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
    public IReadOnlyList<RDocDocument> IncludeDirectives { get; }

    /// <summary>
    /// Initializes a parsed YAML document.
    /// </summary>
    public YamlDeserializationResult(
        IReadOnlyDictionary<string, object?> data,
        IReadOnlyList<RDocDocument> includeDirectives)
    {
        Data = data;
        IncludeDirectives = new ReadOnlyCollection<RDocDocument>(
            new List<RDocDocument>(includeDirectives));
    }
}
