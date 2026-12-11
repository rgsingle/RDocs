using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace RDocs.Core.Parsing.Yaml;

/// <summary>
/// Represents data and generic directives parsed from a YAML section.
/// </summary>
public sealed class YamlDeserializationResult
{
    private Dictionary<object, Dictionary<string, SourceLocation>>? _locations;
    /// <summary>
    /// Gets the local data mapping.
    /// </summary>
    public IReadOnlyDictionary<string, object?> Data { get; }

    /// <summary>
    /// Gets the ordered root directive declarations.
    /// </summary>
    public IReadOnlyList<YamlDirective> Directives { get; }

    /// <summary>
    /// Gets the first ordinary root mapping key location, when available.
    /// </summary>
    public SourceLocation? FirstDataLocation { get; }

    /// <summary>
    /// Initializes a parsed YAML document.
    /// </summary>
    public YamlDeserializationResult(IReadOnlyDictionary<string, object?> data, IReadOnlyList<YamlDirective> directives, SourceLocation? firstDataLocation = null)
    {
        Data = new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>(data, System.StringComparer.Ordinal));

        Directives = new ReadOnlyCollection<YamlDirective>(new List<YamlDirective>(directives));
        FirstDataLocation = firstDataLocation;
    }

    /// <summary>Retains locations of parsed mapping keys for semantic validation.</summary>
    internal void SetLocations(Dictionary<object, Dictionary<string, SourceLocation>> locations, object root)
    {
        _locations = locations;
        if (locations.TryGetValue(root, out var rootLocations))
            locations[Data] = rootLocations;
    }

    /// <summary>Finds the location of a mapping property or sequence item when present.</summary>
    internal SourceLocation? LocationOf(object mapping, string key) =>
        _locations != null && _locations.TryGetValue(mapping, out var locations)
            ? locations.TryGetValue(key, out var location) ? location : System.Linq.Enumerable.FirstOrDefault(locations.Values)
            : null;
}
