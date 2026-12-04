using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace RDocs.Core.Parsing.Templates;

/// <summary>
/// Represents a literal-reference INCLUDE or CALL statement.
/// </summary>
public sealed class SimpleStatementTemplateSection
    : StatementTemplateSection
{
    /// <summary>
    /// Initializes and validates one INCLUDE or CALL payload.
    /// </summary>
    internal SimpleStatementTemplateSection(TemplateStatementHeader header)
        : base(header)
    {
        var withIndex =
            TemplateStatementSyntax.FindKeyword(header.Payload, "WITH");
        var targetText = (withIndex < 0
                ? header.Payload
                : header.Payload[..withIndex])
            .Trim();
        Target = TemplateStatementSyntax.ParseStringLiteral(
            targetText,
            header.PayloadLocation);
        Mappings = withIndex < 0
            ? Array.Empty<TemplateWithMapping>()
            : ParseMappings(
                header,
                withIndex);
    }

    /// <summary>
    /// Gets the literal included path or definition name.
    /// </summary>
    public string Target { get; }

    /// <summary>
    /// Gets immutable ordered WITH mappings, or an empty list when absent.
    /// </summary>
    public IReadOnlyList<TemplateWithMapping> Mappings { get; }

    /// <summary>
    /// Gets whether this statement explicitly supplied WITH.
    /// </summary>
    public bool HasWith => Mappings.Count > 0;

    /// <summary>
    /// Parses and validates WITH source and target operands.
    /// </summary>
    private static IReadOnlyList<TemplateWithMapping> ParseMappings(
        TemplateStatementHeader header,
        int withIndex)
    {
        var mappingText = header.Payload[(withIndex + 4)..].Trim();
        var parts = TemplateStatementSyntax.SplitTopLevel(mappingText);
        if (parts.Count == 0 ||
            parts.Exists(part => string.IsNullOrWhiteSpace(part.Text)) ||
            parts.Count != header.ExpressionReferences.Count)
            throw new TemplateParseException(
                "WITH requires at least one valid source-to-target mapping.",
                header.KeywordLocation);

        var names = new HashSet<string>(StringComparer.Ordinal);
        var mappings = new List<TemplateWithMapping>();
        for (var index = 0; index < parts.Count; index++)
        {
            var part = parts[index].Text;
            var asIndex =
                TemplateStatementSyntax.FindKeyword(part, "AS");
            var target = (asIndex < 0
                    ? part
                    : part[(asIndex + 2)..])
                .Trim();
            if (!TemplateStatementSyntax.IsIdentifier(target) ||
                !names.Add(target))
                throw new TemplateParseException(
                    $"WITH target '{target}' is invalid or duplicated.",
                    header.KeywordLocation);

            mappings.Add(new TemplateWithMapping(
                header.ExpressionReferences[index],
                target));
        }
        return new ReadOnlyCollection<TemplateWithMapping>(mappings);
    }
}
