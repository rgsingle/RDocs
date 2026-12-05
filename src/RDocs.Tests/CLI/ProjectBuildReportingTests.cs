using RDocs.CLI;
using RDocs.Core.Projects;

namespace RDocs.Tests.CLI
{
    /// <summary>Exercises immediate project build output using isolated project fixtures.</summary>
    [TestClass]
    public sealed class ProjectBuildReportingTests
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "rdocs-report-" + Guid.NewGuid().ToString("N"));

        /// <summary>Gets the copied project file.</summary>
        private string ProjectPath => Path.Combine(_root, "project.yaml");
        /// <summary>Gets the output root.</summary>
        private string Output => Path.Combine(_root, "output");

        /// <summary>Copies the fixture to an isolated workspace.</summary>
        [TestInitialize]
        public void SetUp()
        {
            CopyDirectory(Path.Combine(AppContext.BaseDirectory, "Fixtures", "SiteGeneration"), _root);
        }

        /// <summary>Removes the isolated workspace.</summary>
        [TestCleanup]
        public void TearDown()
        {
            if (Directory.Exists(_root))
                Directory.Delete(_root, true);
        }

        /// <summary>Emits one success line per operation, including mixed modes and raw asset bytes.</summary>
        [TestMethod]
        public void Build_Success_ReportsEachOperationImmediately()
        {
            File.WriteAllText(ProjectPath,
                """
                sourceDirectory: content
                templateDirectory: templates
                outputDirectory: output
                documents:
                  - input: two.rdoc
                    output: upper.HTML
                  - input: raw.rdoc
                    output: raw.htm
                assets:
                  source: static
                  destination: assets
                """);
            Directory.CreateDirectory(Output);
            File.WriteAllText(Path.Combine(Output, "upper.HTML"), "old");
            File.WriteAllText(Path.Combine(Output, "unrelated.txt"), "keep");
            var console = new MemoryConsole();

            int exit = Run(console, Path.GetRelativePath(Environment.CurrentDirectory, ProjectPath));

            Assert.AreEqual(0, exit);
            Assert.AreEqual(string.Empty, console.Error.ToString());
            string text = console.Out.ToString();
            StringAssert.Contains(text, $"Building project: {ProjectPath}");
            StringAssert.Contains(text, $"Output root: {Output}");
            StringAssert.Contains(text, $"{Path.Combine(_root, "content", "two.rdoc")} -> {Path.Combine(Output, "upper.HTML")} [HTML]");
            StringAssert.Contains(text, $"{Path.Combine(_root, "content", "raw.rdoc")} -> {Path.Combine(Output, "raw.htm")} [raw]");
            StringAssert.Contains(text, "copied asset:");
            StringAssert.Contains(text, "prepared asset directory:");
            Assert.IsFalse(text.Contains("created", StringComparison.OrdinalIgnoreCase));
            Assert.IsFalse(text.Contains("replaced", StringComparison.OrdinalIgnoreCase));
            CollectionAssert.AreEqual(File.ReadAllBytes(Path.Combine(_root, "content", "static", "raw.html")), File.ReadAllBytes(Path.Combine(Output, "assets", "raw.html")));
            Assert.AreEqual("keep", File.ReadAllText(Path.Combine(Output, "unrelated.txt")));
        }

        /// <summary>Renders into temporary storage before the final build copies outputs into place.</summary>
        [TestMethod]
        public void Project_RenderThenBuild_SeparatesTemporaryAndFinalOutputs()
        {
            var project = RDocProject.Load(ProjectPath);
            var renderedMessages = new List<string>();
            var copiedMessages = new List<string>();
            RDocProjectRender render = project.Render((operation, source, destination, mode) => renderedMessages.Add(operation));
            string stagedDocument = Path.Combine(render.TemporaryDirectory, "guide", "index.html");
            try
            {
                Assert.IsTrue(File.Exists(stagedDocument));
                Assert.IsFalse(Directory.Exists(Output));
                Assert.AreEqual(3, renderedMessages.Count);
                Assert.IsTrue(renderedMessages.All(message => message == "rendered document"));

                project.Build(render, (operation, source, destination, mode) => copiedMessages.Add(operation));

                Assert.IsTrue(File.Exists(Path.Combine(Output, "guide", "index.html")));
                Assert.AreEqual(3, copiedMessages.Count(message => message == "published document"));
                Assert.IsTrue(copiedMessages.Any(message => message == "copied asset"));
            }
            finally
            {
                render.Dispose();
            }

            Assert.IsFalse(Directory.Exists(render.TemporaryDirectory));
        }

        /// <summary>Rejects a rendered workspace from a different loaded project instance.</summary>
        [TestMethod]
        public void Project_Build_RejectsWorkspaceFromDifferentProjectInstance()
        {
            var project = RDocProject.Load(ProjectPath);
            var otherProject = RDocProject.Load(ProjectPath);
            using RDocProjectRender render = project.Render();

            Assert.ThrowsExactly<ArgumentException>(() => otherProject.Build(render));
        }

        /// <summary>Emits an asset-directory success even when the asset tree contains no files.</summary>
        [TestMethod]
        public void Build_EmptyAssets_ReportsPreparedDirectory()
        {
            Directory.CreateDirectory(Path.Combine(_root, "content", "empty"));
            File.WriteAllText(ProjectPath,
                """
                sourceDirectory: content
                outputDirectory: output
                documents:
                  - input: raw.rdoc
                    output: raw.txt
                assets:
                  source: empty
                  destination: assets
                """);
            var console = new MemoryConsole();

            Assert.AreEqual(0, Run(console, ProjectPath));
            StringAssert.Contains(console.Out.ToString(), $"prepared asset directory: {Path.Combine(_root, "content", "empty")} -> {Path.Combine(Output, "assets")}");
            Assert.IsTrue(Directory.Exists(Path.Combine(Output, "assets")));
        }

        /// <summary>Explains unavailable context on load failure and leaves stdout empty.</summary>
        [TestMethod]
        public void Build_LoadFailure_ReportsUnknownContext()
        {
            var console = new MemoryConsole();

            Assert.AreEqual(1, Run(console, Path.Combine(_root, "missing.yaml")));
            Assert.AreEqual(string.Empty, console.Out.ToString());
            StringAssert.Contains(console.Error.ToString(), "Project load stage failed");
            StringAssert.Contains(console.Error.ToString(), "output root and document and asset totals are unknown");
            StringAssert.Contains(console.Error.ToString(), "No outputs were published");
        }

        /// <summary>Reports rendered documents before an asset enumeration failure without publishing outputs.</summary>
        [TestMethod]
        public void Build_IncompleteAssetEnumeration_ReportsRenderedDocumentsWithoutPublication()
        {
            var project = RDocProject.Load(ProjectPath);
            Directory.Delete(Path.Combine(_root, "content", "static"), true);
            var lines = new List<string>();
            var builder = new RDocProjectBuilder(project);

            var error = Assert.ThrowsExactly<RDocProjectBuildException>(() => builder.Build((operation, source, destination, mode) => lines.Add(operation)));

            Assert.AreEqual("asset enumeration", error.Stage);
            Assert.AreEqual(3, lines.Count);
            Assert.IsTrue(lines.All(line => line == "rendered document"));
            StringAssert.Contains(error.Message, "asset enumeration failed");
            Assert.IsFalse(Directory.Exists(Output));
        }

        /// <summary>Reports a preflight failure and publishes no output.</summary>
        [TestMethod]
        public void Build_PreflightFailure_ReportsStage()
        {
            Directory.CreateDirectory(Path.Combine(Output, "guide"));
            Directory.CreateDirectory(Path.Combine(Output, "about.html"));
            var console = new MemoryConsole();

            Assert.AreEqual(1, Run(console, ProjectPath), console.Out.ToString() + console.Error.ToString());
            StringAssert.Contains(console.Out.ToString(), $"Building project: {ProjectPath}");
            StringAssert.Contains(console.Error.ToString(), "Project build stage failed during preflight");
            StringAssert.Contains(console.Error.ToString(), Path.Combine(Output, "about.html"));
            Assert.IsFalse(File.Exists(Path.Combine(Output, "guide", "index.html")));
        }

        /// <summary>Streams earlier document success before reporting a later render failure.</summary>
        [TestMethod]
        public void Build_LaterRenderFailure_ReportsCompletedWorkImmediately()
        {
            File.Delete(Path.Combine(_root, "templates", "alternate.html"));
            Directory.CreateDirectory(Output);
            File.WriteAllText(Path.Combine(Output, "about.html"), "previous");
            var console = new MemoryConsole();

            Assert.AreEqual(1, Run(console, ProjectPath));
            StringAssert.Contains(console.Out.ToString(), $"{Path.Combine(Output, "guide", "index.html")} [HTML]");
            Assert.IsFalse(console.Out.ToString().Contains("reference.txt", StringComparison.Ordinal));
            string error = console.Error.ToString();
            StringAssert.Contains(error, "document render");
            StringAssert.Contains(error, Path.Combine(_root, "content", "two.rdoc"));
            StringAssert.Contains(error, Path.Combine(Output, "about.html"));
            StringAssert.Contains(error, "[HTML]");
            StringAssert.Contains(error, "later documents were not rendered");
            Assert.AreEqual("previous", File.ReadAllText(Path.Combine(Output, "about.html")));
            Assert.IsFalse(File.Exists(Path.Combine(Output, "reference.txt")));
        }

        /// <summary>Reports document outputs before a subsequent asset source disappears.</summary>
        [TestMethod]
        public void Build_AssetSourceRemovedAfterDocuments_ReportsPriorOperations()
        {
            var project = RDocProject.Load(ProjectPath);
            var builder = new RDocProjectBuilder(project);
            var lines = new List<string>();
            var error = Assert.ThrowsExactly<RDocProjectBuildException>(() => builder.Build((operation, source, destination, mode) =>
            {
                lines.Add($"{operation}: {destination}");
                if (operation == "published document" && destination == Path.Combine(Output, "reference.txt"))
                    Directory.Delete(Path.Combine(_root, "content", "static"), true);
            }));

            Assert.AreEqual("asset copy/publication", error.Stage);
            Assert.AreEqual(3, lines.Count(line => line.StartsWith("published document:", StringComparison.Ordinal)));
            Assert.IsFalse(lines.Any(line => line.StartsWith("copied asset:", StringComparison.Ordinal)));
            Assert.IsTrue(File.Exists(Path.Combine(Output, "guide", "index.html")));
            Assert.IsTrue(File.Exists(Path.Combine(Output, "about.html")));
            Assert.IsTrue(File.Exists(Path.Combine(Output, "reference.txt")));
            Assert.IsFalse(File.Exists(error.InputPath));
            Assert.IsNotNull(error.InnerException);
        }

        /// <summary>Reports asset directory creation failure caused by a real filesystem obstruction.</summary>
        [TestMethod]
        public void Build_AssetDirectoryFailure_ReportsPublishedDocuments()
        {
            var project = RDocProject.Load(ProjectPath);
            var builder = new RDocProjectBuilder(project);
            var lines = new List<string>();
            var error = Assert.ThrowsExactly<RDocProjectBuildException>(() => builder.Build((operation, source, destination, mode) =>
            {
                lines.Add(operation);
                if (operation == "published document" && destination == Path.Combine(Output, "reference.txt"))
                    File.WriteAllText(Path.Combine(Output, "assets"), "blocking file");
            }));

            Assert.AreEqual("asset directory preparation", error.Stage);
            Assert.AreEqual(3, lines.Count(line => line == "published document"));
            Assert.IsFalse(lines.Contains("copied asset"));
            Assert.IsTrue(File.Exists(Path.Combine(Output, "reference.txt")));
        }

        /// <summary>A destination created after preflight causes a real later move failure.</summary>
        [TestMethod]
        public void Build_DestinationBecomesDirectory_ReportsEarlierPublicationAndCleansStaging()
        {
            var console = new MemoryConsole();
            var project = RDocProject.Load(ProjectPath);
            using RDocProjectRender render = project.Render();
            string temporaryDirectory = render.TemporaryDirectory;

            var error = Assert.ThrowsExactly<RDocProjectBuildException>(() => project.Build(render, (operation, source, destination, mode) =>
            {
                if (operation == "published document" && destination == Path.Combine(Output, "guide", "index.html"))
                    Directory.CreateDirectory(Path.Combine(Output, "about.html"));
                console.Out.WriteLine($"{operation}: {destination}");
            }));

            Assert.AreEqual("document publication", error.Stage);
            Assert.IsTrue(console.Out.ToString().Contains(Path.Combine(Output, "guide", "index.html"), StringComparison.Ordinal));
            Assert.IsFalse(console.Out.ToString().Contains($"published document: {Path.Combine(_root, "content", "two.rdoc")} -> {Path.Combine(Output, "about.html")}", StringComparison.Ordinal));
            Assert.IsTrue(Directory.Exists(Path.Combine(Output, "about.html")));

            render.Dispose();
            Assert.IsFalse(Directory.Exists(temporaryDirectory));
        }

        /// <summary>Reports a locked destination's publication failure through the CLI on Windows.</summary>
        [TestMethod]
        public void Build_LockedDestination_ReportsPublicationFailure()
        {
            if (!OperatingSystem.IsWindows())
                return;
            Directory.CreateDirectory(Output);
            string destination = Path.Combine(Output, "about.html");
            File.WriteAllText(destination, "previous");
            var console = new MemoryConsole();
            using (var locked = new FileStream(destination, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                Assert.AreEqual(1, Run(console, ProjectPath));
            }

            StringAssert.Contains(console.Out.ToString(), $"{Path.Combine(Output, "guide", "index.html")} [HTML]");
            StringAssert.Contains(console.Error.ToString(), "document publication");
            StringAssert.Contains(console.Error.ToString(), destination);
            Assert.AreEqual("previous", File.ReadAllText(destination));
            Assert.AreEqual(0, Directory.GetFiles(Output, ".rdocs-*.tmp", SearchOption.AllDirectories).Length);
        }

        /// <summary>The legacy API preserves a locked destination and removes staging files.</summary>
        [TestMethod]
        public void Build_LegacyApi_LockedDestinationThrowsAndCleansStaging()
        {
            if (!OperatingSystem.IsWindows())
                return;
            Directory.CreateDirectory(Output);
            string destination = Path.Combine(Output, "about.html");
            File.WriteAllText(destination, "previous");
            var builder = new RDocProjectBuilder(RDocProject.Load(ProjectPath));
            using (var locked = new FileStream(destination, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                var error = Assert.Throws<Exception>(() => builder.Build());
                Assert.IsTrue(error is IOException or UnauthorizedAccessException);
            }

            Assert.AreEqual("previous", File.ReadAllText(destination));
            Assert.IsTrue(File.Exists(Path.Combine(Output, "guide", "index.html")));
            Assert.AreEqual(0, Directory.GetFiles(Output, ".rdocs-*.tmp", SearchOption.AllDirectories).Length);
        }

        /// <summary>Runs a project build through the public CLI application.</summary>
        private static int Run(MemoryConsole console, string projectPath) => new RDocApplication(new CommandLineParser(), new DiagnosticPresenter(), console).Run(["build", projectPath]);

        /// <summary>Copies a fixture tree without sharing mutable files.</summary>
        private static void CopyDirectory(string source, string destination)
        {
            Directory.CreateDirectory(destination);
            foreach (string file in Directory.GetFiles(source))
                File.Copy(file, Path.Combine(destination, Path.GetFileName(file)));
            foreach (string child in Directory.GetDirectories(source))
                CopyDirectory(child, Path.Combine(destination, Path.GetFileName(child)));
        }
    }
}
