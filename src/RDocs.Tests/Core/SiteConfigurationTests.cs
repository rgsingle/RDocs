using RDocs.Core;
using RDocs.Core.Parsing.Markdown;
using RDocs.Core.Rendering.HTML;
using RDocs.Core.SiteGenerator;

namespace RDocs.Tests.Core
{
    /// <summary>Exercises site configuration, flat templates, and path validation.</summary>
    [TestClass]
    public sealed class SiteConfigurationTests
    {
        private readonly string _directory = Path.Combine(Path.GetTempPath(), "rdocs-site-" + Guid.NewGuid().ToString("N"));

        /// <summary>Creates a minimal independent site fixture.</summary>
        [TestInitialize]
        public void SetUp()
        {
            Directory.CreateDirectory(Path.Combine(_directory, "content", "static"));
            Directory.CreateDirectory(Path.Combine(_directory, "templates"));
            File.WriteAllText(Path.Combine(_directory, "content", "one.rdoc"), "---\n# One");
            File.WriteAllText(Path.Combine(_directory, "content", "two.rdoc"), "---\n# Two");
            File.WriteAllText(Path.Combine(_directory, "templates", "page.html"), "<title>{{title}}</title><main>{{body}}</main>");
        }

        /// <summary>Removes the test fixture.</summary>
        [TestCleanup]
        public void TearDown()
        {
            if (Directory.Exists(_directory))
                Directory.Delete(_directory, true);
        }

        /// <summary>Loads page and asset declarations using their independent roots.</summary>
        [TestMethod]
        public void Load_ValidManifest_ResolvesPathsAndRendersTemplateRoles()
        {
            File.WriteAllText(Path.Combine(_directory, "templates", "alternate.html"), "<title>{{title}}</title><article>{{body}}</article>");
            File.WriteAllText(Path.Combine(_directory, "templates", "unused.html"), "{{invalid}}");
            File.WriteAllText(Path.Combine(_directory, "templates", "paragraph.html"), "<section>{{children}}</section>");
            File.WriteAllText(Path.Combine(_directory, "templates", "text.html"), "{{text}}");
            File.WriteAllText(Path.Combine(_directory, "templates", "heading.html"), "<h{{level}}{{idAttribute}}>{{children}}</h{{level}}>");
            File.WriteAllText(Path.Combine(_directory, "templates", "future.css"), "body {}");
            string manifest = WriteManifest(
                """
                pages:
                  - source: one.rdoc
                    destination: guide/index.html
                  - source: two.rdoc
                    destination: about.html
                    template: alternate.html
                assets:
                  source: static
                  destination: assets
                """);

            SiteConfiguration site = Load(manifest);

            Assert.AreEqual(Path.GetFullPath(manifest), site.ManifestPath);
            Assert.AreEqual(Path.Combine(_directory, "content"), site.DocumentSourceDirectory);
            Assert.AreEqual(Path.Combine(_directory, "out"), site.OutputDirectory);
            Assert.AreEqual(Path.Combine(_directory, "content", "one.rdoc"), site.Pages[0].SourcePath);
            Assert.AreEqual(Path.Combine(_directory, "out", "guide", "index.html"), site.Pages[0].DestinationPath);
            Assert.AreEqual(Path.Combine(_directory, "templates", "page.html"), site.Pages[0].TemplatePath);
            Assert.AreEqual(Path.Combine(_directory, "templates", "alternate.html"), site.Pages[1].TemplatePath);
            Assert.IsNotNull(site.Assets);
            Assert.AreEqual(Path.Combine(_directory, "content", "static"), site.Assets.SourceDirectory);
            Assert.AreEqual(Path.Combine(_directory, "out", "assets"), site.Assets.DestinationDirectory);
            Assert.IsFalse(Directory.Exists(site.OutputDirectory));
            Assert.ThrowsExactly<NotSupportedException>(() => ((IList<SitePage>)site.Pages).Clear());

            var document = new MarkdownParser().Parse("# Hello\n\nA paragraph");
            string defaultPage = new MarkdownRenderer(document, site.TemplateDirectory, pageTemplateFilename: site.Pages[0].TemplateFilename).Render();
            var alternateRenderer = new MarkdownRenderer(document, site.TemplateDirectory, pageTemplateFilename: site.Pages[1].TemplateFilename);
            string alternatePage = alternateRenderer.Render();
            StringAssert.Contains(defaultPage, "<main><h1>Hello</h1><section>A paragraph</section></main>");
            StringAssert.Contains(alternatePage, "<article><h1>Hello</h1><section>A paragraph</section></article>");
            File.WriteAllText(Path.Combine(_directory, "templates", "paragraph.html"), "<p>{{children}}</p>");
            StringAssert.Contains(alternateRenderer.Render(), "<article><h1>Hello</h1><p>A paragraph</p></article>");
        }

