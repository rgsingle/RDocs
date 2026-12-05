using RDocs.CLI;
using RDocs.Core;
using RDocs.Core.Projects;

namespace RDocs.Tests.CLI
{
    /// <summary>Exercises build reports and their CLI presentation using isolated project fixtures.</summary>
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

        /// <summary>Reports mixed output modes and byte-preserving assets without guessing file history.</summary>
        [TestMethod]
        public void Build_Success_ReportsModesAndCopiedAssetsOnStdout()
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
            StringAssert.Contains(text, $"Project: {ProjectPath}");
            StringAssert.Contains(text, $"Output root: {Output}");
            StringAssert.Contains(text, $"{Path.Combine(Output, "upper.HTML")} [HTML]");
            StringAssert.Contains(text, $"{Path.Combine(Output, "raw.htm")} [raw]");
            StringAssert.Contains(text, "bytes preserved");
            Assert.IsFalse(text.Contains("created", StringComparison.OrdinalIgnoreCase));
            Assert.IsFalse(text.Contains("replaced", StringComparison.OrdinalIgnoreCase));
            CollectionAssert.AreEqual(File.ReadAllBytes(Path.Combine(_root, "content", "static", "raw.html")), File.ReadAllBytes(Path.Combine(Output, "assets", "raw.html")));
            Assert.AreEqual("keep", File.ReadAllText(Path.Combine(Output, "unrelated.txt")));
        }

        /// <summary>Reports an empty asset tree without counting directories as files.</summary>
        [TestMethod]
        public void Build_EmptyAssets_ReportsZeroFiles()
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
            StringAssert.Contains(console.Out.ToString(), "Asset directories prepared: 1; asset files copied (bytes preserved): 0.");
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

        /// <summary>Reports unknown asset totals when enumeration fails before any output is published.</summary>
        [TestMethod]
        public void Build_IncompleteAssetEnumeration_ReportsKnownWorkAndUnknownTotal()
        {
            var project = RDocProject.Load(ProjectPath);
            Directory.Delete(Path.Combine(_root, "content", "static"), true);

            var report = new RDocProjectBuilder(project).BuildWithReport();
            var console = new MemoryConsole();
            new ProjectBuildPresenter().WriteFailure(console, report);

            Assert.IsNotNull(report.Error);
            Assert.AreEqual("asset enumeration", report.FailureStage);
            Assert.IsFalse(report.AssetEnumerationComplete);
            Assert.IsTrue(report.Documents.All(item => !item.Attempted && !item.Completed));
            StringAssert.Contains(console.Error.ToString(), "total asset files and directories are unknown");
            StringAssert.Contains(console.Error.ToString(), Path.Combine(Output, "guide", "index.html"));
            Assert.IsFalse(Directory.Exists(Output));
        }

        /// <summary>Reports preflight failures and all known unattempted outputs.</summary>
        [TestMethod]
        public void Build_PreflightFailure_ReportsNoCompletions()
        {
            Directory.CreateDirectory(Path.Combine(Output, "guide"));
            Directory.CreateDirectory(Path.Combine(Output, "about.html"));
            var console = new MemoryConsole();

            Assert.AreEqual(1, Run(console, ProjectPath));
            Assert.AreEqual(string.Empty, console.Out.ToString());
            string text = console.Error.ToString();
            StringAssert.Contains(text, "preflight failed");
            StringAssert.Contains(text, "Completed:" + Environment.NewLine + "  none known");
            StringAssert.Contains(text, Path.Combine(Output, "guide", "index.html"));
            StringAssert.Contains(text, Path.Combine(Output, "reference.txt"));
            StringAssert.Contains(text, Path.Combine(Output, "assets", "raw.html"));
            Assert.IsFalse(File.Exists(Path.Combine(Output, "guide", "index.html")));
        }

        /// <summary>Separates an unsuccessful later render from earlier and unattempted outputs.</summary>
        [TestMethod]
        public void Build_LaterRenderFailure_ReportsCompletedAndUnattempted()
        {
            File.Delete(Path.Combine(_root, "templates", "alternate.html"));
            Directory.CreateDirectory(Output);
            File.WriteAllText(Path.Combine(Output, "about.html"), "previous");
            var console = new MemoryConsole();

            Assert.AreEqual(1, Run(console, ProjectPath));
            Assert.AreEqual(string.Empty, console.Out.ToString());
            string text = console.Error.ToString();
            StringAssert.Contains(text, "document render failed");
            StringAssert.Contains(text, "Output mode: HTML");
            StringAssert.Contains(text, Path.Combine(Output, "guide", "index.html"));
            StringAssert.Contains(text, Path.Combine(Output, "about.html"));
            StringAssert.Contains(text, Path.Combine(Output, "reference.txt"));
            StringAssert.Contains(text, Path.Combine(Output, "assets", "raw.html"));
            Assert.AreEqual("previous", File.ReadAllText(Path.Combine(Output, "about.html")));
            Assert.IsFalse(File.Exists(Path.Combine(Output, "reference.txt")));
        }

        /// <summary>Reports an asset publication failure after earlier files without assuming enumeration order.</summary>
        [TestMethod]
        public void Build_AssetPublicationFailure_ReportsEveryKnownOutcome()
        {
            File.WriteAllText(Path.Combine(_root, "content", "static", "extra-a.txt"), "a");
            File.WriteAllText(Path.Combine(_root, "content", "static", "extra-b.txt"), "b");
            int assetMoves = 0;
            var project = RDocProject.Load(ProjectPath);
            var builder = new RDocProjectBuilder(project, (source, destination) =>
            {
                if (destination.StartsWith(Path.Combine(Output, "assets") + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) && ++assetMoves == 2)
                    throw new IOException("injected asset publication failure");
                File.Move(source, destination, true);
            }, File.Delete);

            var report = builder.BuildWithReport();
            var console = new MemoryConsole();
            new ProjectBuildPresenter().WriteFailure(console, report);

            Assert.AreEqual("asset copy/publication", report.FailureStage);
            Assert.AreEqual(1, report.AssetFiles.Count(item => item.Completed));
            Assert.AreEqual(1, report.AssetFiles.Count(item => item.Attempted && !item.Completed));
            Assert.IsTrue(report.AssetFiles.Any(item => !item.Attempted));
            Assert.IsTrue(report.Documents.All(item => item.Completed));
            foreach (var item in report.Documents.Concat(report.AssetFiles).Concat(report.AssetDirectories))
                StringAssert.Contains(console.Error.ToString(), item.Destination);
            StringAssert.Contains(console.Error.ToString(), "injected asset publication failure");
            StringAssert.Contains(console.Error.ToString(), "failed destination's state may be unknown");
        }

        /// <summary>Reports a later asset directory failure separately from file publication.</summary>
        [TestMethod]
        public void Build_AssetDirectoryFailure_ReportsDocumentsAndUnattemptedAssets()
        {
            var project = RDocProject.Load(ProjectPath);
            var builder = new RDocProjectBuilder(project, (source, destination) =>
            {
                File.Move(source, destination, true);
                if (destination == Path.Combine(Output, "reference.txt"))
                    File.WriteAllText(Path.Combine(Output, "assets"), "blocking file");
            }, File.Delete);

            var report = builder.BuildWithReport();
            var console = new MemoryConsole();
            new ProjectBuildPresenter().WriteFailure(console, report);

            Assert.AreEqual("asset directory preparation", report.FailureStage);
            Assert.IsTrue(report.Documents.All(item => item.Completed));
            Assert.IsTrue(report.AssetFiles.All(item => !item.Attempted));
            StringAssert.Contains(console.Error.ToString(), Path.Combine(Output, "reference.txt"));
            foreach (var item in report.AssetFiles)
                StringAssert.Contains(console.Error.ToString(), item.Destination);
        }

        /// <summary>Reports a real locked document destination through the CLI on Windows.</summary>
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

            StringAssert.Contains(console.Error.ToString(), "document publication failed");
            StringAssert.Contains(console.Error.ToString(), "Output mode: HTML");
            StringAssert.Contains(console.Error.ToString(), Path.Combine(Output, "guide", "index.html"));
            StringAssert.Contains(console.Error.ToString(), Path.Combine(Output, "reference.txt"));
            Assert.AreEqual("previous", File.ReadAllText(destination));
            Assert.AreEqual(string.Empty, console.Out.ToString());
        }

        /// <summary>Preserves the primary publication error and exposes failed staging cleanup.</summary>
        [TestMethod]
        public void Build_PublicationAndCleanupFailure_PreservesBothErrors()
        {
            var project = RDocProject.Load(ProjectPath);
            var builder = new RDocProjectBuilder(project, (_, _) => throw new IOException("move failed"), _ => throw new UnauthorizedAccessException("cleanup denied"));

            var report = builder.BuildWithReport();
            var console = new MemoryConsole();
            new ProjectBuildPresenter().WriteFailure(console, report);

            Assert.AreEqual("document publication", report.FailureStage);
            Assert.AreEqual("move failed", report.Error!.Message);
            Assert.AreEqual("cleanup denied", report.CleanupError!.Message);
            Assert.IsNotNull(report.TemporaryPath);
            Assert.IsTrue(File.Exists(report.TemporaryPath));
            Assert.IsFalse(report.Documents[0].Completed);
            StringAssert.Contains(console.Error.ToString(), report.TemporaryPath);
            StringAssert.Contains(console.Error.ToString(), "cleanup denied");
            StringAssert.Contains(console.Error.ToString(), "may remain");
            Assert.AreSame(report.CleanupError, report.Error.Data["RDocs.CleanupError"]);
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

        /// <summary>Reports cleanup-only failures and does not swallow unexpected exceptions.</summary>
        [TestMethod]
        public void Build_CleanupOnlyAndUnexpectedFailure_AreNotSuccess()
        {
            var project = RDocProject.Load(ProjectPath);
            var cleanupBuilder = new RDocProjectBuilder(project, (source, destination) => File.Copy(source, destination, true), _ => throw new IOException("cleanup only"));
            var report = cleanupBuilder.BuildWithReport();

            Assert.AreEqual("cleanup only", report.Error!.Message);
            Assert.AreSame(report.Error, report.CleanupError);
            Assert.AreEqual("temporary output cleanup", report.FailureStage);
            Assert.IsTrue(report.Documents[0].Completed);
            var unexpectedBuilder = new RDocProjectBuilder(project, (_, _) => throw new InvalidOperationException("unexpected"), File.Delete);
            var error = Assert.ThrowsExactly<InvalidOperationException>(() => unexpectedBuilder.BuildWithReport());
            Assert.AreEqual("unexpected", error.Message);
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
