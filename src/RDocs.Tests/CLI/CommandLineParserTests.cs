using RDocs.CLI;

namespace RDocs.Tests.CLI;

/// <summary>
/// Verifies dotnet-style command routing and the compatibility CLI contract.
/// </summary>
[TestClass]
public sealed class CommandLineParserTests
{
    private readonly CommandLineParser _parser = new();

    /// <summary>
    /// Verifies that the render subcommand accepts documented positional paths.
    /// </summary>
    [TestMethod]
    public void Parse_RenderCommandWithPaths_ReturnsRenderCommand()
    {
        var result = _parser.Parse(
            ["render", "input.rdoc", "output.md"]);

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(CommandKind.Render, result.Command!.Kind);
        Assert.AreEqual("input.rdoc", result.Command.InputPath);
        Assert.AreEqual("output.md", result.Command.OutputPath);
    }

    /// <summary>
    /// Verifies compatibility with the README's original two-path invocation.
    /// </summary>
    [TestMethod]
    public void Parse_LegacyPaths_ReturnsRenderCommand()
    {
        var result = _parser.Parse(["input.rdoc", "output.md"]);

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual("input.rdoc", result.Command!.InputPath);
        Assert.AreEqual("output.md", result.Command.OutputPath);
    }

    /// <summary>
    /// Verifies the build command retains its project-file argument.
    /// </summary>
    [TestMethod]
    public void Parse_BuildProject_ReturnsBuildCommand()
    {
        var result = _parser.Parse(["build", "docs/build.yaml"]);

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(CommandKind.Build, result.Command!.Kind);
        Assert.AreEqual("docs/build.yaml", result.Command.ProjectFilePath);
    }

    /// <summary>Parses live build arguments and exposes command-specific help.</summary>
    [TestMethod]
    public void Parse_BuildLive_HandlesOptionsAndHelp()
    {
        var result = _parser.Parse(["build-live", "project.yaml", "--line-endings", "crlf"]);
        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(CommandKind.BuildLive, result.Command!.Kind);
        Assert.AreEqual("project.yaml", result.Command.ProjectFilePath);
        Assert.AreEqual(LineEndingMode.CrLf, result.Command.LineEndings);
        Assert.AreEqual("build-live", _parser.Parse(["build-live", "--help"]).Command!.HelpTarget);
        Assert.AreEqual("build-live", _parser.Parse(["help", "build-live"]).Command!.HelpTarget);
        Assert.IsFalse(_parser.Parse(["build-live"]).IsSuccess);
        Assert.IsFalse(_parser.Parse(["build-live", "project.yaml", "--line-endings", "bad"]).IsSuccess);
    }

    /// <summary>Parses optional output line endings for both render and build commands.</summary>
    [TestMethod]
    [DataRow("lf", LineEndingMode.Lf)]
    [DataRow("CRLF", LineEndingMode.CrLf)]
    public void Parse_LineEndings_SelectsRequestedFormat(string value, LineEndingMode expected)
    {
        var render = _parser.Parse(["render", "input.rdoc", "output.html", "--line-endings", value]);
        var legacy = _parser.Parse(["input.rdoc", "output.md", $"--line-endings={value}"]);
        var build = _parser.Parse(["build", "project.yaml", "--line-endings", value]);
        Assert.IsTrue(render.IsSuccess);
        Assert.IsTrue(legacy.IsSuccess);
        Assert.IsTrue(build.IsSuccess);
        Assert.AreEqual(expected, render.Command!.LineEndings);
        Assert.AreEqual(expected, legacy.Command!.LineEndings);
        Assert.AreEqual(expected, build.Command!.LineEndings);
        Assert.IsNull(_parser.Parse(["build", "project.yaml"]).Command!.LineEndings);
        Assert.IsFalse(_parser.Parse(["init", "project", "--line-endings", value]).IsSuccess);
    }

    /// <summary>Rejects missing, invalid, and duplicate line-ending options as usage errors.</summary>
    [TestMethod]
    [DataRow("render")]
    [DataRow("build")]
    public void Parse_LineEndings_RejectsInvalidValues(string command)
    {
        string[] prefix = command == "render" ? ["render", "input.rdoc", "output.md"] : ["build", "project.yaml"];
        foreach (string[] suffix in new[]
        {
            new[] { "--line-endings" },
            new[] { "--line-endings=" },
            new[] { "--line-endings", "native" },
            new[] { "--line-endings", "lf", "--line-endings", "crlf" }
        })
        {
            var result = _parser.Parse(prefix.Concat(suffix).ToArray());
            Assert.IsFalse(result.IsSuccess);
            Assert.AreEqual(command, result.UsageCommand);
            StringAssert.Contains(result.Error!, "--line-endings");
        }
    }

    /// <summary>Parses the --clean option for build and build-live commands.</summary>
    [TestMethod]
    public void Parse_BuildClean_HandlesOption()
    {
        var build = _parser.Parse(["build", "project.yaml", "--clean"]);
        Assert.IsTrue(build.IsSuccess);
        Assert.AreEqual(CommandKind.Build, build.Command!.Kind);
        Assert.IsTrue(build.Command.Clean);

        var buildLive = _parser.Parse(["build-live", "project.yaml", "--clean"]);
        Assert.IsTrue(buildLive.IsSuccess);
        Assert.AreEqual(CommandKind.BuildLive, buildLive.Command!.Kind);
        Assert.IsTrue(buildLive.Command.Clean);

        var buildNoClean = _parser.Parse(["build", "project.yaml"]);
        Assert.IsTrue(buildNoClean.IsSuccess);
        Assert.IsFalse(buildNoClean.Command!.Clean);
    }

