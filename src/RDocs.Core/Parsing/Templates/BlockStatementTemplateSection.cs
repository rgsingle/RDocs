namespace RDocs.Core.Parsing.Templates;


/// <summary>
/// Represents an opening block statement linked to its flat end target.
/// </summary>
public abstract class BlockStatementTemplateSection
    : StatementTemplateSection
{
    /// <summary>
    /// Initializes a flat block opening section.
    /// </summary>
    private protected BlockStatementTemplateSection(
        TemplateStatementHeader header)
        : base(header)
    {
    }

    /// <summary>
    /// Gets the required closing keyword.
    /// </summary>
    public abstract string ClosingKeyword { get; }

    /// <summary>
    /// Gets the resolved closing keyword location.
    /// </summary>
    public SourceLocation ClosingKeywordLocation { get; internal set; }

    /// <summary>
    /// Gets the exclusive target after this block.
    /// </summary>
    public int EndTarget { get; internal set; } = -1;

    /// <summary>
    /// Creates a located error for a missing closer.
    /// </summary>
    internal TemplateParseException MissingTerminator() =>
        new(
            $"Template block '{Keyword}' is missing closing statement '{ClosingKeyword}'.",
            KeywordLocation);
}
