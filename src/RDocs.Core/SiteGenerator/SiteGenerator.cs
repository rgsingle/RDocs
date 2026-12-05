using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using RDocs.Core.Parsing.Markdown;
using RDocs.Core.Rendering.HTML;

namespace RDocs.Core.SiteGenerator
{
    /// <summary>Generates HTML pages and recursively copies a site's assets.</summary>
    public sealed class SiteGenerator
    {
        private readonly SiteConfiguration _configuration;
        private static readonly StringComparer _pathComparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

        /// <summary>Captures a validated site configuration.</summary>
        public SiteGenerator(SiteConfiguration configuration)
        {
            _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        }

        /// <summary>Checks paths, then publishes pages and assets in declaration order.</summary>
        public void Generate()
        {
            CheckPath(_configuration.ManifestPath);
            CheckPath(_configuration.DocumentSourceDirectory);
            CheckPath(_configuration.TemplateDirectory);
            CheckPath(_configuration.OutputDirectory);
            var files = new List<(string Source, string Destination)>();
            var directories = new List<string>();
            if (_configuration.Assets is not null)
                CollectAssets(_configuration.Assets.SourceDirectory, _configuration.Assets.DestinationDirectory, files, directories);

            var destinations = new HashSet<string>(_pathComparer);
            foreach (SitePage page in _configuration.Pages)
            {
                CheckPath(page.SourcePath);
                CheckPath(page.TemplatePath);
                ValidateDestination(page.DestinationPath, destinations);
            }
            foreach (string directory in directories)
            {
                CheckPath(directory);
                if (File.Exists(directory))
                    throw new IOException($"Asset directory '{directory}' conflicts with an existing file.");
                CheckParents(directory);
            }
            foreach (var file in files)
                ValidateDestination(file.Destination, destinations);

            var overrides = new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>());
            foreach (SitePage page in _configuration.Pages)
            {
                string markdown = new RDocRenderer(new RDocDocument(page.SourcePath), overrides).Render();
                var document = new MarkdownParser().Parse(markdown);
                string html = new MarkdownRenderer(document, _configuration.TemplateDirectory, pageTemplateFilename: page.TemplateFilename).Render();
                Publish(page.DestinationPath, temporary => WritePage(temporary, html));
            }
            foreach (string directory in directories)
            {
                CheckPath(directory);
                Directory.CreateDirectory(directory);
            }
            foreach (var file in files)
            {
                CheckPath(file.Source);
                Publish(file.Destination, temporary => File.Copy(file.Source, temporary));
            }
        }

        /// <summary>Writes a new UTF-8 page staging file without a byte-order mark.</summary>
        private static void WritePage(string path, string html)
        {
            using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            using var writer = new StreamWriter(stream, new UTF8Encoding(false));
            writer.Write(html);
        }

        /// <summary>Enumerates asset entries without following symbolic links or junctions.</summary>
        private static void CollectAssets(string source, string destination, List<(string Source, string Destination)> files, List<string> directories)
        {
            CheckPath(source);
            directories.Add(destination);
            foreach (string entry in Directory.EnumerateFileSystemEntries(source))
            {
                CheckPath(entry);
                string target = Path.Combine(destination, Path.GetFileName(entry));
                if ((File.GetAttributes(entry) & FileAttributes.Directory) != 0)
                    CollectAssets(entry, target, files, directories);
                else
                    files.Add((entry, target));
            }
        }

        /// <summary>Rejects collisions and unsafe existing destination components.</summary>
        private void ValidateDestination(string path, HashSet<string> destinations)
        {
            CheckPath(path);
            if (_pathComparer.Equals(path, _configuration.ManifestPath))
                throw new IOException($"Output path '{path}' conflicts with the site manifest.");
            foreach (string existing in destinations)
            {
                if (IsWithin(path, existing) || IsWithin(existing, path))
                    throw new IOException($"Output path '{path}' conflicts with '{existing}'.");
            }
            if (Directory.Exists(path))
                throw new IOException($"Output path '{path}' is an existing directory.");
            CheckParents(path);
            destinations.Add(path);
        }

        /// <summary>Rejects files blocking a destination's parent directories.</summary>
        private static void CheckParents(string path)
        {
            for (string? parent = Path.GetDirectoryName(path); parent is not null; parent = Path.GetDirectoryName(parent))
            {
                if (File.Exists(parent))
                    throw new IOException($"Output parent '{parent}' is an existing file.");
            }
        }

        /// <summary>Checks equality and separator-aware containment using platform path casing.</summary>
        private static bool IsWithin(string path, string root)
        {
            string prefix = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;
            return _pathComparer.Equals(path, root) || path.StartsWith(prefix, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
        }

        /// <summary>Rejects links in existing components of a path, including dangling links.</summary>
        private static void CheckPath(string path)
        {
            string? current = Path.GetFullPath(path);
            while (current is not null)
            {
                try
                {
                    if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                        throw new IOException($"Symbolic links and junctions are not supported in site paths: '{current}'.");
                }
                catch (FileNotFoundException) { }
                catch (DirectoryNotFoundException) { }
                current = Path.GetDirectoryName(current);
            }
        }

        /// <summary>Stages one file beside its destination and replaces only that destination.</summary>
        private static void Publish(string destination, Action<string> write)
        {
            CheckPath(destination);
            string directory = Path.GetDirectoryName(destination)!;
            Directory.CreateDirectory(directory);
            CheckPath(destination);
            string temporary = Path.Combine(directory, $".rdocs-{Guid.NewGuid():N}.tmp");
            try
            {
                write(temporary);
                CheckPath(destination);
                File.Move(temporary, destination, true);
            }
            finally
            {
                if (File.Exists(temporary))
                    File.Delete(temporary);
            }
        }
    }
}
