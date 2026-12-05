using RDocs.CLI;
using RDocs.Core;
using RDocs.Core.SiteGenerator;
using System.Diagnostics;

namespace RDocs.Tests.CLI
{
    /// <summary>Exercises site generation through the CLI and core API.</summary>
    [TestClass]
    public sealed class SiteCommandTests
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "rdocs-site-command-" + Guid.NewGuid().ToString("N"));

        /// <summary>Creates independent source, template, manifest, and output roots.</summary>
        [TestInitialize]
        public void SetUp()
        {
            Directory.CreateDirectory(Path.Combine(_root, "content", "static", "nested"));
            Directory.CreateDirectory(Path.Combine(_root, "templates"));
            Directory.CreateDirectory(Path.Combine(_root, "manifests"));
            File.WriteAllText(Path.Combine(_root, "templates", "page.html"), "<title>{{title}}</title><main>{{body}}</main>");
            File.WriteAllText(Path.Combine(_root, "templates", "alternate.html"), "<title>{{title}}</title><article>{{body}}</article>");
            File.WriteAllText(Path.Combine(_root, "templates", "heading.html"), "<h{{level}}{{idAttribute}}>{{children}}</h{{level}}>");
            File.WriteAllText(Path.Combine(_root, "templates", "paragraph.html"), "<p>{{children}}</p>");
            File.WriteAllText(Path.Combine(_root, "templates", "text.html"), "{{text}}");
            File.WriteAllText(Path.Combine(_root, "templates", "link.html"), "<a{{destinationAttribute}}>{{children}}</a>");
            File.WriteAllText(Path.Combine(_root, "content", "one.rdoc"), "name: \"Ada & Co\"\n---\n# {{ name }}\n\n{% INCLUDE \"child.rdoc\" %}\n\n[bad](javascript:alert)");
            File.WriteAllText(Path.Combine(_root, "content", "child.rdoc"), "---\nIncluded");
            File.WriteAllText(Path.Combine(_root, "content", "two.rdoc"), "---\n# Second");
            File.WriteAllBytes(Path.Combine(_root, "content", "static", "nested", "image.bin"), [0, 1, 255, 42]);
            File.WriteAllText(Manifest,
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
        }

        /// <summary>Removes the independent fixture.</summary>
        [TestCleanup]
        public void TearDown()
        {
            if (Directory.Exists(_root))
                Directory.Delete(_root, true);
        }

        /// <summary>Gets the fixture's manifest path.</summary>
        private string Manifest => Path.Combine(_root, "manifests", "site.yaml");

        /// <summary>Gets the fixture's output directory.</summary>
        private string Output => Path.Combine(_root, "output");

        /// <summary>Renders evaluated content with selected templates and replaces only declared files.</summary>
        [TestMethod]
        public void Run_Generate_GeneratesPagesAndRecursiveAssetsAndRebuilds()
        {
            Directory.CreateDirectory(Path.Combine(Output, "guide"));
            File.WriteAllText(Path.Combine(Output, "guide", "index.html"), "old page");
            File.WriteAllText(Path.Combine(Output, "unrelated.txt"), "keep");
            var console = new MemoryConsole();
            var application = CreateApplication(console);

            int result = application.Run(Arguments());

            Assert.AreEqual((int)ExitCode.Success, result, console.Error.ToString());
            string first = File.ReadAllText(Path.Combine(Output, "guide", "index.html"));
            StringAssert.Contains(first, "<title>Ada &amp; Co</title>");
            StringAssert.Contains(first, "<h1>Ada &amp; Co</h1><p>Included");
            StringAssert.Contains(first, "<a>bad</a>");
            StringAssert.Contains(File.ReadAllText(Path.Combine(Output, "about.html")), "<article><h1>Second</h1></article>");
            CollectionAssert.AreEqual(new byte[] { 0, 1, 255, 42 }, File.ReadAllBytes(Path.Combine(Output, "assets", "nested", "image.bin")));
            File.WriteAllText(Path.Combine(_root, "content", "two.rdoc"), "---\n# Updated");
            File.WriteAllBytes(Path.Combine(_root, "content", "static", "nested", "image.bin"), [255, 0, 9]);
            Assert.AreEqual((int)ExitCode.Success, application.Run(Arguments()), console.Error.ToString());
            StringAssert.Contains(File.ReadAllText(Path.Combine(Output, "about.html")), "Updated");
            Assert.AreEqual("keep", File.ReadAllText(Path.Combine(Output, "unrelated.txt")));
            CollectionAssert.AreEqual(new byte[] { 255, 0, 9 }, File.ReadAllBytes(Path.Combine(Output, "assets", "nested", "image.bin")));
        }

        /// <summary>Runs the checked-in sample using its supplied content root.</summary>
        [TestMethod]
        public void Run_DocumentedExample_GeneratesPagesAndAsset()
        {
            string examples = Path.Combine(AppContext.BaseDirectory, "examples");
            var console = new MemoryConsole();
            int result = CreateApplication(console).Run(["generate", Path.Combine(examples, "site.yaml"), Path.Combine(examples, "site-content"), Path.Combine(_root, "templates"), Output]);
            Assert.AreEqual((int)ExitCode.Success, result, console.Error.ToString());
            StringAssert.Contains(File.ReadAllText(Path.Combine(Output, "index.html")), "Example Site");
            StringAssert.Contains(File.ReadAllText(Path.Combine(Output, "about", "index.html")), "About");
            Assert.AreEqual(File.ReadAllText(Path.Combine(examples, "site-content", "static", "notice.txt")), File.ReadAllText(Path.Combine(Output, "assets", "notice.txt")));
        }

        /// <summary>Reports failed RDoc evaluation rather than rendering raw template text.</summary>
        [TestMethod]
        public void Run_Generate_RenderFailureReportsErrorWithoutPublishingThatPage()
        {
            File.WriteAllText(Path.Combine(_root, "content", "one.rdoc"), "---\n{{ missing }}");
            var console = new MemoryConsole();
            Assert.AreEqual((int)ExitCode.ProcessingFailure, CreateApplication(console).Run(Arguments()));
            StringAssert.Contains(console.Error.ToString(), "missing");
            Assert.IsFalse(File.Exists(Path.Combine(Output, "guide", "index.html")));
        }

        /// <summary>Reports missing templates and leaves earlier published pages in place.</summary>
        [TestMethod]
        public void Run_Generate_TemplateFailureMayLeaveEarlierPage()
        {
            File.Delete(Path.Combine(_root, "templates", "alternate.html"));
            var console = new MemoryConsole();
            Assert.AreEqual((int)ExitCode.ProcessingFailure, CreateApplication(console).Run(Arguments()));
            StringAssert.Contains(console.Error.ToString(), "alternate.html");
            Assert.IsTrue(File.Exists(Path.Combine(Output, "guide", "index.html")));
            Assert.IsFalse(File.Exists(Path.Combine(Output, "about.html")));
        }

        /// <summary>Reports invalid page template placeholders without replacing the destination.</summary>
        [TestMethod]
        public void Run_Generate_InvalidTemplate_PreservesDestination()
        {
            File.WriteAllText(Path.Combine(_root, "templates", "page.html"), "<main>{{body}}</main>");
            Directory.CreateDirectory(Path.Combine(Output, "guide"));
            string destination = Path.Combine(Output, "guide", "index.html");
            File.WriteAllText(destination, "previous");
            var console = new MemoryConsole();
            Assert.AreEqual((int)ExitCode.ProcessingFailure, CreateApplication(console).Run(Arguments()));
            StringAssert.Contains(console.Error.ToString(), "page.html");
            Assert.AreEqual("previous", File.ReadAllText(destination));
        }

        /// <summary>Rejects destination conflicts before any output is published.</summary>
        [TestMethod]
        public void Generate_AssetDestinationBlockedByFile_PreservesExistingOutput()
        {
            Directory.CreateDirectory(Output);
            File.WriteAllText(Path.Combine(Output, "assets"), "keep");
            var config = SiteConfigurationLoader.Load(Manifest, Path.Combine(_root, "content"), Path.Combine(_root, "templates"), Output);
            Assert.ThrowsExactly<IOException>(() => new SiteGenerator(config).Generate());
            Assert.AreEqual("keep", File.ReadAllText(Path.Combine(Output, "assets")));
            Assert.IsFalse(File.Exists(Path.Combine(Output, "guide", "index.html")));
        }

        /// <summary>Rejects a file blocking an empty asset destination before publishing pages.</summary>
        [TestMethod]
        public void Generate_EmptyAssetDestinationBlockedByAncestorFile_DoesNotPublish()
        {
            Directory.CreateDirectory(Path.Combine(_root, "content", "empty"));
            Directory.CreateDirectory(Output);
            File.WriteAllText(Path.Combine(Output, "blocked"), "keep");
            File.WriteAllText(Manifest, "pages:\n  - source: one.rdoc\n    destination: index.html\nassets:\n  source: empty\n  destination: blocked/assets");
            var config = SiteConfigurationLoader.Load(Manifest, Path.Combine(_root, "content"), Path.Combine(_root, "templates"), Output);
            Assert.ThrowsExactly<IOException>(() => new SiteGenerator(config).Generate());
            Assert.AreEqual("keep", File.ReadAllText(Path.Combine(Output, "blocked")));
            Assert.IsFalse(File.Exists(Path.Combine(Output, "index.html")));
        }

        /// <summary>Generates multiple evaluated pages and recursive assets directly through the core API.</summary>
        [TestMethod]
        public void Generate_CoreApi_RendersSelectedTemplatesAndReplacesAssetBytes()
        {
            Directory.CreateDirectory(Path.Combine(Output, "assets", "nested"));
            File.WriteAllBytes(Path.Combine(Output, "assets", "nested", "image.bin"), [8, 8]);
            var config = SiteConfigurationLoader.Load(Manifest, Path.Combine(_root, "content"), Path.Combine(_root, "templates"), Output);
            new SiteGenerator(config).Generate();
            StringAssert.Contains(File.ReadAllText(Path.Combine(Output, "guide", "index.html")), "Ada &amp; Co");
            StringAssert.Contains(File.ReadAllText(Path.Combine(Output, "about.html")), "<article><h1>Second</h1></article>");
            CollectionAssert.AreEqual(new byte[] { 0, 1, 255, 42 }, File.ReadAllBytes(Path.Combine(Output, "assets", "nested", "image.bin")));
        }

        /// <summary>Propagates a template error after earlier pages have been published.</summary>
        [TestMethod]
        public void Generate_CoreApi_MissingTemplateLeavesEarlierPage()
        {
            File.Delete(Path.Combine(_root, "templates", "alternate.html"));
            var config = SiteConfigurationLoader.Load(Manifest, Path.Combine(_root, "content"), Path.Combine(_root, "templates"), Output);
            var exception = Assert.ThrowsExactly<FileNotFoundException>(() => new SiteGenerator(config).Generate());
            StringAssert.Contains(exception.Message, "alternate.html");
            Assert.IsTrue(File.Exists(Path.Combine(Output, "guide", "index.html")));
            Assert.IsFalse(File.Exists(Path.Combine(Output, "about.html")));
        }

        /// <summary>Propagates evaluation failures rather than rendering raw source.</summary>
        [TestMethod]
        public void Generate_CoreApi_EvaluationFailurePreservesDestination()
        {
            File.WriteAllText(Path.Combine(_root, "content", "one.rdoc"), "---\n{{ missing }}");
            Directory.CreateDirectory(Path.Combine(Output, "guide"));
            string destination = Path.Combine(Output, "guide", "index.html");
            File.WriteAllText(destination, "previous");
            var config = SiteConfigurationLoader.Load(Manifest, Path.Combine(_root, "content"), Path.Combine(_root, "templates"), Output);
            Assert.ThrowsExactly<RDocRenderException>(() => new SiteGenerator(config).Generate());
            Assert.AreEqual("previous", File.ReadAllText(destination));
        }

        /// <summary>Propagates invalid template errors without replacing the affected page.</summary>
        [TestMethod]
        public void Generate_CoreApi_InvalidTemplatePreservesDestination()
        {
            File.WriteAllText(Path.Combine(_root, "templates", "page.html"), "<main>{{body}}</main>");
            Directory.CreateDirectory(Path.Combine(Output, "guide"));
            string destination = Path.Combine(Output, "guide", "index.html");
            File.WriteAllText(destination, "previous");
            var config = SiteConfigurationLoader.Load(Manifest, Path.Combine(_root, "content"), Path.Combine(_root, "templates"), Output);
            Assert.ThrowsExactly<FormatException>(() => new SiteGenerator(config).Generate());
            Assert.AreEqual("previous", File.ReadAllText(destination));
        }

        /// <summary>Rejects a linked asset directory in the core API before publication.</summary>
        [TestMethod]
        public void Generate_CoreApi_LinkedAssetIsRejected()
        {
            string outside = Path.Combine(_root, "outside");
            Directory.CreateDirectory(outside);
            string link = Path.Combine(_root, "content", "static", "linked");
            CreateDirectoryLink(link, outside);
            var config = SiteConfigurationLoader.Load(Manifest, Path.Combine(_root, "content"), Path.Combine(_root, "templates"), Output);
            var exception = Assert.ThrowsExactly<IOException>(() => new SiteGenerator(config).Generate());
            StringAssert.Contains(exception.Message, "Symbolic links and junctions");
            Assert.IsFalse(Directory.Exists(Output));
            Directory.Delete(link);
        }

        /// <summary>Rejects an output junction before it can redirect writes outside the output tree.</summary>
        [TestMethod]
        public void Run_Generate_OutputJunction_IsRejected()
        {
            Directory.CreateDirectory(Output);
            string outside = Path.Combine(_root, "outside");
            Directory.CreateDirectory(outside);
            string link = Path.Combine(Output, "guide");
            CreateDirectoryLink(link, outside);
            var console = new MemoryConsole();
            Assert.AreEqual((int)ExitCode.ProcessingFailure, CreateApplication(console).Run(Arguments()));
            StringAssert.Contains(console.Error.ToString(), "Symbolic links and junctions");
            Assert.IsFalse(File.Exists(Path.Combine(outside, "index.html")));
            Directory.Delete(link);
        }

        /// <summary>Rejects linked asset subdirectories before traversing or publishing pages.</summary>
        [TestMethod]
        public void Run_Generate_AssetJunction_IsRejected()
        {
            string outside = Path.Combine(_root, "outside");
            Directory.CreateDirectory(outside);
            File.WriteAllText(Path.Combine(outside, "secret.txt"), "not an asset");
            string link = Path.Combine(_root, "content", "static", "linked");
            CreateDirectoryLink(link, outside);
            var console = new MemoryConsole();
            Assert.AreEqual((int)ExitCode.ProcessingFailure, CreateApplication(console).Run(Arguments()));
            StringAssert.Contains(console.Error.ToString(), "Symbolic links and junctions");
            Assert.IsFalse(Directory.Exists(Output));
            Directory.Delete(link);
        }

        /// <summary>Rejects a linked output root even when it points into the source tree.</summary>
        [TestMethod]
        public void Run_Generate_LinkedOutputRoot_IsRejected()
        {
            CreateDirectoryLink(Output, Path.Combine(_root, "content"));
            var console = new MemoryConsole();
            Assert.AreEqual((int)ExitCode.ProcessingFailure, CreateApplication(console).Run(Arguments()));
            StringAssert.Contains(console.Error.ToString(), "Symbolic links and junctions");
            Assert.IsFalse(File.Exists(Path.Combine(_root, "content", "guide", "index.html")));
            Directory.Delete(Output);
        }

        /// <summary>Rejects a page destination inside the asset destination.</summary>
        [TestMethod]
        public void Run_Generate_PageAssetCollision_IsRejected()
        {
            File.WriteAllText(Manifest, "pages:\n  - source: one.rdoc\n    destination: assets/index.html\nassets:\n  source: static\n  destination: assets");
            var console = new MemoryConsole();
            Assert.AreEqual((int)ExitCode.ProcessingFailure, CreateApplication(console).Run(Arguments()));
            StringAssert.Contains(console.Error.ToString(), "conflicts");
            Assert.IsFalse(Directory.Exists(Output));
        }

        /// <summary>Reports usage errors when one of the four paths is absent.</summary>
        [TestMethod]
        public void Run_Generate_MissingPath_ReturnsUsageFailure()
        {
            var console = new MemoryConsole();
            Assert.AreEqual((int)ExitCode.UsageFailure, CreateApplication(console).Run(["generate", Manifest]));
            StringAssert.Contains(console.Error.ToString(), "<source-directory>");
        }

        /// <summary>Exposes generate help and does not register a site alias.</summary>
        [TestMethod]
        public void Run_GenerateHelp_DescribesRequiredPaths()
        {
            var console = new MemoryConsole();
            Assert.AreEqual((int)ExitCode.Success, CreateApplication(console).Run(["generate", "--help"]));
            StringAssert.Contains(console.Out.ToString(), "generate <manifest> <source-directory> <template-directory> <output-directory>");
            Assert.IsNull(new CommandLineGrammar().FindRootCommand("site"));
        }

        /// <summary>Builds a CLI application with a replaceable console.</summary>
        private static RDocApplication CreateApplication(MemoryConsole console) =>
            new(new CommandLineParser(), new DiagnosticPresenter(new CommandLineGrammar()), console);

        /// <summary>Creates a junction on Windows or a symbolic link on other platforms.</summary>
        private static void CreateDirectoryLink(string link, string target)
        {
            if (OperatingSystem.IsWindows())
            {
                var start = new ProcessStartInfo("cmd.exe") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
                start.Arguments = $"/c mklink /J \"{link}\" \"{target}\"";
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

        /// <summary>Supplies all four independent fixture paths.</summary>
        private string[] Arguments() => ["generate", Manifest, Path.Combine(_root, "content"), Path.Combine(_root, "templates"), Output];
    }
}
