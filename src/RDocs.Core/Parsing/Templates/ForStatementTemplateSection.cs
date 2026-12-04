namespace RDocs.Core.Parsing.Templates;

/// <summary>
/// Represents a flat FOR block with one bound expression.
/// </summary>
public sealed class ForStatementTemplateSection
    : BlockStatementTemplateSection
{
    /// <summary>
    /// Initializes and validates a FOR declaration.
    /// </summary>
    internal ForStatementTemplateSection(TemplateStatementHeader header)
        : base(header)
    {
        var inIndex = TemplateStatementSyntax.FindKeyword(header.Payload, "IN");
        if (inIndex < 0)
            throw new TemplateParseException(
                "FOR requires '<binding> IN <bound>'.",
                header.KeywordLocation);
        Binding = header.Payload[..inIndex].Trim();
        if (!TemplateStatementSyntax.IsIdentifier(Binding))
            throw new TemplateParseException(
                "FOR requires one valid binding name.",
                header.KeywordLocation);
        if (header.ExpressionReferences.Count != 1)
            throw new TemplateParseException(
                "FOR requires exactly one bound expression.",
                header.KeywordLocation);
        Bound = header.ExpressionReferences[0];
    }

    /// <inheritdoc />
    public override string ClosingKeyword => "ENDFOR";

    /// <summary>
    /// Gets the zero-based loop binding name.
    /// </summary>
    public string Binding { get; }

    /// <summary>
    /// Gets the upper-bound expression.
    /// </summary>
    public TemplateExpressionReference Bound { get; }

}
