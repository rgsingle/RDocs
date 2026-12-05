namespace RDocs.Core.Parsing.Yaml;

/// <summary>
/// Represents one line of YAML source text.
/// </summary>
internal sealed class YamlLine
{
    /// <summary>
    /// Gets the original source text without the line ending.
    /// </summary>
    public string Text { get; }

    /// <summary>
    /// Gets the one-based source line number.
    /// </summary>
    public int Number { get; }

    /// <summary>
    /// Gets the zero-based source offset.
    /// </summary>
    public int Offset { get; }

    /// <summary>
    /// Gets whether the source line ended with a line break.
    /// </summary>
    public bool HasLineBreak { get; }

    /// <summary>
    /// Initializes a YAML source line.
    /// </summary>
    public YamlLine(string text, int number, int offset, bool hasLineBreak)
    {
        Text = text;
        Number = number;
        Offset = offset;
        HasLineBreak = hasLineBreak;
    }
}
