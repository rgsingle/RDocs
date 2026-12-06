using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using RDocs.Dynamic;

namespace RDocs.Core.Parsing.Templates;

/// <summary>
/// Provides immutable keyword, operands, and source data for a statement.
/// </summary>
public class StatementTemplateSection : TemplateSection
{
    private static readonly HashSet<string> _knownKeywords =
    [
        "IF", "ELSEIF", "ELSE", "ENDIF", "FOR", "FOREACH", "ENDFOR", "INCLUDE"
    ];

    /// <summary>
    /// Gets the unmodified delimiter content.
    /// </summary>
    public string Content { get; }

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

    /// <summary>
    /// Gets the location of the first significant payload character.
    /// </summary>
    internal SourceLocation PayloadLocation { get; }

    /// <summary>
    /// Gets the template-relative start of the statement keyword.
    /// </summary>
    internal int SignificantStart { get; }

    /// <summary>
    /// Initializes a statement from its scanned delimiter content.
    /// </summary>
    internal StatementTemplateSection(RDocTemplate template, string content, int significantStart,
        string keyword)
        : this(template, content, significantStart, keyword,
            LocateExpressionReferences(template, content, significantStart, keyword))
    {
    }

    /// <summary>
    /// Initializes the located statement and its expression references.
    /// </summary>
    private StatementTemplateSection(RDocTemplate template, string content, int significantStart,
        string keyword, List<TemplateExpressionReference> references)
        : base(references.Count > 0 ? references[0].Location : template.LocationAt(significantStart))
    {
        Content = content;
        Keyword = keyword;
        SignificantStart = significantStart;
        KeywordLocation = template.LocationAt(significantStart);
        var remainder = content.Trim()[keyword.Length..];
        Payload = remainder.Trim();
        PayloadLocation = template.LocationAt(
            significantStart + keyword.Length + RDocTemplate.CountLeadingWhitespace(remainder));
        ExpressionReferences = new ReadOnlyCollection<TemplateExpressionReference>(references);
    }

    /// <summary>
    /// Reads the case-sensitive statement keyword from delimiter content.
    /// </summary>
    internal static string ReadKeyword(string content)
    {
        var statement = content.Trim();
        var end = 0;
        while (end < statement.Length && !char.IsWhiteSpace(statement[end]))
            end++;
        return statement[..end];
    }

    /// <summary>
    /// Validates statement keywords and reserved or duplicate bindings.
    /// </summary>
    internal void Validate(RDocTemplate template)
    {
        if (Keyword.Length == 0)
            throw new TemplateParseException("Template statement cannot be empty.", KeywordLocation);
        if (!_knownKeywords.Contains(Keyword))
            throw new TemplateParseException(
                $"Unknown or unsupported template statement keyword '{Keyword}'.", KeywordLocation);

        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (name, location) in GetLoopBindings(template))
        {
            if (ExpressionParser.IsReservedVariableName(name))
                throw new TemplateParseException($"Reserved {Keyword} binding name '{name}'.", location);
            if (!names.Add(name))
                throw new TemplateParseException($"Duplicate {Keyword} binding name '{name}'.", location);
        }
        ValidateIncludeBindings(template);
    }

    /// <summary>
    /// Enumerates loop bindings and their source locations without validating them.
    /// </summary>
    internal IEnumerable<(string Name, SourceLocation Location)> GetLoopBindings(RDocTemplate template)
    {
        if (Keyword is not ("FOR" or "FOREACH"))
            yield break;

        var parts = TemplateStatementSyntax.ParseLoopBindings(Content, Keyword);
        if (parts is null)
            yield break;
        var bodyOffset = SignificantStart + Keyword.Length;
        foreach (var (name, offset) in parts.Value.Bindings)
            if (TemplateStatementSyntax.IsIdentifier(name))
                yield return (name, template.LocationAt(bodyOffset + offset));
        if (parts.Value.Index is { } index && TemplateStatementSyntax.IsIdentifier(index.Name))
            yield return (index.Name, template.LocationAt(bodyOffset + index.Offset));
    }

    /// <summary>
    /// Rejects reserved names introduced by INCLUDE mappings.
    /// </summary>
    private void ValidateIncludeBindings(RDocTemplate template)
    {
        if (Keyword != "INCLUDE")
            return;
        var body = Content.Trim()[Keyword.Length..];
        var withIndex = TemplateStatementSyntax.FindKeyword(body, "WITH");
        if (withIndex < 0)
            return;
        var mappings = body[(withIndex + 4)..];
        foreach (var (mapping, relativeStart) in TemplateStatementSyntax.SplitTopLevel(mappings))
        {
            var asIndex = TemplateStatementSyntax.FindKeyword(mapping, "AS");
            var targetStart = asIndex < 0 ? 0 : asIndex + 2;
            var targetText = mapping[targetStart..];
            var target = targetText.Trim();
            if (!TemplateStatementSyntax.IsIdentifier(target))
                continue;
            var offset = SignificantStart + Keyword.Length + withIndex + 4 +
                relativeStart + targetStart + RDocTemplate.CountLeadingWhitespace(targetText);
            if (ExpressionParser.IsReservedVariableName(target))
                throw new TemplateParseException(
                    $"Reserved INCLUDE binding name '{target}'.", template.LocationAt(offset));
        }
    }

    /// <summary>
    /// Locates statement expression payloads without parsing expressions.
    /// </summary>
    private static List<TemplateExpressionReference> LocateExpressionReferences(
        RDocTemplate template, string content, int significantStart, string keyword)
    {
        var references = new List<TemplateExpressionReference>();
        var bodyStart = significantStart + keyword.Length;
        var body = content.Trim()[keyword.Length..];
        if (keyword is "IF" or "ELSEIF")
        {
            AddReference(template, references, body, bodyStart, 0);
            return references;
        }
        if (keyword is "FOR" or "FOREACH")
        {
            var inIndex = TemplateStatementSyntax.FindKeyword(body, "IN");
            if (inIndex >= 0)
            {
                var expressionStart = inIndex + 2;
                var expression = body[expressionStart..];
                var indexIndex = TemplateStatementSyntax.FindKeyword(expression, "INDEX");
                if (indexIndex >= 0)
                    expression = expression[..indexIndex];
                AddReference(template, references, expression, bodyStart, expressionStart);
            }
            return references;
        }
        var withIndex = TemplateStatementSyntax.FindKeyword(body, "WITH");
        if (withIndex >= 0)
        {
            var mappings = body[(withIndex + 4)..];
            foreach (var (mapping, relativeStart) in TemplateStatementSyntax.SplitTopLevel(mappings))
            {
                var asIndex = TemplateStatementSyntax.FindKeyword(mapping, "AS");
                var source = asIndex >= 0 ? mapping[..asIndex] : mapping;
                AddReference(template, references, source, bodyStart, withIndex + 4 + relativeStart);
            }
        }
        return references;
    }

    /// <summary>
    /// Adds one non-empty, source-located expression reference.
    /// </summary>
    private static void AddReference(RDocTemplate template,
        List<TemplateExpressionReference> references, string text, int bodyStart, int relativeStart)
    {
        var expression = text.Trim();
        if (expression.Length != 0)
            references.Add(new TemplateExpressionReference(expression,
                template.LocationAt(bodyStart + relativeStart + RDocTemplate.CountLeadingWhitespace(text))));
    }
}
