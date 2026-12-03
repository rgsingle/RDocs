using RDocs.Core;

namespace RDocs.Tests.Core;

[TestClass]
public sealed class SourceLocationTests
{
    /// <summary>
    /// Performs the to string returns path line and column operation.
    /// </summary>
    [TestMethod]
    public void ToString_ReturnsPathLineAndColumn()
    {
        var location = new SourceLocation("templates/example.rdoc", 42, 3, 8);

        Assert.AreEqual("templates/example.rdoc:3:8", location.ToString());
    }

    /// <summary>
    /// Performs the constructor stores offset operation.
    /// </summary>
    [TestMethod]
    public void Constructor_StoresOffset()
    {
        var location = new SourceLocation("templates/example.rdoc", 42, 3, 8);

        Assert.AreEqual(42, location.Offset);
    }

    /// <summary>
    /// Performs the constructor invalid position throws argument out of range exception operation.
    /// </summary>
    [TestMethod]
    [DataRow(-1, 1, 1)]
    [DataRow(0, 0, 1)]
    [DataRow(0, 1, 0)]
    public void Constructor_InvalidPosition_ThrowsArgumentOutOfRangeException(int offset, int line, int column)
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            new SourceLocation("example.rdoc", offset, line, column));
    }
}
