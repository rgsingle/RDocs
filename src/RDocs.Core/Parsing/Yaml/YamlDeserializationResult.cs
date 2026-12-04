using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace RDocs.Core.Parsing.Yaml;

/// <summary>
/// Represents metadata and include directives parsed from a YAML section.
/// </summary>
public sealed class YamlDeserializationResult
{
    /// <summary>
    /// Gets the local data mapping.
    /// </summary>
    public IReadOnlyDictionary<string, object?> Data { get; }

    /// <summary>
    /// Gets the ordered import declarations.
    /// </summary>
    public IReadOnlyList<RDocImport> Imports { get; }

    /// <summary>
    /// Initializes a parsed YAML document.
    /// </summary>
    public YamlDeserializationResult(
        IReadOnlyDictionary<string, object?> data,
        IReadOnlyList<RDocImport> imports)
    {
        Data = new ReadOnlyDictionary<string, object?>(
            new Dictionary<string, object?>(data, System.StringComparer.Ordinal));
        Imports = new ReadOnlyCollection<RDocImport>(
            new List<RDocImport>(imports));
    }
}
