using RDocs.Core.Projects;

namespace RDocs.Tests.Core
{
    /// <summary>Exercises project configuration loading and path validation.</summary>
    [TestClass]
    public sealed class RDocProjectTests
    {
        private readonly string _directory = Path.Combine(Path.GetTempPath(), "rdocs-project-" + Guid.NewGuid().ToString("N"));

        /// <summary>Creates independent project input roots.</summary>
        [TestInitialize]
        public void SetUp()
        {
            CopyDirectory(Path.Combine(AppContext.BaseDirectory, "Fixtures", "SiteGeneration"), _directory);
        }

        /// <summary>Removes the independent project fixture.</summary>
        [TestCleanup]
        public void TearDown()
        {
            if (Directory.Exists(_directory))
                Directory.Delete(_directory, true);
        }

        /// <summary>Resolves each project path relative to the project file.</summary>
        [TestMethod]
        public void Load_ValidProject_ResolvesIndependentRootsAndDeclarations()
        {
            string projectPath = WriteProject(
                """
                sourceDirectory: content
                templateDirectory: templates
                outputDirectory: rendered
                data:
                  edition: current
                  optional: null
                documents:
                  - input: one.rdoc
                    output: guide/index.html
                    template: page.html
                assets:
                  source: static
                  destination: assets
                """);

            RDocProject project = RDocProject.Load(projectPath);

            Assert.AreEqual(Path.GetFullPath(projectPath), project.ProjectPath);
            Assert.AreEqual(Path.Combine(_directory, "content"), project.SourceDirectory);
            Assert.AreEqual(Path.Combine(_directory, "templates"), project.TemplateDirectory);
            Assert.AreEqual(Path.Combine(_directory, "rendered"), project.OutputDirectory);
            Assert.AreEqual(Path.Combine(_directory, "content", "one.rdoc"), project.Documents[0].InputPath);
            Assert.AreEqual(Path.Combine(_directory, "rendered", "guide", "index.html"), project.Documents[0].OutputPath);
            Assert.AreEqual("page.html", project.Documents[0].Template);
            Assert.AreEqual("current", project.Data["edition"]);
            Assert.IsNull(project.Data["optional"]);
            Assert.IsNotNull(project.Assets);
            Assert.AreEqual(Path.Combine(_directory, "content", "static"), project.Assets.SourceDirectory);
            Assert.AreEqual(Path.Combine(_directory, "rendered", "assets"), project.Assets.DestinationDirectory);
            Assert.IsFalse(Directory.Exists(project.OutputDirectory));
            Assert.ThrowsExactly<NotSupportedException>(() => ((IList<RDocProjectDocument>)project.Documents).Clear());
        }

        /// <summary>Does not depend on the process working directory or project subdirectory.</summary>
        [TestMethod]
        public void Load_ProjectMoved_UsesProjectRelativePaths()
        {
            string projectPath = WriteProject(
                "sourceDirectory: content\ntemplateDirectory: templates\noutputDirectory: rendered\ndocuments:\n  - input: one.rdoc\n    output: one.html\n");
            string projectDirectory = Path.Combine(_directory, "config");
            Directory.CreateDirectory(projectDirectory);
            string movedPath = Path.Combine(projectDirectory, "project.yaml");
            File.Move(projectPath, movedPath);
            Directory.CreateDirectory(Path.Combine(projectDirectory, "content"));
            Directory.CreateDirectory(Path.Combine(projectDirectory, "templates"));
            File.Copy(Path.Combine(_directory, "content", "one.rdoc"), Path.Combine(projectDirectory, "content", "one.rdoc"));
            File.Copy(Path.Combine(_directory, "templates", "page.html"), Path.Combine(projectDirectory, "templates", "page.html"));

            RDocProject project = RDocProject.Load(movedPath);

            Assert.AreEqual(Path.Combine(projectDirectory, "content", "one.rdoc"), project.Documents[0].InputPath);
            Assert.AreEqual(Path.Combine(projectDirectory, "templates"), project.TemplateDirectory);
            Assert.AreEqual(Path.Combine(projectDirectory, "rendered", "one.html"), project.Documents[0].OutputPath);
        }

