using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Threading;
using RDocs.Core.Parsing.Templates;

namespace RDocs.Core;

/// <summary>
/// Owns the raw text and source-ordered syntax of one template.
/// </summary>
public sealed class RDocTemplate
{
    private readonly string _text;
    private readonly List<int> _lineStarts;
    private readonly Action<string>? _dependency;
    private IReadOnlyList<TemplateSection>? _sections;
    private string _sourceName = string.Empty;
    private int _cursor;
    private int _parseStarted;
    private int _baseOffset;
    private int _baseLine = 1;

    /// <summary>
    /// Gets the raw template text.
    /// </summary>
    public string Text => _text;

    /// <summary>
    /// Gets the syntax sections after successful parsing.
    /// </summary>
    public IReadOnlyList<TemplateSection> Sections =>
        _sections ?? throw new InvalidOperationException("The template has not been parsed successfully.");

    /// <summary>
    /// Initializes a template from raw text.
    /// </summary>
    public RDocTemplate(string text) : this(text, null)
    {
    }

    /// <summary>Creates a template that records resolved dependency paths.</summary>
    internal RDocTemplate(string text, Action<string>? dependency)
    {
        ArgumentNullException.ThrowIfNull(text);
        _text = text;
        _dependency = dependency;
        _lineStarts = BuildLineStarts(text);
    }

    /// <summary>
    /// Sets the source origin when the template is embedded in a document.
    /// </summary>
    internal void SetOrigin(int offset, int line)
    {
        _baseOffset = offset;
        _baseLine = line;
    }

    /// <summary>
    /// Scans the template once and resolves INCLUDE targets.
    /// </summary>
    public void Parse(string absoluteSourcePath)
    {
        if (Interlocked.Exchange(ref _parseStarted, 1) != 0)
            throw new InvalidOperationException("A template can only be parsed once.");
        ArgumentException.ThrowIfNullOrWhiteSpace(absoluteSourcePath);
        if (!Path.IsPathFullyQualified(absoluteSourcePath))
            throw new ArgumentException("The template source path must be absolute.", nameof(absoluteSourcePath));
        _sourceName = absoluteSourcePath;
        _sections = ScanSections();
    }

    /// <summary>
    /// Validates statement syntax and ordering without evaluating expressions.
    /// </summary>
    public void Validate()
    {
        ValidateSections(Sections);
    }

    /// <summary>
    /// Validates scanned statements without changing their syntax nodes.
    /// </summary>
    private void ValidateSections(IReadOnlyList<TemplateSection> sections)
    {
        var blocks = new Stack<(string Keyword, SourceLocation Location, bool ElseSeen)>();
        foreach (var section in sections)
        {
            if (section is not StatementTemplateSection statement)
                continue;
            statement.Validate(this);
            switch (statement.Keyword)
            {
                case "IF":
                    _ = ((IfStatementTemplateSection)statement).Condition;
                    blocks.Push(("IF", statement.KeywordLocation, false));
                    break;
                case "FOR":
                    ((ForStatementTemplateSection)statement).Validate();
                    blocks.Push(("FOR", statement.KeywordLocation, false));
                    break;
                case "FOREACH":
                    ((ForeachStatementTemplateSection)statement).Validate();
                    blocks.Push(("FOREACH", statement.KeywordLocation, false));
                    break;
                case "ELSEIF":
                case "ELSE":
                    if (blocks.Count == 0 || blocks.Peek().Keyword != "IF")
                        throw new TemplateParseException($"Unexpected template statement keyword '{statement.Keyword}'.", statement.KeywordLocation);
                    var conditional = blocks.Pop();
                    if (conditional.ElseSeen)
                        throw new TemplateParseException("Conditional block cannot contain a branch after ELSE or more than one ELSE.", statement.KeywordLocation);
                    if (statement.Keyword == "ELSEIF")
                        _ = ((IfStatementTemplateSection)statement).Condition;
                    else if (!string.IsNullOrWhiteSpace(statement.Payload))
                        throw new TemplateParseException("Template statement 'ELSE' cannot contain operands.", statement.KeywordLocation);
                    blocks.Push((conditional.Keyword, conditional.Location, statement.Keyword == "ELSE"));
                    break;
                case "ENDIF":
                case "ENDFOR":
                    if (!string.IsNullOrWhiteSpace(statement.Payload))
                        throw new TemplateParseException($"Template statement '{statement.Keyword}' cannot contain operands.", statement.KeywordLocation);
                    if (blocks.Count == 0)
                        throw new TemplateParseException($"Unexpected template statement keyword '{statement.Keyword}'.", statement.KeywordLocation);
                    if (statement.Keyword == "ENDIF" ? blocks.Peek().Keyword != "IF" : blocks.Peek().Keyword is not ("FOR" or "FOREACH"))
                    {
                        var expected = blocks.Peek().Keyword == "IF" ? "ENDIF" : "ENDFOR";
                        throw new TemplateParseException($"Mismatched template statement keyword '{statement.Keyword}'; expected '{expected}'.", statement.KeywordLocation);
                    }
                    blocks.Pop();
                    break;
                case "INCLUDE":
                    _ = ((IncludeStatementTemplateSection)statement).Mappings;
                    break;
            }
        }
        if (blocks.Count > 0)
        {
            var block = blocks.Peek();
            throw new TemplateParseException($"Template block '{block.Keyword}' is missing closing statement '{(block.Keyword == "IF" ? "ENDIF" : "ENDFOR")}'.", block.Location);
        }
    }

