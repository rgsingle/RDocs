using System.Collections.ObjectModel;
using RDocs.Core;
using RDocs.Core.Parsing.Templates;

namespace RDocs.Tests.Core;

/// <summary>
/// Verifies template scanning, validation, and source resolution.
/// </summary>
[TestClass]
public sealed class RDocTemplateTests
{
    /// <summary>
    /// Verifies validation requires a successful parse and parsing is single-use.
    /// </summary>
    [TestMethod]
    public void ParseAndValidate_EnforceLifecycle()
    {
        var template = new RDocTemplate("before {{ value + }}");
        Assert.ThrowsExactly<InvalidOperationException>(() => template.Validate());
        template.Parse(Path.GetFullPath("template.rdoc"));
        Assert.ThrowsExactly<InvalidOperationException>(() => template.Parse(Path.GetFullPath("template.rdoc")));
        var sections = template.Sections.ToArray();
        template.Validate();
        template.Validate();
        CollectionAssert.AreEqual(sections, template.Sections.ToArray());
        Assert.AreEqual("value +", template.Sections.OfType<ExpressionTemplateSection>().Single().Expression);
    }

    /// <summary>
    /// Verifies concurrent callers cannot both parse the same template.
    /// </summary>
    [TestMethod]
    public async Task Parse_ConcurrentCalls_OnlyOneSucceeds()
    {
        var template = new RDocTemplate("{{ item }}");
        using var start = new ManualResetEventSlim();
        using var ready = new CountdownEvent(4);
        var path = Path.GetFullPath("parallel.rdoc");
        var tasks = Enumerable.Range(0, 4).Select(_ => Task.Factory.StartNew(() =>
        {
            ready.Signal();
            start.Wait();
            try
            {
                template.Parse(path);
                return true;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)).ToArray();
        var allReady = ready.Wait(TimeSpan.FromSeconds(30));
        start.Set();
        var results = await Task.WhenAll(tasks);
        Assert.IsTrue(allReady);
        Assert.AreEqual(1, results.Count(result => result));
        template.Validate();
    }

    /// <summary>
    /// Verifies a failed parse cannot be retried or validated.
    /// </summary>
    [TestMethod]
    public void Parse_Failure_DoesNotPermitReuseOrValidation()
    {
        var template = new RDocTemplate("{{ unclosed");
        Assert.ThrowsExactly<TemplateParseException>(() => template.Parse(Path.GetFullPath("broken.rdoc")));
        Assert.ThrowsExactly<InvalidOperationException>(() => template.Validate());
        Assert.ThrowsExactly<InvalidOperationException>(() => template.Parse(Path.GetFullPath("broken.rdoc")));
    }

    /// <summary>
    /// Verifies structural and keyword errors are deferred to validation without changing scanned nodes.
    /// </summary>
    [TestMethod]
    [DataRow("{% UNKNOWN thing %}")]
    [DataRow("{% IF condition %}")]
    [DataRow("{% FOR Math IN 2 %}{% ENDFOR %}")]
    [DataRow("{% FOR record IN 2 %}{% ENDFOR %}")]
    [DataRow("{% FOREACH item, item IN pairs %}{% ENDFOR %}")]
    public void Validate_InvalidStructure_DoesNotMutateSections(string text)
    {
        var template = new RDocTemplate(text);
        template.Parse(Path.GetFullPath("structure.rdoc"));
        var sections = template.Sections.ToArray();
        Assert.ThrowsExactly<TemplateParseException>(() => template.Validate());
        CollectionAssert.AreEqual(sections, template.Sections.ToArray());
    }

    /// <summary>
    /// Verifies binding restrictions are reported by validation at the offending name.
    /// </summary>
    [TestMethod]
    [DataRow("{% FOR Math IN 2 %}{% ENDFOR %}", "Math", "Reserved")]
    [DataRow("{% FOREACH item, record IN pairs %}{% ENDFOR %}", "record", "Reserved")]
    [DataRow("{% FOREACH item IN pairs INDEX int %}{% ENDFOR %}", "int", "Reserved")]
    [DataRow("{% FOREACH item, item IN pairs %}{% ENDFOR %}", "item", "Duplicate")]
    [DataRow("{% FOREACH item IN pairs INDEX item %}{% ENDFOR %}", "item", "Duplicate")]
    public void Validate_LoopBindingRestrictions_ReportSourceLocation(string statement, string name, string reason)
    {
        var text = "prefix\n" + statement;
        var template = new RDocTemplate(text);
        var path = Path.GetFullPath("binding-validation.rdoc");
        template.Parse(path);
        var sections = template.Sections.ToArray();

        var error = Assert.ThrowsExactly<TemplateParseException>(() => template.Validate());
        var offset = text.LastIndexOf(name, StringComparison.Ordinal);
        StringAssert.Contains(error.Message, reason);
        Assert.AreEqual(path, error.Location?.SourceName);
        Assert.AreEqual(offset, error.Location?.Offset);
        Assert.AreEqual(2, error.Location?.Line);
        Assert.AreEqual(offset - text.LastIndexOf('\n', offset), error.Location?.Column);
        CollectionAssert.AreEqual(sections, template.Sections.ToArray());
    }

    /// <summary>
    /// Verifies INCLUDE paths are resolved eagerly against the source file.
    /// </summary>
    [TestMethod]
    public void Parse_Include_ResolvesAndRequiresTarget()
    {
        var directory = Path.Combine(Path.GetTempPath(), "RDocs-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var child = Path.Combine(directory, "child.rdoc");
            File.WriteAllText(child, "---\n");
            var template = new RDocTemplate("{% INCLUDE \"child.rdoc\" %}");
            template.Parse(Path.Combine(directory, "parent.rdoc"));
            var include = template.Sections.OfType<IncludeStatementTemplateSection>().Single();
            Assert.AreEqual(child, include.IncludePath);
            template.Validate();

            var missing = new RDocTemplate("{% INCLUDE \"missing.rdoc\" %}");
            var error = Assert.ThrowsExactly<TemplateParseException>(
                () => missing.Parse(Path.Combine(directory, "parent.rdoc")));
            StringAssert.Contains(error.Message, "missing.rdoc");
            Assert.AreEqual(1, error.Location?.Line);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    /// <summary>
    /// Verifies scanning and validation retain only source-ordered syntax nodes.
    /// </summary>
    [TestMethod]
    public void ParseAndValidate_RetainSectionHierarchyAndInstances()
    {
        var directory = Path.Combine(Path.GetTempPath(), "RDocs-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllText(Path.Combine(directory, "child.rdoc"), "---\n");
            var template = new RDocTemplate(
                "raw{# note #}{{ value }}{% IF test %}{% ELSEIF other %}{% ELSE %}{% ENDIF %}" +
                "{% FOR item IN 1 %}{% ENDFOR %}{% FOREACH thing IN things %}{% ENDFOR %}" +
                "{% INCLUDE \"child.rdoc\" %}");
            template.Parse(Path.Combine(directory, "parent.rdoc"));
            var sections = template.Sections.ToArray();
            CollectionAssert.AreEqual(new[]
            {
                typeof(RawTemplateSection), typeof(CommentTemplateSection), typeof(ExpressionTemplateSection),
                typeof(IfStatementTemplateSection), typeof(IfStatementTemplateSection), typeof(StatementTemplateSection),
                typeof(EndIfStatementTemplateSection), typeof(ForStatementTemplateSection), typeof(LoopEndStatementTemplateSection),
                typeof(ForeachStatementTemplateSection), typeof(LoopEndStatementTemplateSection), typeof(IncludeStatementTemplateSection)
            }, sections.Select(section => section.GetType()).ToArray());
            template.Validate();
            CollectionAssert.AreEqual(sections, template.Sections.ToArray());
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    /// <summary>
    /// Verifies expression errors are deferred until rendering.
    /// </summary>
    [TestMethod]
    public void Document_InvalidExpression_IsRejectedOnlyWhenRendered()
    {
        var path = Path.GetFullPath("expression.rdoc");
        var document = new RDocDocument(path, "---\n{{ 1 + }}");
        Assert.IsNotNull(document.Template);
        var renderer = new RDocRenderer(document,
            new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>()));
        Assert.ThrowsExactly<RDocRenderException>(() => renderer.RenderMarkdown());
    }

    /// <summary>
    /// Verifies statement expressions are not parsed during template validation.
    /// </summary>
    [TestMethod]
    [DataRow("{% IF 1 + %}{% ENDIF %}")]
    [DataRow("{% FOR item IN 1 + %}{% ENDFOR %}")]
    [DataRow("{% FOREACH item IN 1 + %}{% ENDFOR %}")]
    public void Document_InvalidStatementExpression_IsRejectedOnlyWhenRendered(string text)
    {
        var document = new RDocDocument(Path.GetFullPath("expression.rdoc"), "---\n" + text);
        document.Template.Validate();
        var renderer = new RDocRenderer(document,
            new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>()));
        Assert.ThrowsExactly<RDocRenderException>(() => renderer.RenderMarkdown());
    }

    /// <summary>
    /// Verifies nested loop collisions are checked by rendering rather than template validation.
    /// </summary>
    [TestMethod]
    public void Document_NestedLoopCollision_IsRejectedDuringRendering()
    {
        const string text = "{% FOR item IN 0 %}{% FOREACH item IN items %}{% ENDFOR %}{% ENDFOR %}";
        var document = new RDocDocument(Path.GetFullPath("nested.rdoc"), "---\n" + text);
        document.Template.Validate();
        var renderer = new RDocRenderer(document,
            new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>()));
        var error = Assert.ThrowsExactly<TemplateParseException>(() => renderer.RenderMarkdown());
        Assert.AreEqual(document.RawText.IndexOf("item IN items", StringComparison.Ordinal), error.Location?.Offset);
    }

    /// <summary>
    /// Verifies all loop binding forms reject enclosing bindings during rendering.
    /// </summary>
    [TestMethod]
    [DataRow("{% FOR clash IN 0 %}{% FOR clash IN 0 %}{% ENDFOR %}{% ENDFOR %}")]
    [DataRow("{% FOR clash IN 0 %}{% FOREACH clash IN items %}{% ENDFOR %}{% ENDFOR %}")]
    [DataRow("{% FOR clash IN 0 %}{% FOREACH first, clash IN items %}{% ENDFOR %}{% ENDFOR %}")]
    [DataRow("{% FOREACH item IN items INDEX clash %}{% FOREACH first IN items INDEX clash %}{% ENDFOR %}{% ENDFOR %}")]
    public void Document_EnclosingBindingForms_AreCheckedAtRender(string text)
    {
        var document = new RDocDocument(Path.GetFullPath("nested.rdoc"), "---\n" + text);
        var renderer = new RDocRenderer(document,
            new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>()));
        var error = Assert.ThrowsExactly<TemplateParseException>(() => renderer.RenderMarkdown());
        Assert.AreEqual(document.RawText.LastIndexOf("clash", StringComparison.Ordinal), error.Location?.Offset);
    }
}
