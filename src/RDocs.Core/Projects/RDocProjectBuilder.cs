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

        /// <summary>Creates a builder with replaceable publication operations for testing.</summary>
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
            var report = BuildWithReport();
            if (report.Error is not null)
                ExceptionDispatchInfo.Capture(report.Error).Throw();
        }

        /// <summary>Builds once and returns completed work and any expected processing failure.</summary>
        /// <returns>A report containing the original failure, if any.</returns>
        public RDocProjectBuildReport BuildWithReport()
        {
            var report = new RDocProjectBuildReport(_project);
            try
            {
                SetContext(report, "preflight", _project.ProjectPath, _project.OutputDirectory);
                ProjectPaths.CheckPath(_project.ProjectPath);
                ProjectPaths.CheckPath(_project.SourceDirectory);
                ProjectPaths.CheckPath(_project.OutputDirectory);
                if (_project.Assets is not null)
                {
                    CollectAssets(_project.Assets.SourceDirectory, _project.Assets.DestinationDirectory, report);
                    report.AssetEnumerationComplete = true;
                }
                var destinations = new HashSet<string>(ProjectPaths.Comparer);
                foreach (var document in _project.Documents)
                {
                    SetContext(report, "preflight", document.InputPath, document.OutputPath);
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
                foreach (var directory in report.AssetDirectories)
                {
                    SetContext(report, "preflight", directory.Source, directory.Destination);
                    ProjectPaths.CheckPath(directory.Destination);
                    if (File.Exists(directory.Destination))
                        throw new IOException($"Asset directory '{directory.Destination}' conflicts with an existing file.");
                    ProjectPaths.CheckParents(directory.Destination);
                }
                foreach (var file in report.AssetFiles)
                {
                    SetContext(report, "preflight", file.Source, file.Destination);
                    ValidateDestination(file.Destination, destinations);
                }

                for (int i = 0; i < _project.Documents.Count; i++)
                {
                    var document = _project.Documents[i];
                    var item = report.Documents[i];
                    item.Attempted = true;
                    SetContext(report, "document render", item.Source, item.Destination);
                    ProjectPaths.CheckPath(document.InputPath);
                    string assetBasePath = document.Template is not null && _project.Assets is not null
                        ? GetAssetBasePath(Path.GetDirectoryName(document.OutputPath)!, _project.Assets.DestinationDirectory)
                        : string.Empty;
                    string rendered = RDocOutputRenderer.Render(document.InputPath, document.OutputPath, _project.Data, _project.TemplateDirectory, document.Template, assetBasePath);
                    SetContext(report, "document publication", item.Source, item.Destination);
                    Publish(document.OutputPath, stream =>
                    {
                        using var writer = new StreamWriter(stream, new UTF8Encoding(false), 1024, true);
                        writer.Write(rendered);
                    }, report, item);
                }
                foreach (var directory in report.AssetDirectories)
                {
                    directory.Attempted = true;
                    SetContext(report, "asset directory preparation", directory.Source, directory.Destination);
                    ProjectPaths.CheckPath(directory.Destination);
                    Directory.CreateDirectory(directory.Destination);
                    directory.Completed = true;
                }
                foreach (var file in report.AssetFiles)
                {
                    file.Attempted = true;
                    SetContext(report, "asset copy/publication", file.Source, file.Destination);
                    ProjectPaths.CheckPath(file.Source);
                    Publish(file.Destination, stream =>
                    {
                        using var input = File.OpenRead(file.Source);
                        input.CopyTo(stream);
                    }, report, file);
                }
                SetContext(report, null, null, null);
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException or RDocException or UnauthorizedAccessException or ArgumentException or NotSupportedException or SecurityException or FormatException)
            {
                report.Error = exception;
            }
            return report;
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
        private static void CollectAssets(string source, string destination, RDocProjectBuildReport report)
        {
            SetContext(report, "asset enumeration", source, destination);
            ProjectPaths.CheckPath(source);
            report.AddAssetDirectory(source, destination);
            foreach (string entry in Directory.EnumerateFileSystemEntries(source))
            {
                string target = Path.Combine(destination, Path.GetFileName(entry));
                SetContext(report, "asset enumeration", entry, target);
                ProjectPaths.CheckPath(entry);
                if ((File.GetAttributes(entry) & FileAttributes.Directory) != 0)
                    CollectAssets(entry, target, report);
                else
                    report.AddAssetFile(entry, target);
                SetContext(report, "asset enumeration", source, destination);
            }
        }

        /// <summary>Records the currently executing stage and paths.</summary>
        private static void SetContext(RDocProjectBuildReport report, string? stage, string? source, string? destination)
        {
            report.FailureStage = stage;
            report.FailureSource = source;
            report.FailureDestination = destination;
        }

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
        private void Publish(string destination, Action<Stream> write, RDocProjectBuildReport report, RDocProjectBuildItem item)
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
                item.Completed = true;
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
                    catch (Exception cleanupException)
                    {
                        report.TemporaryPath = temporary;
                        report.CleanupError = cleanupException;
                        if (primary is null)
                        {
                            SetContext(report, "temporary output cleanup", item.Source, item.Destination);
                            throw;
                        }
                        primary.Data["RDocs.TemporaryPath"] = temporary;
                        primary.Data["RDocs.CleanupError"] = cleanupException;
                    }
                }
            }
        }
    }
}
