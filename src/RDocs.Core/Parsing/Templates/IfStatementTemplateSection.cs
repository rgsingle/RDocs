using System;

namespace RDocs.Core.Parsing.Templates;

/// <summary>
/// Represents one flat IF or ELSEIF condition.
/// </summary>
public sealed class IfStatementTemplateSection
    : BlockStatementTemplateSection
{
    /// <summary>
    /// Initializes and validates a conditional expression operand.
    /// </summary>
    internal IfStatementTemplateSection(TemplateStatementHeader header)
        : base(header)
    {
        if (header.ExpressionReferences.Count != 1)
            throw new TemplateParseException(
                $"{header.Keyword} requires exactly one boolean expression.",
                header.KeywordLocation);
        Condition = header.ExpressionReferences[0];
    }

    /// <inheritdoc />
    public override string ClosingKeyword => "ENDIF";

    /// <summary>
    /// Gets the condition expression.
    /// </summary>
    public TemplateExpressionReference Condition { get; }

    /// <summary>
    /// Gets the linked false-branch target.
    /// </summary>
    public int FalseTarget { get; internal set; } = -1;

}
