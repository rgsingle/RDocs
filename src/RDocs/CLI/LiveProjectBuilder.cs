using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security;
using System.Security.Cryptography;
using System.Threading;
using RDocs.Core;
using RDocs.Core.Projects;

namespace RDocs.CLI;

/// <summary>Continuously reconciles a project's inputs and selectively publishes its outputs.</summary>
internal sealed class LiveProjectBuilder
{
    private readonly string _projectPath;
    private readonly LineEndingMode? _lineEndings;
    private readonly IConsole _console;
    private readonly Dictionary<string, DocumentState> _documents = new(ProjectPaths.Comparer);
    private readonly Dictionary<string, string> _assets = new(ProjectPaths.Comparer);
    private readonly Dictionary<string, string> _owned = new(ProjectPaths.Comparer);
    private readonly HashSet<string> _ownedAssets = new(ProjectPaths.Comparer);
    private readonly HashSet<string> _createdAssetDirectories = new(ProjectPaths.Comparer);
    private readonly HashSet<string> _reportedStale = new(ProjectPaths.Comparer);
    private string? _configurationFingerprint;
    private string? _assetRoot;
    private bool _configurationLoaded;
    private bool _loadFailed;
    private bool _assetsDirty = true;
    private bool _cleanPending;
    private DateTime _assetRetryAt = DateTime.MinValue;

    /// <summary>Creates a live builder for one project.</summary>
    internal LiveProjectBuilder(string projectPath, LineEndingMode? lineEndings, IConsole console, bool clean = false)
    {
        _projectPath = Path.GetFullPath(projectPath);
        _lineEndings = lineEndings;
        _console = console;
        _cleanPending = clean;
    }

    /// <summary>Runs until cancellation, reconciling changes even if filesystem notifications are lost.</summary>
    internal void Run(CancellationToken cancellation)
    {
        if (_cleanPending)
        {
            _cleanPending = false;
            try
            {
                using var project = RDocProject.Load(_projectPath, true);
                _console.Out.WriteLine($"Cleaning output directory: {project.OutputDirectory}");
                if (Directory.Exists(project.OutputDirectory))
                {
                    Directory.Delete(project.OutputDirectory, recursive: true);
                }
            }
            catch (Exception exception) when (IsProcessingError(exception))
            {
                _console.Error.WriteLine($"Error: Failed to clean output directory: {exception.Message}");
            }
        }
        _console.Out.WriteLine($"Watching project: {_projectPath}");
        string? lastError = null;
        while (!cancellation.IsCancellationRequested)
        {
            try
            {
                Reconcile();
                if (lastError is not null)
                    _console.Out.WriteLine("Live build monitoring recovered.");
                lastError = null;
            }
            catch (Exception exception) when (IsProcessingError(exception))
            {
                if (lastError != exception.Message)
                    _console.Error.WriteLine($"Error: Live build failed: {exception.Message}");
                lastError = exception.Message;
            }
            cancellation.WaitHandle.WaitOne(300);
        }
    }

