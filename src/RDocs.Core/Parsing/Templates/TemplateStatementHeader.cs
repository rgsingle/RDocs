using System;
using System.Collections.Generic;

namespace RDocs.Core.Parsing.Templates;

/// <summary>
/// Holds a parsed statement header while its concrete section is constructed.
/// </summary>
internal sealed class TemplateStatementHeader
{
    /// <summary>
    /// Initializes parsed statement header values.
    /// </summary>
    private TemplateStatementHeader(
        string content,
        string payload,
        SourceLocation payloadLocation,
        int endOffset,
        string keyword,
        SourceLocation keywordLocation,
        SourceLocation location,
        IReadOnlyList<TemplateExpressionReference> expressionReferences)
    {
        Content = content;
        Payload = payload;
        PayloadLocation = payloadLocation;
        EndOffset = endOffset;
        Keyword = keyword;
        KeywordLocation = keywordLocation;
        Location = location;
        ExpressionReferences = expressionReferences;
    }

    /// <summary>
    /// Gets the unmodified text between statement delimiters.
    /// </summary>
    public string Content { get; }

    /// <summary>
    /// Gets the trimmed statement payload after its keyword.
    /// </summary>
    public string Payload { get; }

    /// <summary>
    /// Gets the first significant payload character location.
    /// </summary>
    public SourceLocation PayloadLocation { get; }

    /// <summary>
    /// Gets the offset immediately after the statement delimiter.
    /// </summary>
    public int EndOffset { get; }

    /// <summary>
    /// Gets the leading statement keyword.
    /// </summary>
    public string Keyword { get; }

    /// <summary>
    /// Gets the statement keyword location.
    /// </summary>
    public SourceLocation KeywordLocation { get; }

    /// <summary>
    /// Gets the primary statement location.
    /// </summary>
    public SourceLocation Location { get; }

    /// <summary>
    /// Gets expression references embedded in the statement.
    /// </summary>
    public IReadOnlyList<TemplateExpressionReference> ExpressionReferences { get; }

    /// <summary>
    /// Parses and validates a statement header without advancing the cursor.
    /// </summary>
    public static TemplateStatementHeader Parse(
        TemplateParser parser,
        int delimiterStart)
    {
        var (content, significantStart, endOffset) =
            parser.ReadDelimited(delimiterStart);
        var statement = content.Trim();
        var keywordEnd = 0;
        while (keywordEnd < statement.Length &&
               !char.IsWhiteSpace(statement[keywordEnd]))
            keywordEnd++;

        var keyword = statement[..keywordEnd];
        var keywordLocation = parser.LocationAt(significantStart);
        ValidateKeyword(keyword, keywordLocation);
        var references = LocateExpressionReferences(
            parser,
            content,
            significantStart,
            keyword);
        ValidateLoopBindings(
            parser,
            content,
            significantStart,
            keyword);

        var payload = statement[keyword.Length..].Trim();
        var payloadLeading = TemplateParser.CountLeadingWhitespace(
            statement[keyword.Length..]);
        return new TemplateStatementHeader(
            content,
            payload,
            parser.LocationAt(
                significantStart + keyword.Length + payloadLeading),
            endOffset,
            keyword,
            keywordLocation,
            references.Count > 0 ? references[0].Location : keywordLocation,
            references);
    }

    /// <summary>
    /// Rejects empty and unsupported statement keywords.
    /// </summary>
    private static void ValidateKeyword(string keyword, SourceLocation location)
    {
        if (keyword.Length == 0)
            throw new TemplateParseException(
                "Template statement cannot be empty.",
                location);

        if (!TemplateStatementKeywords.Contains(keyword))
            throw new TemplateParseException(
                $"Unknown or unsupported template statement keyword '{keyword}'.",
                location);
    }

