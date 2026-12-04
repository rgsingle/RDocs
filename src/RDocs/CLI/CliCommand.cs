using System;

namespace RDocs.CLI;

/// <summary>
/// Describes a successfully parsed command-line operation.
/// </summary>
public sealed record CliCommand
{
    /// <summary>
    /// Initializes a command whose valid state is provided by a factory method.
    /// </summary>
    private CliCommand(
        CommandKind kind,
        string? inputPath,
        string? outputPath,
        string? helpTarget)
    {
        Kind = kind;
        InputPath = inputPath;
        OutputPath = outputPath;
        HelpTarget = helpTarget;
    }

    /// <summary>
    /// Gets the operation represented by the command.
    /// </summary>
    public CommandKind Kind { get; }

    /// <summary>
    /// Gets the source document path for a render command.
    /// </summary>
    public string? InputPath { get; }

    /// <summary>
    /// Gets the destination path reserved for future output support.
    /// </summary>
    public string? OutputPath { get; }

    /// <summary>
    /// Gets the command whose help should be displayed.
    /// </summary>
    public string? HelpTarget { get; }

    /// <summary>
    /// Creates a command that displays help.
    /// </summary>
    public static CliCommand Help(string? target = null) =>
        new(CommandKind.Help, null, null, target);

    /// <summary>
    /// Creates a command that renders an input document to an output path.
    /// </summary>
    public static CliCommand Render(string inputPath, string outputPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(inputPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);

        return new(CommandKind.Render, inputPath, outputPath, null);
    }
}