        /// <summary>Resolves a relative factory argument against the current working directory.</summary>
        [TestMethod]
        public void Load_RelativeProjectPath_ResolvesFromWorkingDirectory()
        {
            string projectPath = WriteProject(
                "sourceDirectory: content\noutputDirectory: rendered\ndocuments:\n  - input: one.rdoc\n    output: one.md\n");

            var project = RDocProject.Load(Path.GetRelativePath(Environment.CurrentDirectory, projectPath));

            Assert.AreEqual(projectPath, project.ProjectPath);
            Assert.AreEqual(Path.Combine(_directory, "content", "one.rdoc"), project.Documents[0].InputPath);
        }

        /// <summary>Rejects former site-manifest declarations instead of treating them as projects.</summary>
        [TestMethod]
        public void Load_OldSiteSchema_IsRejected()
        {
            string projectPath = WriteProject(
                "pages:\n  - source: one.rdoc\n    destination: one.html\nassets:\n  source: content\n  destination: assets\n");

            Assert.ThrowsExactly<InvalidDataException>(() => RDocProject.Load(projectPath));
        }

        /// <summary>Rejects malformed, unknown, and traversal-bearing project declarations.</summary>
        [TestMethod]
        [DataRow("sourceDirectory: content\noutputDirectory: rendered\ndocuments:\n  - input: ../one.rdoc\n    output: one.md\n")]
        [DataRow("sourceDirectory: content\noutputDirectory: rendered\ndocuments:\n  - input: one.rdoc\n    output: ../one.md\n")]
        [DataRow("sourceDirectory: content\ntemplateDirectory: templates\noutputDirectory: rendered\ndocuments:\n  - input: one.rdoc\n    output: one.html\n    template: ../page.html\n")]
        [DataRow("sourceDirectory: content\noutputDirectory: rendered\nunknown: value\ndocuments:\n  - input: one.rdoc\n    output: one.md\n")]
        [DataRow("sourceDirectory: content\noutputDirectory: rendered\ndocuments:\n  - input: one.txt\n    output: one.md\n")]
        [DataRow("sourceDirectory: content\ntemplateDirectory: ''\noutputDirectory: rendered\ndocuments:\n  - input: one.rdoc\n    output: one.html\n")]
        [DataRow("sourceDirectory: content\noutputDirectory: rendered\ndocuments:\n  - input: one.rdoc\n    output: one.md\n  - input: one.rdoc\n    output: one.md\n")]
        [DataRow("sourceDirectory: content\noutputDirectory: rendered\ndocuments:\n  - input: one.rdoc\n    output: docs\n  - input: one.rdoc\n    output: docs/index.md\n")]
        [DataRow("sourceDirectory: content\noutputDirectory: rendered\ndocuments:\n  - input: one.rdoc\n    output: assets/page.md\nassets:\n  source: static\n  destination: assets\n")]
        [DataRow("outputDirectory: rendered\ndocuments:\n  - input: one.rdoc\n    output: one.md\n")]
        [DataRow("sourceDirectory: content\noutputDirectory: rendered\ndocuments: []\n")]
        [DataRow("sourceDirectory: content\noutputDirectory: rendered\ndata: null\ndocuments:\n  - input: one.rdoc\n    output: one.md\n")]
        [DataRow("sourceDirectory: content\noutputDirectory: rendered\ndocuments:\n  - input: one.rdoc\n    output: one.md\n    template: page.html\n")]
        [DataRow("sourceDirectory: content\ntemplateDirectory: templates\noutputDirectory: rendered\ndocuments:\n  - input: one.rdoc\n    output: one.HTML\n    template: page.HTML\n")]
        [DataRow("%IMPORT:\n  - defaults.rdoc\nsourceDirectory: content\noutputDirectory: rendered\ndocuments:\n  - input: one.rdoc\n    output: one.md\n")]
        public void Load_InvalidProject_RejectsUnsafeOrConflictingPaths(string yaml)
        {
            string projectPath = WriteProject(yaml);

            Assert.ThrowsExactly<InvalidDataException>(() => RDocProject.Load(projectPath));
            Assert.IsFalse(Directory.Exists(Path.Combine(_directory, "rendered")));
        }

