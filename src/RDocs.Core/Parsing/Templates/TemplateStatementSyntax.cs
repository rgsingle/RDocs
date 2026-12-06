using RDocs.Dynamic;
using System;
using System.Collections.Generic;

namespace RDocs.Core.Parsing.Templates;

/// <summary>
/// Parses statement payload shapes without evaluating runtime expressions.
/// </summary>
internal static class TemplateStatementSyntax
{
    /// <summary>
    /// Extracts loop binding text and offsets relative to the end of the keyword.
    /// </summary>
    internal static (List<(string Name, int Offset)> Bindings, (string Name, int Offset)? Index)?
        ParseLoopBindings(string content, string keyword)
    {
        var body = content.Trim()[keyword.Length..];
        var inIndex = FindKeyword(body, "IN");
        if (inIndex < 0)
            return null;

        var bindings = new List<(string Name, int Offset)>();
        foreach (var (text, offset) in SplitTopLevel(body[..inIndex]))
            bindings.Add((text.Trim(), offset + RDocTemplate.CountLeadingWhitespace(text)));

        (string Name, int Offset)? indexBinding = null;
        if (keyword == "FOREACH")
        {
            var remainder = body[(inIndex + 2)..];
            var indexIndex = FindKeyword(remainder, "INDEX");
            if (indexIndex >= 0)
            {
                var indexText = remainder[(indexIndex + 5)..];
                indexBinding = (indexText.Trim(), inIndex + 2 + indexIndex + 5 +
                    RDocTemplate.CountLeadingWhitespace(indexText));
            }
        }
        return (bindings, indexBinding);
    }

    /// <summary>
    /// Finds a top-level standalone keyword.
    /// </summary>
    public static int FindKeyword(string text, string keyword)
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
    /// Splits a top-level comma list while retaining source-relative offsets.
    /// </summary>
    public static List<(string Text, int Offset)> SplitTopLevel(
        string text,
        char separator = ',')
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
    /// Validates a supported case-sensitive binding identifier.
    /// </summary>
    public static bool IsIdentifier(string text)
    {
        if (text.Length == 0 || !(char.IsLetter(text[0]) || text[0] == '_'))
            return false;
        for (var index = 1; index < text.Length; index++)
            if (!(char.IsLetterOrDigit(text[index]) || text[index] == '_'))
                return false;
        return true;
    }

    /// <summary>
    /// Parses and requires one complete double-quoted string literal.
    /// </summary>
    public static string ParseStringLiteral(
        string text,
        SourceLocation location)
    {
        text = text.Trim();
        if (text.Length < 2 || text[0] != '"')
            throw new TemplateParseException(
                "A double-quoted string literal is required.",
                location);

        var escaped = false;
        for (var index = 1; index < text.Length; index++)
        {
            var character = text[index];
            if (escaped)
            {
                escaped = false;
                continue;
            }
            if (character == '\\')
            {
                escaped = true;
                continue;
            }
            if (character != '"')
                continue;
            if (index != text.Length - 1)
                throw new TemplateParseException(
                    "A single complete string literal is required.",
                    location);
            try
            {
                return StringParser.ParseStringAndUnescape(text, 0);
            }
            catch (ExpressionParseException exception)
            {
                throw new TemplateParseException(
                    exception.Message,
                    location,
                    exception);
            }
        }

        throw new TemplateParseException(
            "The required string literal is unterminated.",
            location);
    }
}
