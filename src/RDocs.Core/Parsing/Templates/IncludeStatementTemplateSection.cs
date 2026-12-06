using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace RDocs.Core.Parsing.Templates;

/// <summary>
/// Represents a literal-reference INCLUDE statement.
/// </summary>
public sealed class IncludeStatementTemplateSection
    : StatementTemplateSection
{
    /// <summary>
    /// Initializes an INCLUDE statement with its resolved path.
    /// </summary>
    internal IncludeStatementTemplateSection(
        RDocTemplate template,
        string content,
        int significantStart,
        string keyword
    )
        : base(template, content, significantStart, keyword)
    {
        IncludePath = template.ResolveInclude(this);
    }

    /// <summary>
    /// Gets the literal included path.
    /// </summary>
    public string Target
    {
        get
        {
            var withIndex = TemplateStatementSyntax.FindKeyword(Payload, "WITH");
            var text = withIndex < 0 ? Payload : Payload[..withIndex];
            return TemplateStatementSyntax.ParseStringLiteral(text, PayloadLocation);
        }
    }

    /// <summary>
    /// Gets the resolved absolute INCLUDE target.
    /// </summary>
    public string IncludePath { get; }

    /// <summary>
    /// Gets immutable ordered WITH mappings, or an empty list when absent.
    /// </summary>
    public IReadOnlyList<TemplateWithMapping> Mappings
    {
        get
        {
            var withIndex = TemplateStatementSyntax.FindKeyword(Payload, "WITH");
            return withIndex < 0 ? Array.Empty<TemplateWithMapping>() : ParseMappings(withIndex);
        }
    }

    /// <summary>
    /// Parses and validates WITH source and target operands.
    /// </summary>
    private IReadOnlyList<TemplateWithMapping> ParseMappings(int withIndex)
    {
        var mappingText = Payload[(withIndex + 4)..].Trim();
        var parts = TemplateStatementSyntax.SplitTopLevel(mappingText);
        if (parts.Count == 0 ||
            parts.Exists(part => string.IsNullOrWhiteSpace(part.Text)) ||
            parts.Count != ExpressionReferences.Count)
            throw new TemplateParseException(
                "WITH requires at least one valid source-to-target mapping.",
                KeywordLocation);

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
                    KeywordLocation);

            mappings.Add(new TemplateWithMapping(
                ExpressionReferences[index],
                target));
        }
        return new ReadOnlyCollection<TemplateWithMapping>(mappings);
    }
}
