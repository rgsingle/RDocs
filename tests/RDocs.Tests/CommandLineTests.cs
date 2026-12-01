using System.Diagnostics;
using RDocs;

namespace RDocs.Tests;

/// <summary>Exercises CLI exit codes, diagnostics, and output safety.</summary>
[TestClass]
public sealed class CommandLineTests
{
    /// <summary>Displays help without performing processing.</summary>
    [TestMethod]
    public void HelpPrintsUsageAndSucceeds()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        Assert.AreEqual(0, CommandLine.Run(new[] { "--help" }, output, error));
        StringAssert.Contains(output.ToString(), "Usage:");
        Assert.AreEqual("", error.ToString());
        Assert.AreEqual(0, CommandLine.Run(new[] { "input.rdoc", "--help" }, output, error));
    }

    /// <summary>Resolves the default and explicit output paths.</summary>
    [TestMethod]
    public void ResolvePathsUsesDocumentSiblingOrCurrentDirectory()
    {
        string input = FixturePaths.Get("resolver", "docs", "example.rdoc");
        CommandLinePaths defaultPaths = CommandLine.ResolvePaths(input, null);
        Assert.AreEqual(input, defaultPaths.InputPath);
        Assert.AreEqual(Path.ChangeExtension(input, ".html"), defaultPaths.OutputPath);
        CommandLinePaths explicitPaths = CommandLine.ResolvePaths(input, "output.html");
        Assert.AreEqual(Path.GetFullPath("output.html"), explicitPaths.OutputPath);
    }

    /// <summary>Reports invalid arguments with the usage exit code.</summary>
    [TestMethod]
    [DataRow("")]
    [DataRow("--root")]
    [DataRow("-o")]
    [DataRow("a.rdoc b.rdoc")]
    [DataRow("a.rdoc -o out.html -o other.html")]
    public void InvalidArgumentsReturnUsageError(string arguments)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        Assert.AreEqual(2, CommandLine.Run(arguments.Split(' ', StringSplitOptions.RemoveEmptyEntries), output, error));
        StringAssert.Contains(error.ToString(), "Usage:");
    }

    /// <summary>Does not write output when rendering is unavailable.</summary>
    [TestMethod]
    public void ValidInputReportsRenderingUnavailableWithoutTouchingOutput()
    {
        string input = FixturePaths.Get("cli", "valid.rdoc");
        string target = Path.Combine(Path.GetTempPath(), $"rdocs-output-{Guid.NewGuid():N}.html");
        try
        {
            File.Copy(FixturePaths.Get("cli", "existing-output.txt"), target);
            byte[] expected = File.ReadAllBytes(target);
            using var output = new StringWriter();
            using var error = new StringWriter();
            Assert.AreEqual(1, CommandLine.Run(new[] { input, "-o", target }, output, error));
            StringAssert.Contains(error.ToString(), "Rendering is not implemented");
            CollectionAssert.AreEqual(expected, File.ReadAllBytes(target));
            Assert.IsFalse(File.Exists(Path.ChangeExtension(input, ".html")));
        }
        finally { File.Delete(target); }
    }

    /// <summary>Reports malformed documents and unreadable includes.</summary>
    [TestMethod]
    public void InvalidDocumentAndMissingIncludeReturnProcessingError()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        Assert.AreEqual(1, CommandLine.Run(new[] { FixturePaths.Get("headers", "missing-separator.rdoc") }, output, error));
        StringAssert.Contains(error.ToString(), "RDocs:");
        Assert.AreEqual(1, CommandLine.Run(new[] { FixturePaths.Get("cli", "missing-include.rdoc") }, output, error));
        Assert.AreEqual(1, CommandLine.Run(new[] { FixturePaths.Get("cli", "absolute-include.rdoc") }, output, error));
        StringAssert.Contains(error.ToString(), "Include path must be relative");
        StringAssert.Contains(error.ToString(), $"{FixturePaths.Get("cli", "absolute-include.rdoc")}(2,5)");
    }

    /// <summary>Checks the actual program entry point.</summary>
    [TestMethod]
    public void ProgramEntryPointExposesHelp()
    {
        var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add(typeof(Program).Assembly.Location);
        start.ArgumentList.Add("--help");
        using Process process = Process.Start(start)!;
        string output = process.StandardOutput.ReadToEnd();
        string error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        Assert.AreEqual(0, process.ExitCode, error);
        StringAssert.Contains(output, "Usage:");
    }
}
