namespace RDocs.Core.Parsing.Markdown
{
    /// Identifies a half-open slice of one source line.
    internal readonly record struct MarkdownLine(int Start, int End);
}
