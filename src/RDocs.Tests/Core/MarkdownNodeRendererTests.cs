using RDocs.Core.Parsing.Markdown;
using RDocs.Core.Rendering.HTML;

namespace RDocs.Tests.Core
{
    /// <summary>Exercises Markdown fragment rendering and required component templates.</summary>
    [TestClass]
    public sealed class MarkdownNodeRendererTests
    {
        private static readonly string _templates = Path.Combine(AppContext.BaseDirectory, "templates");

        /// <summary>Renders every step and links each nonfinal step to the next.</summary>
        [TestMethod]
        public void Render_Procedure_RendersVisibleStepsAndNextTarget()
        {
            string html = Render(":::procedure Setup\n:::step First\n**One**\n:::endstep\n:::step Second\nTwo\n:::endstep\n:::endprocedure");
            StringAssert.Contains(html, "<ol class=\"rdoc-procedure-steps\">");
            StringAssert.Contains(html, "id=\"rdoc-procedure-step-1\"");
            StringAssert.Contains(html, "id=\"rdoc-procedure-step-2\"");
            StringAssert.Contains(html, "<strong>One</strong>");
            StringAssert.Contains(html, "data-rdoc-next=\"rdoc-procedure-step-2\" hidden>Next</button>");
            Assert.AreEqual(1, html.Split("data-rdoc-next=").Length - 1);
        }

        /// <summary>Uses distinct IDs for procedures and existing heading IDs in a page.</summary>
        [TestMethod]
        public void Render_Procedures_AvoidHeadingAndStepIdCollisions()
        {
            var document = new MarkdownParser().Parse("# Heading {#rdoc-procedure-step-1}\n\n" +
                ":::procedure\n:::step First\none\n:::endstep\n:::step Second\ntwo\n:::endstep\n:::endprocedure\n\n" +
                ":::procedure\n:::step Third\nthree\n:::endstep\n:::endprocedure");
            string html = new MarkdownRenderer(document, _templates).Render();
            StringAssert.Contains(html, "id=\"rdoc-procedure-step-1\"");
            StringAssert.Contains(html, "id=\"rdoc-procedure-step-2\"");
            StringAssert.Contains(html, "data-rdoc-next=\"rdoc-procedure-step-3\"");
            StringAssert.Contains(html, "id=\"rdoc-procedure-step-4\"");
            Assert.AreEqual(1, html.Split("<script src=\"rdocs.js\" defer>").Length - 1);
            Assert.IsFalse(html.Contains("function targetFor", StringComparison.Ordinal));
        }

        /// <summary>Rejects malformed procedures rather than silently dropping diagnostics.</summary>
        [TestMethod]
        public void Render_MalformedProcedure_ReportsEvaluatedLocation()
        {
            var document = new MarkdownParser().Parse("text\n\n:::procedure Bad\n:::step One\nbody");
            var exception = Assert.ThrowsExactly<FormatException>(() => new MarkdownRenderer(document, _templates).Render());
            StringAssert.Contains(exception.Message, "evaluated line 3");
        }

        /// <summary>Preserves older page overrides without enabling nonfunctional controls.</summary>
        [TestMethod]
        public void Render_ProcedureWithOldPage_KeepsNextHidden()
        {
            string directory = Path.Combine(Path.GetTempPath(), "rdocs-render-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                File.WriteAllText(Path.Combine(directory, "page.html"), "<title>{{title}}</title>{{body}}");
                var document = new MarkdownParser().Parse(":::procedure\n:::step First\none\n:::endstep\n:::step Second\ntwo\n:::endstep\n:::endprocedure");
                string html = new MarkdownRenderer(document, directory).Render();
                StringAssert.Contains(html, "hidden>Next</button>");
                Assert.IsFalse(html.Contains("<script", StringComparison.Ordinal));
            }
            finally { Directory.Delete(directory, true); }
        }

