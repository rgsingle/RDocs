using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace RDocs.Core.Parsing.Yaml;

/// <summary>
/// Represents a root directive with its generic value and source locations.
/// </summary>
public sealed class YamlDirective
{
    /// <summary>Gets the directive name.</summary>
    public string Name { get; }

    /// <summary>Gets the parsed directive value.</summary>
    public object? Value { get; }

    /// <summary>Gets the directive key location.</summary>
    public SourceLocation Location { get; }

    /// <summary>Gets the directive value location.</summary>
    public SourceLocation ValueLocation { get; }

    /// <summary>Gets the locations of top-level sequence entries, if any.</summary>
    public IReadOnlyList<SourceLocation> ItemLocations { get; }

    /// <summary>
    /// Initializes a source-located generic directive.
    /// </summary>
    public YamlDirective(string name, object? value, SourceLocation location,
        SourceLocation valueLocation, IReadOnlyList<SourceLocation> itemLocations)
    {
        Name = name;
        Value = value;
        Location = location;
        ValueLocation = valueLocation;
        ItemLocations = new ReadOnlyCollection<SourceLocation>(new List<SourceLocation>(itemLocations));
    }
}
