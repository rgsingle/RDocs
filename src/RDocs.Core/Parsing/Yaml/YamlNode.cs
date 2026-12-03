namespace RDocs.Core.Parsing.Yaml;

/// <summary>
/// Associates a parsed YAML value with its source location.
/// </summary>
internal sealed class YamlNode
{
    /// <summary>
    /// Gets the parsed value.
    /// </summary>
    public object? Value { get; }

    /// <summary>
    /// Gets the value's source location.
    /// </summary>
    public SourceLocation Location { get; }

    /// <summary>
    /// Initializes a parsed YAML node.
    /// </summary>
    public YamlNode(object? value, SourceLocation location)
    {
        Value = value;
        Location = location;
    }
}