        /// <summary>Supports procedure component overrides and the optional page script placeholder.</summary>
        [TestMethod]
        public void Render_Procedure_CustomComponentsAndPageAreUsed()
        {
            string directory = Path.Combine(Path.GetTempPath(), "rdocs-render-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                File.WriteAllText(Path.Combine(directory, "page.html"), "<title>{{title}}</title>{{body}}<script src=\"{{assetBasePath}}rdocs.js\" defer></script>");
                File.WriteAllText(Path.Combine(directory, "procedure.html"), "<section data-rdoc-procedure>{{title}}<ol>{{children}}</ol></section>");
                File.WriteAllText(Path.Combine(directory, "procedure-step.html"), "<li data-rdoc-step{{idAttribute}} tabindex=\"-1\">{{title}}{{children}}{{next}}</li>");
                File.WriteAllText(Path.Combine(directory, "procedure-title.html"), "<header>{{children}}</header>");
                File.WriteAllText(Path.Combine(directory, "procedure-step-title.html"), "<h3>{{children}}</h3>");
                File.WriteAllText(Path.Combine(directory, "procedure-next.html"), "<button type=\"button\" data-rdoc-next=\"{{targetId}}\" hidden>Continue</button>");
                var document = new MarkdownParser().Parse(":::procedure <Setup>\n:::step First\none\n:::endstep\n:::step Second\ntwo\n:::endstep\n:::endprocedure");
                string html = new MarkdownRenderer(document, directory, assetBasePath: "../assets/").Render();
                StringAssert.Contains(html, "<section data-rdoc-procedure>");
                StringAssert.Contains(html, "<header>&lt;Setup&gt;</header>");
                StringAssert.Contains(html, "<h3>First</h3>");
                StringAssert.Contains(html, "data-rdoc-next=\"rdoc-procedure-step-2\" hidden>Continue</button>");
                StringAssert.Contains(html, "<script src=\"../assets/rdocs.js\" defer></script>");
                Assert.IsFalse(html.Contains("function targetFor", StringComparison.Ordinal));
            }
            finally { Directory.Delete(directory, true); }
        }

        /// <summary>Renders an isolated step as a non-navigating extension fragment.</summary>
        [TestMethod]
        public void Render_StandaloneStep_HasIdAndNoNextControl()
        {
            var document = new MarkdownParser().Parse(":::procedure\n:::step First\nbody\n:::endstep\n:::endprocedure");
            MarkdownNode step = document.Blocks[0].Children.Single(node => node.Kind == MarkdownKind.ProcedureStep);
            string html = new MarkdownNodeRenderer(_templates).Render(step);
            StringAssert.Contains(html, "data-rdoc-step id=\"rdoc-procedure-step-1\"");
            StringAssert.Contains(html, "body");
            Assert.IsFalse(html.Contains("data-rdoc-next", StringComparison.Ordinal));
        }

        /// <summary>Rejects an extension with no registered HTML component.</summary>
        [TestMethod]
        public void Render_UnregisteredExtension_FailsExplicitly()
        {
            var span = new MarkdownSpan(0, 0, 1, 1);
            var node = new MarkdownExtensionContainerNode(MarkdownKind.ExtensionContainer, "unknown",
                span, span, span, Array.Empty<MarkdownNode>());
            var error = Assert.ThrowsExactly<InvalidOperationException>(() => new MarkdownNodeRenderer(_templates).Render(node));
            StringAssert.Contains(error.Message, "unknown");
        }

        /// <summary>Validates placeholders on the independently overridable navigation component.</summary>
        [TestMethod]
        public void Render_ProcedureNextWithInvalidPlaceholder_Fails()
        {
            string directory = Path.Combine(Path.GetTempPath(), "rdocs-render-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                File.WriteAllText(Path.Combine(directory, "procedure-next.html"), "<button>{{children}}</button>");
                var document = new MarkdownParser().Parse(":::procedure\n:::step First\none\n:::endstep\n:::step Second\ntwo\n:::endstep\n:::endprocedure");
                var error = Assert.ThrowsExactly<FormatException>(() => new MarkdownNodeRenderer(directory).Render(document.Blocks[0]));
                StringAssert.Contains(error.Message, "procedure-next.html");
            }
            finally { Directory.Delete(directory, true); }
        }

