using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace RDocs.Core.Parsing.Templates;

/// <summary>
/// Represents a statement delimiter's inner text.
/// </summary>
public sealed class StatementTemplateSection : TemplateSection
{
    /// <summary>
    /// Gets the unmodified text between statement delimiters.
    /// </summary>
    public string Content { get; }

    /// <summary>
    /// Gets the trimmed statement text.
    /// </summary>
    public string Statement { get; }

    /// <summary>
    /// Gets the leading statement keyword.
    /// </summary>
    public string Keyword { get; }

    /// <summary>
    /// Gets the statement keyword location.
    /// </summary>
    public SourceLocation KeywordLocation { get; }

    /// <summary>
    /// Gets dynamic expression references contained by the statement.
    /// </summary>
    public IReadOnlyList<TemplateExpressionReference> ExpressionReferences { get; }

    /// <summary>
    /// Initializes a statement template section.
    /// </summary>
    public StatementTemplateSection(
        string content,
        SourceLocation keywordLocation,
        SourceLocation location,
        string keyword,
        IReadOnlyList<TemplateExpressionReference> expressionReferences)
        : base(location)
    {
        Content = content ?? throw new ArgumentNullException(nameof(content));
        Statement = Content.Trim();
        Keyword = keyword;
        KeywordLocation = keywordLocation;
        ExpressionReferences = new ReadOnlyCollection<TemplateExpressionReference>(
            new List<TemplateExpressionReference>(expressionReferences));
    }
}
