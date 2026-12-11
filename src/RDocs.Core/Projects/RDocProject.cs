using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Security;
using System.Text;
using RDocs.Core.Parsing.Yaml;
using RDocs.Core.Rendering.HTML;

namespace RDocs.Core.Projects
{
    /// <summary>A validated project with resolved paths, ordered declarations, and owned render state.</summary>
    public sealed class RDocProject : IDisposable
    {
        private string? _temporaryDirectory;
        private bool _rendered;
        private bool _disposed;

        /// <summary>Gets the absolute project file path.</summary>
        public string ProjectPath { get; }
        /// <summary>Gets the absolute document source directory.</summary>
        public string SourceDirectory { get; }
        /// <summary>Gets the optional absolute HTML template directory.</summary>
        public string? TemplateDirectory { get; }
        /// <summary>Gets the absolute output directory.</summary>
        public string OutputDirectory { get; }
        /// <summary>Gets the ordered documents.</summary>
        public IReadOnlyList<RDocProjectDocument> Documents { get; }
        /// <summary>Gets the shallow project-level data overrides.</summary>
        public IReadOnlyDictionary<string, object?> Data { get; }
        /// <summary>Gets the optional asset declaration.</summary>
        public RDocProjectAssetFolder? Assets { get; }
        internal IReadOnlyList<ProjectNavigationItem> Navigation { get; }
        /// <summary>Gets the owned temporary render directory, if one exists.</summary>
        public string? TemporaryDirectory => _temporaryDirectory;

        /// <summary>Creates a validated project snapshot.</summary>
        internal RDocProject(
            string projectPath,
            string sourceDirectory,
            string? templateDirectory,
            string outputDirectory,
            IList<RDocProjectDocument> documents,
            IDictionary<string, object?> data,
            RDocProjectAssetFolder? assets,
            IReadOnlyList<ProjectNavigationItem>? navigation = null
        )
        {
            ProjectPath = projectPath;
            SourceDirectory = sourceDirectory;
            TemplateDirectory = templateDirectory;
            OutputDirectory = outputDirectory;
            Documents = new ReadOnlyCollection<RDocProjectDocument>(new List<RDocProjectDocument>(documents));
            Data = new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>(data, System.StringComparer.Ordinal));
            Assets = assets;
            Navigation = navigation ?? Array.Empty<ProjectNavigationItem>();
        }

        /// <summary>Loads a project, resolving its paths relative to the project file.</summary>
        /// <param name="projectPath">Path of the YAML project file.</param>
        /// <returns>The validated project.</returns>
        public static RDocProject Load(string projectPath) => Load(projectPath, false);

        /// <summary>Loads a project, optionally retaining missing live-build inputs for recovery.</summary>
        internal static RDocProject Load(string projectPath, bool allowMissingInputs)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(projectPath);
            string path = Path.GetFullPath(projectPath);
            ProjectPaths.CheckPath(path);
            string directory = Path.GetDirectoryName(path)!;
            var parsed = new SimpleYamlDeserializer(File.ReadAllText(path), path).Deserialize();
            if (parsed.Directives.Count != 0)
                throw new InvalidDataException("Project files do not support YAML directives.");
            var root = parsed.Data;
            ValidateProperties(root, new[] { "sourceDirectory", "templateDirectory", "outputDirectory", "documents", "data", "assets", "navigation" }, "project");
            string source = Path.GetFullPath(RequiredString(root, "sourceDirectory", "project"), directory);
            string output = Path.GetFullPath(RequiredString(root, "outputDirectory", "project"), directory);
            string? templates = root.ContainsKey("templateDirectory") ? Path.GetFullPath(RequiredString(root, "templateDirectory", "project"), directory) : null;
            ProjectPaths.CheckPath(source);
            ProjectPaths.CheckPath(output);
            if (!allowMissingInputs && !Directory.Exists(source))
                throw new DirectoryNotFoundException($"Source directory '{source}' does not exist.");
            if (File.Exists(output))
                throw new InvalidDataException($"Output directory '{output}' is an existing file.");
            if (ProjectPaths.Overlaps(source, output))
                throw new InvalidDataException("Source and output directories must not overlap.");
            if (templates is not null && ProjectPaths.Overlaps(templates, output))
                throw new InvalidDataException("Template and output directories must not overlap.");

