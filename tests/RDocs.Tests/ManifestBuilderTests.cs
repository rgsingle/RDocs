using RDocs;

namespace RDocs.Tests;

/// <summary>Exercises manifest parsing, output safety, and independent page generation.</summary>
[TestClass]
public sealed class ManifestBuilderTests
{
    /// <summary>Builds checked-in sources from another working directory.</summary>
    [TestMethod]
    public void BuildGeneratesGoldenPages()
    {
        using var generated = FixtureOutputDirectory.Create("manifest", Path.Combine("generated", "build"));
        string fixtureDirectory = FixturePaths.Get("manifest");
        string manifest = FixturePaths.Get("manifest", "site.yaml");
        using var output = new StringWriter();
        using var error = new StringWriter();
        Assert.AreEqual(0, CommandLine.Run(new[] { "build", manifest }, output, error), error.ToString());
        foreach (string name in new[] { "first", "second" })
            CollectionAssert.AreEqual(File.ReadAllBytes(Path.Combine(fixtureDirectory, $"{name}.expected.html")),
                File.ReadAllBytes(Path.Combine(generated.DirectoryPath, $"{name}.html")));
        Assert.AreEqual("", error.ToString());
    }

    /// <summary>Rejects malformed checked-in manifests before writing any output.</summary>
    [TestMethod]
    [DataRow("missing-output.yaml")]
    [DataRow("duplicate-output-key.yaml")]
    [DataRow("absolute-source.yaml")]
    [DataRow("drive-source.yaml")]
    [DataRow("empty-output.yaml")]
    [DataRow("empty-documents.yaml")]
    [DataRow("tab-indentation.yaml")]
    public void InvalidManifestDoesNotWriteOutputs(string fixture)
    {
        string manifest = FixturePaths.Get("manifest", "manifests", fixture);
        using var output = new StringWriter();
        using var error = new StringWriter();
        Assert.AreEqual(1, CommandLine.Run(new[] { "build", manifest }, output, error));
        StringAssert.Contains(error.ToString(), fixture);
        Assert.IsFalse(File.Exists(FixturePaths.Get("manifest", "generated", "invalid", "first.html")));
    }

    /// <summary>Rejects collisions with sources, templates, the manifest, or another output.</summary>
    [TestMethod]
    [DataRow("collision-source-one.yaml", "output would replace the manifest or a source")]
    [DataRow("collision-source-two.yaml", "output would replace the manifest or a source")]
    [DataRow("collision-template.yaml", "output would replace an included template")]
    [DataRow("collision-manifest.yaml", "output would replace the manifest or a source")]
    [DataRow("collision-output.yaml", "Duplicate output")]
    [DataRow("collision-source-alias.yaml", "Duplicate source")]
    public void CollisionsAbortBeforeWriting(string fixture, string diagnostic)
    {
        string directory = FixturePaths.Get("manifest");
        string manifest = FixturePaths.Get("manifest", "manifests", fixture);
        byte[] source = File.ReadAllBytes(Path.Combine(directory, "second.rdoc"));
        byte[] template = File.ReadAllBytes(Path.Combine(directory, "shared.html"));
        byte[] before = File.ReadAllBytes(manifest);
        using var output = new StringWriter();
        using var error = new StringWriter();
        Assert.AreEqual(1, CommandLine.Run(new[] { "build", manifest }, output, error));
        StringAssert.Contains(error.ToString(), diagnostic);
        CollectionAssert.AreEqual(source, File.ReadAllBytes(Path.Combine(directory, "second.rdoc")));
        CollectionAssert.AreEqual(template, File.ReadAllBytes(Path.Combine(directory, "shared.html")));
        CollectionAssert.AreEqual(before, File.ReadAllBytes(manifest));
        Assert.IsFalse(File.Exists(Path.Combine(directory, "generated", "collision", "first.html")));
        Assert.IsFalse(File.Exists(Path.Combine(directory, "generated", "collision", "second.html")));
    }

    /// <summary>Preparation errors abort the entire batch so unread resources cannot be overwritten.</summary>
    [TestMethod]
    public void MissingSourceAbortsBeforeWriting()
    {
        string manifest = FixturePaths.Get("manifest", "manifests", "missing-source.yaml");
        using var output = new StringWriter();
        using var error = new StringWriter();
        Assert.AreEqual(1, CommandLine.Run(new[] { "build", manifest }, output, error));
        StringAssert.Contains(error.ToString(), "second.rdoc");
        Assert.IsFalse(File.Exists(FixturePaths.Get("manifest", "generated", "missing-source", "first.html")));
    }

