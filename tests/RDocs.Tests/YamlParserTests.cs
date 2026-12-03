using RDocs;

namespace RDocs.Tests;

/// <summary>Exercises the standalone YAML subset parser.</summary>
[TestClass]
public sealed class YamlParserTests
{
    /// <summary>Rejects duplicate fields and mixed scalar/object sequences.</summary>
    [TestMethod]
    [DataRow("object-duplicate.rdoc", "duplicate object field")]
    [DataRow("object-mixed.rdoc", "cannot mix")]
    public void RejectsInvalidObjectSequences(string fixture, string message)
    {
        string path = FixturePaths.Get("headers", fixture);
        var error = Assert.ThrowsExactly<RDocsFormatException>(() => new DocumentReader().Read(path));
        StringAssert.Contains(error.Message, message);
        Assert.AreEqual(path, error.SourcePath);
    }

    /// <summary>Preserves scalar sequence items ending in a colon.</summary>
    [TestMethod]
    public void ScalarItemEndingInColonRemainsScalar()
    {
        string path = FixturePaths.Get("headers", "scalar-colon.rdoc");
        Document document = new DocumentReader().Read(path);
        Assert.AreEqual("ready:", document.Metadata["items"].Values[0]);
        Assert.IsNull(document.Metadata["items"].Objects);
    }

    /// <summary>Parses checked-in document text without reading it itself.</summary>
    [TestMethod]
    public void ParsesDocumentHeaderAndPreservesBody()
    {
        string path = FixturePaths.Get("headers", "valid.rdoc");
        Document document = new YamlParser().ParseDocument(File.ReadAllText(path), path);
        Assert.AreEqual("Example", document.Metadata["title"].Values[0]);
        CollectionAssert.AreEqual(new[] { "first", "second" }, document.Metadata["tags"].Values.ToArray());
        Assert.AreEqual("body\r\n---\n", document.Body);
    }

    /// <summary>Decodes quoted scalars in headers, sequences, objects, and includes.</summary>
    [TestMethod]
    public void ParsesEscapedQuotedScalars()
    {
        string path = FixturePaths.Get("headers", "quoted-scalars.rdoc");
        Document document = new DocumentReader().Read(path);
        Assert.AreEqual("She said \"go\": now", document.Metadata["title"].Values[0]);
        Assert.AreEqual("", document.Metadata["empty"].Values[0]);
        Assert.AreEqual(@"C:\temp\file", document.Metadata["pattern"].Values[0]);
        Assert.AreEqual(@"C:\temp", document.Metadata["plain"].Values[0]);
        CollectionAssert.AreEqual(new[] { "One \"quote\"", "backslash \\" }, document.Metadata["items"].Values.ToArray());
        var group = document.Metadata["groups"].ObjectValues![0];
        Assert.AreEqual("A \"group\"", group["label"].Values[0]);
        var child = group["children"].ObjectValues![0];
        Assert.AreEqual(@"Nested \ value", child["label"].Values[0]);
        Assert.AreEqual("inner \"value\"", child["values"].Values[0]);
        Assert.AreEqual(@"template\name.rdoc", document.Includes[0]);
    }

    /// <summary>Renders decoded quoted metadata with normal HTML escaping.</summary>
    [TestMethod]
    public void RendersEscapedQuotedMetadata()
    {
        string path = FixturePaths.Get("render", "quoted-scalars.rdoc");
        Document document = new DocumentReader().Read(path);
        string output = new TemplateRenderer().Render(document, new Dictionary<string, Template>());
        Assert.AreEqual("She said &quot;go&quot;: now|Backslash \\ and &quot;quotes&quot;", output.TrimEnd());
    }

