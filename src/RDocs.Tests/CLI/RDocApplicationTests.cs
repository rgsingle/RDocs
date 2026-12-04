using RDocs.CLI;

namespace RDocs.Tests.CLI;

/// <summary>
/// Verifies application routing, diagnostics, and exit codes.
/// </summary>
[TestClass]
public sealed class RDocApplicationTests
{
    /// <summary>
    /// Verifies help succeeds and identifies the unavailable render command.
    /// </summary>
    [TestMethod]
    public void Run_Help_ReturnsSuccessAndWritesHelp()
    {
        var console = new MemoryConsole();
        var application = CreateApplication(console);

        var exitCode = application.Run(["--help"]);

        Assert.AreEqual((int)ExitCode.Success, exitCode);
        StringAssert.Contains(console.Out.ToString(), "Usage: RDocs");
        StringAssert.Contains(console.Out.ToString(), "not implemented");
        Assert.AreEqual(string.Empty, console.Error.ToString());
    }

    /// <summary>
    /// Verifies invalid arguments retain their usage diagnostic.
    /// </summary>
    [TestMethod]
    public void Run_InvalidArguments_ReturnsUsageFailureAndDiagnostic()
    {
        var console = new MemoryConsole();
        var application = CreateApplication(console);

        var exitCode = application.Run(["input.rdoc"]);

        Assert.AreEqual((int)ExitCode.UsageFailure, exitCode);
        Assert.AreEqual(
            "Error: Missing required argument '<output>' or option '--output'." +
            Environment.NewLine +
            "Usage: RDocs render <input> [output] [options]" +
            Environment.NewLine,
            console.Error.ToString());
        Assert.AreEqual(string.Empty, console.Out.ToString());
    }

    /// <summary>
    /// Verifies render fails explicitly without reading input or modifying output.
    /// </summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Run_RenderUnavailable_DoesNotTouchFiles(bool inputExists)
    {
        var directory = Path.Combine(Path.GetTempPath(), $"RDocs-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var input = Path.Combine(directory, "input.rdoc");
        var output = Path.Combine(directory, "output.md");
        try
        {
            if (inputExists)
                File.WriteAllText(input, "invalid document");
            File.WriteAllText(output, "existing");
            var console = new MemoryConsole();
            var application = CreateApplication(console);

            var exitCode = application.Run(["render", input, "--output", output]);

            Assert.AreEqual((int)ExitCode.ProcessingFailure, exitCode);
            Assert.AreEqual("existing", File.ReadAllText(output));
            Assert.AreEqual(
                "Error: Template rendering is not implemented." + Environment.NewLine,
                console.Error.ToString());
            Assert.AreEqual(inputExists ? 2 : 1, Directory.GetFiles(directory).Length);
        }
        finally
        {
            if (File.Exists(input))
                File.Delete(input);
            File.Delete(output);
            Directory.Delete(directory);
        }
    }

    /// <summary>
    /// Creates an application around a captured console.
    /// </summary>
    private static RDocApplication CreateApplication(MemoryConsole console) =>
        new(new CommandLineParser(), new DiagnosticPresenter(), console);
}