        /// <summary>Renders Markdown using the supplied example templates.</summary>
        private static string Render(
            string source
        ) => RenderDocument(new MarkdownNodeRenderer(_templates), new MarkdownParser().Parse(source));

        /// <summary>Renders each top-level node in order for fragment assertions.</summary>
        private static string RenderDocument(MarkdownNodeRenderer renderer, MarkdownDocument document) =>
            string.Concat(document.Blocks.Select(renderer.Render));

        /// <summary>Uses the embedded component until a live override is added or removed.</summary>
        [TestMethod]
        public void Render_MissingComponents_UseBuiltInsAndReflectOverrides()
        {
            string directory = Path.Combine(Path.GetTempPath(), "rdocs-render-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                var renderer = new MarkdownNodeRenderer(directory);
                var document = new MarkdownParser().Parse("**hello**");
                File.WriteAllText(Path.Combine(directory, "text.html"), "{{text}}");
                File.WriteAllText(Path.Combine(directory, "paragraph.html"), "<p>{{children}}</p>");
                Assert.AreEqual("<p><strong>hello</strong></p>", renderer.Render(document.Blocks[0]));
                File.WriteAllText(Path.Combine(directory, "bold.html"), "<strong>{{children}}</strong>");
                Assert.AreEqual("<p><strong>hello</strong></p>", renderer.Render(document.Blocks[0]));
                File.WriteAllText(Path.Combine(directory, "bold.html"), "<b>{{children}}</b>");
                Assert.AreEqual("<p><b>hello</b></p>", renderer.Render(document.Blocks[0]));
                File.Delete(Path.Combine(directory, "bold.html"));
                Assert.AreEqual("<p><strong>hello</strong></p>", renderer.Render(document.Blocks[0]));
            }
            finally { Directory.Delete(directory, true); }
        }

        /// <summary>Checks nested blocks, heading IDs, list starts and task states.</summary>
        [TestMethod]
        public void Render_BlocksAndLists_PreservesStructure()
        {
            string html = Render("# Title {#id}\n\n> quoted **bold**\n\n3. one\n4. two\n   - nested\n\n- [x] Done\n- [ ] Later\n- plain\n\n---");
            Assert.AreEqual("<h1 id=\"id\">Title</h1><blockquote><p>quoted <strong>bold</strong></p></blockquote>" +
                "<ol start=\"3\"><li><p>one</p></li><li><p>two</p><ul><li><p>nested</p></li></ul></li></ol>" +
                "<ul><li><input type=\"checkbox\" disabled checked> <p>Done</p></li>" +
                "<li><input type=\"checkbox\" disabled> <p>Later</p></li><li><p>plain</p></li></ul><hr>", html);
        }

        /// <summary>Checks all inline styles and unresolved shortcodes and footnotes.</summary>
        [TestMethod]
        public void Render_InlineNodes_PreservesContent()
        {
            string html = Render("**bold *nested*** `a<b` ~~old~~ ==mark== H~2~ X^2^ :joy: [^missing]\n\n[^note]: **body**\n\nterm\n: first\n: second");
            Assert.AreEqual("<p><strong>bold <em>nested</em></strong> <code>a&lt;b</code> <del>old</del> " +
                "<mark>mark</mark> H<sub>2</sub> X<sup>2</sup> :joy: <sup class=\"footnote-reference\">[^missing]</sup></p>" +
                "<div class=\"footnote-definition\" data-label=\"note\">[^note]: <strong>body</strong></div>" +
                "<dl><dt>term</dt><dd>first</dd><dd>second</dd></dl>", html);
        }

