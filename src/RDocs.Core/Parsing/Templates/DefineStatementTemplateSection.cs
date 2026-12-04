namespace RDocs.Core.Parsing.Templates;

/// <summary>
/// Represents a DEFINE block.
/// </summary>
public sealed class DefineStatementTemplateSection : BlockStatementTemplateSection
{
    /// <summary>
    /// Initializes a DEFINE statement from a parsed header.
    /// </summary>
    internal DefineStatementTemplateSection(TemplateStatementHeader header)
        : base(header)
    {
    }

    /// <inheritdoc />
    public override string ClosingKeyword => "ENDDEFINE";
}
