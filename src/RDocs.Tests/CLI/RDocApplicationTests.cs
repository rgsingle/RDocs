using RDocs.CLI;

namespace RDocs.Tests.CLI;

/// <summary>
/// Verifies application routing, diagnostics, and exit codes.
/// </summary>
[TestClass]
public sealed class RDocApplicationTests
{
    /// <summary>
    /// Verifies help succeeds and describes the render command.
    /// </summary>
    [TestMethod]
    public void Run_Help_ReturnsSuccessAndWritesHelp()
    {
        var console = new MemoryConsole();
        var application = CreateApplication(console);

        var exitCode = application.Run(["--help"]);

        Assert.AreEqual((int)ExitCode.Success, exitCode);
        StringAssert.Contains(console.Out.ToString(), "Usage: RDocs");
        StringAssert.Contains(console.Out.ToString(), "Render an RDoc document");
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
    /// Verifies every documented invocation form renders the same output.
    /// </summary>
    [TestMethod]
    [DataRow("positional")]
    [DataRow("--output")]
    [DataRow("--output=...")]
    [DataRow("-o")]
    [DataRow("legacy")]
    public void Run_Render_WritesRenderedOutput(string invocation)
    {
        var directory = Path.Combine(Path.GetTempPath(), $"RDocs-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var input = Path.Combine(directory, "input.rdoc");
        var output = Path.Combine(directory, "output.md");
        try
        {
            File.WriteAllText(input, "name: Ada\n---\nHello {{ name }}!");
            var console = new MemoryConsole();
            var application = CreateApplication(console);

            var exitCode = application.Run(CreateArguments(invocation, input, output));

            Assert.AreEqual((int)ExitCode.Success, exitCode);
            Assert.AreEqual("Hello Ada!", File.ReadAllText(output));
            Assert.AreEqual(string.Empty, console.Error.ToString());
            Assert.AreEqual(2, Directory.GetFiles(directory).Length);
        }
        finally
        {
            if (File.Exists(input))
                File.Delete(input);
            if (File.Exists(output))
                File.Delete(output);
            Directory.Delete(directory);
        }
    }

    /// <summary>
    /// Verifies a missing input fails without creating the requested output.
    /// </summary>
    [TestMethod]
    public void Run_MissingInput_ReturnsProcessingFailureWithoutOutput()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"RDocs-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var input = Path.Combine(directory, "missing.rdoc");
        var output = Path.Combine(directory, "output.md");
        try
        {
            var console = new MemoryConsole();
            var exitCode = CreateApplication(console).Run(["render", input, output]);

            Assert.AreEqual((int)ExitCode.ProcessingFailure, exitCode);
            StringAssert.Contains(console.Error.ToString(), "Unable to load or render input");
            Assert.IsFalse(File.Exists(output));
            Assert.AreEqual(0, Directory.GetFiles(directory).Length);
        }
        finally
        {
            Directory.Delete(directory);
        }
    }

    /// <summary>
    /// Verifies parse and render failures do not create output files.
    /// </summary>
    [TestMethod]
    [DataRow("invalid document")]
    [DataRow("---\n{{ missing }}")]
    public void Run_ParseOrRenderFailure_DoesNotCreateOutput(string source)
    {
        var directory = Path.Combine(Path.GetTempPath(), $"RDocs-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var input = Path.Combine(directory, "input.rdoc");
        var output = Path.Combine(directory, "output.md");
        try
        {
            File.WriteAllText(input, source);
            var console = new MemoryConsole();
            var exitCode = CreateApplication(console).Run(["render", input, output]);

            Assert.AreEqual((int)ExitCode.ProcessingFailure, exitCode);
            StringAssert.Contains(console.Error.ToString(), "Unable to load or render input");
            Assert.IsFalse(File.Exists(output));
            Assert.AreEqual(1, Directory.GetFiles(directory).Length);
        }
        finally
        {
            if (File.Exists(input))
                File.Delete(input);
            Directory.Delete(directory);
        }
    }

    /// <summary>
    /// Verifies an existing destination is preserved and not overwritten.
    /// </summary>
    [TestMethod]
    public void Run_ExistingOutput_ReturnsProcessingFailureWithoutOverwriting()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"RDocs-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var input = Path.Combine(directory, "input.rdoc");
        var output = Path.Combine(directory, "output.md");
        try
        {
            File.WriteAllText(input, "---\nRendered");
            File.WriteAllText(output, "existing");
            var console = new MemoryConsole();
            var exitCode = CreateApplication(console).Run(["render", input, output]);

            Assert.AreEqual((int)ExitCode.ProcessingFailure, exitCode);
            StringAssert.Contains(console.Error.ToString(), "already exists");
            Assert.AreEqual("existing", File.ReadAllText(output));
            Assert.AreEqual(2, Directory.GetFiles(directory).Length);
        }
        finally
        {
            if (File.Exists(input))
                File.Delete(input);
            if (File.Exists(output))
                File.Delete(output);
            Directory.Delete(directory);
        }
    }

    /// <summary>
    /// Verifies an unavailable output directory reports a processing failure.
    /// </summary>
    [TestMethod]
    public void Run_UnavailableOutputDirectory_ReturnsProcessingFailure()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"RDocs-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var input = Path.Combine(directory, "input.rdoc");
        var output = Path.Combine(directory, "missing", "output.md");
        try
        {
            File.WriteAllText(input, "---\nRendered");
            var console = new MemoryConsole();
            var exitCode = CreateApplication(console).Run(["render", input, output]);

            Assert.AreEqual((int)ExitCode.ProcessingFailure, exitCode);
            StringAssert.Contains(console.Error.ToString(), "Unable to write output");
            Assert.AreEqual(1, Directory.GetFiles(directory).Length);
        }
        finally
        {
            if (File.Exists(input))
                File.Delete(input);
            Directory.Delete(directory);
        }
    }