        /// <summary>Checks code, tables, alignment and uneven body rows.</summary>
        [TestMethod]
        public void Render_TableAndFence_RetainsMetadataAndSource()
        {
            string html = Render("| A | B | C | D |\n| :--- | :---: | ---: | --- |\n| x | **y** | z | q | extra |\n| short |\n\n```csharp\n<a>&\n```");
            Assert.AreEqual("<table><thead><tr><th align=\"left\">A</th><th align=\"center\">B</th>" +
                "<th align=\"right\">C</th><th>D</th></tr></thead><tbody><tr><td align=\"left\">x</td>" +
                "<td align=\"center\"><strong>y</strong></td><td align=\"right\">z</td><td>q</td><td>extra</td></tr>" +
                "<tr><td align=\"left\">short</td></tr></tbody></table><pre><code class=\"language-csharp\">&lt;a&gt;&amp;\n</code></pre>", html);
        }

        /// <summary>Checks escaping, image alternative text, and accepted destinations.</summary>
        [TestMethod]
        public void Render_TextAndAttributes_AreEscaped()
        {
            string html = Render("<script>& \" \n\n[**safe**](https://example.test/?a=1&b=\"x\") ![**alt** & `code`](img.png?a=1&b=2)\n\n```x\" onclick=\"bad\n<&\n```");
            Assert.AreEqual("<p>&lt;script&gt;&amp; &quot; </p><p><a href=\"https://example.test/?a=1&amp;b=&quot;x&quot;\"><strong>safe</strong></a> " +
                "<img src=\"img.png?a=1&amp;b=2\" alt=\"alt &amp; code\"></p>" +
                "<pre><code class=\"language-x&quot; onclick=&quot;bad\">&lt;&amp;\n</code></pre>", html);
        }

        /// <summary>Checks unsafe or obfuscated schemes cannot produce active default destinations.</summary>
        [TestMethod]
        public void Render_Destinations_RejectsUnsafeSchemesAndControls()
        {
            string html = Render("[a](javascript:alert) [b](JaVaScRiPt:alert) [c](data:text/html) [d](java\tscript:alert) " +
                "[e](javascript&#58;alert) [f](\\javascript:alert) ![g](data:image/svg+xml) " +
                "[ok](mailto:a@example.com) ![pic](https://example.com/p.png) [relative](../doc#part) [network](//example.com/a)");
            Assert.AreEqual("<p><a>a</a> <a>b</a> <a>c</a> <a>d</a> <a href=\"javascript&amp;#58;alert\">e</a> <a>f</a> " +
                "<img alt=\"g\"> <a href=\"mailto:a@example.com\">ok</a> <img src=\"https://example.com/p.png\" alt=\"pic\"> " +
                "<a href=\"../doc#part\">relative</a> <a href=\"//example.com/a\">network</a></p>", html);
        }

        /// <summary>Checks single-pass substitution and reloading component files between renders.</summary>
        [TestMethod]
        public void Render_Components_ReflectFileChanges()
        {
            string directory = Path.Combine(Path.GetTempPath(), "rdocs-render-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                File.WriteAllText(Path.Combine(directory, "paragraph.html"), "<section>{{children}}</section>");
                CopyTemplates(directory, "text.html", "bold.html");
                var parser = new MarkdownParser();
                var renderer = new MarkdownNodeRenderer(directory);
                var document = parser.Parse("**{{text}}**");
                Assert.AreEqual("<section><strong>{{text}}</strong></section>", renderer.Render(document.Blocks[0]));
                File.WriteAllText(Path.Combine(directory, "paragraph.html"), "<article>{{children}}</article>");
                Assert.AreEqual("<article><strong>{{text}}</strong></article>", renderer.Render(document.Blocks[0]));
            }
            finally { Directory.Delete(directory, true); }
        }

