using RDocs.Core.Parsing.Markdown;
using RDocs.Core.Projects;
using RDocs.Core.Rendering.HTML;

namespace RDocs.Tests.Core
{
    /// <summary>Exercises complete Markdown page rendering and document isolation.</summary>
    [TestClass]
    public sealed class MarkdownRendererTests
    {
        private static readonly string _templates = Path.Combine(AppContext.BaseDirectory, "templates");

        /// <summary>Checks page structure, nested heading title, and encoded source data.</summary>
        [TestMethod]
        public void Render_DefaultPage_ComposesDocumentAndHeadingTitle()
        {
            var document = new MarkdownParser().Parse("> ## **Hello** & `world`\n\n[link](javascript:bad)");
            string html = new MarkdownRenderer(document, _templates).Render();
            Assert.AreEqual("<!DOCTYPE html>\n<html lang=\"en\">\n<head>\n<meta charset=\"utf-8\">\n" +
                "<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n" +
                "<title>Hello &amp; world</title>\n<link rel=\"stylesheet\" href=\"rdocs.css\">\n</head>\n" +
                "<body><main class=\"rdoc-content\"><blockquote><h2><strong>Hello</strong> &amp; <code>world</code></h2></blockquote>" +
                "<p><a>link</a></p></main></body>\n</html>\n", html.Replace("\r\n", "\n"));
            Assert.IsTrue(File.Exists(Path.Combine(_templates, "rdocs.css")), "The linked stylesheet must be delivered with the templates.");
        }

        /// <summary>Checks explicit title escaping, empty explicit titles, and no-heading fallback.</summary>
        [TestMethod]
        public void Render_Title_UsesExplicitOrFallbackValue()
        {
            var document = new MarkdownParser().Parse("# Heading\n\ntext");
            StringAssert.Contains(new MarkdownRenderer(document, _templates, "<unsafe & \"title\">").Render(),
                "<title>&lt;unsafe &amp; &quot;title&quot;&gt;</title>");
            StringAssert.Contains(new MarkdownRenderer(document, _templates, "").Render(), "<title></title>");
            StringAssert.Contains(new MarkdownRenderer(new MarkdownParser().Parse("text"), _templates).Render(), "<title>Untitled</title>");
            StringAssert.Contains(new MarkdownRenderer(new MarkdownParser().Parse("#   "), _templates).Render(), "<title>Untitled</title>");
            Assert.ThrowsExactly<ArgumentNullException>(() => new MarkdownRenderer(null!, _templates));
        }

        /// <summary>Checks selected page files are reloaded and substituted once per render.</summary>
        [TestMethod]
        public void Render_CustomPage_ReflectsFileChanges()
        {
            string directory = Path.Combine(Path.GetTempPath(), "rdocs-page-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                string path = Path.Combine(directory, "custom.html");
                File.WriteAllText(path, "<html><title>{{title}}</title><main>{{body}}</main></html>");
                CopyTemplates(directory, "text.html", "bold.html", "paragraph.html");
                var document = new MarkdownParser().Parse("**{{title}}**");
                var renderer = new MarkdownRenderer(document, directory, "<title>", "custom.html");
                Assert.AreEqual("<html><title>&lt;title&gt;</title><main><p><strong>{{title}}</strong></p></main></html>", renderer.Render());
                File.WriteAllText(path, "<title>{{title}}</title><article>{{body}}</article>");
                Assert.AreEqual("<title>&lt;title&gt;</title><article><p><strong>{{title}}</strong></p></article>", renderer.Render());
            }
            finally { Directory.Delete(directory, true); }
        }

        /// <summary>Escapes the optional asset prefix without reinterpreting substituted content.</summary>
        [TestMethod]
        public void Render_AssetBasePath_IsEscapedAndSubstitutedOnce()
        {
            var document = new MarkdownParser().Parse("# Example");
            string html = new MarkdownRenderer(document, _templates, assetBasePath: "a&\"<{{title}}/").Render();
            StringAssert.Contains(html, "href=\"a&amp;&quot;&lt;{{title}}/rdocs.css\"");
            Assert.ThrowsExactly<ArgumentNullException>(() =>
                new MarkdownRenderer(document, _templates, assetBasePath: null!));
        }