    /// <summary>
    /// Locates embedded statement expression payloads.
    /// </summary>
    private static List<TemplateExpressionReference> LocateExpressionReferences(
        TemplateParser parser,
        string content,
        int significantStart,
        string keyword)
    {
        var references = new List<TemplateExpressionReference>();
        var bodyStart = significantStart + keyword.Length;
        var body = content.Trim()[keyword.Length..];

        if (keyword is "IF" or "ELSEIF" or "TOC")
        {
            AddReference(parser, references, body, bodyStart, 0);
            return references;
        }

        if (keyword is "FOR" or "FOREACH")
        {
            var inIndex = TemplateStatementSyntax.FindKeyword(body, "IN");
            if (inIndex >= 0)
            {
                var expressionStart = inIndex + 2;
                var expression = body[expressionStart..];
                var indexIndex =
                    TemplateStatementSyntax.FindKeyword(expression, "INDEX");
                if (indexIndex >= 0)
                    expression = expression[..indexIndex];

                AddReference(
                    parser,
                    references,
                    expression,
                    bodyStart,
                    expressionStart);
            }

            return references;
        }

        var withIndex = TemplateStatementSyntax.FindKeyword(body, "WITH");
        if (withIndex >= 0)
        {
            var mappings = body[(withIndex + 4)..];
            foreach (var (mapping, relativeStart) in
                     TemplateStatementSyntax.SplitTopLevel(mappings))
            {
                var asIndex =
                    TemplateStatementSyntax.FindKeyword(mapping, "AS");
                var source = asIndex >= 0 ? mapping[..asIndex] : mapping;
                AddReference(
                    parser,
                    references,
                    source,
                    bodyStart,
                    withIndex + 4 + relativeStart);
            }
        }

        return references;
    }

    /// <summary>
    /// Rejects duplicate loop binding names.
    /// </summary>
    private static void ValidateLoopBindings(
        TemplateParser parser,
        string content,
        int significantStart,
        string keyword)
    {
        if (keyword is not ("FOR" or "FOREACH"))
            return;

        var trimmed = content.Trim();
        var body = trimmed[keyword.Length..];
        var inIndex = TemplateStatementSyntax.FindKeyword(body, "IN");
        if (inIndex < 0)
            return;

        var bindings = body[..inIndex];
        var names = new HashSet<string>(StringComparer.Ordinal);
        var bodyOffset = significantStart + keyword.Length;
        foreach (var (binding, relativeStart) in
                 TemplateStatementSyntax.SplitTopLevel(bindings))
        {
            var nameOffset = TemplateParser.CountLeadingWhitespace(binding);
            var name = binding.Trim();
            if (name.Length == 0 ||
                !TemplateStatementSyntax.IsIdentifier(name))
                continue;

            if (!names.Add(name))
                throw new TemplateParseException(
                    $"Duplicate {keyword} binding name '{name}'.",
                    parser.LocationAt(bodyOffset + relativeStart + nameOffset));
        }

        if (keyword != "FOREACH")
            return;

        var remainder = body[(inIndex + 2)..];
        var indexIndex =
            TemplateStatementSyntax.FindKeyword(remainder, "INDEX");
        if (indexIndex < 0)
            return;

        var indexText = remainder[(indexIndex + 5)..];
        var indexNameOffset =
            TemplateParser.CountLeadingWhitespace(indexText);
        var indexName = indexText.Trim();
        if (indexName.Length > 0 &&
            TemplateStatementSyntax.IsIdentifier(indexName) &&
            !names.Add(indexName))
        {
            var absoluteStart =
                bodyOffset + inIndex + 2 + indexIndex + 5 + indexNameOffset;
            throw new TemplateParseException(
                $"Duplicate FOREACH binding name '{indexName}'.",
                parser.LocationAt(absoluteStart));
        }
    }

    /// <summary>
    /// Adds one non-empty expression reference.
    /// </summary>
    private static void AddReference(
        TemplateParser parser,
        List<TemplateExpressionReference> references,
        string text,
        int bodyStart,
        int relativeStart)
    {
        var leading = TemplateParser.CountLeadingWhitespace(text);
        var expression = text.Trim();
        if (expression.Length == 0)
            return;

        references.Add(new TemplateExpressionReference(
            expression,
            parser.LocationAt(bodyStart + relativeStart + leading)));
    }

}
