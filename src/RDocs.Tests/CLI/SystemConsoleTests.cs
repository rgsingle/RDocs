using RDocs.CLI;
using System.IO;

namespace RDocs.Tests.CLI;

/// <summary>
/// Verifies console abstraction writer injection.
/// </summary>
[TestClass]
public sealed class SystemConsoleTests
{
    /// <summary>
    /// Verifies that explicitly supplied writers are exposed unchanged.
    /// </summary>
    [TestMethod]
    public void Constructor_SuppliedWriters_ExposesSuppliedInstances()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var console = new SystemConsole(output, error);

        Assert.AreSame(output, console.Out);
        Assert.AreSame(error, console.Error);

        console.Out.Write("output");
        console.Error.Write("error");

        Assert.AreEqual("output", output.ToString());
        Assert.AreEqual("error", error.ToString());
    }
}
