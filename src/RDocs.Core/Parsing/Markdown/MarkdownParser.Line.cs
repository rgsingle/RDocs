namespace RDocs.Core.Parsing.Markdown;

public sealed partial class MarkdownParser
{
    /// <summary>Identifies a half-open slice of one source line.</summary>
    private readonly record struct Line(int Start, int End);
}
