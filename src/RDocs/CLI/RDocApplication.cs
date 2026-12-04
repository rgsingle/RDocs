using System;

namespace RDocs.CLI;

/// <summary>
/// Coordinates argument parsing, diagnostics, and exit routing.
/// </summary>
public sealed class RDocApplication
{
    private readonly CommandLineParser _parser;
    private readonly DiagnosticPresenter _diagnostics;
    private readonly IConsole _console;

    /// <summary>
    /// Initializes an application with replaceable command-line and console dependencies.
    /// </summary>
    public RDocApplication(
        CommandLineParser parser,
        DiagnosticPresenter diagnostics,
        IConsole console)
    {
        _parser = parser ?? throw new ArgumentNullException(nameof(parser));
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

        _diagnostics.WriteProcessingError(_console, "Template rendering is not implemented.");
        return (int)ExitCode.ProcessingFailure;
    }
}