        /// <summary>Rejects roots that overlap an output tree and missing required inputs.</summary>
        [TestMethod]
        public void Load_InvalidRoots_RejectsOverlapAndMissingInputs()
        {
            string projectPath = WriteProject(
                "sourceDirectory: content\noutputDirectory: content/rendered\ndocuments:\n  - input: one.rdoc\n    output: one.md\n");
            Assert.ThrowsExactly<InvalidDataException>(() => RDocProject.Load(projectPath));

            projectPath = WriteProject(
                "sourceDirectory: content\noutputDirectory: rendered\ndocuments:\n  - input: missing.rdoc\n    output: one.md\n");
            Assert.ThrowsExactly<FileNotFoundException>(() => RDocProject.Load(projectPath));

            projectPath = WriteProject(
                "sourceDirectory: content\ntemplateDirectory: templates\noutputDirectory: templates/rendered\ndocuments:\n  - input: one.rdoc\n    output: one.md\n");
            Assert.ThrowsExactly<InvalidDataException>(() => RDocProject.Load(projectPath));
        }

        /// <summary>Allows a sibling asset directory with either path separator while retaining source-relative assets.</summary>
        [TestMethod]
        [DataRow("../assets")]
        [DataRow("..\\assets")]
        public void Load_SiblingAssets_ResolvesWithinProjectRoot(string source)
        {
            Directory.CreateDirectory(Path.Combine(_directory, "assets"));
            string path = WriteProject(
                "sourceDirectory: content\noutputDirectory: rendered\ndocuments:\n  - input: one.rdoc\n    output: one.html\n" +
                $"assets:\n  source: {source}\n  destination: assets\n");
            using var project = RDocProject.Load(path);
            Assert.AreEqual(Path.Combine(_directory, "assets"), project.Assets!.SourceDirectory);
        }

        /// <summary>Rejects asset sources outside the project, absolute paths, and output-tree overlaps.</summary>
        [TestMethod]
        [DataRow("../../outside")]
        [DataRow("..\\..\\outside")]
        [DataRow("..")]
        [DataRow("/assets")]
        [DataRow("C:\\assets")]
        [DataRow("../rendered")]
        [DataRow("../rendered/assets")]
        public void Load_UnsafeSiblingAssets_IsRejected(string source)
        {
            Directory.CreateDirectory(Path.Combine(_directory, "rendered", "assets"));
            string path = WriteProject(
                "sourceDirectory: content\noutputDirectory: rendered\ndocuments:\n  - input: one.rdoc\n    output: one.html\n" +
                $"assets:\n  source: {source}\n  destination: assets\n");
            Assert.ThrowsExactly<InvalidDataException>(() => RDocProject.Load(path));
        }

        /// <summary>Copies fixture files into an isolated directory.</summary>
        private static void CopyDirectory(string source, string destination)
        {
            Directory.CreateDirectory(destination);
            foreach (string file in Directory.GetFiles(source))
                File.Copy(file, Path.Combine(destination, Path.GetFileName(file)));
            foreach (string child in Directory.GetDirectories(source))
                CopyDirectory(child, Path.Combine(destination, Path.GetFileName(child)));
        }

        /// <summary>Writes project content beside its independent source roots.</summary>
        private string WriteProject(string yaml)
        {
            string projectPath = Path.Combine(_directory, "project.yaml");
            File.WriteAllText(projectPath, yaml);
            return projectPath;
        }
    }
}
