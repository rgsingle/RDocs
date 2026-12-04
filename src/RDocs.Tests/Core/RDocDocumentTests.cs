using RDocs.Core;

namespace RDocs.Tests.Core;

[TestClass]
public sealed class RDocDocumentTests
{
    /// <summary>
    /// Performs the constructor exposes file path operation.
    /// </summary>
    [TestMethod]
    public void Constructor_ExposesFilePath()
    {
        var document = CreateDocument();

        Assert.AreEqual(AbsolutePath("example.rdoc"), document.FilePath);
    }

    /// <summary>
    /// Performs the constructor exposes data operation.
    /// </summary>
    [TestMethod]
    public void Constructor_ExposesData()
    {
        var document = CreateDocument();

        Assert.AreEqual("RDocs", document.Data["title"]);
    }

    /// <summary>
    /// Performs the constructor exposes template operation.
    /// </summary>
    [TestMethod]
    public void Constructor_ExposesTemplate()
    {
        var document = CreateDocument();

        Assert.AreEqual("# {{ title }}", document.Template);
    }

    /// <summary>
    /// Verifies that the parsed document retains its path and raw text.
    /// </summary>
    [TestMethod]
    public void Constructor_ExposesPathAndRawText()
    {
        var raw = "title: RDocs\n---\nBody";
        var document = new RDocDocument(AbsolutePath("example.rdoc"), raw);

        Assert.AreEqual(raw, document.RawText);
        Assert.AreEqual(AbsolutePath("example.rdoc"), document.FilePath);
    }

