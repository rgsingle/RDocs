using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using RDocs.Core.Parsing.Yaml;
using RDocs.Core.Rendering.HTML;

namespace RDocs.Core.Projects
{
    /// <summary>A validated project with resolved paths and ordered declarations.</summary>
    public sealed class RDocProject
    {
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
        /// <summary>Gets the immutable sidebar links declared in project data.</summary>
        public IReadOnlyList<SidebarNavigationItem> SidebarNavigation { get; }
        /// <summary>Gets the optional asset declaration.</summary>
        public RDocProjectAssetFolder? Assets { get; }

        /// <summary>Creates a validated project snapshot.</summary>
        internal RDocProject(string projectPath, string sourceDirectory, string? templateDirectory, string outputDirectory, IList<RDocProjectDocument> documents, IDictionary<string, object?> data, IList<SidebarNavigationItem> sidebarNavigation, RDocProjectAssetFolder? assets)
        {
            ProjectPath = projectPath;
            SourceDirectory = sourceDirectory;
            TemplateDirectory = templateDirectory;
            OutputDirectory = outputDirectory;
            Documents = new ReadOnlyCollection<RDocProjectDocument>(new List<RDocProjectDocument>(documents));
            Data = new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>(data, System.StringComparer.Ordinal));
            SidebarNavigation = new ReadOnlyCollection<SidebarNavigationItem>(new List<SidebarNavigationItem>(sidebarNavigation));
            Assets = assets;
        }