    /// <summary>Combines --clean with other build options.</summary>
    [TestMethod]
    public void Parse_BuildClean_CombinesWithOtherOptions()
    {
        var result = _parser.Parse(["build", "project.yaml", "--clean", "--line-endings", "lf"]);
        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(CommandKind.Build, result.Command!.Kind);
        Assert.IsTrue(result.Command.Clean);
        Assert.AreEqual(LineEndingMode.Lf, result.Command.LineEndings);
    }

    /// <summary>Rejects --clean on commands that don't support it.</summary>
    [TestMethod]
    public void Parse_CleanOnUnsupportedCommand_ReturnsFailure()
    {
        var result = _parser.Parse(["render", "input.rdoc", "output.md", "--clean"]);
        Assert.IsFalse(result.IsSuccess);
        StringAssert.Contains(result.Error!, "--clean");
    }

    /// <summary>
    /// Accepts omitted HTML templates and preserves an explicitly supplied path.
    /// </summary>
    [TestMethod]
    [DataRow("output.html")]
    [DataRow("output.HTML")]
    public void Parse_HtmlRender_TemplatesAreOptional(string output)
    {
        var missing = _parser.Parse(["render", "input.rdoc", output]);
        Assert.IsTrue(missing.IsSuccess);
        Assert.IsNull(missing.Command!.TemplateDirectory);

        var supplied = _parser.Parse(["render", "input.rdoc", output, "--templates", "templates"]);
        Assert.IsTrue(supplied.IsSuccess);
        Assert.AreEqual("templates", supplied.Command!.TemplateDirectory);
    }

    /// <summary>
    /// Leaves non-HTML extensions as raw render outputs without requiring templates.
    /// </summary>
    [TestMethod]
    [DataRow("output.htm")]
    [DataRow("output")]
    [DataRow("output.md")]
    public void Parse_RawRender_DoesNotRequireTemplates(string output)
    {
        Assert.IsTrue(_parser.Parse(["render", "input.rdoc", output]).IsSuccess);
    }

    /// <summary>
    /// Verifies that output can be supplied through long, short, or inline options.
    /// </summary>
    [TestMethod]
    [DataRow("--output", "output.md")]
    [DataRow("-o", "output.md")]
    [DataRow("--output=output.md", null)]
    public void Parse_RenderOutputOption_ReturnsRenderCommand(string option, string? value)
    {
        var arguments = value is null
            ? new[] { "render", "input.rdoc", option }
            : new[] { "render", "input.rdoc", option, value };

        var result = _parser.Parse(arguments);

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual("output.md", result.Command!.OutputPath);
    }

    /// <summary>
    /// Verifies root, command, and help-subcommand routes.
    /// </summary>
    [TestMethod]
    [DataRow("--help", null)]
    [DataRow("-h", null)]
    [DataRow("help", null)]
    [DataRow("render --help", "render")]
    [DataRow("build --help", "build")]
    [DataRow("help render", "render")]
    [DataRow("help build", "build")]
    public void Parse_HelpRoutes_ReturnsHelpCommand(string commandLine, string? target)
    {
        var result = _parser.Parse(commandLine.Split(' '));

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(CommandKind.Help, result.Command!.Kind);
        Assert.AreEqual(target, result.Command.HelpTarget);
    }

    /// <summary>
    /// Verifies deterministic required command and argument diagnostics.
    /// </summary>
    [TestMethod]
    [DataRow(
        new string[0],
        "A command is required.")]
    [DataRow(
        new[] { "render" },
        "Missing required argument '<input>'.")]
    [DataRow(
        new[] { "render", "input.rdoc" },
        "Missing required argument '<output>' or option '--output'.")]
    public void Parse_MissingValues_ReturnsUsageFailure(string[] arguments, string expected)
    {
        var result = _parser.Parse(arguments);

        Assert.IsFalse(result.IsSuccess);
        Assert.AreEqual(expected, result.Error);
    }

    /// <summary>
    /// Verifies that command, option, and argument shape errors are rejected.
    /// </summary>
    [TestMethod]
    [DataRow(
        new[] { "unknown" },
        "Unknown command 'unknown'.")]
    [DataRow(
        new[] { "help", "unknown" },
        "Unknown command 'unknown'.")]
    [DataRow(
        new[] { "generate", "project.yaml", "source", "templates", "output" },
        "Unknown command 'generate'.")]
    [DataRow(
        new[] { "help", "generate" },
        "Unknown command 'generate'.")]
    [DataRow(
        new[] { "render", "--unknown" },
        "Unknown option '--unknown'.")]
    [DataRow(
        new[] { "render", "input.rdoc", "--output" },
        "Option '--output' requires a value.")]
    [DataRow(
        new[] { "render", "input.rdoc", "--output=" },
        "Option '--output' requires a value.")]
    [DataRow(
        new[] { "render", "--help=true" },
        "Option '--help' does not accept a value.")]
    [DataRow(
        new[]
        {
            "render",
            "input.rdoc",
            "output.md",
            "--output=other.md"
        },
        "The output path cannot be supplied both positionally and with '--output'.")]
    [DataRow(
        new[]
        {
            "render",
            "input.rdoc",
            "output.md",
            "extra"
        },
        "Unexpected argument 'extra'.")]
    [DataRow(
        new[] { "build" },
        "Missing required argument '<project-file>'.")]
    [DataRow(
        new[] { "build", "project.yaml", "extra" },
        "Unexpected argument 'extra'.")]
    [DataRow(
        new[] { "render", "input.txt", "output.md" },
        "Input path 'input.txt' must use the .rdoc extension.")]
    public void Parse_InvalidCommandLine_ReturnsUsageFailure(string[] arguments, string expected)
    {
        var result = _parser.Parse(arguments);

        Assert.IsFalse(result.IsSuccess);
        Assert.AreEqual(expected, result.Error);
    }
}
