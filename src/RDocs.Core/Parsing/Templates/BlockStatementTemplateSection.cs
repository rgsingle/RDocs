using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace RDocs.Core.Parsing.Templates;

/// <summary>
/// Provides balanced nested-body behavior for opening statement blocks.
/// </summary>
public abstract class BlockStatementTemplateSection : StatementTemplateSection
{
    private IReadOnlyList<TemplateSection> _body = Array.Empty<TemplateSection>();
    private SourceLocation? _closingKeywordLocation;

    /// <summary>
    /// Initializes a block statement from a parsed header.
    /// </summary>
    private protected BlockStatementTemplateSection(TemplateStatementHeader header)
        : base(header)
    {
    }

    /// <summary>
    /// Gets the parsed primary body of the block.
    /// </summary>
    public IReadOnlyList<TemplateSection> Body => _body;

    /// <summary>
    /// Gets the keyword that terminates this block.
    /// </summary>
    public abstract string ClosingKeyword { get; }

    /// <summary>
    /// Gets the closing keyword source location after successful parsing.
    /// </summary>
    public SourceLocation? ClosingKeywordLocation => _closingKeywordLocation;

    /// <summary>
    /// Parses the block body and consumes its closing statement.
    /// </summary>
    internal virtual void ParseBody(TemplateParser parser)
    {
        var boundaries = new HashSet<string>(StringComparer.Ordinal)
        {
            ClosingKeyword
        };
        var (body, boundary) = parser.ParseUntil(boundaries, ClosingKeyword);
        if (boundary is null)
            throw MissingTerminator();

        SetBody(body);
        CompleteBoundary(parser, boundary);
    }

    /// <summary>
    /// Stores an immutable parsed body.
    /// </summary>
    protected void SetBody(IReadOnlyList<TemplateSection> body)
    {
        ArgumentNullException.ThrowIfNull(body);
        _body = new ReadOnlyCollection<TemplateSection>(
            new List<TemplateSection>(body));
    }

    /// <summary>
    /// Consumes and records an expected closing statement.
    /// </summary>
    private protected void CompleteBoundary(
        TemplateParser parser,
        TemplateStatementHeader boundary)
    {
        if (boundary.Keyword != ClosingKeyword)
            throw new TemplateParseException(
                $"Template statement keyword '{boundary.Keyword}' does not match expected '{ClosingKeyword}'.",
                boundary.KeywordLocation);

        parser.AdvanceTo(boundary.EndOffset);
        _closingKeywordLocation = boundary.KeywordLocation;
    }

    /// <summary>
    /// Creates a located error for a missing closing statement.
    /// </summary>
    protected TemplateParseException MissingTerminator() =>
        new(
            $"Template block '{Keyword}' is missing closing statement '{ClosingKeyword}'.",
            KeywordLocation);
}
