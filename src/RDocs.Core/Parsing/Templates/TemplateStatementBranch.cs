using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace RDocs.Core.Parsing.Templates;

/// <summary>
/// Stores a conditional branch header and its parsed body.
/// </summary>
public sealed class TemplateStatementBranch
{
    /// <summary>
    /// Initializes a conditional branch from its parsed header and body.
    /// </summary>
    internal TemplateStatementBranch(
        TemplateStatementHeader header,
        IReadOnlyList<TemplateSection> body)
    {
        Keyword = header.Keyword;
        KeywordLocation = header.KeywordLocation;
        Location = header.Location;
        ExpressionReferences = new ReadOnlyCollection<TemplateExpressionReference>(
            new List<TemplateExpressionReference>(header.ExpressionReferences));
        Body = new ReadOnlyCollection<TemplateSection>(
            new List<TemplateSection>(body));
    }

    /// <summary>
    /// Gets the branch keyword.
    /// </summary>
    public string Keyword { get; }

    /// <summary>
    /// Gets the branch keyword location.
    /// </summary>
    public SourceLocation KeywordLocation { get; }

    /// <summary>
    /// Gets the primary branch statement location.
    /// </summary>
    public SourceLocation Location { get; }

    /// <summary>
    /// Gets expressions contained by the branch statement.
    /// </summary>
    public IReadOnlyList<TemplateExpressionReference> ExpressionReferences { get; }

    /// <summary>
    /// Gets the immutable parsed branch body.
    /// </summary>
    public IReadOnlyList<TemplateSection> Body { get; }
}