    /// <summary>Processes the current configuration and changes in its known dependencies.</summary>
    internal void Reconcile()
    {
        string configurationFingerprint = Fingerprint(_projectPath);
        bool configChanged = !_configurationLoaded || configurationFingerprint != _configurationFingerprint;
        if (configChanged)
        {
            _configurationFingerprint = configurationFingerprint;
            _configurationLoaded = true;
            foreach (DocumentState state in _documents.Values)
                state.Dirty = true;
            _assetsDirty = true;
        }

        RDocProject project;
        try
        {
            project = RDocProject.Load(_projectPath, true);
        }
        catch (Exception exception) when (IsProcessingError(exception))
        {
            if (configChanged || !_loadFailed)
                _console.Error.WriteLine($"Error: Project load failed for '{_projectPath}': {exception.Message}");
            _loadFailed = true;
            return;
        }

        if (_loadFailed)
            _console.Out.WriteLine("Project load recovered.");
        _loadFailed = false;
        using (project)
        {
            if (_assetRoot is null || project.Assets is null ||
                !ProjectPaths.Comparer.Equals(_assetRoot, project.Assets.SourceDirectory))
            {
                _assets.Clear();
                _assetRoot = project.Assets?.SourceDirectory;
                _assetsDirty = true;
            }

            var destinations = new HashSet<string>(project.Documents.Select(d => d.OutputPath), ProjectPaths.Comparer);
            foreach (string removed in _documents.Keys.Where(path => !destinations.Contains(path)).ToArray())
                _documents.Remove(removed);

            bool complete = true;
            foreach (RDocProjectDocument document in project.Documents)
            {
                if (!_documents.TryGetValue(document.OutputPath, out DocumentState? state))
                {
                    state = new DocumentState();
                    state.Dependencies[document.InputPath] = SafeFingerprint(document.InputPath);
                    _documents.Add(document.OutputPath, state);
                }

                if (state.Dirty || DateTime.UtcNow >= state.RetryAt || DependenciesChanged(state) ||
                    (document.Template is not null && TemplatesChanged(project.TemplateDirectory, state)))
                    BuildDocument(project, document, state);
                complete &= state.RetryAt == DateTime.MaxValue && !state.Dirty;
            }
            bool assetsComplete = BuildAssets(project);
            RemoveObsoleteOutputs(project, complete, assetsComplete);
        }
    }

    /// <summary>Builds one document and retains dependency observations across failures.</summary>
    private void BuildDocument(RDocProject project, RDocProjectDocument document, DocumentState state)
    {
        var observed = new Dictionary<string, string>(ProjectPaths.Comparer);
        void Observe(string path)
        {
            if (ProjectPaths.IsWithin(path, project.OutputDirectory))
                throw new IOException($"Input dependency '{path}' is inside the output directory.");
            if (!observed.ContainsKey(path))
                observed.Add(path, SafeFingerprint(path));
            ProjectPaths.CheckPath(path);
        }

        using var selected = new RDocProject(project.ProjectPath, project.SourceDirectory, project.TemplateDirectory,
            project.OutputDirectory, [document], new Dictionary<string, object?>(project.Data), project.Assets, project.Navigation);
        bool success = false;
        string templateBefore = document.Template is null ? "raw" : SafeTemplateFingerprint(project.TemplateDirectory);
        try
        {
            selected.Render(null, text => LineEndingConverter.Convert(text, _lineEndings), Observe);
            selected.Build(null, false, null);
            _owned[document.OutputPath] = Fingerprint(document.OutputPath);
            _ownedAssets.Remove(document.OutputPath);
            _reportedStale.Remove(document.OutputPath);
            success = true;
            _console.Out.WriteLine($"Published: {document.InputPath} -> {document.OutputPath}");
        }
        catch (Exception exception) when (IsProcessingError(exception))
        {
            string message = exception is RDocProjectBuildException build && build.InnerException is not null
                ? build.InnerException.Message : exception.Message;
            _console.Error.WriteLine($"Error: {document.InputPath} -> {document.OutputPath}: {message}");
            if (document.Template is not null)
            {
                try
                {
                    string html = "<!doctype html><html><head><meta charset=\"utf-8\"><title>Build error</title></head>" +
                        "<body><h1>Build error</h1><pre>" + WebUtility.HtmlEncode(message) + "</pre></body></html>";
                    project.PublishLiveError(document, LineEndingConverter.Convert(html, _lineEndings));
                    _owned[document.OutputPath] = Fingerprint(document.OutputPath);
                    _ownedAssets.Remove(document.OutputPath);
                    _reportedStale.Remove(document.OutputPath);
                    _console.Out.WriteLine($"Published error page: {document.OutputPath}");
                }
                catch (Exception publicationError) when (IsProcessingError(publicationError))
                {
                    _console.Error.WriteLine($"Error: Could not publish error page '{document.OutputPath}': {publicationError.Message}");
                }
            }
        }

        if (success)
            state.Dependencies.Clear();
        else
            foreach (string previous in state.Dependencies.Keys.ToArray())
                if (!observed.ContainsKey(previous))
                    state.Dependencies[previous] = SafeFingerprint(previous);
        foreach (var dependency in observed)
            state.Dependencies[dependency.Key] = dependency.Value;
        state.TemplateFingerprint = document.Template is null ? "raw" : SafeTemplateFingerprint(project.TemplateDirectory);
        state.Dirty = observed.Any(entry => SafeFingerprint(entry.Key) != entry.Value) ||
            templateBefore != state.TemplateFingerprint;
        state.RetryAt = success ? DateTime.MaxValue : DateTime.UtcNow.AddSeconds(2);
    }

