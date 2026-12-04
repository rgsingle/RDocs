namespace RDocs.Core.Parsing.Markdown
{
    /// <summary>
    /// Describes a half-open character span within the original Markdown source.
    /// </summary>
    public readonly record struct MarkdownSpan(int Start, int Length, int Line, int Column);
}