    /// <summary>
    /// Scans the template into source-ordered syntax sections.
    /// </summary>
    private IReadOnlyList<TemplateSection> ScanSections()
    {
        var sections = new List<TemplateSection>();
        while (_cursor < _text.Length)
        {
            var start = FindNextDelimiter(_cursor);
            if (start < 0)
            {
                AddRaw(sections, _cursor, _text.Length);
                _cursor = _text.Length;
                break;
            }
            var delimiter = _text[start..(start + 2)];
            var (content, significantStart, end) = ReadDelimited(start);
            var trim = delimiter is "{%" or "{#" ? FindStandaloneEnd(start, end) : null;
            AddRaw(sections, _cursor, trim?.Start ?? start);
            if (delimiter == "{{")
                sections.Add(ExpressionTemplateSection.Parse(this, start));
            else if (delimiter == "{#")
            {
                sections.Add(CommentTemplateSection.Parse(this, start));
                _cursor = trim?.End ?? end;
            }
            else
            {
                var keyword = StatementTemplateSection.ReadKeyword(content);
                sections.Add(keyword switch
                {
                    "FOR" => new ForStatementTemplateSection(this, content, significantStart, keyword),
                    "FOREACH" => new ForeachStatementTemplateSection(this, content, significantStart, keyword),
                    "ENDFOR" => new LoopEndStatementTemplateSection(this, content, significantStart, keyword),
                    "IF" or "ELSEIF" => new IfStatementTemplateSection(this, content, significantStart, keyword),
                    "ENDIF" => new EndIfStatementTemplateSection(this, content, significantStart, keyword),
                    "INCLUDE" => new IncludeStatementTemplateSection(this, content, significantStart, keyword),
                    _ => new StatementTemplateSection(this, content, significantStart, keyword)
                });
                _cursor = trim?.End ?? end;
            }
        }
        return new ReadOnlyCollection<TemplateSection>(sections);
    }