    /// <summary>Copies changed assets using the project publisher and retains unchanged destinations.</summary>
    private bool BuildAssets(RDocProject project)
    {
        if (project.Assets is null)
            return true;
        if (_assetsDirty && DateTime.UtcNow < _assetRetryAt)
            return false;
        try
        {
            var current = SnapshotDirectory(project.Assets.SourceDirectory);
            var changed = new HashSet<string>(ProjectPaths.Comparer);
            foreach (var entry in current)
                if (_assetsDirty || !_assets.TryGetValue(entry.Key, out string? previous) || previous != entry.Value)
                    changed.Add(entry.Key);
            if (changed.Count > 0 || _assetsDirty)
            {
                PrepareAssetTransitions(project.Assets, current);
                var newDirectories = new HashSet<string>(
                    current.Where(entry => entry.Value == "directory")
                        .Select(entry => AssetDestination(project.Assets, entry.Key))
                        .Where(path => !Directory.Exists(path)),
                    ProjectPaths.Comparer);
                using var selected = new RDocProject(project.ProjectPath, project.SourceDirectory, project.TemplateDirectory,
                    project.OutputDirectory, [], new Dictionary<string, object?>(project.Data), project.Assets);
                selected.Render();
                selected.Build((operation, source, destination, _) =>
                {
                    if (operation == "copied asset")
                    {
                        _owned[destination] = Fingerprint(destination);
                        _ownedAssets.Add(destination);
                        _reportedStale.Remove(destination);
                    }
                    else if (operation == "prepared asset directory" && newDirectories.Contains(destination))
                        _createdAssetDirectories.Add(destination);
                }, true, changed);
                _console.Out.WriteLine($"Published assets: {changed.Count} file(s)");
            }
            _assets.Clear();
            foreach (var entry in current)
                _assets.Add(entry.Key, entry.Value);
            var after = SnapshotDirectory(project.Assets.SourceDirectory);
            _assetsDirty = current.Count != after.Count ||
                current.Any(entry => !after.TryGetValue(entry.Key, out string? value) || value != entry.Value);
            _assetRetryAt = DateTime.MinValue;
            return !_assetsDirty;
        }
        catch (Exception exception) when (IsProcessingError(exception))
        {
            _console.Error.WriteLine($"Error: Asset build failed: {exception.Message}");
            _assetsDirty = true;
            _assetRetryAt = DateTime.UtcNow.AddSeconds(2);
            return false;
        }
    }

    /// <summary>Retires session-owned blockers when an asset changes between file and directory.</summary>
    private void PrepareAssetTransitions(RDocProjectAssetFolder assets, Dictionary<string, string> current)
    {
        var filesToRemove = new HashSet<string>(ProjectPaths.Comparer);
        var directoriesToRemove = new HashSet<string>(ProjectPaths.Comparer);
        foreach (var entry in current)
        {
            string destination = AssetDestination(assets, entry.Key);
            ProjectPaths.CheckPath(destination);
            if (entry.Value == "directory" && File.Exists(destination))
                CheckOwnedFile(destination, filesToRemove);
            else if (entry.Value != "directory" && Directory.Exists(destination))
                CheckOwnedDirectory(destination, filesToRemove, directoriesToRemove);
        }

        foreach (string file in filesToRemove)
        {
            ProjectPaths.CheckPath(file);
            if (Fingerprint(file) != _owned[file])
                throw new IOException($"Asset destination '{file}' was modified after publication.");
            File.Delete(file);
            _owned.Remove(file);
            _ownedAssets.Remove(file);
            _reportedStale.Remove(file);
        }
        foreach (string directory in directoriesToRemove.OrderByDescending(path => path.Length))
        {
            ProjectPaths.CheckPath(directory);
            Directory.Delete(directory);
            _createdAssetDirectories.Remove(directory);
        }
    }