        /// <summary>Resolves manifest declarations independently of the manifest directory.</summary>
        [TestMethod]
        public void Load_ManifestMoved_UsesSuppliedRoots()
        {
            string manifest = WriteManifest("pages:\n  - source: one.rdoc\n    destination: one.html\nassets:\n  source: static\n  destination: assets");
            string otherDirectory = Path.Combine(_directory, "manifests");
            Directory.CreateDirectory(otherDirectory);
            string moved = Path.Combine(otherDirectory, "site.yaml");
            File.Move(manifest, moved);

            SiteConfiguration site = Load(moved);

            Assert.AreEqual(Path.Combine(_directory, "content", "one.rdoc"), site.Pages[0].SourcePath);
            Assert.AreEqual(Path.Combine(_directory, "templates", "page.html"), site.Pages[0].TemplatePath);
            Assert.AreEqual(Path.Combine(_directory, "out", "one.html"), site.Pages[0].DestinationPath);
            Assert.IsNotNull(site.Assets);
            Assert.AreEqual(Path.Combine(_directory, "content", "static"), site.Assets.SourceDirectory);
        }

        /// <summary>Resolves relative CLI-style inputs from the current working directory.</summary>
        [TestMethod]
        public void Load_RelativeInputs_ResolveAgainstWorkingDirectory()
        {
            string manifest = WriteManifest("pages:\n  - source: one.rdoc\n    destination: one.html");
            string workingDirectory = Environment.CurrentDirectory;

            SiteConfiguration site = SiteConfigurationLoader.Load(
                Path.GetRelativePath(workingDirectory, manifest),
                Path.GetRelativePath(workingDirectory, Path.Combine(_directory, "content")),
                Path.GetRelativePath(workingDirectory, Path.Combine(_directory, "templates")),
                Path.GetRelativePath(workingDirectory, Path.Combine(_directory, "out")));

            Assert.AreEqual(manifest, site.ManifestPath);
            Assert.AreEqual(Path.Combine(_directory, "content", "one.rdoc"), site.Pages[0].SourcePath);
            Assert.AreEqual(Path.Combine(_directory, "templates", "page.html"), site.Pages[0].TemplatePath);
            Assert.AreEqual(Path.Combine(_directory, "out", "one.html"), site.Pages[0].DestinationPath);
        }

        /// <summary>Rejects malformed or unsafe manifest declarations with their location.</summary>
        [TestMethod]
        [DataRow("pages:\n  - source: one.rdoc\n    destination: ../escape.html", "pages[0].destination")]
        [DataRow("pages:\n  - source: ../one.rdoc\n    destination: one.html", "pages[0].source")]
        [DataRow("pages:\n  - source: one.rdoc\n    destination: one.html\n    template: ../page.html", "pages[0].template")]
        [DataRow("pages:\n  - source: one.rdoc\n    destination: one.html\n    template: page.HTML", "pages[0].template")]
        [DataRow("pages:\n  - source: one.rdoc\n    destination: assets/one.html\nassets:\n  source: static\n  destination: assets", "assets.destination")]
        [DataRow("pages:\n  - source: one.rdoc\n    destination: one.html\nassets:\n  source: static\n  destination: one.html/assets", "assets.destination")]
        [DataRow("pages:\n  - source: one.rdoc\n    destination: one.html\n  - source: two.rdoc\n    destination: one.html", "pages[1].destination")]
        [DataRow("pages:\n  - source: one.rdoc\n    destination: one.html\n    unknown: value", "unknown")]
        [DataRow("pages:\n  - source: one.rdoc\n    destination: one.html\nassets:\n  - source: static\n    destination: assets", "assets")]
        [DataRow("pages:\n  - source: one.rdoc\n    destination: one.html\noutputDirectory: out", "outputDirectory")]
        [DataRow("pages:\n  - source: one.rdoc\n    destination: one.html\n    template:", "pages[0].template")]
        public void Load_InvalidManifest_ReportsField(string yaml, string expected)
        {
            string manifest = WriteManifest(yaml);

            var error = Assert.ThrowsExactly<InvalidDataException>(() => Load(manifest));

            StringAssert.Contains(error.Message, manifest);
            StringAssert.Contains(error.Message, expected);
            Assert.IsFalse(Directory.Exists(Path.Combine(_directory, "out")));
        }

        /// <summary>Rejects duplicate YAML keys and unsupported directives.</summary>
        [TestMethod]
        public void Load_InvalidYamlAndDirectives_ReportFailure()
        {
            string duplicate = WriteManifest("pages:\n  - source: one.rdoc\n    source: two.rdoc\n    destination: one.html");
            Assert.ThrowsExactly<DocumentParseException>(() => Load(duplicate));
            string directive = WriteManifest("%IMPORT:\n  - shared.rdoc\npages:\n  - source: one.rdoc\n    destination: one.html");
            var error = Assert.ThrowsExactly<InvalidDataException>(() => Load(directive));
            StringAssert.Contains(error.Message, "directives");
        }