        /// <summary>Loads a project, resolving its paths relative to the project file.</summary>
        /// <param name="projectPath">Path of the YAML project file.</param>
        /// <returns>The validated project.</returns>
        public static RDocProject Load(string projectPath)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(projectPath);
            string path = Path.GetFullPath(projectPath);
            ProjectPaths.CheckPath(path);
            string directory = Path.GetDirectoryName(path)!;
            var parsed = new SimpleYamlDeserializer(File.ReadAllText(path), path).Deserialize();
            if (parsed.Directives.Count != 0)
                throw new InvalidDataException("Project files do not support YAML directives.");
            var root = parsed.Data;
            ValidateProperties(root, new[] { "sourceDirectory", "templateDirectory", "outputDirectory", "documents", "data", "assets" }, "project");
            string source = Path.GetFullPath(RequiredString(root, "sourceDirectory", "project"), directory);
            string output = Path.GetFullPath(RequiredString(root, "outputDirectory", "project"), directory);
            string? templates = root.ContainsKey("templateDirectory") ? Path.GetFullPath(RequiredString(root, "templateDirectory", "project"), directory) : null;
            ProjectPaths.CheckPath(source);
            ProjectPaths.CheckPath(output);
            if (!Directory.Exists(source))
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
            var sidebarNavigation = ReadSidebarNavigation(data);
            if (!root.TryGetValue("documents", out object? rawDocuments) || rawDocuments is not List<object?> entries || entries.Count == 0)
                throw new InvalidDataException("project.documents must be a non-empty YAML sequence.");
            var documents = new List<RDocProjectDocument>();
            for (int i = 0; i < entries.Count; i++)
            {
                string location = $"documents[{i}]";
                if (entries[i] is not IReadOnlyDictionary<string, object?> entry)
                    throw new InvalidDataException($"{location} must be a YAML mapping.");
                ValidateProperties(entry, new[] { "input", "output", "template" }, location);
                string input = ProjectPaths.ResolveRelative(source, RequiredString(entry, "input", location), $"{location}.input");
                if (!string.Equals(Path.GetExtension(input), ".rdoc", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException($"{location}.input must use the .rdoc extension.");
                ProjectPaths.CheckPath(input);
                if (!File.Exists(input))
                    throw new FileNotFoundException($"{location}.input file '{input}' does not exist.", input);
                string destination = ProjectPaths.ResolveRelative(output, RequiredString(entry, "output", location), $"{location}.output");
                foreach (var document in documents)
                    if (ProjectPaths.Overlaps(document.OutputPath, destination))
                        throw new InvalidDataException($"{location}.output conflicts with '{document.OutputPath}'.");
                bool html = string.Equals(Path.GetExtension(destination), ".html", StringComparison.OrdinalIgnoreCase);
                string? template = null;
                if (html)
                {
                    if (templates is null)
                        throw new InvalidDataException("project.templateDirectory is required for HTML output.");
                    template = entry.ContainsKey("template") ? RequiredString(entry, "template", location) : "page.html";
                    if (!MarkdownRenderer.IsValidPageTemplateFilename(template))
                        throw new InvalidDataException($"{location}.template must be a single filename with a lowercase .html extension.");
                }
                else if (entry.ContainsKey("template"))
                    throw new InvalidDataException($"{location}.template is only supported for HTML output.");
                documents.Add(new RDocProjectDocument(input, destination, template));
            }

            RDocProjectAssetFolder? assets = null;
            if (root.TryGetValue("assets", out object? rawAssets))
            {
                if (rawAssets is not IReadOnlyDictionary<string, object?> assetMapping)
                    throw new InvalidDataException("project.assets must be a YAML mapping.");
                ValidateProperties(assetMapping, new[] { "source", "destination" }, "assets");
                string assetSource = ProjectPaths.ResolveRelative(source, RequiredString(assetMapping, "source", "assets"), "assets.source");
                ProjectPaths.CheckPath(assetSource);
                if (!Directory.Exists(assetSource))
                    throw new DirectoryNotFoundException($"Asset source directory '{assetSource}' does not exist.");
                string assetDestination = ProjectPaths.ResolveRelative(output, RequiredString(assetMapping, "destination", "assets"), "assets.destination");
                foreach (var document in documents)
                    if (ProjectPaths.Overlaps(document.OutputPath, assetDestination))
                        throw new InvalidDataException($"assets.destination conflicts with '{document.OutputPath}'.");
                assets = new RDocProjectAssetFolder(assetSource, assetDestination);
            }
            return new RDocProject(path, source, templates, output, documents, data, sidebarNavigation, assets);
        }

        /// <summary>Reads typed sidebar links without changing the project's generic data mapping.</summary>
        private static IList<SidebarNavigationItem> ReadSidebarNavigation(IDictionary<string, object?> data)
        {
            const string location = "project.data.sidebarNavigation";
            var items = new List<SidebarNavigationItem>();
            if (!data.TryGetValue("sidebarNavigation", out object? rawNavigation) || rawNavigation is null)
                return items;
            if (rawNavigation is not List<object?> entries)
                throw new InvalidDataException($"{location} must be a YAML sequence.");

            for (int i = 0; i < entries.Count; i++)
            {
                string itemLocation = $"{location}[{i}]";
                if (entries[i] is not IReadOnlyDictionary<string, object?> entry)
                    throw new InvalidDataException($"{itemLocation} must be a YAML mapping.");
                ValidateProperties(entry, new[] { "label", "url", "children" }, itemLocation);
                var children = new List<SidebarNavigationItem>();
                if (entry.TryGetValue("children", out object? rawChildren) && rawChildren is not null)
                {
                    if (rawChildren is not List<object?> childEntries)
                        throw new InvalidDataException($"{itemLocation}.children must be a YAML sequence.");
                    for (int childIndex = 0; childIndex < childEntries.Count; childIndex++)
                    {
                        string childLocation = $"{itemLocation}.children[{childIndex}]";
                        if (childEntries[childIndex] is not IReadOnlyDictionary<string, object?> child)
                            throw new InvalidDataException($"{childLocation} must be a YAML mapping.");
                        ValidateProperties(child, new[] { "label", "url" }, childLocation);
                        children.Add(new SidebarNavigationItem(
                            RequiredString(child, "label", childLocation),
                            RequiredString(child, "url", childLocation)));
                    }
                }
                items.Add(new SidebarNavigationItem(
                    RequiredString(entry, "label", itemLocation),
                    RequiredString(entry, "url", itemLocation),
                    children));
            }
            return items;
        }

        /// <summary>Rejects unknown keys.</summary>
        private static void ValidateProperties(IReadOnlyDictionary<string, object?> mapping, string[] allowed, string location)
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
