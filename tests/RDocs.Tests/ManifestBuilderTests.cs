using RDocs;

namespace RDocs.Tests;

/// <summary>Exercises manifest parsing, output safety, and independent page generation.</summary>
[TestClass]
public sealed class ManifestBuilderTests
{
    /// <summary>Builds both checked-in sources from another working directory.</summary>
    [TestMethod]
    public void BuildGeneratesGoldenPages()
    {
        string directory = CopyFixtures();
        try
        {
            using var output = new StringWriter();
            using var error = new StringWriter();
            Assert.AreEqual(0, CommandLine.Run(new[] { "build", Path.Combine(directory, "site.yaml") }, output, error), error.ToString());
            foreach (string name in new[] { "first", "second" })
                CollectionAssert.AreEqual(File.ReadAllBytes(Path.Combine(directory, $"{name}.expected.html")),
                    File.ReadAllBytes(Path.Combine(directory, $"{name}.html")));
            Assert.AreEqual("", error.ToString());
        }
        finally { Directory.Delete(directory, true); }
    }

    /// <summary>Rejects malformed manifests before writing any output.</summary>
    [TestMethod]
    [DataRow("documents:\n  - source: first.rdoc\n")]
    [DataRow("documents:\n  - source: first.rdoc\n    output: first.html\n    output: second.html\n")]
    [DataRow("documents:\n  - source: /absolute.rdoc\n    output: first.html\n")]
    [DataRow("documents:\n  - source: C:\\absolute.rdoc\n    output: first.html\n")]
    [DataRow("documents:\n  - source: first.rdoc\n    output: \"\"\n")]
    [DataRow("documents: []\n")]
    [DataRow("documents:\n\t- source: first.rdoc\n    output: first.html\n")]
    public void InvalidManifestDoesNotWriteOutputs(string manifest)
    {
        string directory = CopyFixtures();
        try
        {
            File.WriteAllText(Path.Combine(directory, "site.yaml"), manifest);
            using var output = new StringWriter();
            using var error = new StringWriter();
            Assert.AreEqual(1, CommandLine.Run(new[] { "build", Path.Combine(directory, "site.yaml") }, output, error));
            StringAssert.Contains(error.ToString(), "site.yaml");
            Assert.IsFalse(File.Exists(Path.Combine(directory, "first.html")));
        }
        finally { Directory.Delete(directory, true); }
    }

    /// <summary>Rejects collisions with all sources, templates, the manifest, or another output.</summary>
    [TestMethod]
    [DataRow("first.rdoc", "first.rdoc", "second.rdoc", "second.html")]
    [DataRow("first.rdoc", "second.rdoc", "second.rdoc", "second.html")]
    [DataRow("first.rdoc", "shared.html", "second.rdoc", "second.html")]
    [DataRow("first.rdoc", "site.yaml", "second.rdoc", "second.html")]
    [DataRow("first.rdoc", "first.html", "second.rdoc", "./first.html")]
    [DataRow("first.rdoc", "first.html", "./first.rdoc", "second.html")]
    public void CollisionsAbortBeforeWriting(string source1, string output1, string source2, string output2)
    {
        string directory = CopyFixtures();
        try
        {
            string manifest = Path.Combine(directory, "site.yaml");
            File.WriteAllText(manifest, $"documents:\n  - source: {source1}\n    output: {output1}\n  - source: {source2}\n    output: {output2}\n");
            byte[] source = File.ReadAllBytes(Path.Combine(directory, "second.rdoc"));
            byte[] template = File.ReadAllBytes(Path.Combine(directory, "shared.html"));
            byte[] before = File.ReadAllBytes(manifest);
            using var output = new StringWriter();
            using var error = new StringWriter();
            Assert.AreEqual(1, CommandLine.Run(new[] { "build", manifest }, output, error));
            Assert.AreNotEqual("", error.ToString());
            CollectionAssert.AreEqual(source, File.ReadAllBytes(Path.Combine(directory, "second.rdoc")));
            CollectionAssert.AreEqual(template, File.ReadAllBytes(Path.Combine(directory, "shared.html")));
            CollectionAssert.AreEqual(before, File.ReadAllBytes(manifest));
            Assert.IsFalse(File.Exists(Path.Combine(directory, "first.html")));
            Assert.IsFalse(File.Exists(Path.Combine(directory, "second.html")));
        }
        finally { Directory.Delete(directory, true); }
    }

    /// <summary>Preparation errors abort the entire batch so unread resources cannot be overwritten.</summary>
    [TestMethod]
    public void MissingSourceAbortsBeforeWriting()
    {
        string directory = CopyFixtures();
        try
        {
            File.Delete(Path.Combine(directory, "second.rdoc"));
            using var output = new StringWriter();
            using var error = new StringWriter();
            Assert.AreEqual(1, CommandLine.Run(new[] { "build", Path.Combine(directory, "site.yaml") }, output, error));
            StringAssert.Contains(error.ToString(), "second.rdoc");
            Assert.IsFalse(File.Exists(Path.Combine(directory, "first.html")));
        }
        finally { Directory.Delete(directory, true); }
    }