        /// <summary>Rejects missing inputs, wrong asset kinds, and overlapping roots.</summary>
        [TestMethod]
        public void Load_InvalidInputs_RejectsMissingAndOverlappingPaths()
        {
            string manifest = WriteManifest("pages:\n  - source: missing.rdoc\n    destination: one.html");
            var missing = Assert.ThrowsExactly<FileNotFoundException>(() => Load(manifest));
            StringAssert.Contains(missing.Message, "pages[0].source");
            manifest = WriteManifest("pages:\n  - source: one.rdoc\n    destination: one.html\nassets:\n  source: one.rdoc\n  destination: assets");
            var asset = Assert.ThrowsExactly<DirectoryNotFoundException>(() => Load(manifest));
            StringAssert.Contains(asset.Message, "assets.source");
            manifest = WriteManifest("pages:\n  - source: one.rdoc\n    destination: one.html");
            Assert.ThrowsExactly<InvalidDataException>(() => SiteConfigurationLoader.Load(manifest, Path.Combine(_directory, "content"), Path.Combine(_directory, "templates"), Path.Combine(_directory, "content", "out")));
            Assert.ThrowsExactly<InvalidDataException>(() => SiteConfigurationLoader.Load(manifest, Path.Combine(_directory, "content"), Path.Combine(_directory, "templates"), Path.Combine(_directory, "templates", "out")));
        }

        /// <summary>Does not inspect unrelated or missing templates during configuration loading.</summary>
        [TestMethod]
        public void Load_FlatTemplates_DefersTemplateValidation()
        {
            string templates = Path.Combine(_directory, "templates");
            string otherPage = Path.Combine(templates, "unused.html");
            File.WriteAllText(otherPage, "{{invalid}}");
            File.WriteAllText(Path.Combine(templates, "paragraph.html"), "{{invalid}}");
            File.Delete(Path.Combine(templates, "page.html"));
            string manifest = WriteManifest("pages:\n  - source: one.rdoc\n    destination: one.html");
            SiteConfiguration site = Load(manifest);
            var renderer = new MarkdownRenderer(new MarkdownParser().Parse(""), site.TemplateDirectory, pageTemplateFilename: site.Pages[0].TemplateFilename);
            var error = Assert.ThrowsExactly<FileNotFoundException>(() => renderer.Render());
            StringAssert.Contains(error.Message, site.Pages[0].TemplatePath);
        }

        /// <summary>Checks an absent explicitly selected template is reported at render time.</summary>
        [TestMethod]
        public void Load_PageTemplates_DefersMissingSelectedFile()
        {
            string manifest = WriteManifest("pages:\n  - source: one.rdoc\n    destination: one.html\n    template: missing.html");
            SiteConfiguration site = Load(manifest);
            var renderer = new MarkdownRenderer(new MarkdownParser().Parse(""), site.TemplateDirectory, pageTemplateFilename: site.Pages[0].TemplateFilename);
            var error = Assert.ThrowsExactly<FileNotFoundException>(() => renderer.Render());
            StringAssert.Contains(error.Message, Path.Combine(site.TemplateDirectory, "missing.html"));
        }

        /// <summary>Checks the bundled example can be used as a flat template directory.</summary>
        [TestMethod]
        public void BundledTemplates_ContainUsableLowercasePage()
        {
            string templates = Path.Combine(AppContext.BaseDirectory, "templates");
            string[] names = Directory.GetFiles(templates).Select(Path.GetFileName).ToArray()!;
            CollectionAssert.Contains(names, "page.html");
            CollectionAssert.DoesNotContain(names, "Page.html");
            var document = new MarkdownParser().Parse("# Example\n\nBody");
            string html = new MarkdownRenderer(document, templates).Render();
            StringAssert.Contains(html, "<title>Example</title>");
            StringAssert.Contains(html, "<p>Body</p>");
        }

        /// <summary>Writes a manifest under a directory separate from the input roots.</summary>
        private string WriteManifest(string yaml)
        {
            string manifest = Path.Combine(_directory, "site.yaml");
            File.WriteAllText(manifest, yaml);
            return manifest;
        }

        /// <summary>Loads a fixture using its four explicit paths.</summary>
        private SiteConfiguration Load(string manifest) => SiteConfigurationLoader.Load(manifest, Path.Combine(_directory, "content"), Path.Combine(_directory, "templates"), Path.Combine(_directory, "out"));
    }
}
