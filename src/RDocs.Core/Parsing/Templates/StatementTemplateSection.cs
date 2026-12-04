using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace RDocs.Core.Parsing.Templates;

/// <summary>
/// Provides immutable keyword and source data for a flat statement section.
/// </summary>
public abstract class StatementTemplateSection : TemplateSection
{
    /// <summary>
    /// Initializes common statement data from a parsed header.
    /// </summary>
    private protected StatementTemplateSection(TemplateStatementHeader header)
        : base(header.Location)
    {
        Content = header.Content;
        Statement = header.Content.Trim();
        Payload = header.Payload;
        Keyword = header.Keyword;
        KeywordLocation = header.KeywordLocation;
        ExpressionReferences = new ReadOnlyCollection<TemplateExpressionReference>(
            new List<TemplateExpressionReference>(header.ExpressionReferences));
    }

    /// <summary>
    /// Gets the unmodified delimiter content.
    /// </summary>
    public string Content { get; }

    /// <summary>
    /// Gets the trimmed full statement text.
    /// </summary>
    public string Statement { get; }

    /// <summary>
    /// Gets the trimmed payload after the keyword.
    /// </summary>
    public string Payload { get; }

    /// <summary>
    /// Gets the case-sensitive leading keyword.
    /// </summary>
    public string Keyword { get; }

    /// <summary>
    /// Gets the keyword source location.
    /// </summary>
    public SourceLocation KeywordLocation { get; }

    /// <summary>
    /// Gets located expression operands embedded in this statement.
    /// </summary>
    public IReadOnlyList<TemplateExpressionReference> ExpressionReferences { get; }

}
