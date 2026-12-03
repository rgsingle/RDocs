using RDocs.Dynamic;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace RDocs.Core.Parsing;

/// <summary>
/// Parses template text into ordered polymorphic sections and nested control-flow programs.
/// </summary>
public sealed class TemplateParser
{
    private string _template = string.Empty;
    private string _sourceName = string.Empty;
    private int _baseOffset;
    private int _baseLine;
    private List<int> _lineStarts = [];
    private readonly Dictionary<string, StatementTemplateSection> _definitions = new(StringComparer.Ordinal);

    /// <summary>
    /// Parses a template using source information from its containing RDocs document.
    /// </summary>
    public TemplateProgram Parse(string template, string sourceName, int baseOffset = 0, int baseLine = 1)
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
        _definitions.Clear();

        var tokens = Lex();
        var index = 0;
        var sections = ParseSequence(tokens, ref index, null);
        if (index != tokens.Count)
            throw Failure($"Unexpected template statement '{tokens[index].Text}'.", tokens[index].Location);

        return new TemplateProgram(sections, _definitions);
    }

    /// <summary>
    /// Tokenizes literal, expression, statement, and comment sections.
    /// </summary>
    private List<Token> Lex()
    {
        var tokens = new List<Token>();
        var rawStart = 0;
        var index = 0;

        while (index < _template.Length)
        {
            var expression = _template.IndexOf("{{", index, StringComparison.Ordinal);
            var statement = _template.IndexOf("{%", index, StringComparison.Ordinal);
            var comment = _template.IndexOf("{#", index, StringComparison.Ordinal);
            var start = MinNonNegative(expression, statement, comment);
            if (start < 0)
                break;

            var close = _template.AsSpan(start).StartsWith("{{".AsSpan(), StringComparison.Ordinal) ? "}}" :
                _template.AsSpan(start).StartsWith("{%".AsSpan(), StringComparison.Ordinal) ? "%}" : "#}";
            var endStart = FindClosingDelimiter(start + 2, close);
            if (endStart < 0)
                throw Failure($"Unterminated template delimiter '{_template[start..(start + 2)]}'.", LocationAt(start));

            var end = endStart + 2;
            var kind = _template.AsSpan(start).StartsWith("{{".AsSpan(), StringComparison.Ordinal)
                ? TokenKind.Expression
                : _template.AsSpan(start).StartsWith("{%".AsSpan(), StringComparison.Ordinal)
                    ? TokenKind.Statement
                    : TokenKind.Comment;
            var standalone = kind != TokenKind.Expression && IsStandalone(start, end);
            var rawEnd = standalone ? GetLineStart(start) : start;
            if (rawEnd > rawStart)
                AddRaw(tokens, _template[rawStart..rawEnd], LocationAt(rawStart));

            var contentStart = start + 2;
            var contentEnd = endStart;
            if (kind != TokenKind.Comment)
            {
                var leading = CountLeadingWhitespace(_template, contentStart, contentEnd);
                var trailing = CountTrailingWhitespace(_template, contentStart, contentEnd);
                contentStart += leading;
                contentEnd -= trailing;
                tokens.Add(new Token(
                    kind,
                    _template[contentStart..contentEnd],
                    LocationAt(kind == TokenKind.Expression ? contentStart : start)));
            }

            rawStart = standalone ? GetNextLineStart(end) : end;
            index = rawStart;
        }

        if (rawStart < _template.Length)
            AddRaw(tokens, _template[rawStart..], LocationAt(rawStart));

        return tokens;
    }

    /// <summary>
    /// Finds a closing delimiter outside quoted expression or statement strings.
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

            if (character is '"' or '\'')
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
    /// Adds literal text and coalesces text separated only by an omitted comment.
    /// </summary>
    private static void AddRaw(List<Token> tokens, string content, SourceLocation location)
    {
        if (tokens.Count > 0 && tokens[^1].Kind == TokenKind.Raw)
        {
            var previous = tokens[^1];
            tokens[^1] = previous with { Text = previous.Text + content };
            return;
        }

        tokens.Add(new Token(TokenKind.Raw, content, location));
    }

    /// <summary>
    /// Builds ordered sections until a matching closing statement is encountered.
    /// </summary>
    private List<TemplateSection> ParseSequence(
        IReadOnlyList<Token> tokens,
        ref int index,
        ISet<string>? stopStatements)
    {
        var sections = new List<TemplateSection>();
        while (index < tokens.Count)
        {
            var token = tokens[index];
            if (token.Kind == TokenKind.Raw)
            {
                sections.Add(new RawTemplateSection(token.Text, token.Location));
                index++;
                continue;
            }

            if (token.Kind == TokenKind.Expression)
            {
                if (token.Text.Length == 0)
                    throw Failure("A template expression cannot be empty.", token.Location);

                sections.Add(new ExpressionTemplateSection(token.Text, token.Location));
                index++;
                continue;
            }

            var command = GetCommand(token.Text);
            if (stopStatements?.Contains(command) == true)
                break;

            if (command is "ENDIF" or "ELSEIF" or "ELSE" or "ENDFOR" or "ENDDEFINE")
                throw Failure($"Unexpected template statement '{command}'.", token.Location);

            sections.Add(ParseStatement(tokens, ref index));
        }

        return sections;
    }

    /// <summary>
    /// Parses one statement and all nested sections owned by it.
    /// </summary>
    private TemplateSection ParseStatement(IReadOnlyList<Token> tokens, ref int index)
    {
        var token = tokens[index++];
        var command = GetCommand(token.Text);
        var arguments = token.Text[command.Length..].Trim();

        if (command == "IF")
        {
            RequireText(arguments, "IF", token.Location);
            var body = ParseSequence(tokens, ref index, new HashSet<string>(StringComparer.Ordinal) { "ELSEIF", "ELSE", "ENDIF" });
            var alternatives = new List<TemplateBranch>();
            while (index < tokens.Count && GetCommand(tokens[index].Text) == "ELSEIF")
            {
                var branch = tokens[index++];
                var expression = branch.Text["ELSEIF".Length..].Trim();
                RequireText(expression, "ELSEIF", branch.Location);
                alternatives.Add(new TemplateBranch(
                    expression,
                    ParseSequence(tokens, ref index, new HashSet<string>(StringComparer.Ordinal) { "ELSEIF", "ELSE", "ENDIF" }),
                    branch.Location));
            }

            if (index < tokens.Count && GetCommand(tokens[index].Text) == "ELSE")
            {
                var branch = tokens[index++];
                EnsureNoArguments(branch.Text, "ELSE", branch.Location);
                alternatives.Add(new TemplateBranch(
                    null,
                    ParseSequence(tokens, ref index, new HashSet<string>(StringComparer.Ordinal) { "ENDIF" }),
                    branch.Location));
            }

            RequireClosing(tokens, ref index, "ENDIF", token.Location);
            return new StatementTemplateSection(
                TemplateStatementKind.If,
                token.Location,
                arguments,
                body: body,
                alternativeBranches: alternatives);
        }

        if (command is "FOR" or "FOREACH")
        {
            var loop = ParseLoop(command, arguments, token.Location);
            var body = ParseSequence(tokens, ref index, new HashSet<string>(StringComparer.Ordinal) { "ENDFOR" });
            RequireClosing(tokens, ref index, "ENDFOR", token.Location);
            return new StatementTemplateSection(
                loop.Kind,
                token.Location,
                loop.Expression,
                loop.Variables,
                loop.IndexVariable,
                body: body);
        }

        if (command == "DEFINE")
        {
            var name = ParseStringLiteral(arguments, token.Location, "DEFINE");
            var body = ParseSequence(tokens, ref index, new HashSet<string>(StringComparer.Ordinal) { "ENDDEFINE" });
            RequireClosing(tokens, ref index, "ENDDEFINE", token.Location);
            var section = new StatementTemplateSection(
                TemplateStatementKind.Define,
                token.Location,
                reference: name,
                body: body);
            if (!_definitions.TryAdd(name, section))
                throw Failure($"A template definition named '{name}' already exists in this document.", token.Location);

            return section;
        }

        if (command is "INCLUDE" or "CALL")
        {
            var reference = ParseReference(arguments, token.Location, command, out var mappings);
            return new StatementTemplateSection(
                command == "INCLUDE" ? TemplateStatementKind.Include : TemplateStatementKind.Call,
                token.Location,
                reference: reference,
                mappings: mappings);
        }

        throw Failure($"Unsupported template statement '{command}'.", token.Location);
    }

    /// <summary>
    /// Parses a FOR or FOREACH loop header.
    /// </summary>
    private LoopHeader ParseLoop(string command, string arguments, SourceLocation location)
    {
        var inIndex = FindKeyword(arguments, "IN");
        if (inIndex <= 0 || inIndex + 2 >= arguments.Length)
            throw Failure($"Malformed {command} statement.", location);

        var variablesText = arguments[..inIndex].Trim();
        var remainder = arguments[(inIndex + 2)..].Trim();
        var variables = new List<string>();
        foreach (var variable in SplitTopLevel(variablesText, ','))
        {
            var name = variable.Trim();
            if (!IsIdentifier(name))
                throw Failure($"Invalid {command} variable '{name}'.", location);

            variables.Add(name);
        }

        if (command == "FOR" && variables.Count != 1)
            throw Failure("FOR requires exactly one iteration variable.", location);

        string? indexVariable = null;
        var indexKeyword = FindKeyword(remainder, "INDEX");
        var expression = indexKeyword >= 0 ? remainder[..indexKeyword].Trim() : remainder;
        if (indexKeyword >= 0)
        {
            if (command != "FOREACH")
                throw Failure("INDEX is only valid on FOREACH statements.", location);

            indexVariable = remainder[(indexKeyword + "INDEX".Length)..].Trim();
            if (!IsIdentifier(indexVariable))
                throw Failure($"Invalid FOREACH INDEX variable '{indexVariable}'.", location);
        }

        RequireText(expression, command, location);
        return new LoopHeader(
            command == "FOR" ? TemplateStatementKind.For : TemplateStatementKind.ForEach,
            expression,
            variables,
            indexVariable);
    }

    /// <summary>
    /// Parses an include or call reference and optional context mappings.
    /// </summary>
    private string ParseReference(
        string arguments,
        SourceLocation location,
        string command,
        out IReadOnlyList<TemplateMapping> mappings)
    {
        var withIndex = FindKeyword(arguments, "WITH");
        var referenceText = withIndex >= 0 ? arguments[..withIndex].Trim() : arguments;
        var reference = ParseStringLiteral(referenceText, location, command);
        if (withIndex < 0)
        {
            mappings = [];
            return reference;
        }

        var mappingText = arguments[(withIndex + "WITH".Length)..].Trim();
        if (mappingText.Length == 0)
            throw Failure($"{command} WITH requires at least one mapping.", location);

        var parsed = new List<TemplateMapping>();
        var targets = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in SplitTopLevel(mappingText, ','))
        {
            var mapping = item.Trim();
            var asIndex = FindKeyword(mapping, "AS");
            var source = asIndex >= 0 ? mapping[..asIndex].Trim() : mapping;
            var target = asIndex >= 0 ? mapping[(asIndex + 2)..].Trim() : source;
            if (source.Length == 0 || !IsIdentifier(target))
                throw Failure($"Malformed {command} WITH mapping '{mapping}'.", location);

            if (!targets.Add(target))
                throw Failure($"Duplicate WITH target '{target}'.", location);

            parsed.Add(new TemplateMapping(source, target));
        }

        mappings = parsed;
        return reference;
    }

    /// <summary>
    /// Parses a complete double-quoted string literal.
    /// </summary>
    private static string ParseStringLiteral(string text, SourceLocation location, string statement)
    {
        if (text.Length < 2 || text[0] != '"' || text[^1] != '"')
            throw new TemplateParseException($"{statement} requires a string literal reference.", location);

        try
        {
            return StringParser.ParseStringAndUnescape(text, 0);
        }
        catch (Exception exception) when (exception is ExpressionParseException or ArgumentException)
        {
            throw new TemplateParseException($"Invalid {statement} string literal.", location, exception);
        }
    }

    /// <summary>
    /// Requires a closing statement at the current token.
    /// </summary>
    private static void RequireClosing(
        IReadOnlyList<Token> tokens,
        ref int index,
        string expected,
        SourceLocation opening)
    {
        if (index >= tokens.Count || GetCommand(tokens[index].Text) != expected)
            throw new TemplateParseException($"Missing {expected} statement.", opening);

        if (tokens[index].Text[expected.Length..].Trim().Length != 0)
            throw new TemplateParseException($"{expected} does not accept arguments.", tokens[index].Location);

        index++;
    }

    /// <summary>
    /// Splits text on a separator outside nested expressions and string literals.
    /// </summary>
    private List<string> SplitTopLevel(string text, char separator)
    {
        var values = new List<string>();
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
                values.Add(text[start..index]);
                start = index + 1;
            }
        }

        if (depth != 0 || quote.HasValue)
            throw Failure("Unterminated expression syntax in template statement.", new SourceLocation(_sourceName, _baseOffset, _baseLine, 1));

        values.Add(text[start..]);
        return values;
    }

    /// <summary>
    /// Finds a keyword outside nested expressions and quoted strings.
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
            else if (depth == 0 &&
                     string.Compare(text, index, keyword, 0, keyword.Length, StringComparison.Ordinal) == 0 &&
                     (index == 0 || char.IsWhiteSpace(text[index - 1])) &&
                     (index + keyword.Length == text.Length || char.IsWhiteSpace(text[index + keyword.Length])))
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>
    /// Gets the leading statement keyword.
    /// </summary>
    private static string GetCommand(string text)
    {
        var end = 0;
        while (end < text.Length && !char.IsWhiteSpace(text[end]))
            end++;

        return text[..end];
    }

    /// <summary>
    /// Determines whether a value is a valid template variable identifier.
    /// </summary>
    private static bool IsIdentifier(string value)
    {
        if (value.Length == 0 || !(char.IsLetter(value[0]) || value[0] == '_'))
            return false;

        for (var index = 1; index < value.Length; index++)
            if (!(char.IsLetterOrDigit(value[index]) || value[index] == '_'))
                return false;

        return true;
    }

    /// <summary>
    /// Requires non-empty statement arguments.
    /// </summary>
    private static void RequireText(string text, string statement, SourceLocation location)
    {
        if (text.Length == 0)
            throw new TemplateParseException($"{statement} requires an argument.", location);
    }

    /// <summary>
    /// Rejects arguments on a no-argument statement.
    /// </summary>
    private static void EnsureNoArguments(string text, string statement, SourceLocation location)
    {
        if (text[statement.Length..].Trim().Length != 0)
            throw new TemplateParseException($"{statement} does not accept arguments.", location);
    }

    /// <summary>
    /// Determines whether a tag occupies an otherwise blank line.
    /// </summary>
    private bool IsStandalone(int start, int end)
    {
        var lineStart = GetLineStart(start);
        if (!string.IsNullOrWhiteSpace(_template[lineStart..start]))
            return false;

        var lineEnd = _template.IndexOf('\n', end);
        var suffixEnd = lineEnd < 0 ? _template.Length : lineEnd;
        if (!string.IsNullOrWhiteSpace(_template[end..suffixEnd]))
            return false;

        return true;
    }

    /// <summary>
    /// Gets the start of the line following a tag.
    /// </summary>
    private int GetNextLineStart(int index)
    {
        var newline = _template.IndexOf('\n', index);
        return newline < 0 ? _template.Length : newline + 1;
    }

    /// <summary>
    /// Gets the source line start for a template offset.
    /// </summary>
    private int GetLineStart(int offset)
    {
        var newline = _template.LastIndexOf('\n', offset == 0 ? 0 : offset - 1);
        return newline < 0 ? 0 : newline + 1;
    }

    /// <summary>
    /// Creates source locations for template offsets.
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

    /// <summary>
    /// Creates line-start offsets for the template.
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
    /// Returns the smallest non-negative delimiter offset.
    /// </summary>
    private static int MinNonNegative(params int[] values)
    {
        var result = -1;
        foreach (var value in values)
            if (value >= 0 && (result < 0 || value < result))
                result = value;

        return result;
    }

    /// <summary>
    /// Counts leading whitespace in a template range.
    /// </summary>
    private static int CountLeadingWhitespace(string text, int start, int end)
    {
        var count = 0;
        while (start + count < end && char.IsWhiteSpace(text[start + count]))
            count++;

        return count;
    }

    /// <summary>
    /// Counts trailing whitespace in a template range.
    /// </summary>
    private static int CountTrailingWhitespace(string text, int start, int end)
    {
        var count = 0;
        while (end - count - 1 >= start && char.IsWhiteSpace(text[end - count - 1]))
            count++;

        return count;
    }

    /// <summary>
    /// Creates a located parser failure.
    /// </summary>
    private static TemplateParseException Failure(string message, SourceLocation location) =>
        new(message, location);

    private enum TokenKind
    {
        Raw,
        Expression,
        Statement,
        Comment
    }

    /// <summary>
    /// Stores one lexical template token.
    /// </summary>
    private sealed record Token(TokenKind Kind, string Text, SourceLocation Location);

    /// <summary>
    /// Stores parsed loop header values.
    /// </summary>
    private sealed record LoopHeader(
        TemplateStatementKind Kind,
        string Expression,
        IReadOnlyList<string> Variables,
        string? IndexVariable);
}
