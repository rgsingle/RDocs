using System.Collections;
using System.Collections.ObjectModel;
using RDocs.CLI;
using RDocs.Core;
using RDocs.Core.Parsing.Templates;
using RDocs.Tests.CLI;

namespace RDocs.Tests.Core
{
    /// <summary>Exercises explicit TOC statements through parsing, evaluation, and CLI output.</summary>
    [TestClass]
    public sealed class TocTests
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "rdocs-toc-" + Guid.NewGuid().ToString("N"));

        /// <summary>Copies checked-in fixtures into an isolated directory.</summary>
        [TestInitialize]
        public void SetUp()
        {
            CopyDirectory(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Toc"), _root);
        }

        /// <summary>Removes the isolated fixture directory.</summary>
        [TestCleanup]
        public void TearDown()
        {
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
        }

        /// <summary>Checks typed expression locations and rejects inline or operand-free statements.</summary>
        [TestMethod]
        public void Parse_Toc_PreservesExpressionAndRequiresStandalone()
        {
            var sections = new TemplateParser().Parse("before\n  {% TOC items[0] %}\nafter", "test.rdoc");
            var toc = (TocStatementTemplateSection)sections[1];
            Assert.AreEqual("items[0]", toc.Entries.Expression);
            Assert.AreEqual(2, toc.Entries.Location.Line);
            Assert.AreEqual(10, toc.Entries.Location.Column);
            Assert.AreEqual(2, toc.Indentation);
            Assert.ThrowsExactly<TemplateParseException>(() => new TemplateParser().Parse("{% TOC %}", "test.rdoc"));
            Assert.ThrowsExactly<TemplateParseException>(() => new TemplateParser().Parse("text {% TOC items %}", "test.rdoc"));
            Assert.ThrowsExactly<TemplateParseException>(() => new TemplateParser().Parse("> {% TOC items %}", "test.rdoc"));
            Assert.ThrowsExactly<TemplateParseException>(() => new TemplateParser().Parse("{% toc items %}", "test.rdoc"));
        }

        /// <summary>Preserves heading IDs without changing ordinary template comments.</summary>
        [TestMethod]
        public void Render_HeadingIdsAndComments_AreDistinguished()
        {
            string source = "# {{ title }} {#explicit}\n\n> ## Nested {#nested}\n\n{# comment #}\ntext";
            var document = new RDocDocument(Path.Combine(_root, "content", "contents.rdoc"), "---\n" + source);
            var overrides = new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?> { ["title"] = "Title" });
            Assert.AreEqual("# Title {#explicit}\n\n> ## Nested {#nested}\n\ntext", new RDocRenderer(document, overrides).Render().Replace("\r\n", "\n"));
            Assert.ThrowsExactly<TemplateParseException>(() => new TemplateParser().Parse("not a heading {#broken}", "test.rdoc"));
        }

        /// <summary>Checks raw and HTML output, spacing, explicit IDs, and escaped labels.</summary>
        [TestMethod]
        public void Render_Fixture_ProducesMarkdownAndLinkedHtml()
        {
            var console = new MemoryConsole();
            var app = new RDocApplication(new CommandLineParser(), new DiagnosticPresenter(), console);
            string input = Path.Combine(_root, "content", "contents.rdoc");
            string templates = Path.Combine(_root, "templates");
            string raw = Path.Combine(_root, "result.md");
            string html = Path.Combine(_root, "result.html");
            Assert.AreEqual((int)ExitCode.Success, app.Run(["render", input, raw]), console.Error.ToString());
            Assert.AreEqual((int)ExitCode.Success, app.Run(["render", input, html, "--templates", templates]), console.Error.ToString());

            string markdown = File.ReadAllText(raw).Replace("\r\n", "\n");
            StringAssert.Contains(markdown, "Before\n\n- [Introduction](#introduction)\n- [Install \\[safely\\] \\& \\<now\\>](#installation)\n\nAfter");
            string page = File.ReadAllText(html).Replace("\r", "").Replace("\n", "");
            StringAssert.Contains(page, "<p>Before</p><ul><li><p><a href=\"#introduction\">Introduction</a></p></li>");
            StringAssert.Contains(page, "<a href=\"#installation\">Install [safely] &amp; &lt;now&gt;</a>");
            StringAssert.Contains(page, "<p>After</p><h2 id=\"introduction\">Introduction</h2><h2 id=\"installation\">Install [safely] &amp; &lt;now&gt;</h2>");
        }

        /// <summary>Checks project overrides flow into the list and mapped include scope.</summary>
        [TestMethod]
        public void Build_ProjectOverridesAndInclude_UsesEvaluatedScope()
        {
            var console = new MemoryConsole();
            var app = new RDocApplication(new CommandLineParser(), new DiagnosticPresenter(), console);
            Assert.AreEqual((int)ExitCode.Success, app.Run(["build", Path.Combine(_root, "project.yaml")]), console.Error.ToString());
            string raw = File.ReadAllText(Path.Combine(_root, "output", "contents.md"));
            string include = File.ReadAllText(Path.Combine(_root, "output", "include.md"));
            string html = File.ReadAllText(Path.Combine(_root, "output", "contents.html"));
            StringAssert.Contains(raw, "- [Project entry](#project)");
            StringAssert.Contains(include, "- [Project entry](#project)");
            StringAssert.Contains(html, "href=\"#project\"");
            Assert.IsFalse(include.Contains("Child default", StringComparison.Ordinal));

            var document = new RDocDocument(Path.Combine(_root, "content", "include.rdoc"),
                "---\nBefore\n{% INCLUDE \"child.rdoc\" WITH items AS local %}\nAfter");
            var entries = new ArrayList { Entry("One", "one") };
            var overrides = new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?> { ["items"] = entries });
            Assert.AreEqual("Before\n\n- [One](#one)\n\nAfter", new RDocRenderer(document, overrides).Render().Replace("\r\n", "\n"));
        }

        /// <summary>Checks each reached expression is enumerated once and inactive branches are skipped.</summary>
        [TestMethod]
        public void Render_LoopsAndBranches_EvaluatesEachExecutedTocOnce()
        {
            var items = new CountingTocList { Entry("One", "one") };
            string template = "{% IF false %}\n{% TOC missing %}\n{% ENDIF %}\n{% FOR i IN 2 %}\n{% TOC items %}\n{% ENDFOR %}\n";
            string rendered = Render(template, items);
            Assert.AreEqual(2, items.EnumerationCount);
            Assert.AreEqual(2, rendered.Split("- [One](#one)", StringSplitOptions.None).Length - 1);
            Assert.AreEqual("before\nafter", Render("before\n{% TOC items %}\nafter", new ArrayList()));
            Assert.AreEqual("before\nafter", Render("before\n{% FOR i IN 0 %}\n{% TOC items %}\n{% ENDFOR %}\nafter", null));
            Assert.AreEqual("- [One](#one)\n\n", Render("{% TOC items[0] %}", new List<object?> { new ArrayList { Entry("One", "one") } }));
        }

        /// <summary>Rejects malformed list and item values with the expression source location.</summary>
        [TestMethod]
        public void Render_InvalidValues_ReportSourceLocation()
        {
            object?[] invalid =
            [
                null, "not a list", new Dictionary<string, object?>(),
                new ArrayList { "not a mapping" },
                new ArrayList { new Dictionary<string, object?> { ["anchor"] = "ok" } },
                new ArrayList { new Dictionary<string, object?> { ["label"] = "valid" } },
                new ArrayList { Entry("", "ok") },
                new ArrayList { Entry("line\nbreak", "ok") },
                new ArrayList { Entry("valid", "") },
                new ArrayList { Entry("valid", "#bad") },
                new ArrayList { Entry("valid", "bad space") },
                new ArrayList { Entry("valid", "unicode-é") },
                new ArrayList { new Dictionary<string, object?> { ["label"] = 7, ["anchor"] = "ok" } },
            ];
            foreach (object? value in invalid)
            {
                var exception = Assert.ThrowsExactly<RDocRenderException>(() => Render("{% TOC items %}", value));
                Assert.AreEqual(2, exception.Location!.Value.Line);
                Assert.AreEqual(8, exception.Location.Value.Column);
                StringAssert.Contains(exception.Message, "TOC");
            }
            Assert.ThrowsExactly<RDocRenderException>(() => Render("{% TOC missing %}", new ArrayList()));
        }

        /// <summary>Rejects unsupported code-fence and indented list contexts, including across includes.</summary>
        [TestMethod]
        public void Render_UnsupportedContexts_ReportErrors()
        {
            var entries = new ArrayList { Entry("One", "one") };
            Assert.ThrowsExactly<RDocRenderException>(() => Render("```\n{% TOC items %}\n```", entries));
            Assert.ThrowsExactly<RDocRenderException>(() => Render("- item\n  {% TOC items %}\n", entries));
            StringAssert.Contains(Render("- item\n {% TOC items %}\n", entries), "\n\n- [One](#one)\n\n");
            StringAssert.Contains(Render("> ```\n{% TOC items %}\n", entries), "\n\n- [One](#one)\n\n");
            string source = "---\n```\n{% INCLUDE \"child.rdoc\" WITH items AS local %}\n```";
            var doc = new RDocDocument(Path.Combine(_root, "content", "include.rdoc"), source);
            var overrides = new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?> { ["items"] = entries });
            Assert.ThrowsExactly<RDocRenderException>(() => new RDocRenderer(doc, overrides).Render());
        }

        /// <summary>Preserves required-file errors and ignores unused component files.</summary>
        [TestMethod]
        public void Render_MissingComponent_FailsWithoutPublishing()
        {
            var console = new MemoryConsole();
            var app = new RDocApplication(new CommandLineParser(), new DiagnosticPresenter(), console);
            string templates = Path.Combine(_root, "templates");
            File.WriteAllText(Path.Combine(templates, "unused.html"), "{{invalid}}");
            string input = Path.Combine(_root, "content", "contents.rdoc");
            string output = Path.Combine(_root, "ok.html");
            Assert.AreEqual((int)ExitCode.Success, app.Run(["render", input, output, "--templates", templates]), console.Error.ToString());
            File.Delete(Path.Combine(templates, "link.html"));
            string missingOutput = Path.Combine(_root, "missing.html");
            Assert.AreEqual((int)ExitCode.ProcessingFailure, app.Run(["render", input, missingOutput, "--templates", templates]));
            StringAssert.Contains(console.Error.ToString(), "link.html");
            Assert.IsFalse(File.Exists(missingOutput));
        }

        /// <summary>Reports invalid TOC data without publishing a CLI output.</summary>
        [TestMethod]
        public void Render_InvalidToc_FailsWithoutPublishing()
        {
            string input = Path.Combine(_root, "content", "contents.rdoc");
            string output = Path.Combine(_root, "invalid.md");
            File.WriteAllText(input, "contents: invalid\n---\n{% TOC contents %}\n");
            var console = new MemoryConsole();
            var app = new RDocApplication(new CommandLineParser(), new DiagnosticPresenter(), console);
            Assert.AreEqual((int)ExitCode.ProcessingFailure, app.Run(["render", input, output]));
            StringAssert.Contains(console.Error.ToString(), "contents.rdoc:3:8");
            Assert.IsFalse(File.Exists(output));
        }

        /// <summary>Renders a template with the supplied list value.</summary>
        private string Render(string template, object? items)
        {
            var document = new RDocDocument(Path.Combine(_root, "content", "contents.rdoc"), "---\n" + template);
            var overrides = new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?> { ["items"] = items });
            return new RDocRenderer(document, overrides).Render().Replace("\r\n", "\n");
        }

        /// <summary>Creates one TOC mapping.</summary>
        private static Dictionary<string, object?> Entry(string label, string anchor) => new() { ["label"] = label, ["anchor"] = anchor };

        /// <summary>Copies a directory tree for an isolated test.</summary>
        private static void CopyDirectory(string source, string destination)
        {
            Directory.CreateDirectory(destination);
            foreach (string file in Directory.GetFiles(source))
                File.Copy(file, Path.Combine(destination, Path.GetFileName(file)));
            foreach (string directory in Directory.GetDirectories(source))
                CopyDirectory(directory, Path.Combine(destination, Path.GetFileName(directory)));
        }
    }
}
