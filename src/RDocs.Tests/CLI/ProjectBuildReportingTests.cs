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

        /// <summary>A loaded project can render and build repeatedly using its validated declarations.</summary>
        [TestMethod]
        public void Project_BuildRepeatedly_UsesLoadedDeclarations()
        {
            using var project = RDocProject.Load(ProjectPath);
            project.Render();
            string originalWorkspace = project.TemporaryDirectory!;
            File.WriteAllText(ProjectPath, "invalid project");

            project.Build();
            Assert.IsTrue(File.Exists(Path.Combine(Output, "guide", "index.html")));
            Assert.IsFalse(Directory.Exists(originalWorkspace));
            File.WriteAllText(Path.Combine(Output, "reference.txt"), "stale");
            project.Render();
            string secondWorkspace = project.TemporaryDirectory!;
            project.Build();

            Assert.AreNotEqual("stale", File.ReadAllText(Path.Combine(Output, "reference.txt")));
            Assert.AreNotEqual(originalWorkspace, secondWorkspace);
            Assert.IsFalse(Directory.Exists(secondWorkspace));
            Assert.IsNull(project.TemporaryDirectory);
        }

        /// <summary>A project can retry rendering after a selected template becomes available.</summary>
        [TestMethod]
        public void Project_RenderFailure_ReportsOriginalErrorAndCanRetry()
        {
            using var project = RDocProject.Load(ProjectPath);
            string template = Path.Combine(_root, "templates", "alternate.html");
            string contents = File.ReadAllText(template);
            File.Delete(template);

            var failure = Assert.ThrowsExactly<RDocProjectBuildException>(() => project.Render());
            Assert.AreEqual("document render", failure.Stage);
            Assert.IsInstanceOfType<FileNotFoundException>(failure.InnerException);
            Assert.IsFalse(Directory.Exists(Output));
            Assert.IsNull(project.TemporaryDirectory);
            File.WriteAllText(template, contents);
            project.Render();
            project.Build();
            Assert.IsTrue(File.Exists(Path.Combine(Output, "about.html")));
        }

        /// <summary>Project stage callbacks stream results and retain contextual publication failures.</summary>
        [TestMethod]
        public void Project_ReportingStages_StreamAndReportFailure()
        {
            using var project = RDocProject.Load(ProjectPath);
            var operations = new List<string>();
            project.Render((operation, source, destination, mode) => operations.Add(operation));
            string temporaryDirectory = project.TemporaryDirectory!;
            var failure = Assert.ThrowsExactly<RDocProjectBuildException>(() => project.Build((operation, source, destination, mode) =>
            {
                operations.Add(operation);
                if (operation == "published document")
                    throw new IOException("reporting failure");
            }));

            Assert.AreEqual("document publication", failure.Stage);
            Assert.AreEqual("reporting failure", failure.InnerException!.Message);
            Assert.AreEqual(3, operations.Count(operation => operation == "rendered document"));
            Assert.AreEqual(1, operations.Count(operation => operation == "published document"));
            Assert.IsNull(project.TemporaryDirectory);
            Assert.IsFalse(Directory.Exists(temporaryDirectory));
            project.Render();
            project.Build();
            Assert.IsTrue(File.Exists(Path.Combine(Output, "reference.txt")));
        }

        /// <summary>Renders into temporary storage before the final build copies outputs into place.</summary>
        [TestMethod]
        public void Project_RenderThenBuild_SeparatesTemporaryAndFinalOutputs()
        {
            using var project = RDocProject.Load(ProjectPath);
            var renderedMessages = new List<string>();
            var copiedMessages = new List<string>();
            project.Render((operation, source, destination, mode) => renderedMessages.Add(operation));
            string temporaryDirectory = project.TemporaryDirectory!;
            Assert.IsTrue(File.Exists(Path.Combine(temporaryDirectory, "guide", "index.html")));
            Assert.IsFalse(Directory.Exists(Output));
            Assert.AreEqual(3, renderedMessages.Count);
            Assert.IsTrue(renderedMessages.All(message => message == "rendered document"));

            project.Build((operation, source, destination, mode) => copiedMessages.Add(operation));

            Assert.IsTrue(File.Exists(Path.Combine(Output, "guide", "index.html")));
            Assert.AreEqual(3, copiedMessages.Count(message => message == "published document"));
            Assert.IsTrue(copiedMessages.Any(message => message == "copied asset"));
            Assert.IsFalse(Directory.Exists(temporaryDirectory));
            Assert.IsNull(project.TemporaryDirectory);
            Assert.ThrowsExactly<InvalidOperationException>(() => project.Build());
            project.Render();
            string secondTemporaryDirectory = project.TemporaryDirectory!;
            Assert.AreNotEqual(temporaryDirectory, secondTemporaryDirectory);
            project.Dispose();
            Assert.IsFalse(Directory.Exists(temporaryDirectory));
            Assert.IsFalse(Directory.Exists(secondTemporaryDirectory));
        }

        /// <summary>Requires each project to render its own documents before publication.</summary>
        [TestMethod]
        public void Project_Build_RequiresRenderOnSameInstance()
        {
            using var project = RDocProject.Load(ProjectPath);
            using var otherProject = RDocProject.Load(ProjectPath);
            Assert.ThrowsExactly<InvalidOperationException>(() => project.Build());
            project.Render();

            Assert.ThrowsExactly<InvalidOperationException>(() => otherProject.Build());
            Assert.ThrowsExactly<InvalidOperationException>(() => project.Render());
            project.Dispose();
            Assert.ThrowsExactly<ObjectDisposedException>(() => project.Render());
            Assert.ThrowsExactly<ObjectDisposedException>(() => project.Build());
        }

        /// <summary>A failed render cleans its workspace and allows a subsequent render.</summary>
        [TestMethod]
        public void Project_RenderFailure_CleansWorkspaceAndCanRetry()
        {
            using var project = RDocProject.Load(ProjectPath);
            string? temporaryDirectory = null;
            var failure = Assert.ThrowsExactly<RDocProjectBuildException>(() => project.Render((operation, source, destination, mode) =>
            {
                temporaryDirectory = project.TemporaryDirectory;
                throw new IOException("render callback failed");
            }));

            Assert.AreEqual("render callback failed", failure.InnerException!.Message);
            Assert.IsNotNull(temporaryDirectory);
            Assert.IsFalse(Directory.Exists(temporaryDirectory));
            Assert.IsNull(project.TemporaryDirectory);
            Assert.ThrowsExactly<InvalidOperationException>(() => project.Build());
            project.Render();
            project.Build();
            Assert.IsTrue(File.Exists(Path.Combine(Output, "guide", "index.html")));
        }

        /// <summary>Retains the render error and workspace path when temporary cleanup fails.</summary>
        [TestMethod]
        public void Project_RenderFailureAndCleanupFailure_PreservesBothAndCanRetryCleanup()
        {
            if (!OperatingSystem.IsWindows())
                return;
            using var project = RDocProject.Load(ProjectPath);
            FileStream? locked = null;
            string? temporaryDirectory = null;
            try
            {
                var failure = Assert.ThrowsExactly<RDocProjectBuildException>(() => project.Render((operation, source, destination, mode) =>
                {
                    temporaryDirectory = project.TemporaryDirectory;
                    locked = new FileStream(Path.Combine(temporaryDirectory!, "guide", "index.html"), FileMode.Open, FileAccess.Read, FileShare.Read);
                    throw new IOException("original render failure");
                }));

                Assert.AreEqual("original render failure", failure.InnerException!.Message);
                Assert.IsNotNull(failure.CleanupError);
                Assert.AreEqual(temporaryDirectory, failure.TemporaryPath);
                Assert.AreEqual(temporaryDirectory, project.TemporaryDirectory);
                Assert.ThrowsExactly<InvalidOperationException>(() => project.Build());
            }
            finally
            {
                locked?.Dispose();
                project.Dispose();
            }
            Assert.IsFalse(Directory.Exists(temporaryDirectory));
        }

        /// <summary>A publication error remains primary if render workspace cleanup also fails.</summary>
        [TestMethod]
        public void Project_BuildFailureAndCleanupFailure_PreservesBothAndCanRetryCleanup()
        {
            if (!OperatingSystem.IsWindows())
                return;
            using var project = RDocProject.Load(ProjectPath);
            project.Render();
            string temporaryDirectory = project.TemporaryDirectory!;
            FileStream? locked = null;
            try
            {
                var failure = Assert.ThrowsExactly<RDocProjectBuildException>(() => project.Build((operation, source, destination, mode) =>
                {
                    if (operation == "published document")
                    {
                        locked = new FileStream(Path.Combine(temporaryDirectory, "guide", "index.html"), FileMode.Open, FileAccess.Read, FileShare.Read);
                        throw new IOException("original publication failure");
                    }
                }));

                Assert.AreEqual("original publication failure", failure.InnerException!.Message);
                Assert.IsInstanceOfType<Exception>(failure.Data["RDocs.RenderCleanupError"]);
                Assert.AreEqual(temporaryDirectory, failure.Data["RDocs.RenderTemporaryPath"]);
                Assert.AreEqual(temporaryDirectory, project.TemporaryDirectory);
                Assert.ThrowsExactly<InvalidOperationException>(() => project.Build());
            }
            finally
            {
                locked?.Dispose();
                project.Dispose();
            }
            Assert.IsFalse(Directory.Exists(temporaryDirectory));
        }

        /// <summary>A cleanup-only failure is reported after successful publication and remains retryable.</summary>
        [TestMethod]
        public void Project_BuildCleanupFailure_ReportsTemporaryPathAndCanRetryCleanup()
        {
            if (!OperatingSystem.IsWindows())
                return;
            using var project = RDocProject.Load(ProjectPath);
            project.Render();
            string temporaryDirectory = project.TemporaryDirectory!;
            FileStream? locked = null;
            try
            {
                var failure = Assert.ThrowsExactly<RDocProjectBuildException>(() => project.Build((operation, source, destination, mode) =>
                {
                    if (operation == "published document" && locked is null)
                        locked = new FileStream(Path.Combine(temporaryDirectory, "guide", "index.html"), FileMode.Open, FileAccess.Read, FileShare.Read);
                }));

                Assert.AreEqual("temporary render cleanup", failure.Stage);
                Assert.AreSame(failure.InnerException, failure.CleanupError);
                Assert.AreEqual(temporaryDirectory, failure.TemporaryPath);
                Assert.IsTrue(File.Exists(Path.Combine(Output, "reference.txt")));
            }
            finally
            {
                locked?.Dispose();
                project.Dispose();
            }
            Assert.IsFalse(Directory.Exists(temporaryDirectory));
        }

        /// <summary>Unexpected build errors propagate unchanged even if workspace cleanup also fails.</summary>
        [TestMethod]
        public void Project_UnexpectedBuildFailureAndCleanupFailure_PreservesOriginal()
        {
            if (!OperatingSystem.IsWindows())
                return;
            using var project = RDocProject.Load(ProjectPath);
            project.Render();
            string temporaryDirectory = project.TemporaryDirectory!;
            var original = new InvalidOperationException("unexpected failure");
            FileStream? locked = null;
            try
            {
                var failure = Assert.ThrowsExactly<InvalidOperationException>(() => project.Build((operation, source, destination, mode) =>
                {
                    if (operation == "published document")
                    {
                        locked = new FileStream(Path.Combine(temporaryDirectory, "guide", "index.html"), FileMode.Open, FileAccess.Read, FileShare.Read);
                        throw original;
                    }
                }));

                Assert.AreSame(original, failure);
                Assert.IsInstanceOfType<Exception>(failure.Data["RDocs.RenderCleanupError"]);
                Assert.AreEqual(temporaryDirectory, failure.Data["RDocs.RenderTemporaryPath"]);
            }
            finally
            {
                locked?.Dispose();
                project.Dispose();
            }
            Assert.IsFalse(Directory.Exists(temporaryDirectory));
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
            using var project = RDocProject.Load(ProjectPath);
            Directory.Delete(Path.Combine(_root, "content", "static"), true);
            var lines = new List<string>();
            project.Render((operation, source, destination, mode) => lines.Add(operation));

            var error = Assert.ThrowsExactly<RDocProjectBuildException>(() => project.Build((operation, source, destination, mode) => lines.Add(operation)));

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
            using var project = RDocProject.Load(ProjectPath);
            var lines = new List<string>();
            project.Render();
            var error = Assert.ThrowsExactly<RDocProjectBuildException>(() => project.Build((operation, source, destination, mode) =>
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
            using var project = RDocProject.Load(ProjectPath);
            var lines = new List<string>();
            project.Render();
            var error = Assert.ThrowsExactly<RDocProjectBuildException>(() => project.Build((operation, source, destination, mode) =>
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
            using var project = RDocProject.Load(ProjectPath);
            project.Render();
            string temporaryDirectory = project.TemporaryDirectory!;

            var error = Assert.ThrowsExactly<RDocProjectBuildException>(() => project.Build((operation, source, destination, mode) =>
            {
                if (operation == "published document" && destination == Path.Combine(Output, "guide", "index.html"))
                    Directory.CreateDirectory(Path.Combine(Output, "about.html"));
                console.Out.WriteLine($"{operation}: {destination}");
            }));

            Assert.AreEqual("document publication", error.Stage);
            Assert.IsTrue(console.Out.ToString().Contains(Path.Combine(Output, "guide", "index.html"), StringComparison.Ordinal));
            Assert.IsFalse(console.Out.ToString().Contains($"published document: {Path.Combine(Output, "about.html")}", StringComparison.Ordinal));
            Assert.IsTrue(Directory.Exists(Path.Combine(Output, "about.html")));
            Assert.IsFalse(Directory.Exists(temporaryDirectory));
            Assert.IsNull(project.TemporaryDirectory);
            Assert.ThrowsExactly<InvalidOperationException>(() => project.Build());

            project.Dispose();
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

        /// <summary>The project API preserves a locked destination and removes staging files.</summary>
        [TestMethod]
        public void Build_ProjectApi_LockedDestinationThrowsAndCleansStaging()
        {
            if (!OperatingSystem.IsWindows())
                return;
            Directory.CreateDirectory(Output);
            string destination = Path.Combine(Output, "about.html");
            File.WriteAllText(destination, "previous");
            using var project = RDocProject.Load(ProjectPath);
            project.Render();
            using (var locked = new FileStream(destination, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                var error = Assert.ThrowsExactly<RDocProjectBuildException>(() => project.Build());
                Assert.IsTrue(error.InnerException is IOException or UnauthorizedAccessException);
            }

            Assert.AreEqual("previous", File.ReadAllText(destination));
            Assert.IsTrue(File.Exists(Path.Combine(Output, "guide", "index.html")));
            Assert.AreEqual(0, Directory.GetFiles(Output, ".rdocs-*.tmp", SearchOption.AllDirectories).Length);
        }

        /// <summary>Runs a project build through the public CLI application.</summary>
        private static int Run(
            MemoryConsole console,
            string projectPath
        ) => new RDocApplication(new CommandLineParser(), new DiagnosticPresenter(), console).Run(["build", projectPath]);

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
