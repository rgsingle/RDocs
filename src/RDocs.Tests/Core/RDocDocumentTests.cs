using RDocs.Core;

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
    /// Creates document.
    /// </summary>
    private static RDocDocument CreateDocument()
    {
        var source = new RDocSource("title: RDocs\n---\n# {{ title }}", "example.rdoc");
        return new RDocDocument(source);
    }
}
