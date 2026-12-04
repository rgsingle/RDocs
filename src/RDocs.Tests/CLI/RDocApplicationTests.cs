using RDocs.CLI;
using RDocs.Core;
using System;

namespace RDocs.Tests.CLI;

/// <summary>
/// Verifies application routing, exit codes, and engine-boundary behavior.
/// </summary>
[TestClass]
public sealed class RDocApplicationTests
{
    /// <summary>
    /// Verifies that help writes usage to standard output and succeeds.
    /// </summary>
    [TestMethod]
    public void Run_Help_ReturnsSuccessAndWritesHelp()
    {
        var engineCalled = false;
        var console = new MemoryConsole();
        var application = CreateApplication(
            console,
            path =>
            {
                engineCalled = true;
                return string.Empty;
            });

        var exitCode = application.Run(["--help"]);

        Assert.AreEqual((int)ExitCode.Success, exitCode);
        Assert.IsFalse(engineCalled);
        StringAssert.Contains(console.Out.ToString(), "Usage: RDocs");
        Assert.AreEqual(string.Empty, console.Error.ToString());
    }

    /// <summary>
    /// Verifies that parser failures use the usage exit and error stream.
    /// </summary>
    [TestMethod]
    public void Run_InvalidArguments_ReturnsUsageFailureAndDiagnostic()
    {
        var console = new MemoryConsole();
        var application = CreateApplication(console, _ => string.Empty);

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
    /// Verifies that valid commands reach the engine and return success.
    /// </summary>
    [TestMethod]
    public void Run_ValidCommand_ReachesEngineAndReturnsSuccess()
    {
        string? renderedPath = null;
        var console = new MemoryConsole();
        var application = CreateApplication(
            console,
            path =>
            {
                renderedPath = path;
                return "rendered";
            });

        var exitCode = application.Run(
            ["render", "input.rdoc", "--output", "output.md"]);

        Assert.AreEqual((int)ExitCode.Success, exitCode);
        Assert.AreEqual("input.rdoc", renderedPath);
        Assert.AreEqual(string.Empty, console.Out.ToString());
        Assert.AreEqual(string.Empty, console.Error.ToString());
    }

    /// <summary>
    /// Verifies that unsupported rendering becomes a processing diagnostic.
    /// </summary>
    [TestMethod]
    public void Run_UnsupportedRendering_ReturnsProcessingFailure()
    {
        var console = new MemoryConsole();
        var application = CreateApplication(
            console,
            _ => throw new NotSupportedException(
                "Template rendering is not implemented in this phase."));

        var exitCode = application.Run(
            ["render", "input.rdoc", "--output", "output.md"]);

        Assert.AreEqual((int)ExitCode.ProcessingFailure, exitCode);
        Assert.AreEqual(
            "Error: Template rendering is not implemented in this phase." +
            Environment.NewLine,
            console.Error.ToString());
    }

    /// <summary>
    /// Verifies that source-located engine failures retain their diagnostics.
    /// </summary>
    [TestMethod]
    public void Run_DocumentFailure_ReturnsProcessingFailureWithLocation()
    {
        var console = new MemoryConsole();
        var application = CreateApplication(
            console,
            _ => throw new DocumentParseException(
                "Unable to read document.",
                new SourceLocation("input.rdoc", 0, 1, 1)));

        var exitCode = application.Run(
            ["render", "input.rdoc", "--output", "output.md"]);

        Assert.AreEqual((int)ExitCode.ProcessingFailure, exitCode);
        StringAssert.StartsWith(
            console.Error.ToString(),
            "Error: input.rdoc:1:1: Unable to read document.");
    }

    /// <summary>
    /// Creates an application around a captured console and engine callback.
    /// </summary>
    private static RDocApplication CreateApplication(
        MemoryConsole console,
        Func<string, string> renderPath) =>
        new(
            new CommandLineParser(),
            new StubRDocEngine(renderPath),
            new DiagnosticPresenter(),
            console);
}
