using RDocs.Core;
using RDocs.Dynamic;
using System.Collections.ObjectModel;
using System.Globalization;

namespace RDocs.Tests.Core;

/// <summary>
/// Verifies renderer configuration ownership and partial template rendering.
/// </summary>
[TestClass]
public sealed class RDocRendererTests
{
    /// <summary>
    /// Verifies null documents are rejected with the argument name.
    /// </summary>
    [TestMethod]
    public void Constructor_NullDocument_ThrowsArgumentNullException()
    {
        var exception = Assert.ThrowsExactly<ArgumentNullException>(
            () => new RDocRenderer(null!, new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>())));

        Assert.AreEqual("document", exception.ParamName);
    }

    /// <summary>
    /// Verifies null override dictionaries are rejected with the argument name.
    /// </summary>
    [TestMethod]
    public void Constructor_NullOverrides_ThrowsArgumentNullException()
    {
        var exception = Assert.ThrowsExactly<ArgumentNullException>(
            () => new RDocRenderer(CreateDocument(), null!));

        Assert.AreEqual("overrides", exception.ParamName);
    }

    /// <summary>
    /// Verifies an empty overlay retains the parsed document without modifying its data.
    /// </summary>
    [TestMethod]
    public void Constructor_EmptyOverrides_RetainsDocument()
    {
        var document = CreateDocument();
        var renderer = new RDocRenderer(
            document,
            new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>()));

        Assert.AreSame(document, renderer.Document);
        Assert.IsEmpty(renderer.Overrides);
        Assert.AreEqual("Original", document.Header.Data["title"]);
    }

    /// <summary>
    /// Verifies null overrides, new keys and case-distinct entries remain separate from document data.
    /// </summary>
    [TestMethod]
    public void Constructor_Overrides_PreservesEntriesWithoutMergingDocumentData()
    {
        var document = CreateDocument();
        var entries = new Dictionary<string, object?>
        {
            ["title"] = null,
            ["Title"] = "Distinct",
            ["extra"] = 42,
        };
        var renderer = new RDocRenderer(document, new ReadOnlyDictionary<string, object?>(entries));

        Assert.HasCount(3, renderer.Overrides);
        Assert.IsTrue(renderer.Overrides.ContainsKey("title"));
        Assert.IsNull(renderer.Overrides["title"]);
        Assert.AreEqual("Distinct", renderer.Overrides["Title"]);
        Assert.AreEqual(42, renderer.Overrides["extra"]);
        Assert.AreEqual("Original", document.Header.Data["title"]);
        Assert.IsFalse(document.Header.Data.ContainsKey("Title"));
        Assert.IsFalse(document.Header.Data.ContainsKey("extra"));
    }

    /// <summary>
    /// Verifies caller entry mutations cannot change the snapshot, which uses ordinal lookup.
    /// </summary>
    [TestMethod]
    public void Constructor_SnapshotsEntriesWithOrdinalKeys()
    {
        var entries = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
        {
            ["title"] = "Override",
        };
        var overrides = new ReadOnlyDictionary<string, object?>(entries);
        var renderer = new RDocRenderer(CreateDocument(), overrides);

        entries["title"] = "Changed";
        entries["added"] = true;
        entries.Remove("title");

        Assert.AreNotSame(overrides, renderer.Overrides);
        Assert.HasCount(1, renderer.Overrides);
        Assert.AreEqual("Override", renderer.Overrides["title"]);
        Assert.IsFalse(renderer.Overrides.ContainsKey("Title"));
        Assert.IsFalse(renderer.Overrides.ContainsKey("added"));
    }

    /// <summary>
    /// Verifies the snapshot cannot be edited but intentionally shares nested values.
    /// </summary>
    [TestMethod]
    public void Constructor_SnapshotIsReadOnlyAndShallow()
    {
        var nested = new Dictionary<string, object?> { ["value"] = "Before" };
        var renderer = new RDocRenderer(
            CreateDocument(),
            new ReadOnlyDictionary<string, object?>(
                new Dictionary<string, object?> { ["nested"] = nested }));

        Assert.ThrowsExactly<NotSupportedException>(
            () => ((IDictionary<string, object?>)renderer.Overrides).Add("new", 1));
        nested["value"] = "After";

        Assert.AreSame(nested, renderer.Overrides["nested"]);
        Assert.AreEqual("After", ((Dictionary<string, object?>)renderer.Overrides["nested"]!)["value"]);
    }

    /// <summary>Checks evaluated text uses overrides without modifying document data.</summary>
    [TestMethod]
    public void RenderMarkdown_EvaluatesDocumentWithOverrides()
    {
        var renderer = CreateRenderer("render-markdown-evaluates-document-with-overrides-1.rdoc", new() { ["title"] = "Updated" });

        Assert.AreEqual("# Updated", renderer.RenderMarkdown());
        Assert.AreEqual("Original", renderer.Document.Header.Data["title"]);
    }

    /// <summary>Checks the public Markdown entry point has no include-tracking parameters.</summary>
    [TestMethod]
    public void RenderMarkdown_HasParameterlessPublicEntryPoint()
    {
        var method = typeof(RDocRenderer).GetMethod(nameof(RDocRenderer.RenderMarkdown));

        Assert.IsNotNull(method);
        Assert.AreEqual(0, method.GetParameters().Length);
    }

    /// <summary>Checks HTML is rendered from evaluated Markdown including nested includes.</summary>
    [TestMethod]
    public void RenderHTML_EvaluatesOverridesAndNestedIncludesBeforeRendering()
    {
        var renderer = CreateIncludeRenderer("html", new() { ["title"] = "Updated" });
        string html = renderer.RenderHTML(Path.Combine(AppContext.BaseDirectory, "templates"));
        StringAssert.Contains(html, "<title>Updated</title>");
        StringAssert.Contains(html, "<h1>Updated</h1><p><strong>Updated</strong></p>");
        StringAssert.Contains(html, "<link rel=\"stylesheet\" href=\"style.css\">");
    }

    /// <summary>Evaluates procedure text for HTML while retaining markers in raw output.</summary>
    [TestMethod]
    public void Render_Procedure_EvaluatesBeforeHtmlWithoutChangingRawOutput()
    {
        WithTemporaryDirectory(directory =>
        {
            string path = Path.Combine(directory, "procedure.rdoc");
            File.WriteAllText(path, "title: World\n---\n:::procedure Greeting\n:::step Say hello\nHello {{ title }}.\n:::endstep\n:::endprocedure");
            var renderer = new RDocRenderer(new RDocDocument(path),
                new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>()));
            string markdown = renderer.RenderMarkdown();
            StringAssert.Contains(markdown, ":::step Say hello");
            StringAssert.Contains(markdown, "Hello World.");
            string html = renderer.RenderHTML(null);
            StringAssert.Contains(html, "<ol class=\"rdoc-procedure-steps\">");
            StringAssert.Contains(html, "Hello World.");
            Assert.IsFalse(html.Contains(":::step", StringComparison.Ordinal));
        });
    }

    /// <summary>Checks custom page templates receive the supplied asset prefix.</summary>
    [TestMethod]
    public void RenderHTML_CustomTemplateAndAssetPrefix_AreUsed()
    {
        WithTemporaryDirectory(directory =>
        {
            File.WriteAllText(Path.Combine(directory, "custom.html"),
                "<title>{{title}}</title><main>{{body}}</main><link href=\"{{assetBasePath}}rdocs.css\">");
            var renderer = CreateRenderer("literal-empty.rdoc");

            string html = renderer.RenderHTML(directory, "custom.html", "../assets/");

            Assert.AreEqual("<title>Untitled</title><main></main><link href=\"../assets/rdocs.css\">", html);
        });
    }

    /// <summary>Renders the embedded kit and rejects missing selections without falling back.</summary>
    [TestMethod]
    public void RenderHTML_BuiltInTemplates_RenderAndValidateSelections()
    {
        var renderer = CreateIncludeRenderer("html", new() { ["title"] = "Built in" });
        string html = renderer.RenderHTML(null);
        Assert.AreEqual(renderer.RenderHTML(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "RDocs.Core", "Rendering", "HTML", "Templates")), html);
        StringAssert.Contains(html, "<title>Built in</title>");
        Assert.AreEqual(html, renderer.RenderHTML(null, "page.html"));
        StringAssert.Contains(Assert.ThrowsExactly<FileNotFoundException>(() =>
            renderer.RenderHTML(null, "missing.html")).Message, "missing.html");
        Assert.ThrowsExactly<ArgumentException>(() => renderer.RenderHTML(null, "../page.html"));
        Assert.ThrowsExactly<ArgumentException>(() => renderer.RenderHTML(" "));
    }

    /// <summary>Checks every canonical HTML and CSS file is embedded byte-for-byte.</summary>
    [TestMethod]
    public void BuiltInKit_ContainsCanonicalTemplatesAndStylesheet()
    {
        var assembly = typeof(RDocRenderer).Assembly;
        const string prefix = "RDocs.HtmlTemplates.";
        string directory = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "RDocs.Core", "Rendering", "HTML", "Templates");
        var files = Directory.GetFiles(directory).Select(Path.GetFileName).OrderBy(name => name, StringComparer.Ordinal).ToArray();
        var resources = assembly.GetManifestResourceNames().Where(name => name.StartsWith(prefix, StringComparison.Ordinal))
            .Select(name => name[prefix.Length..]).OrderBy(name => name, StringComparer.Ordinal).ToArray();
        CollectionAssert.AreEqual(files, resources);
        foreach (string? file in files)
        {
            using Stream stream = assembly.GetManifestResourceStream(prefix + file)!;
            using var memory = new MemoryStream();
            stream.CopyTo(memory);
            CollectionAssert.AreEqual(File.ReadAllBytes(Path.Combine(directory, file!)), memory.ToArray());
        }
    }

    /// <summary>Checks evaluation failures precede HTML configuration and template errors.</summary>
    [TestMethod]
    public void RenderHTML_EvaluatesBeforeValidatingTemplates()
    {
        var invalidDocument = CreateRenderer("render-h-t-m-l-evaluates-before-validating-templates-1.rdoc");
        Assert.ThrowsExactly<RDocRenderException>(() => invalidDocument.RenderHTML(null));

        var renderer = CreateRenderer("literal-empty.rdoc");
        WithTemporaryDirectory(directory =>
        {
            Assert.ThrowsExactly<FileNotFoundException>(() => renderer.RenderHTML(directory, "missing.html"));
            Assert.ThrowsExactly<ArgumentException>(() => renderer.RenderHTML(directory, "../page.html"));
        });
    }

    /// <summary>
    /// Verifies literal sections are emitted in order and comments are omitted.
    /// </summary>
    [TestMethod]
    [DataRow("literal-empty.rdoc", "")]
    [DataRow("literal-text.rdoc", "Literal text")]
    [DataRow("literal-comments.rdoc", "before  middle  after")]
    [DataRow("literal-crlf.rdoc", "first\r\nlast\r\n")]
    public void Render_LiteralsAndComments_ReturnsExpectedText(string fixture, string expected)
    {
        var document = CreateDocument(fixture);
        var renderer = new RDocRenderer(
            document,
            new ReadOnlyDictionary<string, object?>(
                new Dictionary<string, object?> { ["title"] = "Override" }));

        Assert.AreEqual(expected, renderer.RenderMarkdown());
        Assert.AreEqual(expected, renderer.RenderMarkdown());
        Assert.AreEqual("Original", document.Header.Data["title"]);
        Assert.AreEqual("Override", renderer.Overrides["title"]);
    }

    [TestMethod]
    public void Render_Expressions_UsesMergedDataAndPreservesRawOutput()
    {
        var document = CreateDocument("render-expressions-uses-merged-data-and-preserves-raw-output-1.rdoc");
        var renderer = new RDocRenderer(document, new ReadOnlyDictionary<string, object?>(
            new Dictionary<string, object?> { ["title"] = "Changed", ["Title"] = "Distinct", ["extra"] = 40, ["nil"] = null }));

        Assert.AreEqual("Changed|Distinct|42|||<b>raw</b>!", renderer.RenderMarkdown());
        Assert.AreEqual("Changed|Distinct|42|||<b>raw</b>!", renderer.RenderMarkdown());
        Assert.AreEqual("Original", document.Header.Data["title"]);
        Assert.IsFalse(document.Header.Data.ContainsKey("extra"));
    }

    [TestMethod]
    public void Render_NullOverride_ReplacesDocumentValue()
    {
        var renderer = new RDocRenderer(CreateDocument("render-null-override-replaces-document-value-1.rdoc"),
            new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?> { ["title"] = null }));

        Assert.AreEqual("[]", renderer.RenderMarkdown());
    }

    [TestMethod]
    public void Render_Expressions_ReadDocumentDataAndNestedValues()
    {
        var document = CreateDocument("document-nested.rdoc");
        var renderer = new RDocRenderer(document, new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>()));

        Assert.AreEqual("ORIGINAL: First", renderer.RenderMarkdown());
    }

    [TestMethod]
    public void Render_Expression_FormatsUsingInvariantCulture()
    {
        var originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            var renderer = new RDocRenderer(CreateDocument("render-expression-formats-using-invariant-culture-1.rdoc"),
                new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?> { ["amount"] = 12.5m }));

            Assert.AreEqual("1.5|12.5", renderer.RenderMarkdown());
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    [TestMethod]
    public void Render_MissingVariable_ReportsExactMultilineLocation()
    {
        var document = CreateDocument("render-missing-variable-reports-exact-multiline-location-1.rdoc");
        var renderer = new RDocRenderer(document, new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>()));

        var exception = Assert.ThrowsExactly<RDocRenderException>(() => renderer.RenderMarkdown());

        StringAssert.Contains(exception.Message, "Unknown identifier 'missing'");
        Assert.IsInstanceOfType<ExpressionParseException>(exception.InnerException);
        Assert.AreEqual(new SourceLocation(document.FilePath, document.RawText.IndexOf("missing", StringComparison.Ordinal), 4, 2), exception.Location);
    }

    [TestMethod]
    [DataRow("invalid-title.rdoc", "Unknown identifier 'Title'")]
    [DataRow("invalid-expression.rdoc", "Expression expected")]
    public void Render_InvalidExpression_ReportsParseError(string fixture, string message)
    {
        var document = CreateDocument(fixture);
        var renderer = new RDocRenderer(document, new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>()));

        var exception = Assert.ThrowsExactly<RDocRenderException>(() => renderer.RenderMarkdown());

        StringAssert.Contains(exception.Message, message);
        Assert.IsInstanceOfType<ExpressionParseException>(exception.InnerException);
        Assert.AreEqual(document.FilePath, exception.Location?.SourceName);
    }

    [TestMethod]
    [DataRow("overflow.rdoc", typeof(OverflowException))]
    [DataRow("divide-zero.rdoc", typeof(DivideByZeroException))]
    public void Render_ExpressionRuntimeFailure_ReportsLocation(string fixture, Type exceptionType)
    {
        var document = CreateDocument(fixture);
        var renderer = new RDocRenderer(document, new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>()));

        var exception = Assert.ThrowsExactly<RDocRenderException>(() => renderer.RenderMarkdown());

        Assert.AreEqual(exceptionType, exception.InnerException?.GetType());
        Assert.AreEqual(document.Template.Sections[0].Location, exception.Location);
    }

    [TestMethod]
    [DataRow(true, true, "A")]
    [DataRow(false, true, "B")]
    [DataRow(false, false, "C")]
    public void Render_Conditional_SelectsOneBranch(bool first, bool second, string expected)
    {
        var renderer = CreateRenderer("render-conditional-selects-one-branch-1.rdoc",
            new() { ["first"] = first, ["second"] = second });

        Assert.AreEqual(expected, renderer.RenderMarkdown());
    }

    [TestMethod]
    public void Render_Conditional_SkipsUnreachableExpressionsAndEmptyBranch()
    {
        var renderer = CreateRenderer("render-conditional-skips-unreachable-expressions-and-empty-branch-1.rdoc");

        Assert.AreEqual("ok|", renderer.RenderMarkdown());
    }

    /// <summary>
    /// Verifies boundary scans handle nested conditionals across loop iterations.
    /// </summary>
    [TestMethod]
    public void Render_NestedConditionalLoops_ScanMatchingBoundaries()
    {
        var renderer = CreateRenderer(
            "render-nested-conditional-loops-scan-matching-boundaries-1.rdoc");
        Assert.AreEqual("ac", renderer.RenderMarkdown());
    }

    [TestMethod]
    [DataRow("control-if.rdoc", "boolean")]
    [DataRow("control-for-negative.rdoc", "non-negative integer")]
    [DataRow("control-for-decimal.rdoc", "non-negative integer")]
    [DataRow("control-for-null.rdoc", "non-negative integer")]
    [DataRow("control-foreach-null.rdoc", "enumerable")]
    [DataRow("control-foreach-number.rdoc", "enumerable")]
    public void Render_InvalidControlOperand_ReportsExpressionLocation(string fixture, string message)
    {
        var renderer = CreateRenderer(fixture);
        var section = (RDocs.Core.Parsing.Templates.StatementTemplateSection)renderer.Document.Template.Sections[0];

        var exception = Assert.ThrowsExactly<RDocRenderException>(() => renderer.RenderMarkdown());

        StringAssert.Contains(exception.Message, message);
        Assert.AreEqual(section.ExpressionReferences[0].Location, exception.Location);
    }

    [TestMethod]
    public void Render_StatementExpressionError_ReportsTokenLocation()
    {
        var renderer = CreateRenderer("render-statement-expression-error-reports-token-location-1.rdoc");

        var exception = Assert.ThrowsExactly<RDocRenderException>(() => renderer.RenderMarkdown());

        Assert.IsInstanceOfType<ExpressionParseException>(exception.InnerException);
        Assert.AreEqual(renderer.Document.RawText.IndexOf("missing", StringComparison.Ordinal), exception.Location?.Offset);
    }

    [TestMethod]
    public void Render_For_NestedLoopsUseDistinctBindings()
    {
        var renderer = CreateRenderer("render-for-nested-loops-use-distinct-bindings-1.rdoc",
            new() { ["count"] = 3 });

        Assert.AreEqual("0[0]0;1[01]1;2[012]2;", renderer.RenderMarkdown());
        Assert.AreEqual("0[0]0;1[01]1;2[012]2;", renderer.RenderMarkdown());
    }

    /// <summary>
    /// Verifies permitted case variants and ordinary bindings resolve during rendering.
    /// </summary>
    [TestMethod]
    public void Render_Loops_ResolveOrdinaryAndCaseVariantBindings()
    {
        var renderer = CreateRenderer(
            "render-loops-resolve-ordinary-and-case-variant-bindings-1.rdoc",
            new() { ["tuples"] = new[] { (3, 4, 5) } });

        Assert.AreEqual("013450", renderer.RenderMarkdown());
    }

    [TestMethod]
    [DataRow("bound-zero.rdoc", "")]
    [DataRow("bound-long.rdoc", "012")]
    [DataRow("bound-uint.rdoc", "012")]
    public void Render_For_HandlesBounds(string fixture, string expected)
    {
        var renderer = CreateRenderer(fixture);
        Assert.AreEqual(expected, renderer.RenderMarkdown());
    }

    [TestMethod]
    public void Render_Foreach_HandlesIndexAndRemovesBindings()
    {
        var renderer = CreateRenderer("render-foreach-handles-index-and-removes-bindings-1.rdoc",
            new() { ["items"] = new[] { "a", "b" } });

        Assert.AreEqual("0=a;1=b;", renderer.RenderMarkdown());
    }

    /// <summary>
    /// Verifies override variables cannot be shadowed even in an unexecuted loop.
    /// </summary>
    [TestMethod]
    public void Render_OverrideCollision_RejectsBindingBeforeExecution()
    {
        var renderer = CreateRenderer("render-override-collision-rejects-binding-before-execution-1.rdoc",
            new() { ["clash"] = 4 });
        var exception = Assert.ThrowsExactly<TemplateParseException>(() => renderer.RenderMarkdown());
        Assert.AreEqual(renderer.Document.RawText.IndexOf("clash", StringComparison.Ordinal), exception.Location?.Offset);
        StringAssert.Contains(exception.Message, "clash");
    }

    /// <summary>
    /// Verifies every multiline binding reports its own collision location.
    /// </summary>
    [TestMethod]
    [DataRow("key")]
    [DataRow("entry")]
    [DataRow("pos")]
    public void Render_MultilineLoopCollision_ReportsBinding(string name)
    {
        var renderer = CreateRenderer("multiline-loop.rdoc", new() { [name] = 4 });
        var exception = Assert.ThrowsExactly<TemplateParseException>(() => renderer.RenderMarkdown());
        Assert.AreEqual(renderer.Document.RawText.IndexOf(name, StringComparison.Ordinal), exception.Location?.Offset);
        StringAssert.Contains(exception.Message, $"'{name}'");
    }

    /// <summary>
    /// Verifies renderers sharing a template keep visible binding checks independent.
    /// </summary>
    [TestMethod]
    public async Task Render_SharedTemplate_SeparatesConcurrentVisibleBindings()
    {
        var document = CreateDocument("shared-loop.rdoc");
        var allowed = new RDocRenderer(document,
            new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>()));
        var conflicting = new RDocRenderer(document,
            new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?> { ["item"] = 9 }));
        var tasks = Enumerable.Range(0, 20).Select(index => Task.Run(() =>
        {
            if (index % 2 == 0)
                return allowed.RenderMarkdown();
            var error = Assert.ThrowsExactly<TemplateParseException>(() => conflicting.RenderMarkdown());
            StringAssert.Contains(error.Message, "item");
            return "collision";
        }));

        var results = await Task.WhenAll(tasks);
        Assert.AreEqual(10, results.Count(result => result == "01"));
        Assert.AreEqual(10, results.Count(result => result == "collision"));
    }

    /// <summary>
    /// Verifies bare and explicit INCLUDE targets can override child data.
    /// </summary>
    [TestMethod]
    [DataRow("target-bare", "override")]
    [DataRow("target-explicit", "override!")]
    public void Render_IncludeVisibleTarget_OverridesChildData(string fixture, string expected)
    {
        var renderer = CreateIncludeRenderer(fixture, new() { ["data"] = "override" });
        Assert.AreEqual(expected, renderer.RenderMarkdown());
    }

    [TestMethod]
    public void Render_Foreach_DestructuresDictionaryAndTuples()
    {
        var renderer = CreateRenderer("render-foreach-destructures-dictionary-and-tuples-1.rdoc",
            new() { ["map"] = new Dictionary<string, int> { ["x"] = 7 }, ["tuples"] = new[] { (1, 2, 3) } });

        Assert.AreEqual("x=7;|123", renderer.RenderMarkdown());
    }

    [TestMethod]
    public void Render_Foreach_EmptyAndNestedConditional()
    {
        var renderer = CreateRenderer("render-foreach-empty-and-nested-conditional-1.rdoc",
            new() { ["empty"] = Array.Empty<int>(), ["items"] = new[] { 1, 2, 3 } });

        Assert.AreEqual("x23", renderer.RenderMarkdown());
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(2)]
    public void Render_Foreach_InvalidDestructuring_ReportsLocation(int scenario)
    {
        object source = scenario switch { 0 => new[] { 1 }, 1 => new[] { (1, 2, 3) }, _ => new[] { (Key: "x", Value: 1) } };
        var fixture = scenario == 2 ? "destructure-three.rdoc" : "destructure-two.rdoc";
        var renderer = CreateRenderer(fixture, new() { ["source"] = source });

        var exception = Assert.ThrowsExactly<RDocRenderException>(() => renderer.RenderMarkdown());

        StringAssert.Contains(exception.Message, "FOREACH");
        Assert.AreEqual(((RDocs.Core.Parsing.Templates.StatementTemplateSection)renderer.Document.Template.Sections[0]).KeywordLocation, exception.Location);
    }

    [TestMethod]
    public void Render_Foreach_DisposesEnumeratorOnSuccessAndFailure()
    {
        var disposed = 0;
        IEnumerable<int> Source()
        {
            try { yield return 1; }
            finally { disposed++; }
        }
        var data = new Dictionary<string, object?> { ["items"] = Source() };
        Assert.AreEqual("1", CreateRenderer("render-foreach-disposes-enumerator-on-success-and-failure-1.rdoc", data).RenderMarkdown());
        Assert.ThrowsExactly<RDocRenderException>(() => CreateRenderer("render-foreach-disposes-enumerator-on-success-and-failure-2.rdoc", data).RenderMarkdown());
        Assert.AreEqual(2, disposed);
    }

    [TestMethod]
    public void Render_Foreach_NestedFailureDisposesBothEnumerators()
    {
        var disposed = 0;
        IEnumerable<int> Source()
        {
            try { yield return 1; }
            finally { disposed++; }
        }
        var renderer = CreateRenderer("render-foreach-nested-failure-disposes-both-enumerators-1.rdoc",
            new() { ["items"] = Source() });

        Assert.ThrowsExactly<RDocRenderException>(() => renderer.RenderMarkdown());
        Assert.AreEqual(2, disposed);
    }

    [TestMethod]
    public void Render_LoopBinding_DoesNotLeak()
    {
        var renderer = CreateRenderer("render-loop-binding-does-not-leak-1.rdoc");

        var exception = Assert.ThrowsExactly<RDocRenderException>(() => renderer.RenderMarkdown());
        StringAssert.Contains(exception.Message, "Unknown identifier 'i'");
    }

    /// <summary>Creates a renderer for a checked-in fixture.</summary>
    private static RDocRenderer CreateRenderer(string fixture, Dictionary<string, object?>? data = null) =>
        new(CreateDocument(fixture), new ReadOnlyDictionary<string, object?>(data ?? new Dictionary<string, object?>()));

    [TestMethod]
    public void Render_Include_UsesChildDataAndExplicitMappedOverrides()
    {
        var renderer = CreateIncludeRenderer("scoped", new() { ["title"] = "parent override", ["nil"] = null });
        Assert.AreEqual("before [child:parent override:imported:] after", renderer.RenderMarkdown());
        Assert.AreEqual("before [child:parent override:imported:] after", renderer.RenderMarkdown());
        Assert.AreEqual("Original", renderer.Document.Header.Data["title"]);
    }

    [TestMethod]
    public void Render_Include_ResolvesNestedPathsAndLoopBindings()
    {
        var renderer = CreateIncludeRenderer("loop");
        Assert.AreEqual("C0C1C2", renderer.RenderMarkdown());
    }

    [TestMethod]
    public void Render_Include_WithoutMappingsUsesOnlyChildScope()
    {
        var renderer = CreateIncludeRenderer("scope");
        Assert.AreEqual("child", renderer.RenderMarkdown());
        string child = IncludeFixture("scope", "child.rdoc");
        byte[] original = File.ReadAllBytes(child);
        try
        {
            File.Copy(IncludeFixture("scope-missing", "child.rdoc"), child, overwrite: true);
            var exception = Assert.ThrowsExactly<RDocRenderException>(() => renderer.RenderMarkdown());
            Assert.AreEqual(child, exception.Location?.SourceName);
            StringAssert.Contains(exception.Message, "Unknown identifier 'title'");
        }
        finally
        {
            File.WriteAllBytes(child, original);
        }
    }

    [TestMethod]
    public void Render_Include_MappingExpressionsUseCallerScopeIndependently()
    {
        var renderer = CreateIncludeRenderer("mapping", new() { ["a"] = 4 });
        Assert.AreEqual("5:4", renderer.RenderMarkdown());
    }

    [TestMethod]
    public void Parse_Include_SkippedBranchRequiresExistingTarget()
    {
        var error = Assert.ThrowsExactly<TemplateParseException>(() => CreateIncludeRenderer("skipped"));
        StringAssert.Contains(error.Message, "missing.rdoc");
    }

    [TestMethod]
    [DataRow("include-empty.rdoc")]
    [DataRow("include-blank.rdoc")]
    public void Render_Include_InvalidPath_ReportsLocation(string fixture)
    {
        var exception = Assert.ThrowsExactly<TemplateParseException>(() => CreateRenderer(fixture));
        Assert.IsNotNull(exception.Location);
        StringAssert.Contains(exception.Message, "relative path");
    }

    [TestMethod]
    public void Render_Include_AbsolutePath_ReportsLocation()
    {
        var exception = Assert.ThrowsExactly<TemplateParseException>(() => CreateRenderer("include-absolute.rdoc"));
        Assert.IsNotNull(exception.Location);
        StringAssert.Contains(exception.Message, "relative path");
    }

    [TestMethod]
    public void Render_Include_MissingFile_ReportsCallerAndCause()
    {
        var exception = Assert.ThrowsExactly<TemplateParseException>(() => CreateIncludeRenderer("missing"));
        Assert.IsNotNull(exception.Location);
        StringAssert.Contains(exception.Message, "missing.rdoc");
    }

    [TestMethod]
    public void Render_Include_InvalidMapping_ReportsCallerExpressionLocation()
    {
        var renderer = CreateIncludeRenderer("invalid-mapping");
        var exception = Assert.ThrowsExactly<RDocRenderException>(() => renderer.RenderMarkdown());
        Assert.AreEqual(renderer.Document.RawText.IndexOf("missing", StringComparison.Ordinal), exception.Location?.Offset);
        Assert.IsInstanceOfType<ExpressionParseException>(exception.InnerException);
    }

    [TestMethod]
    public void Render_Include_InvalidChild_ReportsChildLocation()
    {
        var renderer = CreateIncludeRenderer("invalid-child");
        var exception = Assert.ThrowsExactly<TemplateParseException>(() => renderer.RenderMarkdown());
        Assert.AreEqual(IncludeFixture("invalid-child", "child.rdoc"), exception.Location?.SourceName);
    }

    [TestMethod]
    public void Render_Include_CycleIsReportedButRepeatedIncludesAreAllowed()
    {
        var repeated = CreateIncludeRenderer("repeated");
        Assert.AreEqual("xx", repeated.RenderMarkdown());
        string child = IncludeFixture("repeated", "child.rdoc");
        byte[] original = File.ReadAllBytes(child);
        try
        {
            File.Copy(IncludeFixture("cycle", "child.rdoc"), child, overwrite: true);
            var exception = Assert.ThrowsExactly<RDocRenderException>(() => repeated.RenderMarkdown());
            Assert.AreEqual(child, exception.Location?.SourceName);
            StringAssert.Contains(exception.Message, "Circular INCLUDE");
        }
        finally
        {
            File.WriteAllBytes(child, original);
        }
    }

    /// <summary>Creates a renderer for a checked-in include fixture graph.</summary>
    private static RDocRenderer CreateIncludeRenderer(string fixture, Dictionary<string, object?>? data = null) =>
        new(new RDocDocument(IncludeFixture(fixture, "root.rdoc")),
            new ReadOnlyDictionary<string, object?>(data ?? new Dictionary<string, object?>()));

    /// <summary>Gets a file from a checked-in include fixture graph.</summary>
    private static string IncludeFixture(string fixture, string filename) =>
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "RenderIncludes", fixture, filename);

    private static void WithTemporaryDirectory(Action<string> action)
    {
        var directory = Path.Combine(Path.GetTempPath(), "RDocs-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            action(directory);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    /// <summary>
    /// Loads a checked-in renderer document fixture.
    /// </summary>
    private static RDocDocument CreateDocument(string fixture = "default.rdoc") =>
        new(Path.Combine(AppContext.BaseDirectory, "Fixtures", "RendererCases", fixture));
}
