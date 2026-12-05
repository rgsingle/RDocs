namespace RDocs.Core.Parsing.Markdown
{
    /// Describes a half-open character span within the original Markdown source.
    public readonly record struct MarkdownSpan(int Start, int Length, int Line, int Column);
}
