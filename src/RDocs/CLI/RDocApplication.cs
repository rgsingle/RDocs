using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Security;
using System.Text;
using RDocs.Core;
using RDocs.Core.SiteGenerator;

namespace RDocs.CLI
{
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
        public RDocApplication(CommandLineParser parser, DiagnosticPresenter diagnostics, IConsole console)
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

            return command.Kind switch
            {
                CommandKind.Render => Render(command),
                CommandKind.Build => Build(command),
                CommandKind.Generate => GenerateSite(command),
                _ => throw new InvalidOperationException($"Unsupported command kind '{command.Kind}'.")
            };
        }

        /// <summary>
        /// Generates the configured site and reports processing errors.
        /// </summary>
        private int GenerateSite(CliCommand command)
        {
            try
            {
                var configuration = SiteConfigurationLoader.Load(command.ProjectFilePath!, command.InputPath!, command.TemplateDirectory!, command.OutputPath!);
                new SiteGenerator(configuration).Generate();
                return (int)ExitCode.Success;
            }
            catch (Exception exception) when (
                exception is RDocException or InvalidDataException or IOException or UnauthorizedAccessException or
                    ArgumentException or NotSupportedException or SecurityException or FormatException)
            {
                _diagnostics.WriteProcessingError(_console, $"Unable to generate site: {exception.Message}");
                return (int)ExitCode.ProcessingFailure;
            }
        }

        /// <summary>
        /// Loads, renders, and writes one parsed render command.
        /// </summary>
        private int Render(CliCommand command)
        {
            var overrides = new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>());
            if (!TryRenderInput(command.InputPath!, overrides, out var rendered))
                return (int)ExitCode.ProcessingFailure;

            return WriteOutput(command.OutputPath!, rendered);
        }

        /// <summary>
        /// Loads and renders every project entry before publishing any output.
        /// </summary>
        private int Build(CliCommand command)
        {
            BuildProject project;
            try
            {
                project = BuildProject.Load(command.ProjectFilePath!);
            }
            catch (Exception exception) when (
                exception is IOException or InvalidDataException or RDocException or
                    UnauthorizedAccessException or ArgumentException or NotSupportedException or SecurityException)
            {
                _diagnostics.WriteProcessingError(
                    _console,
                    $"Unable to load build project '{command.ProjectFilePath}': {exception.Message}");
                return (int)ExitCode.ProcessingFailure;
            }

            var outputs = new List<(string Path, string Content)>();
            foreach (var entry in project.Documents)
            {
                if (!TryRenderInput(entry.InputPath, project.Data, out var rendered))
                    return (int)ExitCode.ProcessingFailure;
                outputs.Add((entry.OutputPath, rendered));
            }

            return WriteBuildOutputs(project.OutputDirectory, outputs);
        }

        /// <summary>
        /// Loads and renders one document, reporting input and template errors.
        /// </summary>
        private bool TryRenderInput(string inputPath, ReadOnlyDictionary<string, object?> overrides, out string rendered)
        {
            try
            {
                var document = new RDocDocument(Path.GetFullPath(inputPath));
                rendered = new RDocRenderer(document, overrides).Render();
                return true;
            }
            catch (Exception exception) when (
                exception is RDocException or IOException or UnauthorizedAccessException or
                    ArgumentException or NotSupportedException or SecurityException)
            {
                _diagnostics.WriteProcessingError(
                    _console,
                    $"Unable to load or render input '{inputPath}': {exception.Message}");
                rendered = string.Empty;
                return false;
            }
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

        /// <summary>
        /// Stages all build outputs before publishing them without overwriting existing files.
        /// </summary>
        private int WriteBuildOutputs(string outputDirectory, IReadOnlyList<(string Path, string Content)> outputs)
        {
            var staged = new List<(string TemporaryPath, string OutputPath)>();
            var published = new List<string>();
            try
            {
                Directory.CreateDirectory(outputDirectory);
                foreach (var output in outputs)
                {
                    if (File.Exists(output.Path) || Directory.Exists(output.Path))
                    {
                        throw new IOException(
                            $"Output path '{output.Path}' already exists; existing files are not overwritten.");
                    }
                }

                foreach (var output in outputs)
                {
                    var temporaryPath = Path.Combine(
                        outputDirectory,
                        $".rdocs-{Guid.NewGuid():N}.tmp");
                    staged.Add((temporaryPath, output.Path));
                    using var stream = new FileStream(
                        temporaryPath,
                        FileMode.CreateNew,
                        FileAccess.Write,
                        FileShare.None);
                    using var writer = new StreamWriter(stream, new UTF8Encoding(false));
                    writer.Write(output.Content);
                }

                foreach (var item in staged)
                {
                    File.Move(item.TemporaryPath, item.OutputPath);
                    published.Add(item.OutputPath);
                }

                return (int)ExitCode.Success;
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException or ArgumentException or
                    NotSupportedException or SecurityException)
            {
                var cleanupErrors = new List<string>();
                foreach (var outputPath in published.AsEnumerable().Reverse())
                    TryDelete(outputPath, cleanupErrors);
                foreach (var item in staged)
                    TryDelete(item.TemporaryPath, cleanupErrors);

                var message = $"Unable to publish build outputs in '{outputDirectory}': {exception.Message}";
                if (cleanupErrors.Count > 0)
                    message += $" Cleanup failed for: {string.Join("; ", cleanupErrors)}";
                _diagnostics.WriteProcessingError(_console, message);
                return (int)ExitCode.ProcessingFailure;
            }
        }

        /// <summary>
        /// Removes a staged or newly published file and records cleanup failures.
        /// </summary>
        private static void TryDelete(string path, ICollection<string> errors)
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException or ArgumentException or
                    NotSupportedException or SecurityException)
            {
                errors.Add($"'{path}': {exception.Message}");
            }
        }
    }
}
