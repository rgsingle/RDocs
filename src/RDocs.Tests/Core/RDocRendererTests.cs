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
        Assert.AreEqual("Original", document.Data["title"]);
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
        Assert.AreEqual("Original", document.Data["title"]);
        Assert.IsFalse(document.Data.ContainsKey("Title"));
        Assert.IsFalse(document.Data.ContainsKey("extra"));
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
        var renderer = CreateRenderer("# {{ title }}{# hidden #}", new() { ["title"] = "Updated" });

        Assert.AreEqual("# Updated", renderer.RenderMarkdown());
        Assert.AreEqual("Original", renderer.Document.Data["title"]);
    }

    /// <summary>Checks HTML is rendered from evaluated Markdown including nested includes.</summary>
    [TestMethod]
    public void RenderHTML_EvaluatesOverridesAndNestedIncludesBeforeRendering()
    {
        WithTemporaryDirectory(directory =>
        {
            File.WriteAllText(Path.Combine(directory, "child.rdoc"), "---\n{% INCLUDE \"leaf.rdoc\" WITH entry %}");
            File.WriteAllText(Path.Combine(directory, "leaf.rdoc"), "---\n**{{ entry }}**");
            var renderer = CreateFileRenderer(directory,
                "# {{ title }}\n\n{% INCLUDE \"child.rdoc\" WITH title AS entry %}",
                new() { ["title"] = "Updated" });

            string html = renderer.RenderHTML(Path.Combine(AppContext.BaseDirectory, "templates"));

            StringAssert.Contains(html, "<title>Updated</title>");
            StringAssert.Contains(html, "<h1>Updated</h1><p><strong>Updated</strong></p>");
            StringAssert.Contains(html, "href=\"rdocs.css\"");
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
            var renderer = CreateRenderer("");

            string html = renderer.RenderHTML(directory, "custom.html", "../assets/");

            Assert.AreEqual("<title>Untitled</title><main></main><link href=\"../assets/rdocs.css\">", html);
        });
    }

    /// <summary>Checks evaluation failures precede HTML configuration and template errors.</summary>
    [TestMethod]
    public void RenderHTML_EvaluatesBeforeValidatingTemplates()
    {
        var invalidDocument = CreateRenderer("{{ missing }}");
        Assert.ThrowsExactly<RDocRenderException>(() => invalidDocument.RenderHTML(null));

        var renderer = CreateRenderer("");
        var missingDirectory = Assert.ThrowsExactly<ArgumentNullException>(() => renderer.RenderHTML(null));
        Assert.AreEqual("templateDirectory", missingDirectory.ParamName);
        WithTemporaryDirectory(directory =>
        {
            Assert.ThrowsExactly<FileNotFoundException>(() => renderer.RenderHTML(directory));
            Assert.ThrowsExactly<ArgumentException>(() => renderer.RenderHTML(directory, "../page.html"));
        });
    }

    /// <summary>
    /// Verifies literal sections are emitted in order and comments are omitted.
    /// </summary>
    [TestMethod]
    [DataRow("", "")]
    [DataRow("Literal text", "Literal text")]
    [DataRow("before {# hidden #} middle {# another #} after", "before  middle  after")]
    [DataRow("first\r\n{# hidden #}\r\nlast\r\n", "first\r\nlast\r\n")]
    public void Render_LiteralsAndComments_ReturnsExpectedText(string template, string expected)
    {
        var document = CreateDocument(template);
        var renderer = new RDocRenderer(
            document,
            new ReadOnlyDictionary<string, object?>(
                new Dictionary<string, object?> { ["title"] = "Override" }));

        Assert.AreEqual(expected, renderer.RenderMarkdown());
        Assert.AreEqual(expected, renderer.RenderMarkdown());
        Assert.AreEqual("Original", document.Data["title"]);
        Assert.AreEqual("Override", renderer.Overrides["title"]);
    }

    [TestMethod]
    public void Render_Expressions_UsesMergedDataAndPreservesRawOutput()
    {
        var document = CreateDocument("{{ title }}|{{ Title }}|{{ extra + 2 }}|{{ nil }}|{{ null }}|{{ \"<b>raw</b>\" }}{# comment #}!");
        var renderer = new RDocRenderer(document, new ReadOnlyDictionary<string, object?>(
            new Dictionary<string, object?> { ["title"] = "Changed", ["Title"] = "Distinct", ["extra"] = 40, ["nil"] = null }));

        Assert.AreEqual("Changed|Distinct|42|||<b>raw</b>!", renderer.RenderMarkdown());
        Assert.AreEqual("Changed|Distinct|42|||<b>raw</b>!", renderer.RenderMarkdown());
        Assert.AreEqual("Original", document.Data["title"]);
        Assert.IsFalse(document.Data.ContainsKey("extra"));
    }

    [TestMethod]
    public void Render_NullOverride_ReplacesDocumentValue()
    {
        var renderer = new RDocRenderer(CreateDocument("[{{ title }}]"),
            new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?> { ["title"] = null }));

        Assert.AreEqual("[]", renderer.RenderMarkdown());
    }

    [TestMethod]
    public void Render_Expressions_ReadDocumentDataAndNestedValues()
    {
        var document = new RDocDocument(Path.GetFullPath("renderer.rdoc"),
            "title: Original\nitems:\n  - First\n---\n{{ title.ToUpper() }}: {{ items[0] }}");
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
            var renderer = new RDocRenderer(CreateDocument("{{ 1.5 }}|{{ amount }}"),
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
        var document = CreateDocument("prefix {{ 1 +\r\n missing }}");
        var renderer = new RDocRenderer(document, new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>()));

        var exception = Assert.ThrowsExactly<RDocRenderException>(() => renderer.RenderMarkdown());

        StringAssert.Contains(exception.Message, "Unknown identifier 'missing'");
        Assert.IsInstanceOfType<ExpressionParseException>(exception.InnerException);
        Assert.AreEqual(new SourceLocation(document.FilePath, document.RawText.IndexOf("missing", StringComparison.Ordinal), 4, 2), exception.Location);
    }

    [TestMethod]
    [DataRow("{{ Title }}", "Unknown identifier 'Title'")]
    [DataRow("{{ 1 + }}", "Expression expected")]
    public void Render_InvalidExpression_ReportsParseError(string template, string message)
    {
        var document = CreateDocument(template);
        var renderer = new RDocRenderer(document, new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>()));

        var exception = Assert.ThrowsExactly<RDocRenderException>(() => renderer.RenderMarkdown());

        StringAssert.Contains(exception.Message, message);
        Assert.IsInstanceOfType<ExpressionParseException>(exception.InnerException);
        Assert.AreEqual(document.FilePath, exception.Location?.SourceName);
    }

    [TestMethod]
    [DataRow("{{ 2147483647 + 1 }}", typeof(OverflowException))]
    [DataRow("{{ 1 / 0 }}", typeof(DivideByZeroException))]
    public void Render_ExpressionRuntimeFailure_ReportsLocation(string template, Type exceptionType)
    {
        var document = CreateDocument(template);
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
        var renderer = CreateRenderer("{% IF first %}A{% ELSEIF second %}B{% ELSE %}C{% ENDIF %}",
            new() { ["first"] = first, ["second"] = second });

        Assert.AreEqual(expected, renderer.RenderMarkdown());
    }

    [TestMethod]
    public void Render_Conditional_SkipsUnreachableExpressionsAndEmptyBranch()
    {
        var renderer = CreateRenderer("{% IF true %}ok{% ELSEIF missing %}bad{% ENDIF %}|{% IF false %}{{ missing }}{% ENDIF %}");

        Assert.AreEqual("ok|", renderer.RenderMarkdown());
    }

    /// <summary>
    /// Verifies boundary scans handle nested conditionals across loop iterations.
    /// </summary>
    [TestMethod]
    public void Render_NestedConditionalLoops_ScanMatchingBoundaries()
    {
        var renderer = CreateRenderer(
            "{% FOR i IN 2 %}{% IF i == 0 %}" +
            "{% IF false %}x{% ELSEIF true %}a{% ELSE %}b{% ENDIF %}" +
            "{% ELSEIF i == 1 %}c{% ELSE %}d{% ENDIF %}{% ENDFOR %}");
        Assert.AreEqual("ac", renderer.RenderMarkdown());
    }

    [TestMethod]
    [DataRow("{% IF 1 %}x{% ENDIF %}", "boolean")]
    [DataRow("{% FOR x IN -1 %}x{% ENDFOR %}", "non-negative integer")]
    [DataRow("{% FOR x IN 1.5 %}x{% ENDFOR %}", "non-negative integer")]
    [DataRow("{% FOR x IN null %}x{% ENDFOR %}", "non-negative integer")]
    [DataRow("{% FOREACH x IN null %}x{% ENDFOR %}", "enumerable")]
    [DataRow("{% FOREACH x IN 1 %}x{% ENDFOR %}", "enumerable")]
    public void Render_InvalidControlOperand_ReportsExpressionLocation(string template, string message)
    {
        var renderer = CreateRenderer(template);
        var section = (RDocs.Core.Parsing.Templates.StatementTemplateSection)renderer.Document.Template.Sections[0];

        var exception = Assert.ThrowsExactly<RDocRenderException>(() => renderer.RenderMarkdown());

        StringAssert.Contains(exception.Message, message);
        Assert.AreEqual(section.ExpressionReferences[0].Location, exception.Location);
    }

    [TestMethod]
    public void Render_StatementExpressionError_ReportsTokenLocation()
    {
        var renderer = CreateRenderer("{% IF true && missing %}x{% ENDIF %}");

        var exception = Assert.ThrowsExactly<RDocRenderException>(() => renderer.RenderMarkdown());

        Assert.IsInstanceOfType<ExpressionParseException>(exception.InnerException);
        Assert.AreEqual(renderer.Document.RawText.IndexOf("missing", StringComparison.Ordinal), exception.Location?.Offset);
    }

    [TestMethod]
    public void Render_For_NestedLoopsUseDistinctBindings()
    {
        var renderer = CreateRenderer("{% FOR x IN count %}{{ x }}[{% FOR inner IN x + 1 %}{{ inner }}{% ENDFOR %}]{{ x }};{% ENDFOR %}",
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
            "{% FOR math IN 2 %}{{ math }}{% ENDFOR %}" +
            "{% FOREACH True, False, Null IN tuples INDEX And %}" +
            "{{ True }}{{ False }}{{ Null }}{{ And }}{% ENDFOR %}",
            new() { ["tuples"] = new[] { (3, 4, 5) } });

        Assert.AreEqual("013450", renderer.RenderMarkdown());
    }

    [TestMethod]
    [DataRow("0", "")]
    [DataRow("3L", "012")]
    [DataRow("3U", "012")]
    public void Render_For_HandlesBounds(string bound, string expected)
    {
        var renderer = CreateRenderer("{% FOR i IN " + bound + " %}{{ i }}{% ENDFOR %}");
        Assert.AreEqual(expected, renderer.RenderMarkdown());
    }

    [TestMethod]
    public void Render_Foreach_HandlesIndexAndRemovesBindings()
    {
        var renderer = CreateRenderer("{% FOREACH item IN items INDEX n %}{{ n }}={{ item }};{% ENDFOR %}",
            new() { ["items"] = new[] { "a", "b" } });

        Assert.AreEqual("0=a;1=b;", renderer.RenderMarkdown());
    }

    /// <summary>
    /// Verifies override variables cannot be shadowed even in an unexecuted loop.
    /// </summary>
    [TestMethod]
    public void Render_OverrideCollision_RejectsBindingBeforeExecution()
    {
        var renderer = CreateRenderer("{% IF false %}{% FOR clash IN 1 %}{% ENDFOR %}{% ENDIF %}",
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
        const string text = "{% FOREACH\n  key ,\n  entry IN pairs INDEX\n  pos %}{% ENDFOR %}";
        var renderer = CreateRenderer(text, new() { [name] = 4 });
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
        var document = new RDocDocument(Path.GetFullPath("shared.rdoc"),
            "---\n{% FOR item IN 2 %}{{ item }}{% ENDFOR %}");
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
    [DataRow("{% INCLUDE \"child.rdoc\" WITH data %}", "override")]
    [DataRow("{% INCLUDE \"child.rdoc\" WITH data + \"!\" AS data %}", "override!")]
    public void Render_IncludeVisibleTarget_OverridesChildData(string template, string expected)
    {
        WithTemporaryDirectory(directory =>
        {
            File.WriteAllText(Path.Combine(directory, "child.rdoc"), "data: child\n---\n{{ data }}");
            var document = new RDocDocument(Path.Combine(directory, "root.rdoc"), "data: parent\n---\n" + template);
            var renderer = new RDocRenderer(document,
                new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?> { ["data"] = "override" }));

            Assert.AreEqual(expected, renderer.RenderMarkdown());
        });
    }

    [TestMethod]
    public void Render_Foreach_DestructuresDictionaryAndTuples()
    {
        var renderer = CreateRenderer("{% FOREACH k, v IN map %}{{ k }}={{ v }};{% ENDFOR %}|{% FOREACH a, b, c IN tuples %}{{ a }}{{ b }}{{ c }}{% ENDFOR %}",
            new() { ["map"] = new Dictionary<string, int> { ["x"] = 7 }, ["tuples"] = new[] { (1, 2, 3) } });

        Assert.AreEqual("x=7;|123", renderer.RenderMarkdown());
    }

    [TestMethod]
    public void Render_Foreach_EmptyAndNestedConditional()
    {
        var renderer = CreateRenderer("{% FOREACH item IN empty %}{{ missing }}{% ENDFOR %}{% FOREACH item IN items %}{% IF item > 1 %}{{ item }}{% ELSE %}x{% ENDIF %}{% ENDFOR %}",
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
        var bindings = scenario == 2 ? "a, b, c" : "a, b";
        var renderer = CreateRenderer("{% FOREACH " + bindings + " IN source %}x{% ENDFOR %}", new() { ["source"] = source });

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
        Assert.AreEqual("1", CreateRenderer("{% FOREACH item IN items %}{{ item }}{% ENDFOR %}", data).RenderMarkdown());
        Assert.ThrowsExactly<RDocRenderException>(() => CreateRenderer("{% FOREACH item IN items %}{{ missing }}{% ENDFOR %}", data).RenderMarkdown());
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
        var renderer = CreateRenderer("{% FOREACH a IN items %}{% FOREACH b IN items %}{{ missing }}{% ENDFOR %}{% ENDFOR %}",
            new() { ["items"] = Source() });

        Assert.ThrowsExactly<RDocRenderException>(() => renderer.RenderMarkdown());
        Assert.AreEqual(2, disposed);
    }

    [TestMethod]
    public void Render_LoopBinding_DoesNotLeak()
    {
        var renderer = CreateRenderer("{% FOR i IN 1 %}{{ i }}{% ENDFOR %}{{ i }}");

        var exception = Assert.ThrowsExactly<RDocRenderException>(() => renderer.RenderMarkdown());
        StringAssert.Contains(exception.Message, "Unknown identifier 'i'");
    }

    private static RDocRenderer CreateRenderer(string template, Dictionary<string, object?>? data = null) =>
        new(CreateDocument(template), new ReadOnlyDictionary<string, object?>(data ?? new Dictionary<string, object?>()));

    [TestMethod]
    public void Render_Include_UsesChildDataAndExplicitMappedOverrides()
    {
        WithTemporaryDirectory(directory =>
        {
            File.WriteAllText(Path.Combine(directory, "defaults.rdoc"), "extra: imported\ntitle: imported\n---\nignored");
            File.WriteAllText(Path.Combine(directory, "child.rdoc"), "%IMPORT:\n  - defaults.rdoc\ntitle: child\nentry: default\nnullable: not-null\n---\n[{{ title }}:{{ entry }}:{{ extra }}:{{ nullable }}]");
            var renderer = CreateFileRenderer(directory, "before {% INCLUDE \"child.rdoc\" WITH title AS entry, nil AS nullable %} after",
                new() { ["title"] = "parent override", ["nil"] = null });

            Assert.AreEqual("before [child:parent override:imported:] after", renderer.RenderMarkdown());
            Assert.AreEqual("before [child:parent override:imported:] after", renderer.RenderMarkdown());
            Assert.AreEqual("Original", renderer.Document.Data["title"]);
        });
    }

    [TestMethod]
    public void Render_Include_ResolvesNestedPathsAndLoopBindings()
    {
        WithTemporaryDirectory(directory =>
        {
            Directory.CreateDirectory(Path.Combine(directory, "sub"));
            File.WriteAllText(Path.Combine(directory, "sub", "child.rdoc"), "---\nC{% INCLUDE \"../leaf.rdoc\" WITH i %}");
            File.WriteAllText(Path.Combine(directory, "leaf.rdoc"), "---\n{{ i }}");
            var renderer = CreateFileRenderer(directory, "{% FOR i IN 3 %}{% INCLUDE \"sub/child.rdoc\" WITH i %}{% ENDFOR %}");

            Assert.AreEqual("C0C1C2", renderer.RenderMarkdown());
        });
    }

    [TestMethod]
    public void Render_Include_WithoutMappingsUsesOnlyChildScope()
    {
        WithTemporaryDirectory(directory =>
        {
            File.WriteAllText(Path.Combine(directory, "child.rdoc"), "title: child\n---\n{{ title }}");
            var renderer = CreateFileRenderer(directory, "{% INCLUDE \"child.rdoc\" %}");
            Assert.AreEqual("child", renderer.RenderMarkdown());

            File.WriteAllText(Path.Combine(directory, "child.rdoc"), "---\n{{ title }}");
            var exception = Assert.ThrowsExactly<RDocRenderException>(() => renderer.RenderMarkdown());
            Assert.AreEqual(Path.Combine(directory, "child.rdoc"), exception.Location?.SourceName);
            StringAssert.Contains(exception.Message, "Unknown identifier 'title'");
        });
    }

    [TestMethod]
    public void Render_Include_MappingExpressionsUseCallerScopeIndependently()
    {
        WithTemporaryDirectory(directory =>
        {
            File.WriteAllText(Path.Combine(directory, "child.rdoc"), "---\n{{ first }}:{{ b }}");
            var renderer = CreateFileRenderer(directory, "{% INCLUDE \"child.rdoc\" WITH a + 1 AS first, a AS b %}", new() { ["a"] = 4 });
            Assert.AreEqual("5:4", renderer.RenderMarkdown());
        });
    }

    [TestMethod]
    public void Parse_Include_SkippedBranchRequiresExistingTarget()
    {
        WithTemporaryDirectory(directory =>
        {
            var error = Assert.ThrowsExactly<TemplateParseException>(
                () => CreateFileRenderer(directory, "{% IF false %}{% INCLUDE \"missing.rdoc\" %}{% ENDIF %}ok"));
            StringAssert.Contains(error.Message, "missing.rdoc");
        });
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("   ")]
    public void Render_Include_InvalidPath_ReportsLocation(string target)
    {
        var exception = Assert.ThrowsExactly<TemplateParseException>(() => CreateRenderer("{% INCLUDE \"" + target + "\" %}"));
        Assert.IsNotNull(exception.Location);
        StringAssert.Contains(exception.Message, "relative path");
    }

    [TestMethod]
    public void Render_Include_AbsolutePath_ReportsLocation()
    {
        var path = Path.GetFullPath("child.rdoc").Replace("\\", "/");
        var exception = Assert.ThrowsExactly<TemplateParseException>(() => CreateRenderer("{% INCLUDE \"" + path + "\" %}"));
        Assert.IsNotNull(exception.Location);
        StringAssert.Contains(exception.Message, "relative path");
    }

    [TestMethod]
    public void Render_Include_MissingFile_ReportsCallerAndCause()
    {
        WithTemporaryDirectory(directory =>
        {
            var exception = Assert.ThrowsExactly<TemplateParseException>(
                () => CreateFileRenderer(directory, "{% INCLUDE \"missing.rdoc\" %}"));
            Assert.IsNotNull(exception.Location);
            StringAssert.Contains(exception.Message, "missing.rdoc");
        });
    }

    [TestMethod]
    public void Render_Include_InvalidMapping_ReportsCallerExpressionLocation()
    {
        WithTemporaryDirectory(directory =>
        {
            File.WriteAllText(Path.Combine(directory, "child.rdoc"), "---\n");
            var renderer = CreateFileRenderer(directory, "{% INCLUDE \"child.rdoc\" WITH missing AS entry %}");
            var exception = Assert.ThrowsExactly<RDocRenderException>(() => renderer.RenderMarkdown());
            Assert.AreEqual(renderer.Document.RawText.IndexOf("missing", StringComparison.Ordinal), exception.Location?.Offset);
            Assert.IsInstanceOfType<ExpressionParseException>(exception.InnerException);
        });
    }

    [TestMethod]
    public void Render_Include_InvalidChild_ReportsChildLocation()
    {
        WithTemporaryDirectory(directory =>
        {
            var child = Path.Combine(directory, "child.rdoc");
            File.WriteAllText(child, "---\n{% INVALID %}");
            var renderer = CreateFileRenderer(directory, "{% INCLUDE \"child.rdoc\" %}");
            var exception = Assert.ThrowsExactly<TemplateParseException>(() => renderer.RenderMarkdown());
            Assert.AreEqual(child, exception.Location?.SourceName);
        });
    }

    [TestMethod]
    public void Render_Include_CycleIsReportedButRepeatedIncludesAreAllowed()
    {
        WithTemporaryDirectory(directory =>
        {
            var child = Path.Combine(directory, "child.rdoc");
            File.WriteAllText(child, "---\nx");
            var renderer = CreateFileRenderer(directory, "{% INCLUDE \"child.rdoc\" %}{% INCLUDE \"child.rdoc\" %}");
            Assert.AreEqual("xx", renderer.RenderMarkdown());
            File.WriteAllText(Path.Combine(directory, "root.rdoc"), "---\n");
            File.WriteAllText(child, "---\n{% INCLUDE \"root.rdoc\" %}");
            var exception = Assert.ThrowsExactly<RDocRenderException>(() => renderer.RenderMarkdown());
            Assert.AreEqual(child, exception.Location?.SourceName);
            StringAssert.Contains(exception.Message, "Circular INCLUDE");
        });
    }

    private static RDocRenderer CreateFileRenderer(
        string directory,
        string template,
        Dictionary<string, object?>? data = null
    ) =>
        new(new RDocDocument(Path.Combine(directory, "root.rdoc"), "title: Original\n---\n" + template),
            new ReadOnlyDictionary<string, object?>(data ?? new Dictionary<string, object?>()));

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
    /// Parses a document from supplied text without reading a file.
    /// </summary>
    private static RDocDocument CreateDocument(string template = "{{ title }}") =>
        new(Path.GetFullPath("renderer.rdoc"), "title: Original\n---\n" + template);
}
