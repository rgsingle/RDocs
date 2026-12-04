using System;

namespace RDocs.Core.Parsing.Templates;

/// <summary>
/// Represents a comment delimiter's inner text.
/// </summary>
public sealed class CommentTemplateSection : TemplateSection
{
    /// <summary>
    /// Gets the unmodified comment text.
    /// </summary>
    public string Content { get; }

    /// <summary>
    /// Initializes a comment template section.
    /// </summary>
    public CommentTemplateSection(string content, SourceLocation location)
        : base(location)
    {
        Content = content ?? throw new ArgumentNullException(nameof(content));
    }

    /// <summary>
    /// Parses one comment delimiter and advances the parser cursor.
    /// </summary>
    internal static CommentTemplateSection Parse(
        TemplateParser parser,
        int delimiterStart)
    {
        var (content, significantStart, endOffset) =
            parser.ReadDelimited(delimiterStart);
        parser.AdvanceTo(endOffset);
        return new CommentTemplateSection(
            content,
            parser.LocationAt(significantStart));
    }

}
