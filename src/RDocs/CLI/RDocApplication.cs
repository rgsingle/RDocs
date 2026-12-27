using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Security;
using System.Text;
using System.Threading;
using RDocs.Core;
using RDocs.Core.Projects;
using RDocs.Core.Rendering.HTML;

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
                CommandKind.BuildLive => BuildLive(command),
                CommandKind.Init => Init(command),
                _ => throw new InvalidOperationException($"Unsupported command kind '{command.Kind}'.")
            };
        }

        /// <summary>Builds continuously until the user interrupts the process.</summary>
        private int BuildLive(CliCommand command)
        {
            using var cancellation = new CancellationTokenSource();
            ConsoleCancelEventHandler handler = (_, args) =>
            {
                args.Cancel = true;
                cancellation.Cancel();
            };
            Console.CancelKeyPress += handler;
            try
            {
                new LiveProjectBuilder(command.ProjectFilePath!, command.LineEndings, _console, command.Clean).Run(cancellation.Token);
                return (int)ExitCode.Success;
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException or ArgumentException or
                    NotSupportedException or SecurityException)
            {
                _diagnostics.WriteProcessingError(_console, $"Unable to start live build: {exception.Message}");
                return (int)ExitCode.ProcessingFailure;
            }
            finally
            {
                Console.CancelKeyPress -= handler;
            }
        }

        /// <summary>Creates a runnable project without replacing existing content.</summary>
        private int Init(CliCommand command)
        {
            try
            {
                string path = ProjectInitializer.Create(command.ProjectDirectory!);
                _console.Out.WriteLine($"Created project: {path}");
                return (int)ExitCode.Success;
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException or ArgumentException or
                    NotSupportedException or SecurityException)
            {
                string message = $"Unable to initialize project '{command.ProjectDirectory}': {exception.Message}";
                if (exception.Data["RDocs.InitPartialTarget"] is string partial)
                    message += $" Some project files were created in '{partial}' and remain in place.";
                if (exception.Data["RDocs.InitCleanupError"] is Exception cleanup)
                    message += $" Staging cleanup also failed: {cleanup.Message}";
                _diagnostics.WriteProcessingError(_console, message);
                return (int)ExitCode.ProcessingFailure;
            }
        }

        /// <summary>
        /// Loads, renders, and writes one parsed render command.
        /// </summary>
        private int Render(CliCommand command)
        {
            var overrides = new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>());
            if (!TryRenderInput(command.InputPath!, command.OutputPath!, command.TemplateDirectory, overrides, out var rendered))
                return (int)ExitCode.ProcessingFailure;

            bool publishAssets = string.Equals(Path.GetExtension(command.OutputPath), ".html", StringComparison.OrdinalIgnoreCase) &&
                (command.TemplateDirectory is null || !File.Exists(Path.Combine(command.TemplateDirectory, "page.html")));
            return WriteOutput(command.OutputPath!, LineEndingConverter.Convert(rendered, command.LineEndings),
                publishAssets, command.TemplateDirectory);
        }

        /// <summary>
        /// Builds and publishes the declared project outputs.
        /// </summary>
        private int Build(CliCommand command)
        {
            RDocProject project;
            try
            {
                project = RDocProject.Load(command.ProjectFilePath!);
            }
            catch (Exception exception) when (
                exception is IOException or InvalidDataException or RDocException or
                    UnauthorizedAccessException or ArgumentException or NotSupportedException or SecurityException or FormatException)
            {
                _diagnostics.WriteProcessingError(
                    _console,
                    $"Project load stage failed for '{command.ProjectFilePath}': {exception.Message}");
                _console.Error.WriteLine("Project load failed; output root and document and asset totals are unknown. No outputs were published.");
                return (int)ExitCode.ProcessingFailure;
            }
            _console.Out.WriteLine($"Building project: {project.ProjectPath}");
            _console.Out.WriteLine($"Output root: {project.OutputDirectory}");
            if (command.Clean)
            {
                _console.Out.WriteLine($"Cleaning output directory: {project.OutputDirectory}");
                try
                {
                    if (Directory.Exists(project.OutputDirectory))
                    {
                        Directory.Delete(project.OutputDirectory, recursive: true);
                    }
                }
                catch (Exception exception) when (
                    exception is IOException or UnauthorizedAccessException or ArgumentException or
                        NotSupportedException or SecurityException)
                {
                    _diagnostics.WriteProcessingError(
                        _console,
                        $"Failed to clean output directory '{project.OutputDirectory}': {exception.Message}");
                    return (int)ExitCode.ProcessingFailure;
                }
            }
            int exitCode = (int)ExitCode.Success;
            Exception? primaryFailure = null;
            try
            {
                try
                {
                    project.Render((operation, source, destination, mode) =>
                    {
                        string selectedMode = mode is null ? string.Empty : $" [{mode}]";
                        _console.Out.WriteLine($"  {operation}: {source} -> {destination}{selectedMode}");
                    }, command.LineEndings is null ? null : rendered => LineEndingConverter.Convert(rendered, command.LineEndings));
                }
                catch (RDocProjectBuildException exception)
                {
                    primaryFailure = exception;
                    exitCode = (int)ExitCode.ProcessingFailure;
                    WriteBuildStageError("Render", exception);
                }

                if (primaryFailure is null)
                {
                    try
                    {
                        project.Build((operation, source, destination, mode) =>
                        {
                            string selectedMode = mode is null ? string.Empty : $" [{mode}]";
                            _console.Out.WriteLine($"  {operation}: {source} -> {destination}{selectedMode}");
                        });
                    }
                    catch (RDocProjectBuildException exception)
                    {
                        primaryFailure = exception;
                        exitCode = (int)ExitCode.ProcessingFailure;
                        WriteBuildStageError("Build", exception);
                    }
                }
            }
            catch (Exception exception)
            {
                primaryFailure = exception;
                throw;
            }
            finally
            {
                string? temporaryDirectory = project.TemporaryDirectory;
                try
                {
                    project.Dispose();
                }
                catch (Exception cleanupException)
                {
                    string label = primaryFailure is null ? "Error: Temporary render cleanup failed" : "  Temporary render cleanup also failed";
                    _console.Error.WriteLine($"{label}: {temporaryDirectory}: {cleanupException.Message}");
                    _console.Error.WriteLine("  The temporary render directory may remain; inspect it before removing it.");
                    if (primaryFailure is not null)
                        primaryFailure.Data["RDocs.DisposeCleanupError"] = cleanupException;
                    exitCode = (int)ExitCode.ProcessingFailure;
                }
            }
            return exitCode;
        }

        /// <summary>Writes a stage-specific project processing error and any temporary cleanup failure.</summary>
        private void WriteBuildStageError(string stage, RDocProjectBuildException exception)
        {
            string mode = string.Equals(Path.GetExtension(exception.Destination), ".html", StringComparison.OrdinalIgnoreCase)
                ? " [HTML]"
                : string.Empty;
            _console.Error.WriteLine($"Error: Project {stage.ToLowerInvariant()} stage failed during {exception.Stage}: {exception.InputPath} -> {exception.Destination}{mode}");
            _console.Error.WriteLine($"  Cause: {exception.InnerException!.Message}");
            Exception? cleanupError = exception.CleanupError ?? exception.Data["RDocs.CleanupError"] as Exception;
            string? temporaryPath = exception.TemporaryPath ?? exception.Data["RDocs.TemporaryPath"] as string;
            if (cleanupError is not null)
            {
                if (string.Equals(exception.Stage, "document render", StringComparison.Ordinal) ||
                    string.Equals(exception.Stage, "temporary render cleanup", StringComparison.Ordinal))
                {
                    string label = ReferenceEquals(cleanupError, exception.InnerException) ? "failed" : "also failed";
                    _console.Error.WriteLine($"  Temporary render cleanup {label}: {temporaryPath}: {cleanupError.Message}");
                    _console.Error.WriteLine("  The temporary render directory may remain; inspect it before removing it.");
                }
                else
                {
                    _console.Error.WriteLine($"  Temporary output cleanup also failed: {temporaryPath}: {cleanupError.Message}");
                    _console.Error.WriteLine("  The temporary file may remain; inspect it before removing it.");
                }
            }
            if (exception.Data["RDocs.RenderCleanupError"] is Exception renderCleanup)
            {
                _console.Error.WriteLine($"  Temporary render cleanup also failed: {exception.Data["RDocs.RenderTemporaryPath"]}: {renderCleanup.Message}");
                _console.Error.WriteLine("  The temporary render directory may remain; inspect it before removing it.");
            }
            if (string.Equals(stage, "Render", StringComparison.Ordinal))
                _console.Error.WriteLine("  Render stopped; later documents were not rendered. No final outputs were published.");
            else if (string.Equals(exception.Stage, "temporary render cleanup", StringComparison.Ordinal))
                _console.Error.WriteLine("  All output operations completed before temporary render cleanup failed.");
            else
                _console.Error.WriteLine("  Build stopped; remaining operations were not attempted. Earlier completed outputs and directories remain; the failed destination's state may be unknown.");
        }

        /// <summary>
        /// Loads and renders one document, reporting input and template errors.
        /// </summary>
        private bool TryRenderInput(
            string inputPath,
            string outputPath,
            string? templateDirectory,
            ReadOnlyDictionary<string, object?> overrides,
            out string rendered
        )
        {
            try
            {
                var renderer = new RDocRenderer(new RDocDocument(Path.GetFullPath(inputPath)), overrides);
                rendered = string.Equals(Path.GetExtension(outputPath), ".html", StringComparison.OrdinalIgnoreCase)
                    ? renderer.RenderHTML(templateDirectory)
                    : renderer.RenderMarkdown();
                return true;
            }
            catch (Exception exception) when (
                exception is RDocException or InvalidDataException or IOException or UnauthorizedAccessException or
                    ArgumentException or NotSupportedException or SecurityException or FormatException)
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
        private int WriteOutput(string outputPath, string content, bool publishAssets, string? templateDirectory)
        {
            string? temporaryPath = null;
            string? fullOutputPath = null;
            try
            {
                fullOutputPath = Path.GetFullPath(outputPath);
                var outputDirectory = Path.GetDirectoryName(fullOutputPath)!;
                if (Directory.Exists(fullOutputPath))
                    throw new IOException($"Output path '{fullOutputPath}' already exists as a directory.");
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

                if (publishAssets)
                {
                    PublishAsset(Path.Combine(outputDirectory, "style.css"), templateDirectory, "stylesheet");
                    PublishAsset(Path.Combine(outputDirectory, "rdocs.js"), templateDirectory, "script");
                }
                File.Move(temporaryPath, fullOutputPath, overwrite: true);
                return (int)ExitCode.Success;
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException or ArgumentException or
                    NotSupportedException or SecurityException)
            {
                var message = fullOutputPath is not null &&
                    Directory.Exists(fullOutputPath)
                    ? $"Output path '{fullOutputPath}' already exists as a directory."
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

        /// <summary>Publishes a selected default asset atomically without replacing an existing file.</summary>
        private static void PublishAsset(string path, string? templateDirectory, string role)
        {
            if (File.Exists(path))
                return;
            string? temporaryPath = null;
            Exception? failure = null;
            try
            {
                string filename = Path.GetFileName(path);
                string content = new HtmlTemplateSource(templateDirectory).Read(filename, role, out _);
                temporaryPath = Path.Combine(Path.GetDirectoryName(path)!, $".{filename}.{Guid.NewGuid():N}.tmp");
                using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
                    writer.Write(content);
                try
                {
                    File.Move(temporaryPath, path);
                }
                catch (IOException) when (File.Exists(path))
                {
                    // Another writer's asset wins; never replace it.
                }
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException or ArgumentException or
                    NotSupportedException or SecurityException or FormatException)
            {
                failure = new IOException($"Unable to write {role} '{path}': {exception.Message}", exception);
                throw failure;
            }
            finally
            {
                if (temporaryPath is not null)
                {
                    try
                    {
                        File.Delete(temporaryPath);
                    }
                    catch (Exception cleanupException) when (
                        cleanupException is IOException or UnauthorizedAccessException or ArgumentException or
                            NotSupportedException or SecurityException)
                    {
                        string message = $"Temporary {role} cleanup failed for '{temporaryPath}': {cleanupException.Message}";
                        throw new IOException(failure is null ? message : $"{failure.Message} {message}", failure ?? cleanupException);
                    }
                }
            }
        }
    }
}
