using RDocs.Core;

namespace RDocs.Tests.Core;

[TestClass]
public sealed class PhaseOneContractTests
{
    [TestMethod]
    public void SourceLocation_ToString_ReturnsPathLineAndColumn()
    {
        var location = new SourceLocation("templates/example.rdoc", 42, 3, 8);

        Assert.AreEqual("templates/example.rdoc:3:8", location.ToString());
        Assert.AreEqual(42, location.Offset);
    }

    [TestMethod]
    [DataRow(-1, 1, 1)]
    [DataRow(0, 0, 1)]
    [DataRow(0, 1, 0)]
    public void SourceLocation_InvalidPosition_ThrowsArgumentOutOfRangeException(int offset, int line, int column)
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            new SourceLocation("example.rdoc", offset, line, column));
    }

    [TestMethod]
    public void RDocException_WithLocation_IncludesDiagnosticAndPreservesCause()
    {
        var location = new SourceLocation("example.rdoc", 10, 2, 4);
        var cause = new InvalidOperationException("evaluation failed");
        var exception = new TemplateRenderException("Unable to render expression", location, cause);

        Assert.AreEqual(location, exception.Location);
        Assert.AreSame(cause, exception.InnerException);
        Assert.AreEqual("example.rdoc:2:4: Unable to render expression", exception.Message);
    }

    [TestMethod]
    public void RDocDocument_Constructor_ExposesSourceContract()
    {
        var data = new Dictionary<string, object?> { ["title"] = "RDocs" };
        var document = new RDocDocument("example.rdoc", data, "# {{ title }}");

        Assert.AreEqual("example.rdoc", document.SourceName);
        Assert.AreSame(data, document.Data);
        Assert.AreEqual("# {{ title }}", document.Template);
    }
}
