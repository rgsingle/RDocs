using RDocs.Core;
using System;
using System.IO;

namespace RDocs.CLI;

/// <summary>
/// Coordinates argument parsing, engine execution, diagnostics, and exit routing.
/// </summary>
public sealed class RDocApplication
{
    private readonly CommandLineParser _parser;
    private readonly IRDocEngine _engine;
    private readonly DiagnosticPresenter _diagnostics;
    private readonly IConsole _console;

    /// <summary>
    /// Initializes an application with replaceable command-line and processing dependencies.
    /// </summary>
    public RDocApplication(
        CommandLineParser parser,
        IRDocEngine engine,
        DiagnosticPresenter diagnostics,
        IConsole console)
    {
        _parser = parser ?? throw new ArgumentNullException(nameof(parser));
        _engine = engine ?? throw new ArgumentNullException(nameof(engine));
        _diagnostics = diagnostics ?? throw new ArgumentNullException(nameof(diagnostics));
        _console = console ?? throw new ArgumentNullException(nameof(console));
    }

    /// <summary>
    /// Runs one application invocation and returns its conventional process exit code.
    /// </summary>
    public int Run(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);

        var result = _parser.Parse(args);
        if (!result.IsSuccess)
        {
            _diagnostics.WriteUsageError(
                _console,
                result.Error!,
                result.UsageCommand);
            return (int)ExitCode.UsageFailure;
        }

        var command = result.Command!;
        if (command.Kind == CommandKind.Help)
        {
            _diagnostics.WriteHelp(_console, command.HelpTarget);
            return (int)ExitCode.Success;
        }

        try
        {
            _ = _engine.RenderPath(command.InputPath!);
            return (int)ExitCode.Success;
        }
        catch (Exception exception) when (IsProcessingException(exception))
        {
            _diagnostics.WriteProcessingError(_console, exception.Message);
            return (int)ExitCode.ProcessingFailure;
        }
    }

    /// <summary>
    /// Determines whether an exception represents an expected processing failure.
    /// </summary>
    private static bool IsProcessingException(Exception exception) =>
        exception is RDocException or NotSupportedException or IOException or
            UnauthorizedAccessException;
}