    /// <summary>Missing includes prevent any writes and report the declaring source.</summary>
    [TestMethod]
    public void MissingIncludeAbortsBeforeWriting()
    {
        string directory = CopyFixtures();
        try
        {
            File.Delete(Path.Combine(directory, "shared.html"));
            using var output = new StringWriter();
            using var error = new StringWriter();
            Assert.AreEqual(1, CommandLine.Run(new[] { "build", Path.Combine(directory, "site.yaml") }, output, error));
            StringAssert.Contains(error.ToString(), "first.rdoc");
            StringAssert.Contains(error.ToString(), "second.rdoc");
            StringAssert.Contains(error.ToString(), "shared.html");
            Assert.IsFalse(File.Exists(Path.Combine(directory, "first.html")));
            Assert.IsFalse(File.Exists(Path.Combine(directory, "second.html")));
        }
        finally { Directory.Delete(directory, true); }
    }

    /// <summary>Output write errors do not stop later pages.</summary>
    [TestMethod]
    public void OutputFailureContinues()
    {
        string directory = CopyFixtures();
        try
        {
            string manifest = Path.Combine(directory, "site.yaml");
            File.WriteAllText(manifest, "documents:\n  - source: first.rdoc\n    output: missing/first.html\n  - source: second.rdoc\n    output: second.html\n");
            using var output = new StringWriter();
            using var error = new StringWriter();
            Assert.AreEqual(1, CommandLine.Run(new[] { "build", manifest }, output, error));
            StringAssert.Contains(error.ToString(), "first.rdoc");
            StringAssert.Contains(error.ToString(), "exists and is writable");
            CollectionAssert.AreEqual(File.ReadAllBytes(Path.Combine(directory, "second.expected.html")),
                File.ReadAllBytes(Path.Combine(directory, "second.html")));
        }
        finally { Directory.Delete(directory, true); }
    }

    /// <summary>Reports invalid manifest encoding before producing outputs.</summary>
    [TestMethod]
    public void InvalidUtf8ManifestFails()
    {
        string directory = CopyFixtures();
        try
        {
            string manifest = Path.Combine(directory, "site.yaml");
            File.WriteAllBytes(manifest, new byte[] { 0xff });
            using var output = new StringWriter();
            using var error = new StringWriter();
            Assert.AreEqual(1, CommandLine.Run(new[] { "build", manifest }, output, error));
            StringAssert.Contains(error.ToString(), "not valid UTF-8");
            Assert.IsFalse(File.Exists(Path.Combine(directory, "first.html")));
        }
        finally { Directory.Delete(directory, true); }
    }

    /// <summary>Rendering failures preserve the failed output and do not stop subsequent pages.</summary>
    [TestMethod]
    public void RenderingFailureContinuesAndPreservesExistingOutput()
    {
        string directory = CopyFixtures();
        try
        {
            File.WriteAllText(Path.Combine(directory, "first.rdoc"), "---\n{{ missing }}\n");
            File.WriteAllText(Path.Combine(directory, "first.html"), "existing");
            using var output = new StringWriter();
            using var error = new StringWriter();
            Assert.AreEqual(1, CommandLine.Run(new[] { "build", Path.Combine(directory, "site.yaml") }, output, error));
            StringAssert.Contains(error.ToString(), "first.rdoc");
            StringAssert.Contains(error.ToString(), "Missing variable");
            Assert.AreEqual("existing", File.ReadAllText(Path.Combine(directory, "first.html")));
            CollectionAssert.AreEqual(File.ReadAllBytes(Path.Combine(directory, "second.expected.html")),
                File.ReadAllBytes(Path.Combine(directory, "second.html")));
        }
        finally { Directory.Delete(directory, true); }
    }

    /// <summary>Rejects a symbolic link alias to another document's source.</summary>
    [TestMethod]
    public void OutputSymbolicLinkToAnotherSourceIsProtected()
    {
        string directory = CopyFixtures();
        try
        {
            try
            {
                string alias = Path.Combine(directory, "alias");
                Directory.CreateSymbolicLink(alias, directory);
                File.CreateSymbolicLink(Path.Combine(directory, "first.html"), Path.Combine(alias, "second.rdoc"));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
            {
                Assert.Inconclusive($"Symbolic links are unavailable: {ex.Message}");
            }
            byte[] source = File.ReadAllBytes(Path.Combine(directory, "second.rdoc"));
            using var output = new StringWriter();
            using var error = new StringWriter();
            Assert.AreEqual(1, CommandLine.Run(new[] { "build", Path.Combine(directory, "site.yaml") }, output, error));
            CollectionAssert.AreEqual(source, File.ReadAllBytes(Path.Combine(directory, "second.rdoc")));
            Assert.IsFalse(File.Exists(Path.Combine(directory, "second.html")));
        }
        finally { Directory.Delete(directory, true); }
    }

    /// <summary>Creates a disposable copy of the checked-in manifest fixtures.</summary>
    private static string CopyFixtures()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"rdocs-manifest-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        foreach (string file in Directory.GetFiles(FixturePaths.Get("manifest")))
            File.Copy(file, Path.Combine(directory, Path.GetFileName(file)));
        return directory;
    }
}
