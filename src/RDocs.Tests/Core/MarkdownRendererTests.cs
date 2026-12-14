using RDocs.Core.Parsing.Markdown;
using RDocs.Core.Rendering.HTML;
using System.Diagnostics;

namespace RDocs.Tests.Core
{
    /// <summary>Exercises complete Markdown page rendering and document isolation.</summary>
    [TestClass]
    public sealed class MarkdownRendererTests
    {
        private static readonly string _templates = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "RDocs.Core", "Rendering", "HTML", "Templates");

        /// <summary>Checks page structure, nested heading title, and encoded source data.</summary>
        [TestMethod]
        public void Render_DefaultPage_ComposesDocumentAndHeadingTitle()
        {
            var document = new MarkdownParser().Parse("> ## **Hello** & `world`\n\n[link](javascript:bad)");
            string html = new MarkdownRenderer(document, _templates).Render();
            Assert.AreEqual("<!DOCTYPE html>\n<html lang=\"en\">\n<head>\n<meta charset=\"utf-8\">\n" +
                "<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n" +
                "<title>Hello &amp; world</title>\n<link rel=\"stylesheet\" href=\"style.css\">\n</head>\n" +
                "<body><main class=\"rdoc-content\"><blockquote><h2><strong>Hello</strong> &amp; <code>world</code></h2></blockquote>" +
                "<p><a>link</a></p></main><script src=\"rdocs.js\" defer></script></body>\n</html>\n", html.Replace("\r\n", "\n"));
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
            string directory = Path.Combine(Path.GetTempPath(), "rdocs-page-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                File.WriteAllText(Path.Combine(directory, "page.html"), "<title>{{title}}</title><main>{{body}}</main><a href=\"{{assetBasePath}}file.css\">");
                var document = new MarkdownParser().Parse("");
                string html = new MarkdownRenderer(document, directory, assetBasePath: "a&\"<{{title}}/").Render();
                StringAssert.Contains(html, "href=\"a&amp;&quot;&lt;{{title}}/file.css\"");
                Assert.ThrowsExactly<ArgumentNullException>(() =>
                    new MarkdownRenderer(document, directory, assetBasePath: null!));
            }
            finally { Directory.Delete(directory, true); }
        }

        /// <summary>Keeps existing procedure script placeholders as external asset references.</summary>
        [TestMethod]
        public void Render_ProcedureScriptPlaceholder_ReferencesExternalAsset()
        {
            string directory = Path.Combine(Path.GetTempPath(), "rdocs-page-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                File.WriteAllText(Path.Combine(directory, "page.html"), "<title>{{title}}</title>{{body}}{{procedureScript}}");
                var procedure = new MarkdownParser().Parse(":::procedure\n:::step First\none\n:::endstep\n:::endprocedure");
                string html = new MarkdownRenderer(procedure, directory, assetBasePath: "assets &/").Render();
                StringAssert.Contains(html, "<script src=\"assets &amp;/rdocs.js\" defer></script>");
                Assert.IsFalse(html.Contains("function targetFor", StringComparison.Ordinal));
                string empty = new MarkdownRenderer(new MarkdownParser().Parse("ordinary"), directory).Render();
                Assert.IsFalse(empty.Contains("<script", StringComparison.Ordinal));
            }
            finally { Directory.Delete(directory, true); }
        }

        /// <summary>Reads opted-in CSS on every render and prevents style-element termination.</summary>
        [TestMethod]
        public void Render_StylePlaceholder_ReadsAndSafelyInlinesSelectedStylesheet()
        {
            string directory = Path.Combine(Path.GetTempPath(), "rdocs-page-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                string page = Path.Combine(directory, "page.html");
                string css = Path.Combine(directory, "style.css");
                File.WriteAllText(page, "<title>{{title}}</title><style>{{style}}</style><main>{{body}}</main>");
                var renderer = new MarkdownRenderer(new MarkdownParser().Parse(""), directory);
                StringAssert.Contains(renderer.Render(), "<style>:root {");
                File.WriteAllText(css, "a::after { content: '</StYlE><script>{{title}}</script>'; }\r\n");
                Assert.AreEqual("<title>Untitled</title><style>a::after { content: '\\3C /StYlE><script>{{title}}</script>'; }\r\n</style><main></main>", renderer.Render());
                File.WriteAllText(css, "body { color: red; }");
                StringAssert.Contains(renderer.Render(), "<style>body { color: red; }</style>");
                File.WriteAllText(page, "<title>{{title}}</title><main>{{body}}</main>");
                File.Delete(css);
                Assert.AreEqual("<title>Untitled</title><main></main>", renderer.Render());
            }
            finally { Directory.Delete(directory, true); }
        }

        /// <summary>Combines independent page, component, and stylesheet overrides with embedded files.</summary>
        [TestMethod]
        public void Render_SparseOverrides_FallBackPerFileAndReflectChanges()
        {
            string directory = Path.Combine(Path.GetTempPath(), "rdocs-page-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                string heading = Path.Combine(directory, "heading.html");
                string css = Path.Combine(directory, "style.css");
                string page = Path.Combine(directory, "page.html");
                File.WriteAllText(heading, "<header>{{children}}</header>");
                File.WriteAllText(css, "body { color: red; }");
                var renderer = new MarkdownRenderer(new MarkdownParser().Parse("# <unsafe>"), directory);
                string html = renderer.Render();
                StringAssert.Contains(html, "<title>&lt;unsafe&gt;</title>");
                StringAssert.Contains(html, "<header>&lt;unsafe&gt;</header>");
                StringAssert.Contains(html, "<link rel=\"stylesheet\" href=\"style.css\">");
                Assert.IsFalse(html.Contains("<style>", StringComparison.Ordinal));
                File.WriteAllText(page, "<title>{{title}}</title><style>{{style}}</style><main>{{body}}</main>");
                File.Delete(css);
                html = renderer.Render();
                StringAssert.Contains(html, "<style>:root {");
                StringAssert.Contains(html, "<main><header>&lt;unsafe&gt;</header></main>");
                File.Delete(heading);
                StringAssert.Contains(renderer.Render(), "<main><h1>&lt;unsafe&gt;</h1></main>");
            }
            finally { Directory.Delete(directory, true); }
        }

        /// <summary>Rejects malformed UTF-8 overrides instead of substituting embedded files.</summary>
        [TestMethod]
        [DataRow("page.html")]
        [DataRow("heading.html")]
        [DataRow("style.css")]
        public void Render_InvalidOverrideEncoding_ReportsItsPath(string filename)
        {
            string directory = Path.Combine(Path.GetTempPath(), "rdocs-page-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                string path = Path.Combine(directory, filename);
                if (filename == "style.css")
                    File.WriteAllText(Path.Combine(directory, "page.html"), "<title>{{title}}</title><style>{{style}}</style>{{body}}");
                File.WriteAllBytes(path, [0xff, 0x61]);
                var renderer = new MarkdownRenderer(new MarkdownParser().Parse("# Example"), directory);
                var error = Assert.ThrowsExactly<FormatException>(() => renderer.Render());
                StringAssert.Contains(error.Message, path);
                StringAssert.Contains(error.Message, "UTF-8");
            }
            finally { Directory.Delete(directory, true); }
        }

        /// <summary>Rejects a dangling override rather than treating it as absent.</summary>
        [TestMethod]
        public void Render_DanglingOverride_DoesNotFallBack()
        {
            string directory = Path.Combine(Path.GetTempPath(), "rdocs-page-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            string link = Path.Combine(directory, "page.html");
            bool created = false;
            try
            {
                try
                {
                    File.CreateSymbolicLink(link, Path.Combine(directory, "missing-target"));
                    created = true;
                }
                catch (Exception exception) when (exception is UnauthorizedAccessException or IOException or PlatformNotSupportedException)
                {
                    Assert.Inconclusive($"Creating symbolic links is unavailable: {exception.Message}");
                }
                var renderer = new MarkdownRenderer(new MarkdownParser().Parse(""), directory);
                var error = Assert.ThrowsExactly<FileNotFoundException>(() => renderer.Render());
                StringAssert.Contains(error.Message, link);
            }
            finally
            {
                if (created) File.Delete(link);
                Directory.Delete(directory, true);
            }
        }

        /// <summary>Rejects a broken Windows junction at an override filename.</summary>
        [TestMethod]
        public void Render_BrokenJunction_DoesNotFallBack()
        {
            if (!OperatingSystem.IsWindows()) return;
            string directory = Path.Combine(Path.GetTempPath(), "rdocs-page-" + Guid.NewGuid().ToString("N"));
            string target = Path.Combine(directory, "target");
            string link = Path.Combine(directory, "page.html");
            Directory.CreateDirectory(target);
            bool created = false;
            try
            {
                var start = new ProcessStartInfo("cmd.exe")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardError = true,
                    RedirectStandardOutput = true,
                    Arguments = $"/c mklink /J \"{link}\" \"{target}\""
                };
                using var process = Process.Start(start)!;
                string error = process.StandardError.ReadToEnd();
                process.WaitForExit();
                Assert.AreEqual(0, process.ExitCode, error);
                created = true;
                Directory.Delete(target);
                var renderer = new MarkdownRenderer(new MarkdownParser().Parse(""), directory);
                Exception? failure = null;
                try { renderer.Render(); }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { failure = exception; }
                Assert.IsNotNull(failure, "A broken override must not fall back to the embedded page.");
                StringAssert.Contains(failure.Message, link);
            }
            finally
            {
                if (created) Directory.Delete(link);
                Directory.Delete(directory, true);
            }
        }

        /// <summary>Checks absent overrides fall back while malformed and unknown pages fail.</summary>
        [TestMethod]
        public void Render_InvalidPageTemplate_ReportsFile()
        {
            string directory = Path.Combine(Path.GetTempPath(), "rdocs-page-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                string path = Path.Combine(directory, "page.html");
                var renderer = new MarkdownRenderer(new MarkdownParser().Parse(""), directory);
                StringAssert.Contains(renderer.Render(), "<link rel=\"stylesheet\" href=\"style.css\">");
                var missing = Assert.ThrowsExactly<FileNotFoundException>(() =>
                    new MarkdownRenderer(new MarkdownParser().Parse(""), directory, pageTemplateFilename: "missing.html").Render());
                StringAssert.Contains(missing.Message, "missing.html");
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
                StringAssert.Contains(results[i], $"<body><main class=\"rdoc-content\"><h1>Page {i}</h1><p>Body {i}</p></main><script src=\"rdocs.js\" defer></script></body>");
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
