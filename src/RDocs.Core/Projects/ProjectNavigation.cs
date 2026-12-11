using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using RDocs.Core.Parsing.Yaml;

namespace RDocs.Core.Projects;

/// <summary>Configuration for a page's generated contents list.</summary>
internal sealed record ProjectToc(bool Enabled, int MinLevel, int MaxLevel);

/// <summary>A validated site-navigation item.</summary>
internal sealed record ProjectNavigationItem(string Label, string? Page, string? Fragment, string? Href, IReadOnlyList<ProjectNavigationItem> Children);

/// <summary>Validates navigation declarations and retains their source locations for diagnostics.</summary>
internal static class ProjectNavigation
{
    /// <summary>Reads an optional per-output contents declaration.</summary>
    internal static ProjectToc? ReadToc(IReadOnlyDictionary<string, object?> entry, bool html, YamlDeserializationResult yaml)
    {
        if (!entry.TryGetValue("toc", out object? value)) return null;
        if (!html) throw Error(yaml, entry, "toc", "toc is only supported for HTML output.");
        if (value is not IReadOnlyDictionary<string, object?> map) throw Error(yaml, entry, "toc", "toc must be a mapping.");
        CheckKeys(map, yaml, "enabled", "minLevel", "maxLevel");
        bool enabled = false;
        if (map.TryGetValue("enabled", out object? rawEnabled))
        {
            if (rawEnabled is not bool flag) throw Error(yaml, map, "enabled", "toc.enabled must be a boolean.");
            enabled = flag;
        }
        int min = ReadLevel(map, yaml, "minLevel", 2);
        int max = ReadLevel(map, yaml, "maxLevel", 3);
        if (min > max) throw Error(yaml, map, "minLevel", "toc.minLevel must not exceed toc.maxLevel.");
        return new ProjectToc(enabled, min, max);
    }

    /// <summary>Reads a site menu after all declared output paths are available.</summary>
    internal static IReadOnlyList<ProjectNavigationItem> ReadMenu(IReadOnlyDictionary<string, object?> root, YamlDeserializationResult yaml, string outputRoot, IReadOnlyList<RDocProjectDocument> documents)
    {
        if (!root.TryGetValue("navigation", out object? raw)) return Array.Empty<ProjectNavigationItem>();
        if (raw is not IReadOnlyDictionary<string, object?> map) throw Error(yaml, root, "navigation", "navigation must be a mapping.");
        CheckKeys(map, yaml, "items");
        if (!map.TryGetValue("items", out raw) || raw is not List<object?> items || items.Count == 0)
            throw Error(yaml, map, "items", "navigation.items must be a non-empty sequence.");
        var destinations = new HashSet<string>(StringComparer.Ordinal);
        return ReadItems(items, map, yaml, outputRoot, documents, destinations, 1);
    }

