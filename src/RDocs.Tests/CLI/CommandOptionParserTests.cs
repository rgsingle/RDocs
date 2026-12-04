using RDocs.CLI;

namespace RDocs.Tests.CLI;

/// <summary>
/// Verifies the reusable option parser independently of application commands.
/// </summary>
[TestClass]
public sealed class CommandOptionParserTests
{
    /// <summary>
    /// Verifies mixed options, inline values, and option terminators.
    /// </summary>
    [TestMethod]
    public void Parse_MixedOptionSyntax_ReturnsValuesAndPositionals()
    {
        var command = new CommandDefinition(
            "sample",
            "Sample command.",
            options:
            [
                new("--output", "Output path.", true, "-o"),
                new("--force", "Force processing.", false, "-f")
            ]);

        var result = new CommandOptionParser().Parse(
            command,
            ["input.rdoc", "--output=out.md", "-f", "--", "--literal"]);

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual("out.md", result.Values["--output"]);
        Assert.IsTrue(result.Values.ContainsKey("--force"));
        CollectionAssert.AreEqual(
            new[] { "input.rdoc", "--literal" },
            result.PositionalArguments.ToArray());
    }

    /// <summary>
    /// Verifies that repeated reusable options are rejected deterministically.
    /// </summary>
    [TestMethod]
    public void Parse_DuplicateOption_ReturnsFailure()
    {
        var command = new CommandDefinition(
            "sample",
            "Sample command.",
            options: [new("--output", "Output path.", true, "-o")]);

        var result = new CommandOptionParser().Parse(
            command,
            ["--output=one.md", "-o", "two.md"]);

        Assert.IsFalse(result.IsSuccess);
        Assert.AreEqual(
            "Option '--output' may only be specified once.",
            result.Error);
    }
}
