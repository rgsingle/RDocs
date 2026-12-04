using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace RDocs.Core.Parsing.Templates;

/// <summary>
/// Represents a flat FOREACH block with optional index and destructuring.
/// </summary>
public sealed class ForeachStatementTemplateSection
    : BlockStatementTemplateSection
{
    /// <summary>
    /// Initializes and validates a FOREACH declaration.
    /// </summary>
    internal ForeachStatementTemplateSection(TemplateStatementHeader header)
        : base(header)
    {
        var inIndex = TemplateStatementSyntax.FindKeyword(header.Payload, "IN");
        if (inIndex < 0)
            throw new TemplateParseException(
                "FOREACH requires '<bindings> IN <source>'.",
                header.KeywordLocation);

        var names = TemplateStatementSyntax.SplitTopLevel(
                header.Payload[..inIndex])
            .Select(value => value.Text.Trim())
            .ToList();
        if (names.Count == 0 ||
            names.Any(name => !TemplateStatementSyntax.IsIdentifier(name)))
            throw new TemplateParseException(
                "FOREACH requires valid comma-separated binding names.",
                header.KeywordLocation);
        Bindings = new ReadOnlyCollection<string>(names);

        var remainder = header.Payload[(inIndex + 2)..];
        var indexIndex =
            TemplateStatementSyntax.FindKeyword(remainder, "INDEX");
        if (indexIndex >= 0)
        {
            IndexBinding = remainder[(indexIndex + 5)..].Trim();
            if (!TemplateStatementSyntax.IsIdentifier(IndexBinding))
                throw new TemplateParseException(
                    "FOREACH INDEX requires one valid binding name.",
                    header.KeywordLocation);
        }

        if (header.ExpressionReferences.Count != 1)
            throw new TemplateParseException(
                "FOREACH requires exactly one enumerable expression.",
                header.KeywordLocation);
        Source = header.ExpressionReferences[0];
    }

    /// <inheritdoc />
    public override string ClosingKeyword => "ENDFOR";

    /// <summary>
    /// Gets ordered element or destructuring binding names.
    /// </summary>
    public IReadOnlyList<string> Bindings { get; }

    /// <summary>
    /// Gets the enumerable source expression.
    /// </summary>
    public TemplateExpressionReference Source { get; }

    /// <summary>
    /// Gets the optional zero-based index binding.
    /// </summary>
    public string? IndexBinding { get; }
}
