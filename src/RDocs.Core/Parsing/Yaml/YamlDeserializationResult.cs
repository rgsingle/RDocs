using System.Collections.Generic;
using System.Collections.ObjectModel;
using RDocs.Core.Documents;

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
    public IReadOnlyList<RDocSource> IncludeDirectives { get; }

    /// <summary>
    /// Initializes a parsed YAML document.
    /// </summary>
    public YamlDeserializationResult(
        IReadOnlyDictionary<string, object?> data,
        IReadOnlyList<RDocSource> includeDirectives)
    {
        Data = data;
        IncludeDirectives = new ReadOnlyCollection<RDocSource>(new List<RDocSource>(includeDirectives));
    }
}
