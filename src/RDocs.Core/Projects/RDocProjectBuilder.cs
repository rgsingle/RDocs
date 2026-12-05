using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Security;
using System.Text;
using RDocs.Core.Rendering;

namespace RDocs.Core.Projects
{
    /// <summary>Builds declared project documents and copies assets.</summary>
    public sealed class RDocProjectBuilder
    {
        private readonly RDocProject _project;
        private readonly Action<string, string> _move;
        private readonly Action<string> _delete;

        /// <summary>Creates a builder for a validated project.</summary>
        /// <param name="project">Project to build.</param>
        public RDocProjectBuilder(RDocProject project)
            : this(project, (source, destination) => File.Move(source, destination, true), File.Delete)
        {
        }

        /// <summary>Creates a builder with replaceable publication operations for tests.</summary>
        internal RDocProjectBuilder(RDocProject project, Action<string, string> move, Action<string> delete)
        {
            _project = project ?? throw new ArgumentNullException(nameof(project));
            _move = move ?? throw new ArgumentNullException(nameof(move));
            _delete = delete ?? throw new ArgumentNullException(nameof(delete));
        }

        /// <summary>Preflights all paths, then publishes each output in order.</summary>
        /// <remarks>Workspace paths are trusted and must not be changed concurrently during a build. A later failure leaves earlier outputs in place.</remarks>
        public void Build()
        {
            try
            {
                BuildCore(null);
            }
            catch (RDocProjectBuildException exception)
            {
                ExceptionDispatchInfo.Capture(exception.InnerException!).Throw();
            }
        }

        /// <summary>Builds the project and reports each completed operation immediately.</summary>
        /// <param name="writeOutput">Receives the operation kind, source, destination, and optional output mode.</param>
        public void Build(Action<string, string, string, string?> writeOutput)
        {
            ArgumentNullException.ThrowIfNull(writeOutput);
            BuildCore(writeOutput);
        }

        /// <summary>Runs a build once, wrapping expected processing failures with their current stage and paths.</summary>
        private void BuildCore(Action<string, string, string, string?>? writeOutput)
        {
            string stage = "preflight";
            string? source = _project.ProjectPath;
            string? destination = _project.OutputDirectory;
            Exception? cleanupError = null;
            string? temporaryPath = null;
            try
            {
                ProjectPaths.CheckPath(_project.ProjectPath);
                ProjectPaths.CheckPath(_project.SourceDirectory);
                ProjectPaths.CheckPath(_project.OutputDirectory);
                var files = new List<(string Source, string Destination)>();
                var directories = new List<(string Source, string Destination)>();
                if (_project.Assets is not null)
                {
                    stage = "asset enumeration";
                    CollectAssets(_project.Assets.SourceDirectory, _project.Assets.DestinationDirectory, files, directories, (itemSource, itemDestination) =>
                    {
                        source = itemSource;
                        destination = itemDestination;
                    });
                }

                var destinations = new HashSet<string>(ProjectPaths.Comparer);
                foreach (var document in _project.Documents)
                {
                    stage = "preflight";
                    source = document.InputPath;
                    destination = document.OutputPath;
                    ProjectPaths.CheckPath(document.InputPath);
                    if (!File.Exists(document.InputPath))
                        throw new FileNotFoundException($"Input file '{document.InputPath}' does not exist.", document.InputPath);
                    if (document.Template is not null)
                    {
                        ProjectPaths.CheckPath(_project.TemplateDirectory!);
                        ProjectPaths.CheckPath(Path.Combine(_project.TemplateDirectory!, document.Template));
                    }
                    ValidateDestination(document.OutputPath, destinations);
                }
                foreach (var directory in directories)
                {
                    stage = "preflight";
                    source = directory.Source;
                    destination = directory.Destination;
                    ProjectPaths.CheckPath(directory.Destination);
                    if (File.Exists(directory.Destination))
                        throw new IOException($"Asset directory '{directory.Destination}' conflicts with an existing file.");
                    ProjectPaths.CheckParents(directory.Destination);
                }
                foreach (var file in files)
                {
                    stage = "preflight";
                    source = file.Source;
                    destination = file.Destination;
                    ValidateDestination(file.Destination, destinations);
                }

                foreach (var document in _project.Documents)
                {
                    stage = "document render";
                    source = document.InputPath;
                    destination = document.OutputPath;
                    ProjectPaths.CheckPath(document.InputPath);
                    string assetBasePath = document.Template is not null && _project.Assets is not null
                        ? GetAssetBasePath(Path.GetDirectoryName(document.OutputPath)!, _project.Assets.DestinationDirectory)
                        : string.Empty;
                    string rendered = RDocOutputRenderer.Render(document.InputPath, document.OutputPath, _project.Data, _project.TemplateDirectory, document.Template, assetBasePath);
                    stage = "document publication";
                    Publish(document.OutputPath, stream =>
                    {
                        using var writer = new StreamWriter(stream, new UTF8Encoding(false), 1024, true);
                        writer.Write(rendered);
                    }, ref cleanupError, ref temporaryPath, () =>
                        writeOutput?.Invoke("published document", document.InputPath, document.OutputPath, document.Template is null ? "raw" : "HTML"));
                }
                foreach (var directory in directories)
                {
                    stage = "asset directory preparation";
                    source = directory.Source;
                    destination = directory.Destination;
                    ProjectPaths.CheckPath(directory.Destination);
                    Directory.CreateDirectory(directory.Destination);
                    writeOutput?.Invoke("prepared asset directory", directory.Source, directory.Destination, null);
                }
                foreach (var file in files)
                {
                    stage = "asset copy/publication";
                    source = file.Source;
                    destination = file.Destination;
                    ProjectPaths.CheckPath(file.Source);
                    Publish(file.Destination, stream =>
                    {
                        using var input = File.OpenRead(file.Source);
                        input.CopyTo(stream);
                    }, ref cleanupError, ref temporaryPath, () =>
                        writeOutput?.Invoke("copied asset", file.Source, file.Destination, null));
                }
            }
            catch (Exception exception) when (IsProcessingException(exception))
            {
                if (exception.Data["RDocs.TemporaryPath"] is string path)
                    temporaryPath = path;
                if (exception.Data["RDocs.CleanupError"] is Exception cleanup)
                    cleanupError = cleanup;
                string? failureStage = exception.Data["RDocs.FailureStage"] as string ?? stage;
                string? failureSource = exception.Data["RDocs.FailureSource"] as string ?? source;
                string? failureDestination = exception.Data["RDocs.FailureDestination"] as string ?? destination;
                throw new RDocProjectBuildException(failureStage, failureSource, failureDestination, exception, cleanupError, temporaryPath);
            }
        }

