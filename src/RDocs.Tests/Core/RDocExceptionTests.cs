using RDocs.Core;

namespace RDocs.Tests.Core;

[TestClass]
public sealed class RDocExceptionTests
{
    /// <summary>
    /// Performs the constructor with location includes diagnostic and preserves cause operation.
    /// </summary>
    [TestMethod]
    public void Constructor_WithLocation_IncludesDiagnosticAndPreservesCause()
    {
        var location = new SourceLocation("example.rdoc", 10, 2, 4);
        var cause = new InvalidOperationException("parse failed");
        var exception = new TemplateParseException("Unable to parse template", location, cause);

        Assert.AreEqual(location, exception.Location);
        Assert.AreSame(cause, exception.InnerException);
        Assert.AreEqual("example.rdoc:2:4: Unable to parse template", exception.Message);
    }
}
