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
        int endOffset,
        string keyword,
        SourceLocation keywordLocation,
        SourceLocation location,
        IReadOnlyList<TemplateExpressionReference> expressionReferences)
    {
        Content = content;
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

        return new TemplateStatementHeader(
            content,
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

        if (keyword is "IF" or "ELSEIF")
        {
            AddReference(parser, references, body, bodyStart, 0);
            return references;
        }

        if (keyword is "FOR" or "FOREACH")
        {
            var inIndex = FindKeyword(body, "IN");
            if (inIndex >= 0)
            {
                var expressionStart = inIndex + 2;
                var expression = body[expressionStart..];
                var indexIndex = FindKeyword(expression, "INDEX");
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

        var withIndex = FindKeyword(body, "WITH");
        if (withIndex >= 0)
        {
            var mappings = body[(withIndex + 4)..];
            foreach (var (mapping, relativeStart) in SplitTopLevel(mappings, ','))
            {
                var asIndex = FindKeyword(mapping, "AS");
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
        var inIndex = FindKeyword(body, "IN");
        if (inIndex < 0)
            return;

        var bindings = body[..inIndex];
        var names = new HashSet<string>(StringComparer.Ordinal);
        var bodyOffset = significantStart + keyword.Length;
        foreach (var (binding, relativeStart) in SplitTopLevel(bindings, ','))
        {
            var nameOffset = TemplateParser.CountLeadingWhitespace(binding);
            var name = binding.Trim();
            if (name.Length == 0 || !IsIdentifier(name))
                continue;

            if (!names.Add(name))
                throw new TemplateParseException(
                    $"Duplicate {keyword} binding name '{name}'.",
                    parser.LocationAt(bodyOffset + relativeStart + nameOffset));
        }

        if (keyword != "FOREACH")
            return;

        var remainder = body[(inIndex + 2)..];
        var indexIndex = FindKeyword(remainder, "INDEX");
        if (indexIndex < 0)
            return;

        var indexText = remainder[(indexIndex + 5)..];
        var indexNameOffset =
            TemplateParser.CountLeadingWhitespace(indexText);
        var indexName = indexText.Trim();
        if (indexName.Length > 0 &&
            IsIdentifier(indexName) &&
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

    /// <summary>
    /// Splits a top-level comma list while retaining offsets.
    /// </summary>
    private static List<(string Text, int Offset)> SplitTopLevel(
        string text,
        char separator)
    {
        var values = new List<(string Text, int Offset)>();
        var start = 0;
        var depth = 0;
        char? quote = null;
        var escaped = false;
        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];
            if (quote.HasValue)
            {
                if (escaped)
                    escaped = false;
                else if (character == '\\')
                    escaped = true;
                else if (character == quote)
                    quote = null;
                continue;
            }

            if (character is '\'' or '"')
                quote = character;
            else if (character is '(' or '[')
                depth++;
            else if (character is ')' or ']')
                depth--;
            else if (character == separator && depth == 0)
            {
                values.Add((text[start..index], start));
                start = index + 1;
            }
        }

        values.Add((text[start..], start));
        return values;
    }

    /// <summary>
    /// Finds a standalone keyword outside nested expressions and strings.
    /// </summary>
    private static int FindKeyword(string text, string keyword)
    {
        var depth = 0;
        char? quote = null;
        var escaped = false;
        for (var index = 0; index <= text.Length - keyword.Length; index++)
        {
            var character = text[index];
            if (quote.HasValue)
            {
                if (escaped)
                    escaped = false;
                else if (character == '\\')
                    escaped = true;
                else if (character == quote)
                    quote = null;
                continue;
            }

            if (character is '\'' or '"')
                quote = character;
            else if (character is '(' or '[')
                depth++;
            else if (character is ')' or ']')
                depth--;
            else if (
                depth == 0 &&
                string.Compare(
                    text,
                    index,
                    keyword,
                    0,
                    keyword.Length,
                    StringComparison.Ordinal) == 0 &&
                (index == 0 || char.IsWhiteSpace(text[index - 1])) &&
                (index + keyword.Length == text.Length ||
                 char.IsWhiteSpace(text[index + keyword.Length])))
                return index;
        }

        return -1;
    }

    /// <summary>
    /// Determines whether text is a supported variable identifier.
    /// </summary>
    private static bool IsIdentifier(string text)
    {
        if (text.Length == 0 || !(char.IsLetter(text[0]) || text[0] == '_'))
            return false;

        for (var index = 1; index < text.Length; index++)
            if (!(char.IsLetterOrDigit(text[index]) || text[index] == '_'))
                return false;

        return true;
    }
}
