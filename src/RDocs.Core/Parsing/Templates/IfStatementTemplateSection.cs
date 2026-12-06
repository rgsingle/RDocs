namespace RDocs.Core.Parsing.Templates;

/// <summary>
/// Represents an IF or ELSEIF statement.
/// </summary>
public sealed class IfStatementTemplateSection : StatementTemplateSection
{
    /// <summary>
    /// Initializes a conditional statement without validating its operand.
    /// </summary>
    internal IfStatementTemplateSection(RDocTemplate template, string content, int significantStart, string keyword)
        : base(template, content, significantStart, keyword) { }

    /// <summary>
    /// Gets the condition expression.
    /// </summary>
    public TemplateExpressionReference Condition =>
        ExpressionReferences.Count == 1
            ? ExpressionReferences[0]
            : throw new TemplateParseException($"{Keyword} requires exactly one boolean expression.", KeywordLocation);
}