            var data = new Dictionary<string, object?>(StringComparer.Ordinal);
            if (root.TryGetValue("data", out object? rawData))
            {
                if (rawData is not IReadOnlyDictionary<string, object?> mapping)
                    throw new InvalidDataException("project.data must be a YAML mapping.");
                foreach (var item in mapping)
                    data.Add(item.Key, item.Value);
            }
            if (!root.TryGetValue("documents", out object? rawDocuments) || rawDocuments is not List<object?> entries || entries.Count == 0)
                throw new InvalidDataException("project.documents must be a non-empty YAML sequence.");
            var documents = new List<RDocProjectDocument>();
            for (int i = 0; i < entries.Count; i++)
            {
                string location = $"documents[{i}]";
                if (entries[i] is not IReadOnlyDictionary<string, object?> entry)
                    throw new InvalidDataException($"{location} must be a YAML mapping.");
                ValidateProperties(entry, new[] { "input", "output", "template", "toc" }, location);
                string input = ProjectPaths.ResolveRelative(source, RequiredString(entry, "input", location), $"{location}.input");
                if (!string.Equals(Path.GetExtension(input), ".rdoc", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException($"{location}.input must use the .rdoc extension.");
                ProjectPaths.CheckPath(input);
                if (!allowMissingInputs && !File.Exists(input))
                    throw new FileNotFoundException($"{location}.input file '{input}' does not exist.", input);
                string destination = ProjectPaths.ResolveRelative(output, RequiredString(entry, "output", location), $"{location}.output");
                foreach (var document in documents)
                    if (ProjectPaths.Overlaps(document.OutputPath, destination))
                        throw new InvalidDataException($"{location}.output conflicts with '{document.OutputPath}'.");
                bool html = string.Equals(Path.GetExtension(destination), ".html", StringComparison.OrdinalIgnoreCase);
                string? template = null;
                if (html)
                {
                    template = entry.ContainsKey("template") ? RequiredString(entry, "template", location) : "page.html";
                    if (!MarkdownRenderer.IsValidPageTemplateFilename(template))
                        throw new InvalidDataException($"{location}.template must be a single filename with a lowercase .html extension.");
                }
                else if (entry.ContainsKey("template"))
                    throw new InvalidDataException($"{location}.template is only supported for HTML output.");
                documents.Add(new RDocProjectDocument(input, destination, template, ProjectNavigation.ReadToc(entry, html, parsed)));
            }

            RDocProjectAssetFolder? assets = null;
            if (root.TryGetValue("assets", out object? rawAssets))
            {
                if (rawAssets is not IReadOnlyDictionary<string, object?> assetMapping)
                    throw new InvalidDataException("project.assets must be a YAML mapping.");
                ValidateProperties(assetMapping, new[] { "source", "destination" }, "assets");
                string assetSource = ProjectPaths.ResolveAssetSource(source, directory, RequiredString(assetMapping, "source", "assets"));
                ProjectPaths.CheckPath(assetSource);
                if (!allowMissingInputs && !Directory.Exists(assetSource))
                    throw new DirectoryNotFoundException($"Asset source directory '{assetSource}' does not exist.");
                if (ProjectPaths.Overlaps(assetSource, output))
                    throw new InvalidDataException("Asset source and output directories must not overlap.");
                string assetDestination = ProjectPaths.ResolveRelative(output, RequiredString(assetMapping, "destination", "assets"), "assets.destination");
                foreach (var document in documents)
                    if (ProjectPaths.Overlaps(document.OutputPath, assetDestination))
                        throw new InvalidDataException($"assets.destination conflicts with '{document.OutputPath}'.");
                assets = new RDocProjectAssetFolder(assetSource, assetDestination);
            }
            var navigation = ProjectNavigation.ReadMenu(root, parsed, output, documents);
            return new RDocProject(path, source, templates, output, documents, data, assets, navigation);
        }

        /// <summary>Renders every declared document into this project's temporary directory.</summary>
        /// <remarks>Project operations and workspace paths must not be changed concurrently.</remarks>
        /// <param name="writeOutput">Optional callback invoked after each staged document is complete.</param>
        public void Render(Action<string, string, string, string?>? writeOutput = null)
            => Render(writeOutput, null);

        /// <summary>Renders documents using an optional post-render transformation.</summary>
        internal void Render(Action<string, string, string, string?>? writeOutput, Func<string, string>? transform)
            => Render(writeOutput, transform, null);

        /// <summary>Renders documents while recording attempted input dependencies.</summary>
        internal void Render(Action<string, string, string, string?>? writeOutput, Func<string, string>? transform, Action<string>? dependency)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_temporaryDirectory is not null)
                throw new InvalidOperationException("This project already has a render workspace.");
            string temporaryDirectory = Path.Combine(Path.GetTempPath(), $"rdocs-render-{Guid.NewGuid():N}");
            string? source = ProjectPath;
            string? destination = temporaryDirectory;
            try
            {
                Directory.CreateDirectory(temporaryDirectory);
                _temporaryDirectory = temporaryDirectory;
                foreach (var document in Documents)
                {
                    source = document.InputPath;
                    destination = document.OutputPath;
                    string stagedPath = GetRenderedPath(document.OutputPath);
                    ProjectPaths.CheckPath(document.InputPath);
                    if (document.Template is not null && TemplateDirectory is not null)
                    {
                        ProjectPaths.CheckPath(TemplateDirectory);
                        ProjectPaths.CheckPath(Path.Combine(TemplateDirectory, document.Template));
                    }
                    string assetBasePath = document.Template is not null && Assets is not null
                        ? GetAssetBasePath(Path.GetDirectoryName(document.OutputPath)!, Assets.DestinationDirectory)
                        : string.Empty;
                    var overrides = new ReadOnlyDictionary<string, object?>(
                        new Dictionary<string, object?>(Data, StringComparer.Ordinal));
                    var renderer = new RDocRenderer(new RDocDocument(Path.GetFullPath(document.InputPath), dependency), overrides);
                    bool html = string.Equals(Path.GetExtension(document.OutputPath), ".html", StringComparison.OrdinalIgnoreCase);
                    string rendered = html
                        ? renderer.RenderHTML(TemplateDirectory, document.Template, assetBasePath, Navigation, document.Toc, document.OutputPath)
                        : renderer.RenderMarkdown();
                    if (transform is not null)
                        rendered = transform(rendered);
                    Directory.CreateDirectory(Path.GetDirectoryName(stagedPath)!);
                    using (var stream = new FileStream(stagedPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
                        writer.Write(rendered);
                    writeOutput?.Invoke("rendered document", document.InputPath, document.OutputPath, document.Template is null ? "raw" : "HTML");
                }
                _rendered = true;
            }
            catch (Exception exception)
            {
                Exception? cleanupError = null;
                try
                {
                    CleanupTemporaryDirectory();
                }
                catch (Exception cleanupException)
                {
                    cleanupError = cleanupException;
                    exception.Data["RDocs.TemporaryPath"] = temporaryDirectory;
                    exception.Data["RDocs.CleanupError"] = cleanupException;
                }
                if (IsProcessingException(exception))
                    throw new RDocProjectBuildException("document render", source, destination, exception, cleanupError, cleanupError is null ? null : temporaryDirectory);
                throw;
            }
        }

        /// <summary>Removes this project's temporary rendered documents.</summary>
        public void Dispose()
        {
            if (_disposed)
                return;
            CleanupTemporaryDirectory();
            _disposed = true;
        }

        /// <summary>Deletes the owned render directory, retaining its path if cleanup fails.</summary>
        private void CleanupTemporaryDirectory()
        {
            if (_temporaryDirectory is not null && Directory.Exists(_temporaryDirectory))
                Directory.Delete(_temporaryDirectory, true);
            _temporaryDirectory = null;
            _rendered = false;
        }

        /// <summary>Maps a final output path into the owned render directory.</summary>
        private string GetRenderedPath(string outputPath)
        {
            string relative = Path.GetRelativePath(OutputDirectory, outputPath);
            return Path.GetFullPath(Path.Combine(_temporaryDirectory!, relative));
        }

        /// <summary>Publishes this project's rendered documents and copies declared assets.</summary>
        /// <remarks>Removes the render directory after publication, preserving a primary failure if cleanup also fails.</remarks>
        /// <param name="writeOutput">Optional callback invoked after each output operation completes.</param>
        public void Build(Action<string, string, string, string?>? writeOutput = null)
            => Build(writeOutput, true, null);

        /// <summary>Publishes selected live-build files through the normal safety checks.</summary>
        internal void Build(Action<string, string, string, string?>? writeOutput, bool includeAssets, ISet<string>? assetSelection)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (!_rendered)
                throw new InvalidOperationException("Render the project successfully before building it.");
            Exception? primary = null;
            string temporaryDirectory = _temporaryDirectory!;
            try
            {
                BuildCore(writeOutput, includeAssets, assetSelection);
            }
            catch (Exception exception)
            {
                primary = exception;
                throw;
            }
            finally
            {
                _rendered = false;
                try
                {
                    CleanupTemporaryDirectory();
                }
                catch (Exception cleanupException)
                {
                    if (primary is null)
                        throw new RDocProjectBuildException("temporary render cleanup", ProjectPath, temporaryDirectory, cleanupException, cleanupException, temporaryDirectory);
                    primary.Data["RDocs.RenderTemporaryPath"] = temporaryDirectory;
                    primary.Data["RDocs.RenderCleanupError"] = cleanupException;
                }
            }
        }