    /// <summary>Ensures a blocking file is unchanged and belongs to this live session.</summary>
    private void CheckOwnedFile(string path, ISet<string> files)
    {
        ProjectPaths.CheckPath(path);
        if (!_owned.TryGetValue(path, out string? fingerprint))
            throw new IOException($"Asset destination '{path}' is not owned by this live session.");
        if (Fingerprint(path) != fingerprint)
            throw new IOException($"Asset destination '{path}' was modified after publication.");
        files.Add(path);
    }

    /// <summary>Checks an obsolete directory tree before removing any of its owned entries.</summary>
    private void CheckOwnedDirectory(string root, ISet<string> files, ISet<string> directories)
    {
        var pending = new Stack<string>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            string directory = pending.Pop();
            ProjectPaths.CheckPath(directory);
            if (!_createdAssetDirectories.Contains(directory))
                throw new IOException($"Asset directory '{directory}' is not owned by this live session.");
            directories.Add(directory);
            foreach (string entry in Directory.EnumerateFileSystemEntries(directory))
            {
                ProjectPaths.CheckPath(entry);
                if ((File.GetAttributes(entry) & FileAttributes.Directory) != 0)
                    pending.Push(entry);
                else
                    CheckOwnedFile(entry, files);
            }
        }
    }

    /// <summary>Maps a source asset path to its declared output destination.</summary>
    private static string AssetDestination(RDocProjectAssetFolder assets, string source) =>
        Path.GetFullPath(Path.Combine(assets.DestinationDirectory, Path.GetRelativePath(assets.SourceDirectory, source)));

    /// <summary>Removes unchanged session-owned outputs no longer claimed by the current project.</summary>
    private void RemoveObsoleteOutputs(RDocProject project, bool documentsComplete, bool assetsComplete)
    {
        var desired = new HashSet<string>(project.Documents.Select(document => document.OutputPath), ProjectPaths.Comparer);
        if (project.Assets is not null)
            foreach (string source in _assets.Keys)
                desired.Add(Path.GetFullPath(Path.Combine(project.Assets.DestinationDirectory,
                    Path.GetRelativePath(project.Assets.SourceDirectory, source))));
        foreach (var entry in _owned.ToArray())
        {
            bool canRemove = _ownedAssets.Contains(entry.Key)
                ? assetsComplete
                : documentsComplete && assetsComplete;
            if (!canRemove || !ProjectPaths.IsWithin(entry.Key, project.OutputDirectory) || desired.Contains(entry.Key))
                continue;
            try
            {
                ProjectPaths.CheckPath(project.OutputDirectory);
                ProjectPaths.CheckPath(entry.Key);
                if (Directory.Exists(entry.Key))
                    throw new IOException("Destination is now a directory.");
                if (!File.Exists(entry.Key))
                {
                    _owned.Remove(entry.Key);
                    _ownedAssets.Remove(entry.Key);
                    _reportedStale.Remove(entry.Key);
                    continue;
                }
                if (Fingerprint(entry.Key) != entry.Value)
                    throw new IOException("Destination was modified after publication.");
                ProjectPaths.CheckPath(entry.Key);
                File.Delete(entry.Key);
                _owned.Remove(entry.Key);
                _ownedAssets.Remove(entry.Key);
                _reportedStale.Remove(entry.Key);
                _console.Out.WriteLine($"Removed obsolete output: {entry.Key}");
            }
            catch (Exception exception) when (IsProcessingError(exception))
            {
                if (_reportedStale.Add(entry.Key))
                    _console.Error.WriteLine($"Error: Could not remove obsolete output '{entry.Key}': {exception.Message}");
            }
        }
    }

    /// <summary>Checks whether an observed document dependency changed.</summary>
    private static bool DependenciesChanged(DocumentState state) =>
        state.Dependencies.Any(entry => SafeFingerprint(entry.Key) != entry.Value);

    /// <summary>Detects missing or unreadable dependencies without hiding errors from the next build.</summary>
    private static string SafeFingerprint(string path)
    {
        try
        {
            ProjectPaths.CheckPath(path);
            return Fingerprint(path);
        }
        catch (Exception exception) when (IsProcessingError(exception))
        {
            return "unreadable:" + exception.Message;
        }
    }

    /// <summary>Checks whether the HTML override tree changed.</summary>
    private static bool TemplatesChanged(string? directory, DocumentState state) =>
        SafeTemplateFingerprint(directory) != state.TemplateFingerprint;

    /// <summary>Allows the render attempt to report inaccessible template paths as document failures.</summary>
    private static string SafeTemplateFingerprint(string? directory)
    {
        try { return TemplateFingerprint(directory); }
        catch (Exception exception) when (IsProcessingError(exception))
        {
            return "unreadable:" + exception.Message;
        }
    }

    /// <summary>Calculates a stable digest for the current template override tree.</summary>
    private static string TemplateFingerprint(string? directory)
    {
        if (directory is null)
            return "embedded";
        if (!Directory.Exists(directory))
            return "missing";
        ProjectPaths.CheckPath(directory);
        return string.Join("\n", Directory.EnumerateFileSystemEntries(directory)
            .OrderBy(path => path, ProjectPaths.Comparer)
            .Select(path => path + "\0" + (Directory.Exists(path) ? "directory" : SafeFingerprint(path))));
    }

    /// <summary>Collects fingerprints without following linked asset or template paths.</summary>
    private static Dictionary<string, string> SnapshotDirectory(string directory)
    {
        var result = new Dictionary<string, string>(ProjectPaths.Comparer);
        var pending = new Stack<string>();
        pending.Push(directory);
        while (pending.Count != 0)
        {
            string current = pending.Pop();
            ProjectPaths.CheckPath(current);
            result[current] = "directory";
            foreach (string path in Directory.EnumerateFileSystemEntries(current))
            {
                ProjectPaths.CheckPath(path);
                if ((File.GetAttributes(path) & FileAttributes.Directory) != 0)
                    pending.Push(path);
                else
                    result.Add(path, Fingerprint(path));
            }
        }
        return result;
    }

    /// <summary>Hashes file contents, distinguishing a missing file from an empty file.</summary>
    private static string Fingerprint(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            return Convert.ToHexString(SHA256.HashData(stream));
        }
        catch (FileNotFoundException) { return "missing"; }
        catch (DirectoryNotFoundException) { return "missing"; }
    }

    /// <summary>Identifies recoverable input and publication failures.</summary>
    private static bool IsProcessingError(Exception exception) =>
        exception is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or
            NotSupportedException or SecurityException or FormatException or RDocException or RDocProjectBuildException;

    /// <summary>Stores the last observed document inputs and pending work.</summary>
    private sealed class DocumentState
    {
        /// <summary>Gets the last observed dependency fingerprints.</summary>
        internal Dictionary<string, string> Dependencies { get; } = new(ProjectPaths.Comparer);
        /// <summary>Gets or sets the last HTML template fingerprint.</summary>
        internal string? TemplateFingerprint { get; set; }
        /// <summary>Gets or sets whether the document needs rebuilding.</summary>
        internal bool Dirty { get; set; } = true;
        /// <summary>Gets or sets the next retry after a failed build.</summary>
        internal DateTime RetryAt { get; set; } = DateTime.MaxValue;
    }
}
