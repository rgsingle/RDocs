using System.Collections.Generic;

namespace RDocs.Core.Parsing.Yaml;

/// <summary>
/// Holds sequence item nodes until they are materialized as ordinary list values.
/// </summary>
internal sealed class YamlSequenceValue
{
    /// <summary>
    /// Gets the sequence item nodes.
    /// </summary>
    public List<YamlNode> Items { get; }

    /// <summary>
    /// Initializes a parser sequence value.
    /// </summary>
    public YamlSequenceValue(List<YamlNode> items)
    {
        Items = items;
    }
}
