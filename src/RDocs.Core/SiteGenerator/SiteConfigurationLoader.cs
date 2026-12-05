using System;
using System.Collections.Generic;
using System.IO;
using RDocs.Core.Parsing.Yaml;
using RDocs.Core.Rendering.HTML;

namespace RDocs.Core.SiteGenerator
{
    /// <summary>Loads and validates a site manifest against its four supplied paths.</summary>
    public static class SiteConfigurationLoader
    {
        private static readonly StringComparer _pathComparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

        /// <summary>Loads a site configuration without creating or writing output.</summary>
        public static SiteConfiguration Load(string manifestPath, string documentSourceDirectory, string templateDirectory, string outputDirectory)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(manifestPath);
            ArgumentException.ThrowIfNullOrWhiteSpace(documentSourceDirectory);
            ArgumentException.ThrowIfNullOrWhiteSpace(templateDirectory);
            ArgumentException.ThrowIfNullOrWhiteSpace(outputDirectory);

            string manifest = Path.GetFullPath(manifestPath);
            string sourceRoot = Path.GetFullPath(documentSourceDirectory);
            string templateRoot = Path.GetFullPath(templateDirectory);
            string outputRoot = Path.GetFullPath(outputDirectory);
            RequireDirectory(sourceRoot, "Document source directory");
            RequireDirectory(templateRoot, "Template directory");
            if (File.Exists(outputRoot))
                throw new InvalidDataException($"Output directory '{outputRoot}' is an existing file.");
            RejectOverlap(sourceRoot, outputRoot, "Document source directory", "output directory");
            RejectOverlap(templateRoot, outputRoot, "Template directory", "output directory");

            var parsed = new SimpleYamlDeserializer(File.ReadAllText(manifest), manifest).Deserialize();
            if (parsed.Directives.Count != 0)
                throw Invalid(manifest, "Site manifests do not support YAML directives.");
            var root = parsed.Data;
            ValidateProperties(root, new[] { "pages", "assets" }, manifest, "site");
            if (!root.TryGetValue("pages", out object? rawPages) || rawPages is not List<object?> entries || entries.Count == 0)
                throw Invalid(manifest, "pages must be a non-empty YAML sequence.");

            var pages = new List<SitePage>();
            for (int index = 0; index < entries.Count; index++)
            {
                string location = $"pages[{index}]";
                if (entries[index] is not IReadOnlyDictionary<string, object?> entry)
                    throw Invalid(manifest, $"{location} must be a YAML mapping.");
                ValidateProperties(entry, new[] { "source", "destination", "template" }, manifest, location);
                string source = ResolveRelative(sourceRoot, RequiredString(entry, "source", manifest, location), manifest, $"{location}.source");
                if (!string.Equals(Path.GetExtension(source), ".rdoc", StringComparison.OrdinalIgnoreCase))
                    throw Invalid(manifest, $"{location}.source must use the .rdoc extension.");
                if (!File.Exists(source))
                    throw new FileNotFoundException($"Site manifest '{manifest}': {location}.source file '{source}' does not exist.", source);

                string destination = ResolveRelative(outputRoot, RequiredString(entry, "destination", manifest, location), manifest, $"{location}.destination");
                if (!string.Equals(Path.GetExtension(destination), ".html", StringComparison.OrdinalIgnoreCase))
                    throw Invalid(manifest, $"{location}.destination must use the .html extension.");
                foreach (SitePage page in pages)
                {
                    if (Overlaps(page.DestinationPath, destination))
                        throw Invalid(manifest, $"{location}.destination conflicts with page destination '{page.DestinationPath}'.");
                }

                string template = entry.ContainsKey("template")
                    ? RequiredString(entry, "template", manifest, location)
                    : "page.html";
                if (!MarkdownRenderer.IsValidPageTemplateFilename(template))
                    throw Invalid(manifest, $"{location}.template must be a single page-template filename with a lowercase .html extension.");
                string templatePath = Path.Combine(templateRoot, template);
                pages.Add(new SitePage(source, destination, templatePath));
            }

