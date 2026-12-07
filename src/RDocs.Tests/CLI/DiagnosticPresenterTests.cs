using RDocs.CLI;
using System;

namespace RDocs.Tests.CLI;

/// <summary>
/// Verifies deterministic command-line diagnostic formatting.
/// </summary>
[TestClass]
public sealed class DiagnosticPresenterTests
{
    /// <summary>
    /// Verifies that help is written to standard output in a stable format.
    /// </summary>
    [TestMethod]
    public void WriteHelp_WritesExpectedText()
    {
        var console = new MemoryConsole();

        new DiagnosticPresenter().WriteHelp(console);

        var help = console.Out.ToString();
        StringAssert.StartsWith(
            help,
            "Usage: RDocs <command> [arguments] [options]");
        StringAssert.Contains(help, "Commands:");
        StringAssert.Contains(help, "render");
        StringAssert.Contains(help, "build");
        Assert.IsFalse(help.Contains("generate", StringComparison.OrdinalIgnoreCase));
        StringAssert.Contains(help, "help");
        StringAssert.Contains(help, "Compatibility usage:");
        Assert.AreEqual(string.Empty, console.Error.ToString());
    }

    /// <summary>
    /// Verifies that subcommand help presents its arguments and options.
    /// </summary>
    [TestMethod]
    public void WriteHelp_RenderCommand_WritesCommandContract()
    {
        var console = new MemoryConsole();

        new DiagnosticPresenter().WriteHelp(console, "render");

        var help = console.Out.ToString();
        StringAssert.StartsWith(
            help,
            "Usage: RDocs render <input> [output] [options]");
        StringAssert.Contains(help, "-o, --output <value>");
        StringAssert.Contains(help, "--templates <value>");
        StringAssert.Contains(help, "missing files use the built-in kit");
        StringAssert.Contains(help, "--line-endings <value>");
        StringAssert.Contains(help, "--line-endings <value> Normalize");
        StringAssert.Contains(help, "-h, --help");
    }

    /// <summary>Shows the line-ending option in project build help.</summary>
    [TestMethod]
    public void WriteHelp_BuildCommand_ShowsLineEndings()
    {
        var console = new MemoryConsole();
        new DiagnosticPresenter().WriteHelp(console, "build");
        StringAssert.Contains(console.Out.ToString(), "--line-endings <value>");
        StringAssert.Contains(console.Out.ToString(), "--line-endings <value> Normalize");
    }

    /// <summary>
    /// Verifies that processing diagnostics do not include usage noise.
    /// </summary>
    [TestMethod]
    public void WriteProcessingError_WritesOnlyError()
    {
        var console = new MemoryConsole();

        new DiagnosticPresenter().WriteProcessingError(console, "render failed");

        Assert.AreEqual(
            "Error: render failed" + Environment.NewLine,
            console.Error.ToString());
    }
}
