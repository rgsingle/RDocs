using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using RDocs.Core.Rendering;

namespace RDocs.Core.Projects
{
    /// <summary>Builds declared project documents and copies assets.</summary>
    public sealed class RDocProjectBuilder
    {
        private readonly RDocProject _project;

        /// <summary>Creates a builder for a validated project.</summary>
        /// <param name="project">Project to build.</param>
        public RDocProjectBuilder(RDocProject project)
        {
            _project = project ?? throw new ArgumentNullException(nameof(project));
        }

        /// <summary>Preflights all paths, then publishes each output in order.</summary>
        /// <remarks>Workspace paths are trusted and must not be changed concurrently during a build. A later failure leaves earlier outputs in place.</remarks>
        public void Build()
        {
            ProjectPaths.CheckPath(_project.ProjectPath);
            ProjectPaths.CheckPath(_project.SourceDirectory);
            ProjectPaths.CheckPath(_project.OutputDirectory);
            var files = new List<(string Source, string Destination)>();
            var directories = new List<string>();
            if (_project.Assets is not null)
                CollectAssets(_project.Assets.SourceDirectory, _project.Assets.DestinationDirectory, files, directories);
            var destinations = new HashSet<string>(ProjectPaths.Comparer);
            foreach (var document in _project.Documents)
            {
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
            foreach (string directory in directories)
            {
                ProjectPaths.CheckPath(directory);
                if (File.Exists(directory))
                    throw new IOException($"Asset directory '{directory}' conflicts with an existing file.");
                ProjectPaths.CheckParents(directory);
            }
            foreach (var file in files)
                ValidateDestination(file.Destination, destinations);

            foreach (var document in _project.Documents)
            {
                ProjectPaths.CheckPath(document.InputPath);
                string assetBasePath = document.Template is not null && _project.Assets is not null
                    ? GetAssetBasePath(Path.GetDirectoryName(document.OutputPath)!, _project.Assets.DestinationDirectory)
                    : string.Empty;
                string rendered = RDocOutputRenderer.RenderProject(
                    document.InputPath,
                    document.OutputPath,
                    _project.Data,
                    _project.TemplateDirectory,
                    document.Template,
                    _project.SidebarNavigation,
                    assetBasePath);
                Publish(document.OutputPath, stream =>
                {
                    using var writer = new StreamWriter(stream, new UTF8Encoding(false), 1024, true);
                    writer.Write(rendered);
                });
            }
            foreach (string directory in directories)
            {
                ProjectPaths.CheckPath(directory);
                Directory.CreateDirectory(directory);
            }
            foreach (var file in files)
            {
                ProjectPaths.CheckPath(file.Source);
                Publish(file.Destination, stream =>
                {
                    using var input = File.OpenRead(file.Source);
                    input.CopyTo(stream);
                });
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
        private static void CollectAssets(string source, string destination, List<(string Source, string Destination)> files, List<string> directories)
        {
            ProjectPaths.CheckPath(source);
            directories.Add(destination);
            foreach (string entry in Directory.EnumerateFileSystemEntries(source))
            {
                ProjectPaths.CheckPath(entry);
                string target = Path.Combine(destination, Path.GetFileName(entry));
                if ((File.GetAttributes(entry) & FileAttributes.Directory) != 0)
                    CollectAssets(entry, target, files, directories);
                else
                    files.Add((entry, target));
            }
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
        private static void Publish(string destination, Action<Stream> write)
        {
            ProjectPaths.CheckPath(destination);
            string directory = Path.GetDirectoryName(destination)!;
            Directory.CreateDirectory(directory);
            ProjectPaths.CheckPath(destination);
            string temporary = Path.Combine(directory, $".rdocs-{Guid.NewGuid():N}.tmp");
            bool created = false;
            try
            {
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    created = true;
                    write(stream);
                }
                ProjectPaths.CheckPath(destination);
                File.Move(temporary, destination, true);
            }
            finally
            {
                if (created && File.Exists(temporary))
                    File.Delete(temporary);
            }
        }
    }
}