    /// <summary>Validates a menu tree and resolves output declarations without accessing output files.</summary>
    private static IReadOnlyList<ProjectNavigationItem> ReadItems(List<object?> items, IReadOnlyDictionary<string, object?> parent, YamlDeserializationResult yaml, string root, IReadOnlyList<RDocProjectDocument> documents, HashSet<string> destinations, int depth)
    {
        if (depth > 3) throw Error(yaml, parent, "children", "Navigation supports at most three item levels.");
        var result = new List<ProjectNavigationItem>();
        for (int i = 0; i < items.Count; i++)
        {
            object? raw = items[i];
            if (raw is not IReadOnlyDictionary<string, object?> item)
                throw Error(yaml, items, i.ToString(CultureInfo.InvariantCulture), "Each navigation item must be a mapping.");
            CheckKeys(item, yaml, "label", "page", "fragment", "href", "children");
            string label = ReadString(item, yaml, "label");
            string? page = item.ContainsKey("page") ? ReadString(item, yaml, "page") : null;
            string? href = item.ContainsKey("href") ? ReadString(item, yaml, "href") : null;
            string? fragment = item.ContainsKey("fragment") ? ReadString(item, yaml, "fragment") : null;
            if (page != null && href != null) throw Error(yaml, item, "href", "Use either page or href, not both.");
            if (fragment != null && page == null) throw Error(yaml, item, "fragment", "fragment requires page.");
            if (fragment != null && !Regex.IsMatch(fragment, @"\A[A-Za-z0-9_-]+\z"))
                throw Error(yaml, item, "fragment", "fragment must contain only ASCII letters, digits, underscores, or hyphens.");
            if (page != null)
            {
                string path;
                try { path = ProjectPaths.ResolveRelative(root, page, "navigation.page"); }
                catch (Exception e) when (e is ArgumentException or InvalidDataException or NotSupportedException)
                { throw Error(yaml, item, "page", e.Message); }
                var match = documents.FirstOrDefault(d => d.Template != null && ProjectPaths.Comparer.Equals(d.OutputPath, path));
                if (match == null) throw Error(yaml, item, "page", "page must name a declared HTML output.");
                page = match.OutputPath;
                string key = "page:" + (OperatingSystem.IsWindows() ? page.ToUpperInvariant() : page) + "#" + fragment;
                if (!destinations.Add(key)) throw Error(yaml, item, "page", "Duplicate navigation destination.");
            }
            if (href != null)
            {
                bool validFragment = Regex.IsMatch(href, @"\A#[A-Za-z0-9_-]+\z");
                bool validAbsolute = Uri.TryCreate(href, UriKind.Absolute, out Uri? uri) &&
                    (uri.Scheme == "http" || uri.Scheme == "https" || uri.Scheme == "mailto") &&
                    !href.Any(c => char.IsControl(c) || char.IsWhiteSpace(c) || c == '\\');
                if (!validFragment && !validAbsolute) throw Error(yaml, item, "href", "href must be an HTTP, HTTPS, mailto, or same-page fragment URL.");
                if (!destinations.Add("href:" + href)) throw Error(yaml, item, "href", "Duplicate navigation destination.");
            }
            IReadOnlyList<ProjectNavigationItem> children = Array.Empty<ProjectNavigationItem>();
            if (item.TryGetValue("children", out object? childValue))
            {
                if (childValue is not List<object?> childItems || childItems.Count == 0)
                    throw Error(yaml, item, "children", "children must be a non-empty sequence.");
                children = ReadItems(childItems, item, yaml, root, documents, destinations, depth + 1);
            }
            if (page == null && href == null && children.Count == 0)
                throw Error(yaml, item, "label", "A navigation item requires a destination or children.");
            result.Add(new ProjectNavigationItem(label, page, fragment, href, children));
        }
        return result.AsReadOnly();
    }

    /// <summary>Reads a bounded heading level.</summary>
    private static int ReadLevel(IReadOnlyDictionary<string, object?> map, YamlDeserializationResult yaml, string key, int fallback)
    {
        if (!map.TryGetValue(key, out object? value)) return fallback;
        if (value is int number && number >= 1 && number <= 6) return number;
        if (value is long longNumber && longNumber >= 1 && longNumber <= 6) return (int)longNumber;
        throw Error(yaml, map, key, $"toc.{key} must be an integer from 1 to 6.");
    }

    /// <summary>Reads a required nonempty string.</summary>
    private static string ReadString(IReadOnlyDictionary<string, object?> map, YamlDeserializationResult yaml, string key) =>
        map.TryGetValue(key, out object? value) && value is string text && !string.IsNullOrWhiteSpace(text)
            ? text : throw Error(yaml, map, key, $"{key} must be a non-empty string.");

    /// <summary>Rejects unknown properties at their source location.</summary>
    private static void CheckKeys(IReadOnlyDictionary<string, object?> map, YamlDeserializationResult yaml, params string[] allowed)
    {
        foreach (string key in map.Keys)
            if (!allowed.Contains(key, StringComparer.Ordinal)) throw Error(yaml, map, key, $"Unsupported property '{key}'.");
    }

    /// <summary>Reports a configuration error with its YAML source position.</summary>
    private static InvalidDataException Error(YamlDeserializationResult yaml, object map, string key, string message) =>
        new($"{yaml.LocationOf(map, key) ?? yaml.FirstDataLocation}: {message}");
}
