using System;

namespace RDocs.Core.Parsing.Templates;

/// <summary>
/// Locates one expression embedded in a statement.
/// </summary>
public sealed class TemplateExpressionReference
{
    /// <summary>
    /// Gets the expression text.
    /// </summary>
    public string Expression { get; }

    /// <summary>
    /// Gets the expression source location.
    /// </summary>
    public SourceLocation Location { get; }

    /// <summary>
    /// Initializes an embedded expression reference.
    /// </summary>
    public TemplateExpressionReference(string expression, SourceLocation location)
    {
        Expression = expression ?? throw new ArgumentNullException(nameof(expression));
        Location = location;
    }
}
