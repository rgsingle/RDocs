namespace RDocs.Core.Parsing.Templates;

/// <summary>
/// Represents a FOR block.
/// </summary>
public sealed class ForStatementTemplateSection : BlockStatementTemplateSection
{
    /// <summary>
    /// Initializes a FOR statement from a parsed header.
    /// </summary>
    internal ForStatementTemplateSection(TemplateStatementHeader header)
        : base(header)
    {
    }

    /// <inheritdoc />
    public override string ClosingKeyword => "ENDFOR";
}
