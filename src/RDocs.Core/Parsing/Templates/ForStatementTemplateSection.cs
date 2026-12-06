namespace RDocs.Core.Parsing.Templates;

/// <summary>
/// Represents a FOR statement in the scanned template.
/// </summary>
public sealed class ForStatementTemplateSection : StatementTemplateSection
{
    /// <summary>
    /// Initializes a FOR statement without validating its operands.
    /// </summary>
    internal ForStatementTemplateSection(RDocTemplate template, string content, int significantStart, string keyword)
        : base(template, content, significantStart, keyword) { }

    /// <summary>
    /// Gets the zero-based loop binding name.
    /// </summary>
    public string Binding
    {
        get
        {
            var parts = TemplateStatementSyntax.ParseLoopBindings(Content, Keyword);
            if (parts is null)
                throw new TemplateParseException("FOR requires '<binding> IN <bound>'.", KeywordLocation);
            var bindings = parts.Value.Bindings;
            if (bindings.Count != 1 || !TemplateStatementSyntax.IsIdentifier(bindings[0].Name))
                throw new TemplateParseException("FOR requires one valid binding name.", KeywordLocation);
            return bindings[0].Name;
        }
    }

    /// <summary>
    /// Gets the upper-bound expression.
    /// </summary>
    public TemplateExpressionReference Bound =>
        ExpressionReferences.Count == 1
            ? ExpressionReferences[0]
            : throw new TemplateParseException("FOR requires exactly one bound expression.", KeywordLocation);

    /// <summary>
    /// Validates the statement's operand shape.
    /// </summary>
    internal void Validate()
    {
        _ = Binding;
        _ = Bound;
    }
}