        /// <summary>Checks component-specific placeholders expose escaped values and complete attributes.</summary>
        [TestMethod]
        public void Render_Overrides_ExposeComponentSpecificValues()
        {
            string directory = Path.Combine(Path.GetTempPath(), "rdocs-render-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                File.WriteAllText(Path.Combine(directory, "heading.html"), "<h{{level}}{{idAttribute}}>{{children}}</h{{level}}>");
                File.WriteAllText(Path.Combine(directory, "link.html"), "<a{{destinationAttribute}}>{{children}}</a>");
                File.WriteAllText(Path.Combine(directory, "image.html"), "<img{{destinationAttribute}} alt=\"{{alt}}\">");
                File.WriteAllText(Path.Combine(directory, "table-header-cell.html"), "<th{{alignmentAttribute}}>{{children}}</th>");
                CopyTemplates(directory, "text.html", "paragraph.html", "table.html", "table-row.html");
                var document = new MarkdownParser().Parse("## <title>\n\n[x](javascript:bad) ![a & b](mailto:bad)\n\n| H |\n| ---: |");
                string html = RenderDocument(new MarkdownNodeRenderer(directory), document);
                Assert.AreEqual("<h2>&lt;title&gt;</h2><p><a>x</a> <img alt=\"a &amp; b\"></p>" +
                    "<table><thead><tr><th align=\"right\">H</th></tr></thead><tbody></tbody></table>", html);
                Assert.AreEqual("", RenderDocument(new MarkdownNodeRenderer(directory), new MarkdownParser().Parse("")));
            }
            finally { Directory.Delete(directory, true); }
        }

        /// <summary>Checks invalid files and placeholders report their paths.</summary>
        [TestMethod]
        public void Render_InvalidOverrides_ReportFile()
        {
            string directory = Path.Combine(Path.GetTempPath(), "rdocs-render-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                string path = Path.Combine(directory, "paragraph.html");
                File.WriteAllText(Path.Combine(directory, "text.html"), "{{text}}");
                var renderer = new MarkdownNodeRenderer(directory);
                var node = new MarkdownParser().Parse("hello").Blocks[0];
                foreach (string value in new[] { "{{unknown}}", "{{children", "}}", "{{ children }}", "{{children}}}}" })
                {
                    File.WriteAllText(path, value);
                    var error = Assert.ThrowsExactly<FormatException>(() => renderer.Render(node));
                    StringAssert.Contains(error.Message, path);
                }
                File.WriteAllText(path, "<p>{{children}}</p>");
                File.WriteAllText(Path.Combine(directory, "unknown.html"), "{{invalid}}");
                File.WriteAllText(Path.Combine(directory, "bold.html"), "{{invalid}}");
                Assert.AreEqual("<p>hello</p>", renderer.Render(node));
                Assert.ThrowsExactly<ArgumentNullException>(() => renderer.Render(null!));
                var missing = new MarkdownNodeRenderer(Path.Combine(directory, "missing"));
                var missingError = Assert.ThrowsExactly<DirectoryNotFoundException>(() => missing.Render(node));
                StringAssert.Contains(missingError.Message, "text.html");
            }
            finally { Directory.Delete(directory, true); }
        }

        /// <summary>Checks concurrent calls on one instance retain independent node data.</summary>
        [TestMethod]
        public async Task Render_ConcurrentCalls_UseIndependentOverrides()
        {
            string directory = Path.Combine(Path.GetTempPath(), "rdocs-render-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                File.WriteAllText(Path.Combine(directory, "paragraph.html"), "<section>{{children}}</section>");
                File.WriteAllText(Path.Combine(directory, "text.html"), "{{text}}");
                var renderer = new MarkdownNodeRenderer(directory);
                var results = await Task.WhenAll(Enumerable.Range(0, 20).Select(i => Task.Run(() =>
                    renderer.Render(new MarkdownParser().Parse($"hello {i}").Blocks[0]))));
                for (int i = 0; i < results.Length; i++)
                    Assert.AreEqual($"<section>hello {i}</section>", results[i]);
            }
            finally { Directory.Delete(directory, true); }
        }

        /// <summary>Copies required example component templates into a test directory.</summary>
        private static void CopyTemplates(string directory, params string[] filenames)
        {
            foreach (string filename in filenames)
                File.Copy(Path.Combine(_templates, filename), Path.Combine(directory, filename));
        }
    }
}