    /// <summary>Reports malformed quoted scalars at their source location.</summary>
    [TestMethod]
    [DataRow("quoted-invalid-escape.rdoc", "unsupported escape", 1, 13)]
    [DataRow("quoted-trailing-backslash.rdoc", "unfinished escape", 1, 20)]
    [DataRow("quoted-internal-quote.rdoc", "invalid quoted string", 1, 15)]
    [DataRow("quoted-missing-close.rdoc", "missing closing quote", 1, 8)]
    [DataRow("quoted-nested-invalid.rdoc", "unsupported escape", 4, 21)]
    public void RejectsMalformedQuotedScalars(string fixture, string message, int line, int column)
    {
        string path = FixturePaths.Get("headers", fixture);
        var error = Assert.ThrowsExactly<RDocsFormatException>(() => new DocumentReader().Read(path));
        StringAssert.Contains(error.Message, message);
        Assert.AreEqual(path, error.SourcePath);
        Assert.AreEqual(line, error.Line);
        Assert.AreEqual(column, error.Column);
    }

    /// <summary>Decodes and validates quoted manifest paths before resolving them.</summary>
    [TestMethod]
    public void ParsesEscapedManifestPaths()
    {
        string path = FixturePaths.Get("manifest", "quoted-paths.yaml");
        var entries = new YamlParser().ParseManifest(File.ReadAllText(path), path);
        Assert.HasCount(1, entries);
        string directory = Path.GetDirectoryName(path)!;
        Assert.AreEqual(Path.GetFullPath(@"pages\first.rdoc", directory), entries[0].Source);
        Assert.AreEqual(Path.GetFullPath(@"generated\first.html", directory), entries[0].Output);

        string invalid = FixturePaths.Get("manifest", "quoted-invalid.yaml");
        var error = Assert.ThrowsExactly<RDocsFormatException>(() =>
            new YamlParser().ParseManifest(File.ReadAllText(invalid), invalid));
        StringAssert.Contains(error.Message, "unsupported escape");
        Assert.AreEqual(invalid, error.SourcePath);
        Assert.AreEqual(2, error.Line);
        Assert.AreEqual(19, error.Column);
    }

    /// <summary>Reports source locations for unsupported header syntax.</summary>
    [TestMethod]
    public void ReportsHeaderErrorsAtTheirSource()
    {
        string path = FixturePaths.Get("headers", "flow-sequence.rdoc");
        var error = Assert.ThrowsExactly<RDocsFormatException>(
            () => new YamlParser().ParseDocument(File.ReadAllText(path), path));
        Assert.AreEqual(path, error.SourcePath);
        Assert.AreEqual(1, error.Line);
        Assert.IsTrue(error.Column.GetValueOrDefault() > 0);
    }

    /// <summary>Resolves manifest entries relative to the manifest file.</summary>
    [TestMethod]
    public void ParsesManifestPathsRelativeToManifest()
    {
        string path = FixturePaths.Get("manifest", "site.yaml");
        var entries = new YamlParser().ParseManifest(File.ReadAllText(path), path);
        Assert.HasCount(2, entries);
        Assert.AreEqual(FixturePaths.Get("manifest", "first.rdoc"), entries[0].Source);
        Assert.AreEqual(Path.Combine(Path.GetDirectoryName(path)!, "generated", "build", "first.html"), entries[0].Output);
    }

    /// <summary>Parsing errors do not leak state into subsequent documents.</summary>
    [TestMethod]
    public void ParserCanBeReusedAfterFailure()
    {
        var parser = new YamlParser();
        string invalid = FixturePaths.Get("headers", "duplicate-key.rdoc");
        string valid = FixturePaths.Get("headers", "valid.rdoc");
        Assert.ThrowsExactly<RDocsFormatException>(() => parser.ParseDocument(File.ReadAllText(invalid), invalid));
        Document document = parser.ParseDocument(File.ReadAllText(valid), valid);
        Assert.AreEqual("Example", document.Metadata["title"].Values[0]);
    }

    /// <summary>Rejects drive-qualified paths regardless of host platform.</summary>
    [TestMethod]
    [DataRow("C:page.rdoc")]
    [DataRow("z:page.rdoc")]
    public void ManifestRejectsDriveQualifiedPaths(string source)
    {
        string manifest = $"documents:\n  - source: {source}\n    output: page.html\n";
        var error = Assert.ThrowsExactly<RDocsFormatException>(() =>
            new YamlParser().ParseManifest(manifest, FixturePaths.Get("manifest", "site.yaml")));
        StringAssert.Contains(error.Message, "relative");
    }
}
