using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace RDocs.Core.Parsing;

/// <summary>
/// Represents the local data and import declarations parsed from a YAML section.
/// </summary>
internal sealed class RDocYamlDocument
{
    /// <summary>
    /// Gets the local data mapping.
    /// </summary>
    public IReadOnlyDictionary<string, object?> Data { get; }

    /// <summary>
    /// Gets the ordered import declarations.
    /// </summary>
    public IReadOnlyList<RDocSource> Imports { get; }

    /// <summary>
    /// Initializes a parsed YAML document.
    /// </summary>
    public RDocYamlDocument(IReadOnlyDictionary<string, object?> data, IReadOnlyList<RDocSource> imports)
    {
        Data = data;
        Imports = new ReadOnlyCollection<RDocSource>(new List<RDocSource>(imports));
    }
}