        /// <summary>Reloads selected sidebar components on each page render.</summary>
        [TestMethod]
        public void Render_SidebarComponents_ReflectFileChanges()
        {
            string directory = Path.Combine(Path.GetTempPath(), "rdocs-sidebar-page-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                CopyTemplates(directory, "page.html", "heading.html", "text.html", "sidebar-navigation.html", "sidebar-navigation-item.html");
                var navigation = new[] { new SidebarNavigationItem("First", "/first.html") };
                var renderer = new MarkdownRenderer(
                    new MarkdownParser().Parse("# Page"),
                    directory,
                    title: null,
                    pageTemplateFilename: "page.html",
                    assetBasePath: "",
                    sidebarNavigation: navigation);

                StringAssert.Contains(renderer.Render(), "<li><a href=\"/first.html\">First</a></li>");
                File.WriteAllText(Path.Combine(directory, "sidebar-navigation-item.html"), "<li><a{{hrefAttribute}}><strong>{{label}}</strong></a>{{children}}</li>");

                StringAssert.Contains(renderer.Render(), "<li><a href=\"/first.html\"><strong>First</strong></a></li>");
            }
            finally { Directory.Delete(directory, true); }
        }

        /// <summary>Checks absent and malformed selected page templates fail at render time.</summary>
        [TestMethod]
        public void Render_InvalidPageTemplate_ReportsFile()
        {
            string directory = Path.Combine(Path.GetTempPath(), "rdocs-page-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                string path = Path.Combine(directory, "page.html");
                var renderer = new MarkdownRenderer(new MarkdownParser().Parse(""), directory);
                var missing = Assert.ThrowsExactly<FileNotFoundException>(() => renderer.Render());
                StringAssert.Contains(missing.Message, path);
                foreach (string value in new[] { "{{title}}", "{{body}}", "{{title}}{{body}}{{other}}", "{{title}}{{body", "{{title}}{{body}}}}" })
                {
                    File.WriteAllText(path, value);
                    var error = Assert.ThrowsExactly<FormatException>(() => renderer.Render());
                    StringAssert.Contains(error.Message, path);
                }
                File.WriteAllText(path, "<title>{{title}}</title>{{body}}");
                File.WriteAllText(Path.Combine(directory, "unused.html"), "{{invalid}}");
                Assert.AreEqual("<title>Untitled</title>", renderer.Render());
            }
            finally { Directory.Delete(directory, true); }
        }

        /// <summary>Rejects unsafe page-template filenames without reading the directory.</summary>
        [TestMethod]
        [DataRow("../page.html")]
        [DataRow("nested/page.html")]
        [DataRow("nested\\page.html")]
        [DataRow("page.HTML")]
        [DataRow("C:page.html")]
        public void Constructor_InvalidPageFilename_RejectsUnsafePath(string filename)
        {
            var document = new MarkdownParser().Parse("");
            Assert.ThrowsExactly<ArgumentException>(() => new MarkdownRenderer(document, _templates, pageTemplateFilename: filename));
        }

        /// <summary>Checks multiple renderers can use one template directory concurrently.</summary>
        [TestMethod]
        public async Task Render_ConcurrentDocuments_StayIndependent()
        {
            var parser = new MarkdownParser();
            var pages = Enumerable.Range(0, 20).Select(i =>
                new MarkdownRenderer(parser.Parse($"# Page {i}\n\nBody {i}"), _templates)).ToArray();
            var results = await Task.WhenAll(pages.Select(page => Task.Run(page.Render)));
            for (int i = 0; i < results.Length; i++)
            {
                StringAssert.Contains(results[i], $"<title>Page {i}</title>");
                StringAssert.Contains(results[i], $"<body><main class=\"rdoc-content\"><h1>Page {i}</h1><p>Body {i}</p></main></body>");
                Assert.AreEqual(results[i], pages[i].Render());
            }
        }

        /// <summary>Copies required example component templates into a test directory.</summary>
        private static void CopyTemplates(string directory, params string[] filenames)
        {
            foreach (string filename in filenames)
                File.Copy(Path.Combine(_templates, filename), Path.Combine(directory, filename));
        }
    }
}
