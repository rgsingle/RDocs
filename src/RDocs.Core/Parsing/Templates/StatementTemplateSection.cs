using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace RDocs.Core.Parsing.Templates;

/// <summary>
/// Provides common data for a parsed template statement.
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
        Keyword = header.Keyword;
        KeywordLocation = header.KeywordLocation;
        ExpressionReferences = new ReadOnlyCollection<TemplateExpressionReference>(
            new List<TemplateExpressionReference>(header.ExpressionReferences));
    }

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
    /// Parses a statement and delegates block bodies to the selected subtype.
    /// </summary>
    internal static StatementTemplateSection Parse(
        TemplateParser parser,
        TemplateStatementHeader header)
    {
        StatementTemplateSection section = header.Keyword switch
        {
            "IF" => new IfStatementTemplateSection(header),
            "FOR" => new ForStatementTemplateSection(header),
            "FOREACH" => new ForeachStatementTemplateSection(header),
            "DEFINE" => new DefineStatementTemplateSection(header),
            _ => new SimpleStatementTemplateSection(header)
        };

        parser.AdvanceTo(header.EndOffset);
        if (section is BlockStatementTemplateSection block)
            block.ParseBody(parser);

        return section;
    }
}
