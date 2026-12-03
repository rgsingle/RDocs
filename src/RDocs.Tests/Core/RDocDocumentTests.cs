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
        var data = new Dictionary<string, object?> { ["title"] = "RDocs" };
        var document = new RDocDocument("example.rdoc", data, "# {{ title }}");

        Assert.AreSame(data, document.Data);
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
    /// Creates document.
    /// </summary>
    private static RDocDocument CreateDocument()
    {
        var data = new Dictionary<string, object?> { ["title"] = "RDocs" };
        return new RDocDocument("example.rdoc", data, "# {{ title }}");
    }
}