    /// <summary>Missing includes prevent writes and report each declaring source.</summary>
    [TestMethod]
    public void MissingIncludeAbortsBeforeWriting()
    {
        string manifest = FixturePaths.Get("manifest", "manifests", "missing-include.yaml");
        using var output = new StringWriter();
        using var error = new StringWriter();
        Assert.AreEqual(1, CommandLine.Run(new[] { "build", manifest }, output, error));
        StringAssert.Contains(error.ToString(), "first.rdoc");
        StringAssert.Contains(error.ToString(), "second.rdoc");
        StringAssert.Contains(error.ToString(), "absent.html");
        Assert.IsFalse(File.Exists(FixturePaths.Get("manifest", "generated", "missing-include", "first.html")));
        Assert.IsFalse(File.Exists(FixturePaths.Get("manifest", "generated", "missing-include", "second.html")));
    }

    /// <summary>Output write errors do not stop later pages.</summary>
    [TestMethod]
    public void OutputFailureContinues()
    {
        using var generated = FixtureOutputDirectory.Create("manifest", Path.Combine("generated", "output-failure"));
        string manifest = FixturePaths.Get("manifest", "manifests", "output-failure.yaml");
        string fixtureDirectory = FixturePaths.Get("manifest");
        using var output = new StringWriter();
        using var error = new StringWriter();
        Assert.AreEqual(1, CommandLine.Run(new[] { "build", manifest }, output, error));
        StringAssert.Contains(error.ToString(), "first.rdoc");
        StringAssert.Contains(error.ToString(), "exists and is writable");
        CollectionAssert.AreEqual(File.ReadAllBytes(Path.Combine(fixtureDirectory, "second.expected.html")),
            File.ReadAllBytes(Path.Combine(generated.DirectoryPath, "second.html")));
    }

    /// <summary>Reports invalid manifest encoding before producing outputs.</summary>
    [TestMethod]
    public void InvalidUtf8ManifestFails()
    {
        string manifest = FixturePaths.Get("invalid-utf8.bin");
        using var output = new StringWriter();
        using var error = new StringWriter();
        Assert.AreEqual(1, CommandLine.Run(new[] { "build", manifest }, output, error));
        StringAssert.Contains(error.ToString(), "not valid UTF-8");
    }

    /// <summary>Rendering failures preserve the failed output and do not stop subsequent pages.</summary>
    [TestMethod]
    public void RenderingFailureContinuesAndPreservesExistingOutput()
    {
        using var generated = FixtureOutputDirectory.Create("manifest", Path.Combine("generated", "rendering-failure"));
        string fixtureDirectory = FixturePaths.Get("manifest");
        string manifest = FixturePaths.Get("manifest", "manifests", "rendering-failure.yaml");
        File.WriteAllText(Path.Combine(generated.DirectoryPath, "first.html"), "existing");
        using var output = new StringWriter();
        using var error = new StringWriter();
        Assert.AreEqual(1, CommandLine.Run(new[] { "build", manifest }, output, error));
        StringAssert.Contains(error.ToString(), "first-invalid.rdoc");
        StringAssert.Contains(error.ToString(), "Missing variable");
        Assert.AreEqual("existing", File.ReadAllText(Path.Combine(generated.DirectoryPath, "first.html")));
        CollectionAssert.AreEqual(File.ReadAllBytes(Path.Combine(fixtureDirectory, "second.expected.html")),
            File.ReadAllBytes(Path.Combine(generated.DirectoryPath, "second.html")));
    }

    /// <summary>Rejects a symbolic link alias to another document's source.</summary>
    [TestMethod]
    public void OutputSymbolicLinkToAnotherSourceIsProtected()
    {
        using var generated = FixtureOutputDirectory.Create("manifest", Path.Combine("generated", "output-symlink"));
        string fixtureDirectory = FixturePaths.Get("manifest");
        string manifest = FixturePaths.Get("manifest", "manifests", "output-symlink.yaml");
        try
        {
            string alias = Path.Combine(generated.DirectoryPath, "alias");
            Directory.CreateSymbolicLink(alias, fixtureDirectory);
            File.CreateSymbolicLink(Path.Combine(generated.DirectoryPath, "first.html"), Path.Combine(alias, "second.rdoc"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            Assert.Inconclusive($"Symbolic links are unavailable: {ex.Message}");
        }
        byte[] source = File.ReadAllBytes(Path.Combine(fixtureDirectory, "second.rdoc"));
        using var output = new StringWriter();
        using var error = new StringWriter();
        Assert.AreEqual(1, CommandLine.Run(new[] { "build", manifest }, output, error));
        CollectionAssert.AreEqual(source, File.ReadAllBytes(Path.Combine(fixtureDirectory, "second.rdoc")));
        Assert.IsFalse(File.Exists(Path.Combine(generated.DirectoryPath, "second.html")));
    }
}
