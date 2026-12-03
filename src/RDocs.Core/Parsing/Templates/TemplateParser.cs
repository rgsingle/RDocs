using System;
using System.Collections.Generic;

namespace RDocs.Core.Parsing.Templates;

/// <summary>
/// Splits template text into ordered raw, statement, expression, and comment sections.
/// </summary>
public sealed class TemplateParser
{
    private string _template = string.Empty;
    private string _sourceName = string.Empty;
    private int _baseOffset;
    private int _baseLine;
    private List<int> _lineStarts = [];

    /// <summary>
    /// Lexically parses template text without constructing control-flow or render programs.
    /// </summary>
    public IReadOnlyList<TemplateSection> Parse(
        string template,
        string sourceName,
        int baseOffset = 0,
        int baseLine = 1)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceName);

        if (baseOffset < 0)
            throw new ArgumentOutOfRangeException(nameof(baseOffset));

        if (baseLine < 1)
            throw new ArgumentOutOfRangeException(nameof(baseLine));

        _template = template;
        _sourceName = sourceName;
        _baseOffset = baseOffset;
        _baseLine = baseLine;
        _lineStarts = BuildLineStarts(template);

        var sections = new List<TemplateSection>();
        var rawStart = 0;
        var searchStart = 0;
        while (searchStart < template.Length)
        {
            var delimiterStart = FindNextDelimiter(searchStart);
            if (delimiterStart < 0)
                break;

            if (delimiterStart > rawStart)
                sections.Add(new RawTemplateSection(
                    template[rawStart..delimiterStart],
                    LocationAt(rawStart)));

            var delimiter = template[delimiterStart..(delimiterStart + 2)];
            var closing = delimiter switch
            {
                "{{" => "}}",
                "{%" => "%}",
                _ => "#}"
            };
            var contentStart = delimiterStart + 2;
            var closingStart = FindClosingDelimiter(contentStart, closing);
            if (closingStart < 0)
                throw new TemplateParseException(
                    $"Unterminated template delimiter '{delimiter}'.",
                    LocationAt(delimiterStart));

            var content = template[contentStart..closingStart];
            var leading = CountLeadingWhitespace(content);
            var significantStart = contentStart + leading;
            var sectionLocation = LocationAt(significantStart);

            switch (delimiter)
            {
                case "{{":
                    sections.Add(new ExpressionTemplateSection(content, sectionLocation));
                    break;
                case "{%":
                    sections.Add(ParseStatement(content, significantStart));
                    break;
                default:
                    sections.Add(new CommentTemplateSection(content, sectionLocation));
                    break;
            }

            rawStart = closingStart + 2;
            searchStart = rawStart;
        }

        if (rawStart < template.Length)
            sections.Add(new RawTemplateSection(template[rawStart..], LocationAt(rawStart)));

        return sections.AsReadOnly();
    }

    /// <summary>
    /// Creates a statement section and locates embedded expression payloads.
    /// </summary>
    private StatementTemplateSection ParseStatement(string content, int significantStart)
    {
        var statement = content.Trim();
        var keywordEnd = 0;
        while (keywordEnd < statement.Length && !char.IsWhiteSpace(statement[keywordEnd]))
            keywordEnd++;

        var keyword = statement[..keywordEnd];
        var keywordLocation = LocationAt(significantStart);
        var references = LocateExpressionReferences(content, significantStart, keyword);
        ValidateLoopBindings(content, significantStart, keyword);

        var location = references.Count > 0 ? references[0].Location : keywordLocation;
        return new StatementTemplateSection(
            content,
            keywordLocation,
            location,
            keyword,
            references);
    }

    /// <summary>
    /// Locates statement expressions so diagnostics can point to the invalid payload.
    /// </summary>
    private List<TemplateExpressionReference> LocateExpressionReferences(
        string content,
        int significantStart,
        string keyword)
    {
        var references = new List<TemplateExpressionReference>();
        var bodyStart = significantStart + keyword.Length;
        var body = content.Trim()[keyword.Length..];

        if (keyword is "IF" or "ELSEIF")
        {
            AddReference(references, body, bodyStart, 0);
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

                AddReference(references, expression, bodyStart, expressionStart);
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
                    references,
                    source,
                    bodyStart,
                    withIndex + 4 + relativeStart);
            }
        }

        return references;
    }

    /// <summary>
    /// Rejects duplicate FOR/FOREACH variable and INDEX bindings during lexical parsing.
    /// </summary>
    private void ValidateLoopBindings(string content, int significantStart, string keyword)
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
            var nameOffset = CountLeadingWhitespace(binding);
            var name = binding.Trim();
            if (name.Length == 0 || !IsIdentifier(name))
                continue;

            if (!names.Add(name))
                throw new TemplateParseException(
                    $"Duplicate {keyword} binding name '{name}'.",
                    LocationAt(bodyOffset + relativeStart + nameOffset));
        }

        if (keyword != "FOREACH")
            return;

        var remainder = body[(inIndex + 2)..];
        var indexIndex = FindKeyword(remainder, "INDEX");
        if (indexIndex < 0)
            return;

        var indexText = remainder[(indexIndex + 5)..];
        var indexNameOffset = CountLeadingWhitespace(indexText);
        var indexName = indexText.Trim();
        if (indexName.Length > 0 && IsIdentifier(indexName) && !names.Add(indexName))
        {
            var absoluteStart =
                bodyOffset + inIndex + 2 + indexIndex + 5 + indexNameOffset;
            throw new TemplateParseException(
                $"Duplicate FOREACH binding name '{indexName}'.",
                LocationAt(absoluteStart));
        }
    }

    /// <summary>
    /// Adds a non-empty trimmed expression with its exact source location.
    /// </summary>
    private void AddReference(
        List<TemplateExpressionReference> references,
        string text,
        int bodyStart,
        int relativeStart)
    {
        var leading = CountLeadingWhitespace(text);
        var expression = text.Trim();
        if (expression.Length == 0)
            return;

        references.Add(new TemplateExpressionReference(
            expression,
            LocationAt(bodyStart + relativeStart + leading)));
    }

    /// <summary>
    /// Splits a top-level comma list while retaining relative offsets.
    /// </summary>
    private static List<(string Text, int Offset)> SplitTopLevel(string text, char separator)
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
    /// Finds the next template delimiter outside raw text.
    /// </summary>
    private int FindNextDelimiter(int start)
    {
        var expression = _template.IndexOf("{{", start, StringComparison.Ordinal);
        var statement = _template.IndexOf("{%", start, StringComparison.Ordinal);
        var comment = _template.IndexOf("{#", start, StringComparison.Ordinal);
        var result = -1;
        foreach (var value in new[] { expression, statement, comment })
            if (value >= 0 && (result < 0 || value < result))
                result = value;

        return result;
    }

    /// <summary>
    /// Finds a closing delimiter outside quoted strings.
    /// </summary>
    private int FindClosingDelimiter(int start, string delimiter)
    {
        if (delimiter == "#}")
            return _template.IndexOf(delimiter, start, StringComparison.Ordinal);

        char? quote = null;
        var escaped = false;
        for (var index = start; index <= _template.Length - delimiter.Length; index++)
        {
            var character = _template[index];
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
            {
                quote = character;
                continue;
            }

            if (string.Compare(
                    _template,
                    index,
                    delimiter,
                    0,
                    delimiter.Length,
                    StringComparison.Ordinal) == 0)
                return index;
        }

        return -1;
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
                string.Compare(text, index, keyword, 0, keyword.Length, StringComparison.Ordinal) == 0 &&
                (index == 0 || char.IsWhiteSpace(text[index - 1])) &&
                (index + keyword.Length == text.Length || char.IsWhiteSpace(text[index + keyword.Length])))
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

    /// <summary>
    /// Counts leading whitespace in text.
    /// </summary>
    private static int CountLeadingWhitespace(string text)
    {
        var count = 0;
        while (count < text.Length && char.IsWhiteSpace(text[count]))
            count++;

        return count;
    }

    /// <summary>
    /// Creates line-start offsets for source-location calculations.
    /// </summary>
    private static List<int> BuildLineStarts(string template)
    {
        var starts = new List<int> { 0 };
        for (var index = 0; index < template.Length; index++)
            if (template[index] == '\n')
                starts.Add(index + 1);

        return starts;
    }

    /// <summary>
    /// Converts a template offset into an original source location.
    /// </summary>
    private SourceLocation LocationAt(int offset)
    {
        var lower = 0;
        var upper = _lineStarts.Count - 1;
        while (lower <= upper)
        {
            var middle = lower + (upper - lower) / 2;
            if (_lineStarts[middle] <= offset)
                lower = middle + 1;
            else
                upper = middle - 1;
        }

        var lineIndex = Math.Max(0, upper);
        return new SourceLocation(
            _sourceName,
            _baseOffset + offset,
            _baseLine + lineIndex,
            offset - _lineStarts[lineIndex] + 1);
    }
}
