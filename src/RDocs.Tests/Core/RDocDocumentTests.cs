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

        Assert.AreEqual("example.rdoc", document.FilePath);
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
        var document = new RDocDocument("example.rdoc", raw);

        Assert.AreEqual(raw, document.RawText);
        Assert.AreEqual("example.rdoc", document.FilePath);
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
    /// Verifies that the document retains its constructor inputs and framed raw sections.
    /// </summary>
    [TestMethod]
    public void Constructor_StoresPathRawTextAndSplitSections()
    {
        const string path = "docs/example.rdoc";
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
        var document = new RDocDocument("bom.rdoc", "\uFEFFtitle: Example\r\n---\r\n{{ title }}");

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
        var document = new RDocDocument("empty.rdoc", raw);

        Assert.IsEmpty(document.Template);
        Assert.IsEmpty(document.TemplateSections);
    }

    /// <summary>
    /// Creates document.
    /// </summary>
    private static RDocDocument CreateDocument()
    {
        return new RDocDocument(
            "example.rdoc",
            "title: RDocs\n---\n# {{ title }}");
    }
}
