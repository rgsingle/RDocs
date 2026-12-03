using RDocs.Core;
using RDocs.Core.Documents;

namespace RDocs.Tests.Core;

[TestClass]
public sealed class RDocDocumentTests
{
    /// <summary>
    /// Performs the constructor exposes source name operation.
    /// </summary>
    [TestMethod]
    public void Constructor_ExposesSourceName()
    {
        var document = CreateDocument();

        Assert.AreEqual("example.rdoc", document.SourceName);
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
    /// Verifies that the parsed document retains its raw source object.
    /// </summary>
    [TestMethod]
    public void Constructor_ExposesSource()
    {
        var source = new RDocSource("title: RDocs\n---\nBody", "example.rdoc");
        var document = new RDocDocument(source);

        Assert.AreSame(source, document.Source);
        Assert.AreEqual(source.Content, document.Source.Content);
    }

    /// <summary>
    /// Verifies that import references are extracted before rendering.
    /// </summary>
    [TestMethod]
    public void Constructor_ExtractsImports()
    {
        var source = new RDocSource("%IMPORT:\n  - shared.rdoc\n---\nBody", "example.rdoc");
        var document = new RDocDocument(source);

        Assert.HasCount(1, document.Imports);
        Assert.AreEqual("shared.rdoc", document.Imports[0].Path);
        Assert.AreEqual(2, document.Imports[0].Location.Line);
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
        var expression = (RDocs.Core.Parsing.Templates.ExpressionTemplateSection)document.Sections[0];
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
        Assert.IsEmpty(document.Sections);
    }

    /// <summary>
    /// Creates document.
    /// </summary>
    private static RDocDocument CreateDocument()
    {
        var source = new RDocSource("title: RDocs\n---\n# {{ title }}", "example.rdoc");
        return new RDocDocument(source);
    }
}