    /// <summary>
    /// Verifies that import references are extracted before rendering.
    /// </summary>
    [TestMethod]
    public void Constructor_ExtractsImports()
    {
        var directory = Path.Combine(Path.GetTempPath(), "RDocs-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllText(Path.Combine(directory, "shared.rdoc"), "---\nImported");
            var document = new RDocDocument(
                Path.Combine(directory, "example.rdoc"),
                "%IMPORT:\n  - shared.rdoc\n---\nBody");

            Assert.HasCount(1, document.Imports);
            Assert.AreEqual("shared.rdoc", Path.GetFileName(document.Imports[0].FilePath));
            Assert.AreEqual(1, document.Imports[0].SeparatorLocation.Line);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    /// <summary>
    /// Verifies constructor eagerly loads direct and transitive child documents.
    /// </summary>
    [TestMethod]
    public void Constructor_EagerlyLoadsDirectAndTransitiveImports()
    {
        var document = new RDocDocument(Fixture("root.rdoc"));

        Assert.HasCount(2, document.Imports);
        Assert.AreEqual("first.rdoc", Path.GetFileName(document.Imports[0].FilePath));
        Assert.AreEqual("second.rdoc", Path.GetFileName(document.Imports[1].FilePath));
        Assert.AreEqual(
            "transitive.rdoc",
            Path.GetFileName(document.Imports[1].Imports[0].FilePath));
        Assert.AreEqual(true, document.Imports[1].Imports[0].Data["transitive"]);
    }

    /// <summary>
    /// Verifies eager children retain their own YAML data without parent merging.
    /// </summary>
    [TestMethod]
    public void Constructor_ImportsPreserveLocalData()
    {
        var document = new RDocDocument(Fixture("root.rdoc"));
        var shared = (Dictionary<string, object?>)document.Data["shared"]!;

        Assert.AreEqual("local", document.Data["title"]);
        Assert.IsFalse(document.Data.ContainsKey("fromFirst"));
        Assert.IsFalse(document.Data.ContainsKey("transitive"));
        Assert.AreEqual("first", document.Imports[0].Data["title"]);
        Assert.AreEqual("second", document.Imports[1].Data["title"]);
        Assert.AreEqual("yes", shared["local"]);
        Assert.HasCount(1, shared);
    }

    /// <summary>
    /// Verifies that construction rejects relative file paths.
    /// </summary>
    [TestMethod]
    public void Constructor_RelativeFilePath_ThrowsLocatedParseException()
    {
        var exception = Assert.ThrowsExactly<DocumentParseException>(
            () => new RDocDocument("relative/example.rdoc", "---\nBody"));

        Assert.IsNotNull(exception.Location);
        Assert.AreEqual("relative/example.rdoc", exception.Location.Value.SourceName);
        StringAssert.Contains(exception.Message, "must be absolute");
    }

    /// <summary>
    /// Verifies the path-only constructor also rejects relative file paths before reading.
    /// </summary>
    [TestMethod]
    public void Constructor_PathOnlyRelativeFilePath_ThrowsLocatedParseException()
    {
        var exception = Assert.ThrowsExactly<DocumentParseException>(
            () => new RDocDocument("relative/example.rdoc"));

        Assert.IsNotNull(exception.Location);
        Assert.AreEqual("relative/example.rdoc", exception.Location.Value.SourceName);
        StringAssert.Contains(exception.Message, "must be absolute");
    }

    /// <summary>
    /// Verifies the path-only constructor reads and parses the file.
    /// </summary>
    [TestMethod]
    public void Constructor_FilePath_ReadsDocument()
    {
        var path = Path.GetFullPath(Fixture("first.rdoc"));

        var document = new RDocDocument(path);

        Assert.AreEqual(path, document.FilePath);
        Assert.AreEqual(path, document.TemplateSections[0].Location.SourceName);
        Assert.AreEqual("first", document.Data["title"]);
    }

    /// <summary>
    /// Verifies that the document retains its constructor inputs and framed raw sections.
    /// </summary>
    [TestMethod]
    public void Constructor_StoresPathRawTextAndSplitSections()
    {
        var path = AbsolutePath("docs/example.rdoc");
        const string raw = "title: Example\r\n---\r\n# {{ title }}\r\n";

        var document = new RDocDocument(path, raw);

        Assert.AreEqual(path, document.FilePath);
        Assert.AreEqual(raw, document.RawText);
        Assert.AreEqual("title: Example\r\n", document.Yaml);
        Assert.AreEqual("# {{ title }}\r\n", document.Template);
    }

    /// <summary>
    /// Verifies BOM-prefixed metadata and CRLF source locations.
    /// </summary>
    [TestMethod]
    public void Constructor_BomAndCrLf_PreservesTemplateAndLocations()
    {
        var document = new RDocDocument(
            AbsolutePath("bom.rdoc"),
            "\uFEFFtitle: Example\r\n---\r\n{{ title }}");

        Assert.AreEqual("Example", document.Data["title"]);
        Assert.AreEqual("{{ title }}", document.Template);
        var expression = (RDocs.Core.Parsing.Templates.ExpressionTemplateSection)document.TemplateSections[0];
        Assert.AreEqual(3, expression.Location.Line);
        Assert.AreEqual(4, expression.Location.Column);
        Assert.AreEqual(25, expression.Location.Offset);
    }

    /// <summary>
    /// Verifies an empty body produces no parsed template sections.
    /// </summary>
    [TestMethod]
    [DataRow("---")]
    [DataRow("---\n")]
    [DataRow("---\r\n")]
    public void Constructor_EmptyBody_ProducesNoSections(string raw)
    {
        var document = new RDocDocument(AbsolutePath("empty.rdoc"), raw);

        Assert.IsEmpty(document.Template);
        Assert.IsEmpty(document.TemplateSections);
    }

    /// <summary>
    /// Creates document.
    /// </summary>
    private static RDocDocument CreateDocument()
    {
        return new RDocDocument(
            AbsolutePath("example.rdoc"),
            "title: RDocs\n---\n# {{ title }}");
    }

    /// <summary>
    /// Gets a copied import fixture path.
    /// </summary>
    private static string Fixture(string fileName) =>
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Imports", fileName));

    /// <summary>
    /// Creates an absolute path without requiring the target to exist.
    /// </summary>
    private static string AbsolutePath(string path) =>
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, path));
}