    /// <summary>
    /// Resolves an INCLUDE path while preserving a source-located error.
    /// </summary>
    internal string ResolveInclude(IncludeStatementTemplateSection statement)
    {
        var withIndex = TemplateStatementSyntax.FindKeyword(statement.Payload, "WITH");
        var text = withIndex < 0 ? statement.Payload : statement.Payload[..withIndex];
        var target = TemplateStatementSyntax.ParseStringLiteral(text, statement.PayloadLocation);
        if (string.IsNullOrWhiteSpace(target) || Path.IsPathRooted(target))
            throw new TemplateParseException("INCLUDE requires a non-empty relative path.", statement.PayloadLocation);
        string path;
        try
        {
            path = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(_sourceName) ?? string.Empty, target));
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new TemplateParseException($"Invalid INCLUDE path '{target}'.", statement.PayloadLocation, exception);
        }
        _dependency?.Invoke(path);
        if (!File.Exists(path))
            throw new TemplateParseException($"INCLUDE target '{target}' does not exist.", statement.PayloadLocation);
        return path;
    }

    /// <summary>
    /// Reads one delimiter without advancing parser state.
    /// </summary>
    internal (string Content, int SignificantStart, int EndOffset) ReadDelimited(
        int delimiterStart)
    {
        var delimiter = _text[delimiterStart..(delimiterStart + 2)];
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

        var content = _text[contentStart..closingStart];
        return (
            content,
            contentStart + CountLeadingWhitespace(content),
            closingStart + 2);
    }

    /// <summary>
    /// Advances after a parsed delimiter.
    /// </summary>
    internal void AdvanceTo(int offset)
    {
        if (offset < _cursor || offset > _text.Length)
            throw new ArgumentOutOfRangeException(nameof(offset));
        _cursor = offset;
    }

    /// <summary>
    /// Converts a template-relative offset to an original source location.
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
    /// Counts leading whitespace in parser payload text.
    /// </summary>
    internal static int CountLeadingWhitespace(string text)
    {
        var count = 0;
        while (count < text.Length && char.IsWhiteSpace(text[count]))
            count++;
        return count;
    }

    /// <summary>
    /// Adds one source-ordered literal section.
    /// </summary>
    private void AddRaw(List<TemplateSection> sections, int start, int end)
    {
        if (end <= start)
            return;
        sections.Add(new RawTemplateSection(
            _text[start..end],
            LocationAt(start)));
    }

    /// <summary>
    /// Locates a complete standalone delimiter line and following newline.
    /// </summary>
    private (int Start, int End)? FindStandaloneEnd(int start, int end)
    {
        var lineStart = start == 0
            ? 0
            : _text.LastIndexOf('\n', start - 1) + 1;
        var lineEnd = _text.IndexOf('\n', end);
        var contentEnd = lineEnd < 0 ? _text.Length : lineEnd;
        if (!OnlyHorizontalWhitespace(lineStart, start) ||
            !OnlyHorizontalWhitespace(end, contentEnd))
            return null;

        return (lineStart, lineEnd < 0 ? _text.Length : lineEnd + 1);
    }

    /// <summary>
    /// Determines whether a slice contains line indentation only.
    /// </summary>
    private bool OnlyHorizontalWhitespace(int start, int end)
    {
        for (var index = start; index < end; index++)
            if (_text[index] is not (' ' or '\t' or '\r'))
                return false;
        return true;
    }

    /// <summary>
    /// Finds the next template delimiter.
    /// </summary>
    private int FindNextDelimiter(int start)
    {
        var result = -1;
        foreach (var candidate in new[]
                 {
                     _text.IndexOf("{{", start, StringComparison.Ordinal),
                     _text.IndexOf("{%", start, StringComparison.Ordinal),
                     _text.IndexOf("{#", start, StringComparison.Ordinal)
                 })
        {
            if (candidate >= 0 && (result < 0 || candidate < result))
                result = candidate;
        }
        return result;
    }

    /// <summary>
    /// Finds a closing delimiter outside quoted strings.
    /// </summary>
    private int FindClosingDelimiter(int start, string delimiter)
    {
        if (delimiter == "#}")
            return _text.IndexOf(delimiter, start, StringComparison.Ordinal);

        char? quote = null;
        var escaped = false;
        for (var index = start; index <= _text.Length - delimiter.Length; index++)
        {
            var character = _text[index];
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
            else if (string.Compare(
                         _text,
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
    /// Builds source line-start offsets.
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
