using RDocs;

namespace RDocs.Tests;

/// <summary>Exercises output safety guarantees of complete generation.</summary>
[TestClass]
public sealed class DocumentGeneratorTests
{
    /// <summary>Never replaces the source document or an included template.</summary>
    [TestMethod]
    public void GenerateProtectsInputAndIncludedTemplates()
    {
        string input = FixturePaths.Get("render", "success.rdoc");
        string inputTemplate = FixturePaths.Get("render", "bundle.html");
        byte[] sourceBefore = File.ReadAllBytes(input);
        byte[] templateBefore = File.ReadAllBytes(inputTemplate);
        Assert.ThrowsExactly<RDocsFormatException>(() => new DocumentGenerator().Generate(input, input));
        Assert.ThrowsExactly<RDocsFormatException>(() => new DocumentGenerator().Generate(input, inputTemplate));
        CollectionAssert.AreEqual(sourceBefore, File.ReadAllBytes(input));
        CollectionAssert.AreEqual(templateBefore, File.ReadAllBytes(inputTemplate));
    }

    /// <summary>Protects source files reached through symbolic-link aliases.</summary>
    [TestMethod]
    public void GenerateProtectsSymbolicLinkAliases()
    {
        string source = FixturePaths.Get("headers", "empty-header.rdoc");
        string sourceAlias = Path.Combine(Path.GetTempPath(), $"rdocs-input-link-{Guid.NewGuid():N}.rdoc");
        string outputAlias = Path.Combine(Path.GetTempPath(), $"rdocs-output-link-{Guid.NewGuid():N}.rdoc");
        byte[] sourceBefore = File.ReadAllBytes(source);
        try
        {
            try
            {
                File.CreateSymbolicLink(sourceAlias, source);
                File.CreateSymbolicLink(outputAlias, source);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
            {
                Assert.Inconclusive($"Symbolic links are unavailable on this platform: {ex.Message}");
            }

            Assert.ThrowsExactly<RDocsFormatException>(() => new DocumentGenerator().Generate(sourceAlias, source));
            Assert.ThrowsExactly<RDocsFormatException>(() => new DocumentGenerator().Generate(source, outputAlias));
            CollectionAssert.AreEqual(sourceBefore, File.ReadAllBytes(source));
        }
        finally
        {
            if (File.Exists(sourceAlias)) File.Delete(sourceAlias);
            if (File.Exists(outputAlias)) File.Delete(outputAlias);
        }
    }

    /// <summary>Uses the injected file-system boundary for reads and output replacement.</summary>
    [TestMethod]
    public void GenerateUsesInjectedFileSystem()
    {
        string input = FixturePaths.Get("render", "success.rdoc");
        string target = Path.Combine(Path.GetTempPath(), $"rdocs-output-{Guid.NewGuid():N}.html");
        var fileSystem = new RecordingFileSystem();
        try
        {
            new DocumentGenerator(fileSystem).Generate(input, target);
            Assert.HasCount(2, fileSystem.ReadPaths);
            Assert.AreEqual(1, fileSystem.MoveCount);
            CollectionAssert.AreEqual(
                File.ReadAllBytes(FixturePaths.Get("render", "success.expected.html")),
                File.ReadAllBytes(target));
        }
        finally
        {
            if (File.Exists(target)) File.Delete(target);
        }
    }

    /// <summary>Does not delete a colliding temporary path it failed to create.</summary>
    [TestMethod]
    public void GenerateDoesNotDeleteUnownedTemporaryFile()
    {
        string input = FixturePaths.Get("render", "success.rdoc");
        string target = Path.Combine(Path.GetTempPath(), $"rdocs-output-{Guid.NewGuid():N}.html");
        var fileSystem = new CreateFailureFileSystem();
        try
        {
            var error = Assert.ThrowsExactly<IOException>(() => new DocumentGenerator(fileSystem).Generate(input, target));
            Assert.IsInstanceOfType<IOException>(error.InnerException);
            StringAssert.Contains(error.Message, "Simulated temporary file collision.");
            StringAssert.Contains(error.Message, target);
            Assert.AreEqual(0, fileSystem.DeleteCount);
        }
        finally
        {
            if (File.Exists(target)) File.Delete(target);
        }
    }

    /// <summary>Records pipeline file operations while delegating to the real file system.</summary>
    private sealed class RecordingFileSystem : IFileSystem
    {
        private readonly IFileSystem inner = PhysicalFileSystem.Instance;

        /// <summary>Gets the files read by the generator.</summary>
        public List<string> ReadPaths { get; } = new();
        /// <summary>Gets the number of file replacements performed.</summary>
        public int MoveCount { get; private set; }

        /// <summary>Reads a file and records its path.</summary>
        public byte[] ReadAllBytes(string path)
        {
            ReadPaths.Add(path);
            return inner.ReadAllBytes(path);
        }

        /// <summary>Creates a new output file.</summary>
        public Stream CreateNew(string path) => inner.CreateNew(path);

        /// <summary>Moves the completed output and records the replacement.</summary>
        public void Move(string source, string destination, bool overwrite)
        {
            MoveCount++;
            inner.Move(source, destination, overwrite);
        }

        /// <summary>Checks whether a temporary file remains.</summary>
        public bool Exists(string path) => inner.Exists(path);

        /// <summary>Deletes a temporary file.</summary>
        public void Delete(string path) => inner.Delete(path);

        /// <summary>Resolves symbolic links in a path.</summary>
        public string ResolveSymbolicLinks(string path) => inner.ResolveSymbolicLinks(path);
    }

    /// <summary>Simulates a temporary-path collision before file creation succeeds.</summary>
    private sealed class CreateFailureFileSystem : IFileSystem
    {
        private readonly IFileSystem inner = PhysicalFileSystem.Instance;

        /// <summary>Gets the number of attempted file deletions.</summary>
        public int DeleteCount { get; private set; }

        /// <summary>Reads a real fixture file.</summary>
        public byte[] ReadAllBytes(string path) => inner.ReadAllBytes(path);

        /// <summary>Fails to create a colliding temporary file.</summary>
        public Stream CreateNew(string path) => throw new IOException("Simulated temporary file collision.");

        /// <summary>Moves a file.</summary>
        public void Move(string source, string destination, bool overwrite) => inner.Move(source, destination, overwrite);

        /// <summary>Reports the simulated collision path as an existing file.</summary>
        public bool Exists(string path) => true;

        /// <summary>Records deletion attempts without touching the simulated file.</summary>
        public void Delete(string path) => DeleteCount++;

        /// <summary>Resolves symbolic links in a path.</summary>
        public string ResolveSymbolicLinks(string path) => inner.ResolveSymbolicLinks(path);
    }
}
