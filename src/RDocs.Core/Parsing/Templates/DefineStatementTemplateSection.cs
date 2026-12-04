namespace RDocs.Core.Parsing.Templates;


/// <summary>
/// Represents a named flat definition range.
/// </summary>
public sealed class DefineStatementTemplateSection
    : BlockStatementTemplateSection
{
    /// <summary>
    /// Initializes a definition name literal.
    /// </summary>
    internal DefineStatementTemplateSection(TemplateStatementHeader header)
        : base(header)
    {
        Name = TemplateStatementSyntax.ParseStringLiteral(
            header.Payload,
            header.PayloadLocation);
    }

    /// <inheritdoc />
    public override string ClosingKeyword => "ENDDEFINE";

    /// <summary>
    /// Gets the case-sensitive definition name.
    /// </summary>
    public string Name { get; }

}