        /// <summary>Builds a relative URL prefix to the declared asset destination.</summary>
        internal static string GetAssetBasePath(string pageDirectory, string assetDirectory)
        {
            string relative = Path.GetRelativePath(pageDirectory, assetDirectory);
            if (relative == ".")
                return string.Empty;
            relative = relative.Replace(Path.DirectorySeparatorChar, '/').Replace(Path.AltDirectorySeparatorChar, '/');
            string[] segments = relative.Split('/');
            for (int i = 0; i < segments.Length; i++)
                if (segments[i] != "." && segments[i] != "..")
                    segments[i] = Uri.EscapeDataString(segments[i]);
            return string.Join("/", segments) + "/";
        }

        /// <summary>Enumerates asset files and directories without following links.</summary>
        private static void CollectAssets(string source, string destination, List<(string Source, string Destination)> files, List<(string Source, string Destination)> directories, Action<string, string> setContext)
        {
            setContext(source, destination);
            ProjectPaths.CheckPath(source);
            directories.Add((source, destination));
            foreach (string entry in Directory.EnumerateFileSystemEntries(source))
            {
                string target = Path.Combine(destination, Path.GetFileName(entry));
                setContext(entry, target);
                ProjectPaths.CheckPath(entry);
                if ((File.GetAttributes(entry) & FileAttributes.Directory) != 0)
                    CollectAssets(entry, target, files, directories, setContext);
                else
                    files.Add((entry, target));
                setContext(source, destination);
            }
        }

        /// <summary>Determines whether an exception is a supported project processing failure.</summary>
        private static bool IsProcessingException(Exception exception) =>
            exception is IOException or InvalidDataException or RDocException or UnauthorizedAccessException or
                ArgumentException or NotSupportedException or SecurityException or FormatException;

        /// <summary>Rejects conflicting destinations and blocked or linked paths.</summary>
        private void ValidateDestination(string path, HashSet<string> destinations)
        {
            ProjectPaths.CheckPath(path);
            if (ProjectPaths.Comparer.Equals(path, _project.ProjectPath))
                throw new IOException($"Output path '{path}' conflicts with the project file.");
            foreach (string existing in destinations)
                if (ProjectPaths.Overlaps(path, existing))
                    throw new IOException($"Output path '{path}' conflicts with '{existing}'.");
            if (Directory.Exists(path))
                throw new IOException($"Output path '{path}' is an existing directory.");
            ProjectPaths.CheckParents(path);
            destinations.Add(path);
        }

        /// <summary>Stages and replaces one file beside its destination.</summary>
        private void Publish(string destination, Action<Stream> write, ref Exception? cleanupError, ref string? temporaryPath, Action onPublished)
        {
            ProjectPaths.CheckPath(destination);
            string directory = Path.GetDirectoryName(destination)!;
            Directory.CreateDirectory(directory);
            ProjectPaths.CheckPath(destination);
            string temporary = Path.Combine(directory, $".rdocs-{Guid.NewGuid():N}.tmp");
            bool created = false;
            Exception? primary = null;
            try
            {
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    created = true;
                    write(stream);
                }
                ProjectPaths.CheckPath(destination);
                _move(temporary, destination);
                onPublished();
            }
            catch (Exception exception)
            {
                primary = exception;
                throw;
            }
            finally
            {
                if (created && File.Exists(temporary))
                {
                    try
                    {
                        _delete(temporary);
                    }
                    catch (Exception exception)
                    {
                        cleanupError = exception;
                        temporaryPath = temporary;
                        if (primary is null)
                        {
                            exception.Data["RDocs.FailureStage"] = "temporary output cleanup";
                            exception.Data["RDocs.FailureSource"] = destination;
                            exception.Data["RDocs.FailureDestination"] = destination;
                            throw;
                        }
                        primary.Data["RDocs.TemporaryPath"] = temporary;
                        primary.Data["RDocs.CleanupError"] = exception;
                    }
                }
            }
        }
    }
}
