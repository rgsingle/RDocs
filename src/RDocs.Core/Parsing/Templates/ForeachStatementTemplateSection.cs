namespace RDocs.Core.Parsing.Templates;

/// <summary>
/// Represents a FOREACH block.
/// </summary>
public sealed class ForeachStatementTemplateSection : BlockStatementTemplateSection
{
    /// <summary>
    /// Initializes a FOREACH statement from a parsed header.
    /// </summary>
    internal ForeachStatementTemplateSection(TemplateStatementHeader header)
        : base(header)
    {
    }

    /// <inheritdoc />
    public override string ClosingKeyword => "ENDFOR";
}