        /// <summary>Copies staged documents and assets, wrapping expected failures with operation context.</summary>
        private void BuildCore(Action<string, string, string, string?>? writeOutput, bool includeAssets, ISet<string>? assetSelection)
        {
            string stage = "preflight";
            string? source = ProjectPath;
            string? destination = OutputDirectory;
            Exception? cleanupError = null;
            string? temporaryPath = null;
            try
            {
                ProjectPaths.CheckPath(ProjectPath);
                ProjectPaths.CheckPath(SourceDirectory);
                ProjectPaths.CheckPath(OutputDirectory);
                var files = new List<(string Source, string Destination)>();
                var directories = new List<(string Source, string Destination)>();
                if (includeAssets && Assets is not null)
                {
                    stage = "asset enumeration";
                    CollectAssets(Assets.SourceDirectory, Assets.DestinationDirectory, files, directories, (itemSource, itemDestination) =>
                    {
                        source = itemSource;
                        destination = itemDestination;
                    });
                }

                var destinations = new HashSet<string>(ProjectPaths.Comparer);
                foreach (var document in Documents)
                {
                    stage = "preflight";
                    source = document.InputPath;
                    destination = document.OutputPath;
                    string renderedPath = GetRenderedPath(document.OutputPath);
                    if (!File.Exists(renderedPath))
                        throw new FileNotFoundException($"Rendered document '{renderedPath}' does not exist.", renderedPath);
                    ProjectPaths.CheckPath(renderedPath);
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

                foreach (var document in Documents)
                {
                    stage = "document publication";
                    source = document.InputPath;
                    destination = document.OutputPath;
                    string renderedPath = GetRenderedPath(document.OutputPath);
                    Publish(document.OutputPath, stream =>
                    {
                        using var input = File.OpenRead(renderedPath);
                        input.CopyTo(stream);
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
                    if (assetSelection is not null && !assetSelection.Contains(file.Source))
                        continue;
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

        /// <summary>Publishes an HTML diagnostic with the same destination safety checks as a build.</summary>
        internal void PublishLiveError(RDocProjectDocument document, string html)
        {
            ProjectPaths.CheckPath(ProjectPath);
            ProjectPaths.CheckPath(SourceDirectory);
            ProjectPaths.CheckPath(OutputDirectory);
            ValidateDestination(document.OutputPath, new HashSet<string>(ProjectPaths.Comparer));
            Exception? cleanupError = null;
            string? temporaryPath = null;
            Publish(document.OutputPath, stream =>
            {
                using var writer = new StreamWriter(stream, new UTF8Encoding(false), 1024, true);
                writer.Write(html);
            }, ref cleanupError, ref temporaryPath, () => { });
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
        private static void CollectAssets(
            string source,
            string destination,
            List<(string Source, string Destination)> files,
            List<(string Source, string Destination)> directories,
            Action<string, string> setContext
        )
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
            if (ProjectPaths.Comparer.Equals(path, ProjectPath))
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
        private void Publish(
            string destination,
            Action<Stream> write,
            ref Exception? cleanupError,
            ref string? temporaryPath,
            Action onPublished
        )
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
                File.Move(temporary, destination, true);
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
                        File.Delete(temporary);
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

        /// <summary>Rejects unknown keys.</summary>
        private static void ValidateProperties(
            IReadOnlyDictionary<string, object?> mapping,
            string[] allowed,
            string location
        )
        {
            var names = new HashSet<string>(allowed, StringComparer.Ordinal);
            foreach (string key in mapping.Keys)
                if (!names.Contains(key))
                    throw new InvalidDataException($"{location} contains unsupported property '{key}'.");
        }

        /// <summary>Reads a required nonempty string.</summary>
        private static string RequiredString(IReadOnlyDictionary<string, object?> mapping, string key, string location)
        {
            if (!mapping.TryGetValue(key, out object? value) || value is not string text || string.IsNullOrWhiteSpace(text))
                throw new InvalidDataException($"{location}.{key} must be a non-empty string.");
            return text;
        }
    }
}
