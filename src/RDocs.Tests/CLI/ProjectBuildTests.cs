using RDocs.Core;
using RDocs.Core.Projects;
using System.Diagnostics;

namespace RDocs.Tests.CLI
{
    /// <summary>Exercises consolidated project builds using the public core and CLI surfaces.</summary>
    [TestClass]
    public sealed class ProjectBuildTests
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "rdocs-project-build-" + Guid.NewGuid().ToString("N"));

        /// <summary>Copies the project fixture into an isolated test directory.</summary>
        [TestInitialize]
        public void SetUp()
        {
            CopyDirectory(Path.Combine(AppContext.BaseDirectory, "Fixtures", "SiteGeneration"), _root);
        }

        /// <summary>Removes the isolated fixture.</summary>
        [TestCleanup]
        public void TearDown()
        {
            if (Directory.Exists(_root))
                Directory.Delete(_root, true);
        }

        /// <summary>Gets the copied project's configuration path.</summary>
        private string ProjectPath => Path.Combine(_root, "project.yaml");

        /// <summary>Gets the copied project's output directory.</summary>
        private string Output => Path.Combine(_root, "output");

        /// <summary>Builds HTML and raw documents and recursively copies assets without changing bytes.</summary>
        [TestMethod]
        public void Build_MixedDocumentsAndAssets_RendersNestedShellsAndCopiesRawTrees()
        {
            Directory.CreateDirectory(Path.Combine(_root, "content", "static", "empty"));
            Directory.CreateDirectory(Path.Combine(Output, "guide"));
            Directory.CreateDirectory(Path.Combine(Output, "assets", "nested"));
            File.WriteAllText(Path.Combine(Output, "guide", "index.html"), "stale page");
            File.WriteAllBytes(Path.Combine(Output, "assets", "nested", "image.bin"), [8, 8]);
            File.WriteAllText(Path.Combine(Output, "unrelated.txt"), "preserve");

            Build();

            string home = File.ReadAllText(Path.Combine(Output, "guide", "index.html"));
            StringAssert.Contains(home, "<title>Ada &amp; Co</title>");
            StringAssert.Contains(home, "<h1>Ada &amp; Co</h1><p>Included");
            StringAssert.Contains(File.ReadAllText(Path.Combine(Output, "about.html")), "<article><h1>Second</h1></article>");
            string rawSource = File.ReadAllText(Path.Combine(_root, "content", "raw.rdoc"));
            string expectedRaw = rawSource[(rawSource.IndexOf('\n') + 1)..];
            Assert.AreEqual(expectedRaw, File.ReadAllText(Path.Combine(Output, "reference.txt")));
            CollectionAssert.AreEqual(
                File.ReadAllBytes(Path.Combine(_root, "content", "static", "nested", "image.bin")),
                File.ReadAllBytes(Path.Combine(Output, "assets", "nested", "image.bin")));
            CollectionAssert.AreEqual(
                File.ReadAllBytes(Path.Combine(_root, "content", "static", "raw.html")),
                File.ReadAllBytes(Path.Combine(Output, "assets", "raw.html")));
            Assert.IsTrue(Directory.Exists(Path.Combine(Output, "assets", "empty")));
            Assert.AreEqual("preserve", File.ReadAllText(Path.Combine(Output, "unrelated.txt")));
        }

        /// <summary>Rebuilding replaces declared documents and assets without removing unrelated files.</summary>
        [TestMethod]
        public void Build_Rebuild_ReplacesDeclaredFilesAndPreservesUnrelatedFiles()
        {
            Build();
            File.WriteAllText(Path.Combine(Output, "unrelated.txt"), "keep");
            File.WriteAllText(Path.Combine(_root, "content", "two.rdoc"), "---\n# Updated");
            File.WriteAllBytes(Path.Combine(_root, "content", "static", "nested", "image.bin"), [255, 0, 9]);

            Build();

            StringAssert.Contains(File.ReadAllText(Path.Combine(Output, "about.html")), "<h1>Updated</h1>");
            CollectionAssert.AreEqual(new byte[] { 255, 0, 9 }, File.ReadAllBytes(Path.Combine(Output, "assets", "nested", "image.bin")));
            Assert.AreEqual("keep", File.ReadAllText(Path.Combine(Output, "unrelated.txt")));
        }

        /// <summary>Applies project data after local values while keeping include scopes explicit.</summary>
        [TestMethod]
        public void Build_ProjectDataOverridesAndNullAndIncludesRemainScoped()
        {
            File.WriteAllText(
                Path.Combine(_root, "content", "one.rdoc"),
                "title: local\nnullable: local\n---\n{{ title }}|[{{ nullable }}]|{% INCLUDE \"child.rdoc\" WITH title AS mapped %}");
            File.WriteAllText(Path.Combine(_root, "content", "child.rdoc"), "title: child\n---\n[{{ title }}:{{ mapped }}]");
            File.WriteAllText(
                ProjectPath,
                """
                sourceDirectory: content
                outputDirectory: output
                data:
                  title: project
                  nullable: null
                documents:
                  - input: one.rdoc
                    output: result.txt
                """);

            Build();

            Assert.AreEqual("project|[]|[child:project]", File.ReadAllText(Path.Combine(Output, "result.txt")));
        }

        /// <summary>Publishes no project outputs when rendering a later selected shell fails.</summary>
        [TestMethod]
        public void Build_MissingLaterTemplate_PublishesNoDocuments()
        {
            File.Delete(Path.Combine(_root, "templates", "alternate.html"));

            var failure = Assert.ThrowsExactly<RDocProjectBuildException>(() => Build());
            Assert.AreEqual("document render", failure.Stage);
            Assert.IsInstanceOfType<FileNotFoundException>(failure.InnerException);

            Assert.IsFalse(File.Exists(Path.Combine(Output, "guide", "index.html")));
            Assert.IsFalse(File.Exists(Path.Combine(Output, "about.html")));
            Assert.IsFalse(Directory.Exists(Output));
        }

        /// <summary>Preserves the destination when document evaluation fails.</summary>
        [TestMethod]
        public void Build_EvaluationFailure_PreservesExistingDestination()
        {
            File.WriteAllText(Path.Combine(_root, "content", "one.rdoc"), "---\n{{ missing }}");
            Directory.CreateDirectory(Path.Combine(Output, "guide"));
            string destination = Path.Combine(Output, "guide", "index.html");
            File.WriteAllText(destination, "previous");

            var failure = Assert.ThrowsExactly<RDocProjectBuildException>(() => Build());
            Assert.AreEqual("document render", failure.Stage);
            Assert.IsInstanceOfType<RDocRenderException>(failure.InnerException);

            Assert.AreEqual("previous", File.ReadAllText(destination));
        }

        /// <summary>Rejects blocked output ancestors before publishing documents.</summary>
        [TestMethod]
        public void Build_OutputAncestorIsFile_PreservesExistingFileAndPublishesNothing()
        {
            Directory.CreateDirectory(Output);
            File.WriteAllText(Path.Combine(Output, "blocked"), "preserve");
            File.WriteAllText(
                ProjectPath,
                """
                sourceDirectory: content
                outputDirectory: output
                documents:
                  - input: one.rdoc
                    output: blocked/nested.md
                """);

            var failure = Assert.ThrowsExactly<RDocProjectBuildException>(() => Build());
            Assert.AreEqual("preflight", failure.Stage);
            Assert.IsInstanceOfType<IOException>(failure.InnerException);

            Assert.AreEqual("preserve", File.ReadAllText(Path.Combine(Output, "blocked")));
            Assert.IsFalse(File.Exists(Path.Combine(Output, "blocked", "nested.md")));
        }

        /// <summary>Preflights blocked ancestors even when the asset directory is empty.</summary>
        [TestMethod]
        public void Build_EmptyAssetDestinationBlockedByFile_PublishesNothing()
        {
            Directory.CreateDirectory(Path.Combine(_root, "content", "empty"));
            Directory.CreateDirectory(Output);
            File.WriteAllText(Path.Combine(Output, "blocked"), "preserve");
            File.WriteAllText(ProjectPath,
                """
                sourceDirectory: content
                outputDirectory: output
                documents:
                  - input: one.rdoc
                    output: index.md
                assets:
                  source: empty
                  destination: blocked/assets
                """);

            var failure = Assert.ThrowsExactly<RDocProjectBuildException>(() => Build());
            Assert.AreEqual("preflight", failure.Stage);
            Assert.IsInstanceOfType<IOException>(failure.InnerException);

            Assert.AreEqual("preserve", File.ReadAllText(Path.Combine(Output, "blocked")));
            Assert.IsFalse(File.Exists(Path.Combine(Output, "index.md")));
        }

        /// <summary>Rejects a document destination that would overwrite the project file.</summary>
        [TestMethod]
        public void Build_ProjectFileIsDestination_PreservesProjectAndPublishesNothing()
        {
            Directory.CreateDirectory(Output);
            string projectPath = Path.Combine(Output, "project.yaml");
            const string yaml = """
                sourceDirectory: ../content
                outputDirectory: .
                documents:
                  - input: one.rdoc
                    output: first.md
                  - input: two.rdoc
                    output: project.yaml
                """;
            File.WriteAllText(projectPath, yaml);

            var failure = Assert.ThrowsExactly<RDocProjectBuildException>(() => Build(projectPath));
            Assert.AreEqual("preflight", failure.Stage);
            Assert.IsInstanceOfType<IOException>(failure.InnerException);

            Assert.AreEqual(yaml, File.ReadAllText(projectPath));
            Assert.IsFalse(File.Exists(Path.Combine(Output, "first.md")));
        }

        /// <summary>Rejects a linked asset directory before publishing any document.</summary>
        [TestMethod]
        public void Build_LinkedAssetDirectory_IsRejectedBeforePublication()
        {
            string outside = Path.Combine(_root, "outside");
            Directory.CreateDirectory(outside);
            string link = Path.Combine(_root, "content", "static", "linked");
            CreateDirectoryLink(link, outside);

            try
            {
                var exception = Assert.ThrowsExactly<RDocProjectBuildException>(() => Build());
                Assert.AreEqual("asset enumeration", exception.Stage);
                Assert.IsInstanceOfType<IOException>(exception.InnerException);
                StringAssert.Contains(exception.InnerException.Message, "Symbolic links and junctions");
                Assert.IsFalse(Directory.Exists(Output));
            }
            finally
            {
                Directory.Delete(link);
            }
        }

        /// <summary>Rejects a sibling asset root redirected by a link before any output is published.</summary>
        [TestMethod]
        public void Build_LinkedSiblingAssetDirectory_IsRejected()
        {
            string link = Path.Combine(_root, "assets");
            CreateDirectoryLink(link, Path.Combine(_root, "content", "static"));
            try
            {
                File.WriteAllText(ProjectPath,
                    "sourceDirectory: content\noutputDirectory: output\ndocuments:\n" +
                    "  - input: two.rdoc\n    output: index.html\nassets:\n  source: ../assets\n  destination: assets\n");
                var exception = Assert.ThrowsExactly<IOException>(() => RDocProject.Load(ProjectPath));
                StringAssert.Contains(exception.Message, "Symbolic links and junctions");
                Assert.IsFalse(Directory.Exists(Output));
            }
            finally { Directory.Delete(link); }
        }

        /// <summary>Rejects a linked output subtree before it can redirect writes.</summary>
        [TestMethod]
        public void Build_LinkedOutputAncestor_IsRejected()
        {
            Directory.CreateDirectory(Output);
            string outside = Path.Combine(_root, "outside");
            Directory.CreateDirectory(outside);
            string link = Path.Combine(Output, "guide");
            CreateDirectoryLink(link, outside);

            try
            {
                var exception = Assert.ThrowsExactly<RDocProjectBuildException>(() => Build());
                Assert.AreEqual("preflight", exception.Stage);
                Assert.IsInstanceOfType<IOException>(exception.InnerException);
                StringAssert.Contains(exception.InnerException.Message, "Symbolic links and junctions");
                Assert.IsFalse(File.Exists(Path.Combine(outside, "index.html")));
            }
            finally
            {
                Directory.Delete(link);
            }
        }

        /// <summary>Builds documented examples from initialized projects rather than bundled CSS or template copies.</summary>
        [TestMethod]
        [DataRow("mixed", "index.html", "about/index.html", "Example Site")]
        [DataRow("styling", "styling-sample.html", "guide/styling-sample.html", "A field guide to clear docs")]
        [DataRow("tutorial", "workshop.html", null, "Workshop plan")]
        public void Build_DocumentedExamples_PublicCliBuildsInitializedProject(
            string example, string rootPage, string? nestedPage, string title)
        {
            string source = example == "tutorial"
                ? Path.Combine(AppContext.BaseDirectory, "tutorial")
                : Path.Combine(AppContext.BaseDirectory, "examples", example == "mixed" ? "" : example);
            string exampleRoot = Path.Combine(_root, example + "-example");
            var console = new RDocs.Tests.CLI.MemoryConsole();
            var application = new RDocs.CLI.RDocApplication(new RDocs.CLI.CommandLineParser(),
                new RDocs.CLI.DiagnosticPresenter(), console);
            Assert.AreEqual(0, application.Run(["init", exampleRoot]), console.Error.ToString());
            string content = Path.Combine(source, example == "mixed" ? "site-content" : "content");
            foreach (string input in Directory.GetFiles(content, "*.rdoc"))
                File.Copy(input, Path.Combine(exampleRoot, "content", Path.GetFileName(input)), overwrite: true);
            if (example == "mixed")
                File.Copy(Path.Combine(content, "static", "notice.txt"), Path.Combine(exampleRoot, "assets", "notice.txt"));
            string projectPath = Path.Combine(exampleRoot, "project.yaml");
            File.Copy(Path.Combine(source, "project.yaml"), projectPath, overwrite: true);
            if (example == "tutorial")
            {
                string markdownProject = Path.Combine(exampleRoot, "project-markdown.yaml");
                File.Copy(Path.Combine(source, "project-markdown.yaml"), markdownProject);
                Assert.AreEqual(0, application.Run(["build", markdownProject]), console.Error.ToString());
            }

            string cliAssembly = typeof(RDocs.CLI.RDocApplication).Assembly.Location;
            var start = new ProcessStartInfo("dotnet")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = exampleRoot
            };
            start.ArgumentList.Add(cliAssembly);
            start.ArgumentList.Add("build");
            start.ArgumentList.Add(projectPath);

            using var process = Process.Start(start)!;
            string standardOutput = process.StandardOutput.ReadToEnd();
            string standardError = process.StandardError.ReadToEnd();
            process.WaitForExit();

            Assert.AreEqual(0, process.ExitCode, standardOutput + standardError);
            string html = File.ReadAllText(Path.Combine(exampleRoot, "output", rootPage));
            StringAssert.Contains(html, $"<title>{title}</title>");
            StringAssert.Contains(html, "href=\"assets/style.css\"");
            if (nestedPage is not null)
                StringAssert.Contains(File.ReadAllText(Path.Combine(exampleRoot, "output",
                    nestedPage.Replace('/', Path.DirectorySeparatorChar))), "href=\"../assets/style.css\"");
            if (example == "mixed")
            {
                StringAssert.Contains(File.ReadAllText(Path.Combine(exampleRoot, "output", "about", "index.html")), "About");
                CollectionAssert.AreEqual(
                    File.ReadAllBytes(Path.Combine(content, "static", "notice.txt")),
                    File.ReadAllBytes(Path.Combine(exampleRoot, "output", "assets", "notice.txt")));
            }
            if (example == "styling")
            {
                StringAssert.Contains(html, "<ol class=\"rdoc-procedure-steps\">");
                StringAssert.Contains(html, "data-rdoc-next=\"rdoc-procedure-step-2\" hidden>Next</button>");
                StringAssert.Contains(html, "Save the changes when the page is ready.");
                string nestedHtml = File.ReadAllText(Path.Combine(exampleRoot, "output", "guide", "styling-sample.html"));
                StringAssert.Contains(nestedHtml, "src=\"../assets/rdocs.js\"");
                StringAssert.Contains(nestedHtml, "data-rdoc-next=\"rdoc-procedure-step-2\"");
            }
            if (example == "tutorial")
                StringAssert.Contains(File.ReadAllText(Path.Combine(exampleRoot, "output", "workshop.md")),
                    "Total participant places: 18.");
            CollectionAssert.AreEqual(
                File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "templates", "style.css")),
                File.ReadAllBytes(Path.Combine(exampleRoot, "output", "assets", "style.css")));
        }

        /// <summary>Builds fixture pages through the public CLI and resolves encoded stylesheet URLs.</summary>
        [TestMethod]
        public void Build_AssetPaths_UseEncodedRelativeUrlsAndCopyStylesheet()
        {
            string root = Path.Combine(_root, "asset-paths");
            CopyDirectory(Path.Combine(AppContext.BaseDirectory, "Fixtures", "AssetPaths"), root);
            CopyDirectory(Path.Combine(AppContext.BaseDirectory, "templates"), Path.Combine(root, "templates"));
            string cliAssembly = typeof(RDocs.CLI.RDocApplication).Assembly.Location;
            var start = new ProcessStartInfo("dotnet")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = root
            };
            start.ArgumentList.Add(cliAssembly);
            start.ArgumentList.Add("build");
            start.ArgumentList.Add(Path.Combine(root, "project.yaml"));
            using var process = Process.Start(start)!;
            string stdout = process.StandardOutput.ReadToEnd();
            string stderr = process.StandardError.ReadToEnd();
            process.WaitForExit();
            Assert.AreEqual(0, process.ExitCode, stdout + stderr);

            string output = Path.Combine(root, "output");
            string css = Path.Combine(output, "bundle #100%", "café", "rdocs.css");
            CollectionAssert.AreEqual(File.ReadAllBytes(Path.Combine(root, "content", "static", "rdocs.css")),
                File.ReadAllBytes(css));
            foreach (var (relativePage, href) in new[]
            {
                ("index.html", "bundle%20%23100%25/caf%C3%A9/rdocs.css"),
                ("guide/index.html", "../bundle%20%23100%25/caf%C3%A9/rdocs.css"),
                ("deep/reference/index.html", "../../bundle%20%23100%25/caf%C3%A9/rdocs.css")
            })
            {
                string page = Path.Combine(output, relativePage.Replace('/', Path.DirectorySeparatorChar));
                StringAssert.Contains(File.ReadAllText(page), $"href=\"{href}\"");
                var resolved = new Uri(new Uri(new Uri(page).AbsoluteUri), href);
                Assert.AreEqual(Path.GetFullPath(css), Path.GetFullPath(resolved.LocalPath));
                CollectionAssert.AreEqual(File.ReadAllBytes(css), File.ReadAllBytes(resolved.LocalPath));
            }
            string legacy = File.ReadAllText(Path.Combine(output, "legacy.html"));
            StringAssert.Contains(legacy, "<main><h1>Asset paths</h1>");
            Assert.IsFalse(legacy.Contains("assetBasePath", StringComparison.Ordinal));
            Assert.AreEqual("# Asset paths\n\nThe stylesheet is copied by the project.",
                File.ReadAllText(Path.Combine(output, "raw.md")).Replace("\r\n", "\n").Trim());
        }

        /// <summary>Uses the beside-page fallback when the fixture declares no asset directory.</summary>
        [TestMethod]
        public void Build_WithoutAssets_UsesEmptyAssetPrefix()
        {
            string root = Path.Combine(_root, "asset-paths");
            CopyDirectory(Path.Combine(AppContext.BaseDirectory, "Fixtures", "AssetPaths"), root);
            CopyDirectory(Path.Combine(AppContext.BaseDirectory, "templates"), Path.Combine(root, "templates"));
            Build(Path.Combine(root, "without-assets.yaml"));
            foreach (string page in new[] { Path.Combine("nested", "index.html"), "custom.html" })
                StringAssert.Contains(File.ReadAllText(Path.Combine(root, "no-assets-output", page)), "href=\"rdocs.css\"");
            Assert.IsFalse(File.Exists(Path.Combine(root, "no-assets-output", "rdocs.css")));
        }

        /// <summary>Handles equal directories and encodes directory segments without encoding traversal.</summary>
        [TestMethod]
        public void GetAssetBasePath_EqualAndEscapedDirectories_ProducesRelativeUrl()
        {
            string root = Path.Combine(_root, "url roots");
            Assert.AreEqual("", RDocProject.GetAssetBasePath(root, root));
            Assert.AreEqual("../bundle%20%23100%25/caf%C3%A9/",
                RDocProject.GetAssetBasePath(Path.Combine(root, "guide"),
                    Path.Combine(root, "bundle #100%", "café")));
        }

        /// <summary>Selects HTML only for the .html extension regardless of casing.</summary>
        [TestMethod]
        public void Build_OutputExtensions_SelectHtmlOrRaw()
        {
            File.WriteAllText(ProjectPath,
                """
                sourceDirectory: content
                templateDirectory: templates
                outputDirectory: output
                documents:
                  - input: two.rdoc
                    output: upper.HTML
                  - input: two.rdoc
                    output: raw.htm
                  - input: two.rdoc
                    output: extensionless
                """);

            Build();

            StringAssert.Contains(File.ReadAllText(Path.Combine(Output, "upper.HTML")), "<h1>Second</h1>");
            Assert.AreEqual("# Second", File.ReadAllText(Path.Combine(Output, "raw.htm")).Trim());
            Assert.AreEqual("# Second", File.ReadAllText(Path.Combine(Output, "extensionless")).Trim());
        }

        /// <summary>Links built-in pages to the declared assets without inventing asset content.</summary>
        [TestMethod]
        public void Build_WithoutTemplateDirectory_UsesBuiltInKit()
        {
            File.WriteAllText(ProjectPath,
                """
                sourceDirectory: content
                outputDirectory: output
                documents:
                  - input: two.rdoc
                    output: guide/index.HTML
                  - input: two.rdoc
                    output: named.html
                    template: page.html
                  - input: two.rdoc
                    output: raw.md
                assets:
                  source: static
                  destination: assets
                """);

            using (var project = RDocProject.Load(ProjectPath))
            {
                Assert.IsNull(project.TemplateDirectory);
                project.Render();
                project.Build();
            }

            string html = File.ReadAllText(Path.Combine(Output, "guide", "index.HTML"));
            StringAssert.Contains(html, "<h1>Second</h1>");
            StringAssert.Contains(html, "<link rel=\"stylesheet\" href=\"../assets/style.css\">");
            StringAssert.Contains(File.ReadAllText(Path.Combine(Output, "named.html")), "<h1>Second</h1>");
            StringAssert.Contains(File.ReadAllText(Path.Combine(Output, "named.html")), "href=\"assets/style.css\"");
            Assert.AreEqual("# Second", File.ReadAllText(Path.Combine(Output, "raw.md")).Trim());
            Assert.IsFalse(File.Exists(Path.Combine(Output, "assets", "style.css")));
        }

        /// <summary>Leaves stylesheet provisioning explicit for projects without declared assets.</summary>
        [TestMethod]
        public void Build_BuiltInWithoutAssets_LinksStylesForEveryPage()
        {
            File.WriteAllText(ProjectPath,
                "sourceDirectory: content\noutputDirectory: output\ndocuments:\n" +
                "  - input: two.rdoc\n    output: index.html\n" +
                "  - input: two.rdoc\n    output: nested/one.html\n" +
                "  - input: two.rdoc\n    output: nested/two.html\n");
            Build();
            foreach (string page in new[] { "index.html", "nested/one.html", "nested/two.html" })
                StringAssert.Contains(File.ReadAllText(Path.Combine(Output, page)), "<link rel=\"stylesheet\" href=\"style.css\">");
            Assert.IsFalse(File.Exists(Path.Combine(Output, "style.css")));
            Assert.IsFalse(File.Exists(Path.Combine(Output, "nested", "style.css")));
        }

        /// <summary>Preserves unrelated stylesheet files while replacing declared project output.</summary>
        [TestMethod]
        public void Build_ExistingStylesheet_IsLinkedButNotOverwritten()
        {
            File.WriteAllText(ProjectPath,
                "sourceDirectory: content\noutputDirectory: output\ndocuments:\n  - input: two.rdoc\n    output: index.html\n");
            Directory.CreateDirectory(Output);
            File.WriteAllText(Path.Combine(Output, "index.html"), "previous page");
            File.WriteAllText(Path.Combine(Output, "style.css"), "custom css");
            Build();
            StringAssert.Contains(File.ReadAllText(Path.Combine(Output, "index.html")), "href=\"style.css\"");
            Assert.AreEqual("custom css", File.ReadAllText(Path.Combine(Output, "style.css")));
        }

        /// <summary>Explicitly declared stylesheet assets retain the existing asset overwrite behavior.</summary>
        [TestMethod]
        public void Build_DeclaredStylesheet_RemainsAnIndependentAsset()
        {
            File.WriteAllText(ProjectPath,
                "sourceDirectory: content\noutputDirectory: output\ndocuments:\n  - input: two.rdoc\n    output: index.html\nassets:\n  source: static\n  destination: assets\n");
            File.WriteAllText(Path.Combine(_root, "content", "static", "rdocs.css"), "declared");
            Directory.CreateDirectory(Path.Combine(Output, "assets"));
            File.WriteAllText(Path.Combine(Output, "assets", "rdocs.css"), "old");
            Build();
            Assert.AreEqual("declared", File.ReadAllText(Path.Combine(Output, "assets", "rdocs.css")));
            StringAssert.Contains(File.ReadAllText(Path.Combine(Output, "index.html")), "href=\"assets/style.css\"");
        }

        /// <summary>Allows a declared raw document to use the former implicit stylesheet path.</summary>
        [TestMethod]
        public void Build_DocumentNamedStyleCss_DoesNotConflict()
        {
            File.WriteAllText(ProjectPath,
                "sourceDirectory: content\noutputDirectory: output\ndocuments:\n" +
                "  - input: two.rdoc\n    output: index.html\n" +
                "  - input: two.rdoc\n    output: style.css\n");
            Build();
            Assert.AreEqual("# Second", File.ReadAllText(Path.Combine(Output, "style.css")).Trim());
            StringAssert.Contains(File.ReadAllText(Path.Combine(Output, "index.html")), "href=\"style.css\"");
        }

        /// <summary>Does not fall back when a selected embedded page is absent.</summary>
        [TestMethod]
        public void Build_BuiltInMissingPage_PublishesNothing()
        {
            File.WriteAllText(ProjectPath,
                "sourceDirectory: content\noutputDirectory: output\ndocuments:\n  - input: two.rdoc\n    output: index.html\n    template: missing.html\n");
            var failure = Assert.ThrowsExactly<RDocProjectBuildException>(() => Build());
            Assert.IsInstanceOfType<FileNotFoundException>(failure.InnerException);
            StringAssert.Contains(failure.InnerException!.Message, "missing.html");
            Assert.IsFalse(Directory.Exists(Output));
        }

        /// <summary>Combines sparse overrides and embedded files for root and nested project pages.</summary>
        [TestMethod]
        public void Build_SparseOverrides_UseBuiltInsPerFile()
        {
            string templates = Path.Combine(_root, "sparse");
            Directory.CreateDirectory(templates);
            File.WriteAllText(Path.Combine(templates, "heading.html"), "<header>{{children}}</header>");
            File.WriteAllText(Path.Combine(templates, "style.css"), "body { color: red; }");
            File.WriteAllText(Path.Combine(templates, "custom.html"), "<title>{{title}}</title><style>{{style}}</style><main>{{body}}</main>");
            File.WriteAllText(Path.Combine(_root, "content", "two.rdoc"), "---\n# A & B");
            File.WriteAllText(ProjectPath,
                "sourceDirectory: content\ntemplateDirectory: sparse\noutputDirectory: output\ndocuments:\n" +
                "  - input: two.rdoc\n    output: index.html\n" +
                "  - input: two.rdoc\n    output: nested/index.html\n    template: custom.html\n");
            Build();
            foreach (string output in new[] { "index.html", "nested/index.html" })
            {
                string html = File.ReadAllText(Path.Combine(Output, output));
                StringAssert.Contains(html, "<title>A &amp; B</title>");
                StringAssert.Contains(html, "<header>A &amp; B</header>");
                if (output == "index.html")
                    StringAssert.Contains(html, "<link rel=\"stylesheet\" href=\"style.css\">");
                else
                    StringAssert.Contains(html, "<style>body { color: red; }</style>");
            }
        }

        /// <summary>Rejects missing, non-directory, and unknown named-page override selections.</summary>
        [TestMethod]
        [DataRow("missing")]
        [DataRow("file")]
        [DataRow("unknown")]
        public void Build_InvalidOverrideSelection_PublishesNothing(string choice)
        {
            string path = Path.Combine(_root, "sparse");
            if (choice == "file") File.WriteAllText(path, "not a directory");
            if (choice == "unknown") Directory.CreateDirectory(path);
            File.WriteAllText(ProjectPath,
                "sourceDirectory: content\ntemplateDirectory: sparse\noutputDirectory: output\ndocuments:\n" +
                "  - input: two.rdoc\n    output: index.html\n" +
                (choice == "unknown" ? "    template: missing.html\n" : ""));
            var failure = Assert.ThrowsExactly<RDocProjectBuildException>(() => Build());
            StringAssert.Contains(failure.InnerException!.Message, choice == "unknown" ? "missing.html" : path);
            Assert.IsFalse(Directory.Exists(Output));
        }

        /// <summary>Leaves project outputs untouched if a stylesheet override is unreadable.</summary>
        [TestMethod]
        public void Build_InvalidStylesheetOverride_PreservesExistingOutput()
        {
            File.WriteAllText(Path.Combine(_root, "templates", "page.html"),
                "<title>{{title}}</title><style>{{style}}</style>{{body}}");
            Directory.CreateDirectory(Path.Combine(_root, "templates", "style.css"));
            File.WriteAllText(ProjectPath,
                "sourceDirectory: content\ntemplateDirectory: templates\noutputDirectory: output\ndocuments:\n  - input: two.rdoc\n    output: index.html\n");
            Directory.CreateDirectory(Output);
            File.WriteAllText(Path.Combine(Output, "index.html"), "previous");
            var failure = Assert.ThrowsExactly<RDocProjectBuildException>(() => Build());
            Assert.AreEqual("document render", failure.Stage);
            StringAssert.Contains(failure.InnerException!.Message, "style.css");
            Assert.AreEqual("previous", File.ReadAllText(Path.Combine(Output, "index.html")));
        }

        /// <summary>Defers selected template errors and ignores invalid unused templates.</summary>
        [TestMethod]
        public void Build_InvalidSelectedTemplate_PreservesEarlierAndExistingOutputs()
        {
            File.WriteAllText(Path.Combine(_root, "templates", "unused.html"), "{{invalid}}");
            File.WriteAllText(Path.Combine(_root, "templates", "alternate.html"), "{{invalid}}");
            Directory.CreateDirectory(Output);
            string destination = Path.Combine(Output, "about.html");
            File.WriteAllText(destination, "previous");

            var failure = Assert.ThrowsExactly<RDocProjectBuildException>(() => Build());
            Assert.AreEqual("document render", failure.Stage);
            Assert.IsInstanceOfType<FormatException>(failure.InnerException);

            Assert.IsFalse(File.Exists(Path.Combine(Output, "guide", "index.html")));
            Assert.AreEqual("previous", File.ReadAllText(destination));
        }

        /// <summary>Removes a staging file when replacement of a locked destination fails.</summary>
        [TestMethod]
        public void Build_LockedDestination_RemovesStagingAndKeepsPriorOutput()
        {
            if (!OperatingSystem.IsWindows())
                return;

            Directory.CreateDirectory(Output);
            string destination = Path.Combine(Output, "about.html");
            File.WriteAllText(destination, "previous");
            using (var locked = new FileStream(destination, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                var error = Assert.ThrowsExactly<RDocProjectBuildException>(() => Build());
                Assert.AreEqual("document publication", error.Stage);
                Assert.IsTrue(error.InnerException is IOException or UnauthorizedAccessException);
            }

            Assert.IsTrue(File.Exists(Path.Combine(Output, "guide", "index.html")));
            Assert.AreEqual("previous", File.ReadAllText(destination));
            Assert.AreEqual(0, Directory.GetFiles(Output, ".rdocs-*.tmp", SearchOption.AllDirectories).Length);
        }

        /// <summary>Loads and builds the isolated project using the consolidated core API.</summary>
        private void Build() => Build(ProjectPath);

        /// <summary>Runs both project stages and disposes their project-owned state.</summary>
        private static void Build(string projectPath)
        {
            using var project = RDocProject.Load(projectPath);
            project.Render();
            project.Build();
        }

        /// <summary>Copies a directory tree without sharing mutable files with the fixture.</summary>
        private static void CopyDirectory(string source, string destination)
        {
            Directory.CreateDirectory(destination);
            foreach (string file in Directory.GetFiles(source))
                File.Copy(file, Path.Combine(destination, Path.GetFileName(file)));
            foreach (string child in Directory.GetDirectories(source))
                CopyDirectory(child, Path.Combine(destination, Path.GetFileName(child)));
        }

        /// <summary>Creates a junction on Windows or a symbolic link on other platforms.</summary>
        private static void CreateDirectoryLink(string link, string target)
        {
            if (OperatingSystem.IsWindows())
            {
                var start = new ProcessStartInfo("cmd.exe")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    Arguments = $"/c mklink /J \"{link}\" \"{target}\""
                };
                using var process = Process.Start(start)!;
                string error = process.StandardError.ReadToEnd();
                process.WaitForExit();
                Assert.AreEqual(0, process.ExitCode, error);
            }
            else
            {
                Directory.CreateSymbolicLink(link, target);
            }
        }
    }
}
