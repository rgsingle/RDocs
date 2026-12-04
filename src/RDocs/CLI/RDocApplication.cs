using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Security;
using System.Text;
using RDocs.Core;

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

        return Render(command);
    }

    /// <summary>
    /// Loads, renders, and writes one parsed render command.
    /// </summary>
    private int Render(CliCommand command)
    {
        string rendered;
        try
        {
            var inputPath = Path.GetFullPath(command.InputPath!);
            var document = new RDocDocument(inputPath);
            var overrides = new ReadOnlyDictionary<string, object?>(
                new Dictionary<string, object?>());
            rendered = new RDocRenderer(document, overrides).Render();
        }
        catch (Exception exception) when (
            exception is RDocException or IOException or UnauthorizedAccessException or
                ArgumentException or NotSupportedException or SecurityException)
        {
            _diagnostics.WriteProcessingError(
                _console,
                $"Unable to load or render input '{command.InputPath}': {exception.Message}");
            return (int)ExitCode.ProcessingFailure;
        }

        return WriteOutput(command.OutputPath!, rendered);
    }

    /// <summary>
    /// Writes rendered content through a same-directory temporary file without replacing existing output.
    /// </summary>
    private int WriteOutput(string outputPath, string content)
    {
        string? temporaryPath = null;
        string? fullOutputPath = null;
        try
        {
            fullOutputPath = Path.GetFullPath(outputPath);
            var outputDirectory = Path.GetDirectoryName(fullOutputPath)!;
            temporaryPath = Path.Combine(
                outputDirectory,
                $".{Path.GetFileName(fullOutputPath)}.{Guid.NewGuid():N}.tmp");

            using (var stream = new FileStream(
                temporaryPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None))
            using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
            {
                writer.Write(content);
            }

            File.Move(temporaryPath, fullOutputPath);
            return (int)ExitCode.Success;
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or ArgumentException or
                NotSupportedException or SecurityException)
        {
            var message = fullOutputPath is not null &&
                (File.Exists(fullOutputPath) || Directory.Exists(fullOutputPath))
                ? $"Output path '{fullOutputPath}' already exists; existing files are not overwritten."
                : $"Unable to write output '{outputPath}': {exception.Message}";

            if (temporaryPath is not null)
            {
                try
                {
                    File.Delete(temporaryPath);
                }
                catch (Exception cleanupException) when (
                    cleanupException is IOException or UnauthorizedAccessException or
                        ArgumentException or NotSupportedException or SecurityException)
                {
                    message += $" Temporary output cleanup also failed: {cleanupException.Message}";
                }
            }

            _diagnostics.WriteProcessingError(_console, message);
            return (int)ExitCode.ProcessingFailure;
        }
    }
}
