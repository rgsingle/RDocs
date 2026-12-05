using RDocs.Core.Parsing.Markdown;
using RDocs.Core.Rendering.HTML;

namespace RDocs.Tests.Core
{
    /// <summary>Exercises Markdown fragment rendering and trusted component overrides.</summary>
    [TestClass]
    public sealed class MarkdownNodeRendererTests
    {
        /// <summary>Renders Markdown using the embedded defaults.</summary>
        private static string Render(string source) => RenderDocument(new MarkdownNodeRenderer(), new MarkdownParser().Parse(source));

        /// <summary>Renders each top-level node in order for fragment assertions.</summary>
        private static string RenderDocument(MarkdownNodeRenderer renderer, MarkdownDocument document) =>
            string.Concat(document.Blocks.Select(renderer.Render));

        /// <summary>Checks every documented component is available as an embedded resource.</summary>
        [TestMethod]
        public void EmbeddedDefaults_ContainEveryComponent()
        {
            string[] components = {
                "paragraph", "heading", "blockquote", "ordered-list", "unordered-list", "list-item", "task-item",
                "thematic-break", "fenced-code", "table", "table-row", "table-header-cell", "table-cell",
                "footnote-definition", "definition-list", "definition-term", "definition-description", "text",
                "bold", "italic", "inline-code", "link", "image", "footnote-reference", "strikethrough",
                "highlight", "subscript", "superscript", "emoji"
            };
            const string prefix = "RDocs.Core.Rendering.HTML.Templates.";
            string[] resources = typeof(MarkdownNodeRenderer).Assembly.GetManifestResourceNames()
                .Where(name => name.StartsWith(prefix, StringComparison.Ordinal) && name != prefix + "Page.html")
                .OrderBy(name => name, StringComparer.Ordinal).ToArray();
            CollectionAssert.AreEqual(components.Select(name => prefix + name + ".html")
                .OrderBy(name => name, StringComparer.Ordinal).ToArray(), resources);
            Assert.AreEqual("<p>{{children}}</p>", MarkdownNodeRenderer.LoadDefaultTemplate("paragraph"));
            Assert.AreEqual("<p>plain <strong>bold</strong></p>", Render("plain **bold**"));
        }

        /// <summary>Checks a missing embedded component reports its resource name.</summary>
        [TestMethod]
        public void EmbeddedDefaults_MissingComponent_ReportsResource()
        {
            var error = Assert.ThrowsExactly<InvalidOperationException>(() => MarkdownNodeRenderer.LoadDefaultTemplate("missing"));
            StringAssert.Contains(error.Message, "RDocs.Core.Rendering.HTML.Templates.missing.html");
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

        /// <summary>Checks partial overrides, single-pass substitution, and construction-time snapshots.</summary>
        [TestMethod]
        public void Render_Overrides_ArePartialAndIndependent()
        {
            string directory = Path.Combine(Path.GetTempPath(), "rdocs-render-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                File.WriteAllText(Path.Combine(directory, "paragraph.html"), "<section>{{children}}</section>");
                var parser = new MarkdownParser();
                var renderer = new MarkdownNodeRenderer(directory);
                var document = parser.Parse("**{{text}}**");
                Assert.AreEqual("<section><strong>{{text}}</strong></section>", renderer.Render(document.Blocks[0]));
                Assert.AreEqual("<p><strong>{{text}}</strong></p>", new MarkdownNodeRenderer().Render(document.Blocks[0]));
                File.WriteAllText(Path.Combine(directory, "paragraph.html"), "<article>{{children}}</article>");
                Assert.AreEqual("<section><strong>{{text}}</strong></section>", renderer.Render(document.Blocks[0]));
                Assert.AreEqual("<article><strong>{{text}}</strong></article>", new MarkdownNodeRenderer(directory).Render(document.Blocks[0]));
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
                var document = new MarkdownParser().Parse("## <title>\n\n[x](javascript:bad) ![a & b](mailto:bad)\n\n| H |\n| ---: |");
                string html = RenderDocument(new MarkdownNodeRenderer(directory), document);
                Assert.AreEqual("<h2>&lt;title&gt;</h2><p><a>x</a> <img alt=\"a &amp; b\"></p>" +
                    "<table><thead><tr><th align=\"right\">H</th></tr></thead><tbody></tbody></table>", html);
                Assert.AreEqual("", RenderDocument(new MarkdownNodeRenderer(), new MarkdownParser().Parse("")));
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
                foreach (string value in new[] { "{{unknown}}", "{{children", "}}", "{{ children }}", "{{children}}}}" })
                {
                    File.WriteAllText(path, value);
                    var error = Assert.ThrowsExactly<FormatException>(() => new MarkdownNodeRenderer(directory));
                    StringAssert.Contains(error.Message, path);
                }
                File.Delete(path);
                path = Path.Combine(directory, "unknown.html");
                File.WriteAllText(path, "value");
                var unknown = Assert.ThrowsExactly<FormatException>(() => new MarkdownNodeRenderer(directory));
                StringAssert.Contains(unknown.Message, path);
                Assert.ThrowsExactly<ArgumentNullException>(() => new MarkdownNodeRenderer().Render(null!));
                Assert.ThrowsExactly<DirectoryNotFoundException>(() => new MarkdownNodeRenderer(Path.Combine(directory, "missing")));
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
                var renderer = new MarkdownNodeRenderer(directory);
                var results = await Task.WhenAll(Enumerable.Range(0, 20).Select(i => Task.Run(() =>
                    renderer.Render(new MarkdownParser().Parse($"hello {i}").Blocks[0]))));
                for (int i = 0; i < results.Length; i++)
                    Assert.AreEqual($"<section>hello {i}</section>", results[i]);
            }
            finally { Directory.Delete(directory, true); }
        }
    }
}
