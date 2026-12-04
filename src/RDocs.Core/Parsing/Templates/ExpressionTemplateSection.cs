using System;

namespace RDocs.Core.Parsing.Templates;

/// <summary>
/// Represents an expression delimiter's inner text.
/// </summary>
public sealed class ExpressionTemplateSection : TemplateSection
{
    /// <summary>
    /// Gets the trimmed expression text.
    /// </summary>
    public string Expression { get; }

    /// <summary>
    /// Gets the unmodified text between expression delimiters.
    /// </summary>
    public string Content { get; }

    /// <summary>
    /// Initializes an expression template section.
    /// </summary>
    public ExpressionTemplateSection(string content, SourceLocation location)
        : base(location)
    {
        Content = content ?? throw new ArgumentNullException(nameof(content));
        Expression = Content.Trim();
    }

    /// <summary>
    /// Parses one expression delimiter and advances the parser cursor.
    /// </summary>
    internal static ExpressionTemplateSection Parse(
        TemplateParser parser,
        int delimiterStart)
    {
        var (content, significantStart, endOffset) =
            parser.ReadDelimited(delimiterStart);
        parser.AdvanceTo(endOffset);
        return new ExpressionTemplateSection(
            content,
            parser.LocationAt(significantStart));
    }

}