    /// <summary>
    /// Verifies the documented quick-start example renders through the CLI.
    /// </summary>
    [TestMethod]
    public void Run_DocumentedQuickStartExample_RendersYamlControlFlowAndInclude()
    {
        var input = Path.Combine(AppContext.BaseDirectory, "examples", "quick-start.rdoc");
        var directory = Path.Combine(Path.GetTempPath(), $"RDocs-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var output = Path.Combine(directory, "quick-start.md");
        try
        {
            var console = new MemoryConsole();
            var exitCode = CreateApplication(console).Run(["render", input, output]);

            Assert.AreEqual((int)ExitCode.Success, exitCode, console.Error.ToString());
            Assert.AreEqual(
                string.Join(
                    Environment.NewLine,
                    "# Project Notes",
                    "",
                    "Simple source. Structured documents.",
                    "",
                    "Status: published.",
                    "",
                    "- Step 1",
                    "- Step 2",
                    "- Step 3",
                    "",
                    "*Generated with RDocs: Project Notes*",
                    ""),
                File.ReadAllText(output));
            var bytes = File.ReadAllBytes(output);
            Assert.IsFalse(
                bytes.Length >= 3 &&
                bytes[0] == 0xEF &&
                bytes[1] == 0xBB &&
                bytes[2] == 0xBF,
                "CLI output should be UTF-8 without a byte-order mark.");
        }
        finally
        {
            if (File.Exists(output))
                File.Delete(output);
            Directory.Delete(directory);
        }
    }

    /// <summary>
    /// Builds arguments for each supported CLI invocation form.
    /// </summary>
    private static string[] CreateArguments(
        string invocation,
        string input,
        string output) =>
        invocation switch
        {
            "positional" => ["render", input, output],
            "--output" => ["render", input, "--output", output],
            "--output=..." => ["render", input, $"--output={output}"],
            "-o" => ["render", input, "-o", output],
            "legacy" => [input, output],
            _ => throw new ArgumentOutOfRangeException(nameof(invocation))
        };

    /// <summary>
    /// Creates an application around a captured console.
    /// </summary>
    private static RDocApplication CreateApplication(MemoryConsole console) =>
        new(new CommandLineParser(), new DiagnosticPresenter(), console);
}
