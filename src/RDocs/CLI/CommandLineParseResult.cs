using System;

namespace RDocs.CLI;

/// <summary>
/// Represents either a parsed command or a deterministic usage diagnostic.
/// </summary>
public sealed record CommandLineParseResult
{
    /// <summary>
    /// Initializes a result with either a command or an error.
    /// </summary>
    private CommandLineParseResult(
        CliCommand? command,
        string? error,
        string? usageCommand)
    {
        Command = command;
        Error = error;
        UsageCommand = usageCommand;
    }

    /// <summary>
    /// Gets the parsed command when parsing succeeded.
    /// </summary>
    public CliCommand? Command { get; }

    /// <summary>
    /// Gets the usage error when parsing failed.
    /// </summary>
    public string? Error { get; }

    /// <summary>
    /// Gets the command whose usage should accompany an error.
    /// </summary>
    public string? UsageCommand { get; }

    /// <summary>
    /// Gets whether the command line was parsed successfully.
    /// </summary>
    public bool IsSuccess => Error is null;

    /// <summary>
    /// Creates a successful parse result.
    /// </summary>
    public static CommandLineParseResult Success(CliCommand command) =>
        new(
            command ?? throw new ArgumentNullException(nameof(command)),
            null,
            null);

    /// <summary>
    /// Creates a failed parse result.
    /// </summary>
    public static CommandLineParseResult Failure(
        string error,
        string? usageCommand = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(error);
        return new(null, error, usageCommand);
    }
}
