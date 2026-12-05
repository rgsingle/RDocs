using RDocs.Core.Parsing.Markdown;
using RDocs.Core.Rendering.HTML;

namespace RDocs.Tests.Core
{
    /// <summary>Exercises complete Markdown page rendering and document isolation.</summary>
    [TestClass]
    public sealed class MarkdownRendererTests
    {
        /// <summary>Checks page structure, nested heading title, and encoded source data.</summary>
        [TestMethod]
        public void Render_DefaultPage_ComposesDocumentAndHeadingTitle()
        {
            CollectionAssert.Contains(typeof(MarkdownRenderer).Assembly.GetManifestResourceNames(),
                "RDocs.Core.Rendering.HTML.Templates.Page.html");
            var document = new MarkdownParser().Parse("> ## **Hello** & `world`\n\n[link](javascript:bad)");
            string html = new MarkdownRenderer(document).Render();
            Assert.AreEqual("<!DOCTYPE html>\n<html lang=\"en\">\n<head>\n<meta charset=\"utf-8\">\n" +
                "<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n" +
                "<title>Hello &amp; world</title>\n</head>\n<body><blockquote><h2><strong>Hello</strong> &amp; <code>world</code></h2></blockquote>" +
                "<p><a>link</a></p></body>\n</html>\n", html.Replace("\r\n", "\n"));
        }

        /// <summary>Checks explicit title escaping, empty explicit titles, and no-heading fallback.</summary>
        [TestMethod]
        public void Render_Title_UsesExplicitOrFallbackValue()
        {
            var document = new MarkdownParser().Parse("# Heading\n\ntext");
            StringAssert.Contains(new MarkdownRenderer(document, "<unsafe & \"title\">").Render(),
                "<title>&lt;unsafe &amp; &quot;title&quot;&gt;</title>");
            StringAssert.Contains(new MarkdownRenderer(document, "").Render(), "<title></title>");
            StringAssert.Contains(new MarkdownRenderer(new MarkdownParser().Parse("text")).Render(), "<title>Untitled</title>");
            StringAssert.Contains(new MarkdownRenderer(new MarkdownParser().Parse("#   ")).Render(), "<title>Untitled</title>");
            Assert.ThrowsExactly<ArgumentNullException>(() => new MarkdownRenderer(null!));
        }

        /// <summary>Checks trusted page templates are validated and snapshotted at construction.</summary>
        [TestMethod]
        public void Render_CustomPage_UsesSnapshotAndSinglePassSubstitution()
        {
            string directory = Path.Combine(Path.GetTempPath(), "rdocs-page-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                string path = Path.Combine(directory, "page.html");
                File.WriteAllText(path, "<html><title>{{title}}</title><main>{{body}}</main></html>");
                var document = new MarkdownParser().Parse("**{{title}}**");
                var renderer = new MarkdownRenderer(document, "<title>", pageTemplatePath: path);
                File.WriteAllText(path, "<title>{{title}}</title><article>{{body}}</article>");
                Assert.AreEqual("<html><title>&lt;title&gt;</title><main><p><strong>{{title}}</strong></p></main></html>", renderer.Render());
                Assert.AreEqual("<title>&lt;title&gt;</title><article><p><strong>{{title}}</strong></p></article>",
                    new MarkdownRenderer(document, "<title>", pageTemplatePath: path).Render());
            }
            finally { Directory.Delete(directory, true); }
        }

        /// <summary>Checks malformed or incomplete page templates report their file.</summary>
        [TestMethod]
        public void Constructor_InvalidPageTemplate_ReportsFile()
        {
            string directory = Path.Combine(Path.GetTempPath(), "rdocs-page-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                string path = Path.Combine(directory, "page.html");
                var document = new MarkdownParser().Parse("text");
                foreach (string value in new[] { "{{title}}", "{{body}}", "{{title}}{{body}}{{other}}", "{{title}}{{body", "{{title}}{{body}}}}" })
                {
                    File.WriteAllText(path, value);
                    var error = Assert.ThrowsExactly<FormatException>(() => new MarkdownRenderer(document, pageTemplatePath: path));
                    StringAssert.Contains(error.Message, path);
                }
                var missing = Assert.ThrowsExactly<IOException>(() => new MarkdownRenderer(document, pageTemplatePath: Path.Combine(directory, "missing")));
                StringAssert.Contains(missing.Message, "missing");
            }
            finally { Directory.Delete(directory, true); }
        }

        /// <summary>Checks separate documents share a node renderer without sharing document state.</summary>
        [TestMethod]
        public async Task Render_SharedNodes_DocumentsStayIndependent()
        {
            var nodeRenderer = new MarkdownNodeRenderer();
            var parser = new MarkdownParser();
            var pages = Enumerable.Range(0, 20).Select(i =>
                new MarkdownRenderer(parser.Parse($"# Page {i}\n\nBody {i}"), nodeRenderer: nodeRenderer)).ToArray();
            var results = await Task.WhenAll(pages.Select(page => Task.Run(page.Render)));
            for (int i = 0; i < results.Length; i++)
            {
                StringAssert.Contains(results[i], $"<title>Page {i}</title>");
                StringAssert.Contains(results[i], $"<body><h1>Page {i}</h1><p>Body {i}</p></body>");
                Assert.AreEqual(results[i], pages[i].Render());
            }
        }

        /// <summary>Checks custom component configuration is used by document composition.</summary>
        [TestMethod]
        public void Render_CustomNodeRenderer_UsesItsComponents()
        {
            string directory = Path.Combine(Path.GetTempPath(), "rdocs-page-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                File.WriteAllText(Path.Combine(directory, "paragraph.html"), "<section>{{children}}</section>");
                var renderer = new MarkdownRenderer(new MarkdownParser().Parse("Hello **world**"),
                    nodeRenderer: new MarkdownNodeRenderer(directory));
                StringAssert.Contains(renderer.Render(), "<body><section>Hello <strong>world</strong></section></body>");
            }
            finally { Directory.Delete(directory, true); }
        }
    }
}
