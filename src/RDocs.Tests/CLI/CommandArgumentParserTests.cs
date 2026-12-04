using RDocs.CLI;

namespace RDocs.Tests.CLI;

/// <summary>
/// Verifies the reusable positional argument parser independently.
/// </summary>
[TestClass]
public sealed class CommandArgumentParserTests
{
    /// <summary>
    /// Verifies ordered required and optional positional argument mapping.
    /// </summary>
    [TestMethod]
    public void Parse_RequiredAndOptionalArguments_ReturnsNamedValues()
    {
        var command = new CommandDefinition(
            "sample",
            "Sample command.",
            arguments:
            [
                new("input", "Input path.", true),
                new("output", "Output path.", false)
            ]);

        var result = new CommandArgumentParser().Parse(
            command,
            ["input.rdoc"]);

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual("input.rdoc", result.Values["input"]);
        Assert.IsFalse(result.Values.ContainsKey("output"));
    }

    /// <summary>
    /// Verifies required argument arity diagnostics.
    /// </summary>
    [TestMethod]
    public void Parse_MissingRequiredArgument_ReturnsFailure()
    {
        var command = new CommandDefinition(
            "sample",
            "Sample command.",
            arguments: [new("input", "Input path.", true)]);

        var result = new CommandArgumentParser().Parse(command, []);

        Assert.IsFalse(result.IsSuccess);
        Assert.AreEqual(
            "Missing required argument '<input>'.",
            result.Error);
    }
}
