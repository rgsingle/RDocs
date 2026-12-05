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
            StringAssert.Contains(console.Error.ToString(), "output root and document and asset totals are unknown");
            StringAssert.Contains(console.Error.ToString(), "No outputs were published");
        }

        /// <summary>Reports asset enumeration failure before any output operation starts.</summary>
        [TestMethod]
        public void Build_IncompleteAssetEnumeration_ReportsFailureWithoutOutputLines()
        {
            var project = RDocProject.Load(ProjectPath);
            Directory.Delete(Path.Combine(_root, "content", "static"), true);
            var lines = new List<string>();
            var builder = new RDocProjectBuilder(project);

            var error = Assert.ThrowsExactly<RDocProjectBuildException>(() => builder.Build((operation, source, destination, mode) => lines.Add(operation)));

            Assert.AreEqual("asset enumeration", error.Stage);
            Assert.AreEqual(0, lines.Count);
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

            Assert.AreEqual(1, Run(console, ProjectPath));
            StringAssert.Contains(console.Out.ToString(), $"Building project: {ProjectPath}");
            StringAssert.Contains(console.Error.ToString(), "failed during preflight");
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
            StringAssert.Contains(error, "remaining operations were not attempted");
            Assert.AreEqual("previous", File.ReadAllText(Path.Combine(Output, "about.html")));
            Assert.IsFalse(File.Exists(Path.Combine(Output, "reference.txt")));
        }

        /// <summary>Streams successes before an asset failure without imposing asset enumeration ordering.</summary>
        [TestMethod]
        public void Build_AssetPublicationFailure_ReportsPriorOperations()
        {
            int assetMoves = 0;
            var project = RDocProject.Load(ProjectPath);
            var builder = new RDocProjectBuilder(project, (source, destination) =>
            {
                if (destination.StartsWith(Path.Combine(Output, "assets") + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) && ++assetMoves == 2)
                    throw new IOException("injected asset publication failure");
                File.Move(source, destination, true);
            }, File.Delete);
            var lines = new List<string>();

            var error = Assert.ThrowsExactly<RDocProjectBuildException>(() => builder.Build((operation, source, destination, mode) =>
            {
                Assert.IsTrue(Directory.Exists(destination) || File.Exists(destination));
                lines.Add($"{operation}: {destination}");
            }));

            Assert.AreEqual("asset copy/publication", error.Stage);
            Assert.IsTrue(lines.Any(line => line.Contains("published document", StringComparison.Ordinal)));
            Assert.IsTrue(lines.Any(line => line.Contains("copied asset", StringComparison.Ordinal)));
            Assert.IsFalse(lines.Any(line => line.Contains(Path.GetFileName(error.Destination ?? string.Empty), StringComparison.Ordinal)));
            Assert.AreEqual("injected asset publication failure", error.InnerException!.Message);
        }

        /// <summary>Reports asset directory creation failure after documents have been published.</summary>
        [TestMethod]
        public void Build_AssetDirectoryFailure_ReportsPublishedDocuments()
        {
            var project = RDocProject.Load(ProjectPath);
            var builder = new RDocProjectBuilder(project, (source, destination) =>
            {
                File.Move(source, destination, true);
                if (destination == Path.Combine(Output, "reference.txt"))
                    File.WriteAllText(Path.Combine(Output, "assets"), "blocking file");
            }, File.Delete);
            var lines = new List<string>();

            var error = Assert.ThrowsExactly<RDocProjectBuildException>(() => builder.Build((operation, source, destination, mode) => lines.Add(operation)));

            Assert.AreEqual("asset directory preparation", error.Stage);
            Assert.AreEqual(3, lines.Count(line => line == "published document"));
            Assert.IsFalse(lines.Contains("copied asset"));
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
        }

        /// <summary>Preserves the primary publication error and exposes failed staging cleanup.</summary>
        [TestMethod]
        public void Build_PublicationAndCleanupFailure_PreservesBothErrors()
        {
            var builder = new RDocProjectBuilder(RDocProject.Load(ProjectPath), (_, _) => throw new IOException("move failed"), _ => throw new UnauthorizedAccessException("cleanup denied"));

            var error = Assert.ThrowsExactly<RDocProjectBuildException>(() => builder.Build((operation, source, destination, mode) => Assert.Fail("failed output must not be reported as published")));

            Assert.AreEqual("document publication", error.Stage);
            Assert.AreEqual("move failed", error.InnerException!.Message);
            Assert.AreEqual("cleanup denied", error.CleanupError!.Message);
            Assert.IsNotNull(error.TemporaryPath);
            Assert.IsTrue(File.Exists(error.TemporaryPath));
        }

        /// <summary>Legacy Build throws the original exception when staging cleanup also fails.</summary>
        [TestMethod]
        public void Build_LegacyApi_ThrowsOriginalErrorWithCleanupDetails()
        {
            var builder = new RDocProjectBuilder(RDocProject.Load(ProjectPath), (_, _) => throw new IOException("original move failure"), _ => throw new IOException("cleanup failure"));

            var error = Assert.ThrowsExactly<IOException>(() => builder.Build());

            Assert.AreEqual("original move failure", error.Message);
            Assert.AreEqual("cleanup failure", ((Exception)error.Data["RDocs.CleanupError"]!).Message);
            Assert.IsTrue(File.Exists((string)error.Data["RDocs.TemporaryPath"]!));
        }

        /// <summary>Cleanup-only failures remain failures and unexpected errors still propagate.</summary>
        [TestMethod]
        public void Build_CleanupOnlyAndUnexpectedFailure_AreNotSuccess()
        {
            var project = RDocProject.Load(ProjectPath);
            var cleanupBuilder = new RDocProjectBuilder(project, (source, destination) => File.Copy(source, destination, true), _ => throw new IOException("cleanup only"));
            var completed = new List<string>();

            var cleanup = Assert.ThrowsExactly<RDocProjectBuildException>(() => cleanupBuilder.Build((operation, source, destination, mode) => completed.Add(operation)));

            Assert.AreEqual("temporary output cleanup", cleanup.Stage);
            Assert.AreEqual("cleanup only", cleanup.InnerException!.Message);
            Assert.AreSame(cleanup.InnerException, cleanup.CleanupError);
            Assert.IsTrue(File.Exists(cleanup.TemporaryPath));
            Assert.IsTrue(File.Exists(Path.Combine(Output, "guide", "index.html")));
            Assert.AreEqual("published document", completed[0]);
            var unexpectedBuilder = new RDocProjectBuilder(project, (_, _) => throw new InvalidOperationException("unexpected"), File.Delete);
            var unexpected = Assert.ThrowsExactly<InvalidOperationException>(() => unexpectedBuilder.Build((operation, source, destination, mode) => { }));
            Assert.AreEqual("unexpected", unexpected.Message);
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