            SiteAssetFolder? assets = null;
            if (root.TryGetValue("assets", out object? rawAssets))
            {
                if (rawAssets is not IReadOnlyDictionary<string, object?> assetMapping)
                    throw Invalid(manifest, "assets must be a YAML mapping.");
                ValidateProperties(assetMapping, new[] { "source", "destination" }, manifest, "assets");
                string assetSource = ResolveRelative(sourceRoot, RequiredString(assetMapping, "source", manifest, "assets"), manifest, "assets.source");
                RequireDirectory(assetSource, $"Site manifest '{manifest}': assets.source");
                RejectOverlap(assetSource, outputRoot, "Asset source directory", "output directory");
                string assetDestination = ResolveRelative(outputRoot, RequiredString(assetMapping, "destination", manifest, "assets"), manifest, "assets.destination");
                foreach (SitePage page in pages)
                {
                    if (Overlaps(page.DestinationPath, assetDestination))
                        throw Invalid(manifest, $"assets.destination conflicts with page destination '{page.DestinationPath}'.");
                }
                assets = new SiteAssetFolder(assetSource, assetDestination);
            }

            return new SiteConfiguration(manifest, sourceRoot, templateRoot, outputRoot, pages, assets);
        }

        /// <summary>Rejects mappings with properties outside the site schema.</summary>
        private static void ValidateProperties(IReadOnlyDictionary<string, object?> mapping, string[] allowed, string manifest, string location)
        {
            var allowedNames = new HashSet<string>(allowed, StringComparer.Ordinal);
            foreach (string key in mapping.Keys)
            {
                if (!allowedNames.Contains(key))
                    throw Invalid(manifest, $"{location} contains unsupported property '{key}'.");
            }
        }

        /// <summary>Reads a required non-empty string from a YAML mapping.</summary>
        private static string RequiredString(IReadOnlyDictionary<string, object?> mapping, string name, string manifest, string location)
        {
            if (!mapping.TryGetValue(name, out object? value) || value is not string text || string.IsNullOrWhiteSpace(text))
                throw Invalid(manifest, $"{location}.{name} must be a non-empty string.");
            return text;
        }

        /// <summary>Resolves a relative declaration without allowing traversal or rooted paths.</summary>
        private static string ResolveRelative(string root, string value, string manifest, string location)
        {
            string normalized = value.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
            if (Path.IsPathRooted(normalized) || normalized.Contains(':') || normalized == ".")
                throw Invalid(manifest, $"{location} must be a relative path inside its root.");
            foreach (string segment in normalized.Split(Path.DirectorySeparatorChar))
            {
                if (segment == "..")
                    throw Invalid(manifest, $"{location} must not contain parent traversal.");
            }
            string fullPath = Path.GetFullPath(normalized, root);
            if (_pathComparer.Equals(Path.TrimEndingDirectorySeparator(root), Path.TrimEndingDirectorySeparator(fullPath)) || !IsWithin(fullPath, root))
                throw Invalid(manifest, $"{location} must be a relative path inside its root.");
            return fullPath;
        }

        /// <summary>Requires a configured input directory to exist.</summary>
        private static void RequireDirectory(string path, string location)
        {
            if (!Directory.Exists(path))
                throw new DirectoryNotFoundException($"{location} '{path}' does not exist or is not a directory.");
        }

        /// <summary>Rejects equal or nested input and output paths.</summary>
        private static void RejectOverlap(string first, string second, string firstName, string secondName)
        {
            if (Overlaps(first, second))
                throw new InvalidDataException($"{firstName} '{first}' and {secondName} '{second}' must not overlap.");
        }

        /// <summary>Checks path equality or containment in either direction.</summary>
        private static bool Overlaps(string first, string second) => IsWithin(first, second) || IsWithin(second, first);

        /// <summary>Checks equality or separator-aware containment using platform path casing.</summary>
        private static bool IsWithin(string path, string root)
        {
            string normalizedPath = Path.TrimEndingDirectorySeparator(path);
            string normalizedRoot = Path.TrimEndingDirectorySeparator(root);
            if (_pathComparer.Equals(normalizedPath, normalizedRoot))
                return true;
            string prefix = Path.EndsInDirectorySeparator(normalizedRoot) ? normalizedRoot : normalizedRoot + Path.DirectorySeparatorChar;
            return normalizedPath.StartsWith(prefix, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
        }

        /// <summary>Creates a manifest-specific validation error.</summary>
        private static InvalidDataException Invalid(string manifest, string message) => new InvalidDataException($"Site manifest '{manifest}': {message}");
    }
}
