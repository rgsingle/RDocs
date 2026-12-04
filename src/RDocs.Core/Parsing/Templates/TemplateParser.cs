using System;
using System.Collections.Generic;

namespace RDocs.Core.Parsing.Templates;

/// <summary>
/// Parses template text into ordered raw, statement, expression, and comment sections.
/// </summary>
public sealed class TemplateParser
{
    private readonly object _parseGate = new();
    private string _template = string.Empty;
    private string _sourceName = string.Empty;
    private int _baseOffset;
    private int _baseLine;
    private List<int> _lineStarts = [];
    private int _cursor;
    private bool _isParsing;

    /// <summary>
    /// Structurally parses template text without evaluating or rendering it.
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

        lock (_parseGate)
        {
            if (_isParsing)
                throw new InvalidOperationException(
                    "TemplateParser cannot be reentered while parsing.");

            _isParsing = true;
            try
            {
                Initialize(template, sourceName, baseOffset, baseLine);
                return ParseSections();
            }
            finally
            {
                Reset();
            }
        }
    }

    /// <summary>
    /// Parses sections until an allowed statement boundary or end of template.
    /// </summary>
    internal (
        IReadOnlyList<TemplateSection> Sections,
        TemplateStatementHeader? Boundary) ParseUntil(
        IReadOnlySet<string>? boundaryKeywords,
        string? expectedKeyword)
    {
        var sections = new List<TemplateSection>();
        while (_cursor < _template.Length)
        {
            var delimiterStart = FindNextDelimiter(_cursor);
            if (delimiterStart < 0)
            {
                if (_cursor < _template.Length)
                    sections.Add(new RawTemplateSection(
                        _template[_cursor..],
                        LocationAt(_cursor)));

                _cursor = _template.Length;
                break;
            }

            if (delimiterStart > _cursor)
            {
                sections.Add(new RawTemplateSection(
                    _template[_cursor..delimiterStart],
                    LocationAt(_cursor)));
                _cursor = delimiterStart;
            }

            var delimiter = _template[delimiterStart..(delimiterStart + 2)];
            if (delimiter == "{%")
            {
                var header = TemplateStatementHeader.Parse(this, delimiterStart);
                if (boundaryKeywords?.Contains(header.Keyword) == true)
                    return (sections.AsReadOnly(), header);

                if (TemplateStatementKeywords.IsBlockBoundary(header.Keyword))
                    throw UnexpectedBoundary(header, expectedKeyword);

                sections.Add(StatementTemplateSection.Parse(this, header));
                continue;
            }

            sections.Add(delimiter switch
            {
                "{{" => ExpressionTemplateSection.Parse(this, delimiterStart),
                _ => CommentTemplateSection.Parse(this, delimiterStart)
            });
        }

        return (sections.AsReadOnly(), null);
    }

    /// <summary>
    /// Reads a delimited section without advancing the parser cursor.
    /// </summary>
    internal (string Content, int SignificantStart, int EndOffset) ReadDelimited(
        int delimiterStart)
    {
        var delimiter = _template[delimiterStart..(delimiterStart + 2)];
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

        var content = _template[contentStart..closingStart];
        return (
            content,
            contentStart + CountLeadingWhitespace(content),
            closingStart + 2);
    }

    /// <summary>
    /// Advances the parser cursor to a previously parsed offset.
    /// </summary>
    internal void AdvanceTo(int offset)
    {
        if (offset < _cursor || offset > _template.Length)
            throw new ArgumentOutOfRangeException(nameof(offset));

        _cursor = offset;
    }

    /// <summary>
    /// Converts a template offset into an original source location.
    /// </summary>
    internal SourceLocation LocationAt(int offset)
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
    /// Counts leading whitespace in text.
    /// </summary>
    internal static int CountLeadingWhitespace(string text)
    {
        var count = 0;
        while (count < text.Length && char.IsWhiteSpace(text[count]))
            count++;

        return count;
    }

    /// <summary>
    /// Initializes call-scoped mutable parsing state.
    /// </summary>
    private void Initialize(
        string template,
        string sourceName,
        int baseOffset,
        int baseLine)
    {
        _template = template;
        _sourceName = sourceName;
        _baseOffset = baseOffset;
        _baseLine = baseLine;
        _lineStarts = BuildLineStarts(template);
        _cursor = 0;
    }

    /// <summary>
    /// Clears call-scoped state after success or failure.
    /// </summary>
    private void Reset()
    {
        _template = string.Empty;
        _sourceName = string.Empty;
        _baseOffset = 0;
        _baseLine = 0;
        _lineStarts = [];
        _cursor = 0;
        _isParsing = false;
    }

    /// <summary>
    /// Parses all top-level sections.
    /// </summary>
    private IReadOnlyList<TemplateSection> ParseSections()
    {
        var (sections, _) = ParseUntil(null, null);
        return sections;
    }

    /// <summary>
    /// Finds the next template delimiter.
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
    /// Creates a located error for an unexpected block boundary.
    /// </summary>
    private static TemplateParseException UnexpectedBoundary(
        TemplateStatementHeader header,
        string? expectedKeyword)
    {
        var message = expectedKeyword is null
            ? $"Unexpected template statement keyword '{header.Keyword}'."
            : $"Template statement keyword '{header.Keyword}' does not match expected '{expectedKeyword}'.";
        return new TemplateParseException(message, header.KeywordLocation);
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
}
