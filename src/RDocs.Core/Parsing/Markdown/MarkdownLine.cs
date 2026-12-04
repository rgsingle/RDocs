namespace RDocs.Core.Parsing.Markdown
{
    /// <summary>Identifies a half-open slice of one source line.</summary>
    internal readonly record struct MarkdownLine(int Start, int End);
}
