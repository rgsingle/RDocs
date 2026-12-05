using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using RDocs.Core.Parsing.Markdown;

namespace RDocs.Core.Parsing.Templates;

/// <summary>
/// Parses template text directly into an immutable flat section list.
/// </summary>
public sealed class TemplateParser
{
    private readonly string _template;
    private readonly string _sourceName;
    private readonly int _baseOffset;
    private readonly int _baseLine;
    private readonly List<int> _lineStarts;
    private int _cursor;

    /// <summary>
    /// Initializes a reusable parser.
    /// </summary>
    public TemplateParser()
        : this(string.Empty, string.Empty, 0, 1)
    {
    }

    /// <summary>
    /// Initializes state owned by a single parse operation.
    /// </summary>
    private TemplateParser(string template, string sourceName, int baseOffset, int baseLine)
    {
        _template = template;
        _sourceName = sourceName;
        _baseOffset = baseOffset;
        _baseLine = baseLine;
        _lineStarts = BuildLineStarts(template);
    }

    /// <summary>
    /// Iteratively parses and links template text without evaluating it.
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

        return new TemplateParser(template, sourceName, baseOffset, baseLine)
            .ParseFlatSections();
    }

    /// <summary>
    /// Reads one delimiter without advancing parser state.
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
    /// Advances after a parsed delimiter.
    /// </summary>
    internal void AdvanceTo(int offset)
    {
        if (offset < _cursor || offset > _template.Length)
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
    /// Parses all sections with an explicit block stack.
    /// </summary>
    private IReadOnlyList<TemplateSection> ParseFlatSections()
    {
        var sections = new List<TemplateSection>();
        var blocks = new Stack<ParserBlockFrame>();

        while (_cursor < _template.Length)
        {
            var delimiterStart = FindNextDelimiter(_cursor);
            if (delimiterStart < 0)
            {
                AddRaw(sections, _cursor, _template.Length);
                _cursor = _template.Length;
                break;
            }

            var delimiter = _template[delimiterStart..(delimiterStart + 2)];
            var endOffset = ReadDelimited(delimiterStart).EndOffset;
            var trim = delimiter is "{%" or "{#"
                ? FindStandaloneEnd(delimiterStart, endOffset)
                : null;
            var rawEnd = trim?.Start ?? delimiterStart;
            AddRaw(sections, _cursor, rawEnd);

            if (delimiter == "{{")
            {
                sections.Add(ExpressionTemplateSection.Parse(
                    this,
                    delimiterStart));
                continue;
            }

            if (delimiter == "{#")
            {
                sections.Add(CommentTemplateSection.Parse(
                    this,
                    delimiterStart));
                _cursor = trim?.End ?? endOffset;
                continue;
            }

            var header = TemplateStatementHeader.Parse(this, delimiterStart);
            if (header.Keyword == "TOC" && trim is null)
                throw new TemplateParseException(
                    "TOC must be a standalone statement.",
                    header.KeywordLocation);
            int indentation = 0;
            if (trim is not null)
                while (trim.Value.Start + indentation < delimiterStart && _template[trim.Value.Start + indentation] == ' ')
                    indentation++;
            ProcessStatement(sections, blocks, header, indentation);
            _cursor = trim?.End ?? endOffset;
        }

        if (blocks.Count > 0)
        {
            var frame = blocks.Peek();
            throw frame.Opener.MissingTerminator();
        }

        for (var index = 0; index < sections.Count; index++)
            sections[index].Index = index;

        return new ReadOnlyCollection<TemplateSection>(sections);
    }

    /// <summary>
    /// Adds and links a parsed statement without recursive body parsing.
    /// </summary>
    private void ProcessStatement(
        List<TemplateSection> sections,
        Stack<ParserBlockFrame> blocks,
        TemplateStatementHeader header,
        int indentation)
    {
        switch (header.Keyword)
        {
            case "IF":
                var ifSection = new IfStatementTemplateSection(header);
                sections.Add(ifSection);
                blocks.Push(new ParserBlockFrame(
                    ifSection,
                    ifSection,
                    false));
                break;
            case "ELSEIF":
                ProcessElseIf(sections, blocks, header);
                break;
            case "ELSE":
                ProcessElse(sections, blocks, header);
                break;
            case "ENDIF":
                RequireEmptyPayload(header);
                CloseConditional(sections, blocks, header);
                break;
            case "FOR":
                var forSection = new ForStatementTemplateSection(header);
                sections.Add(forSection);
                blocks.Push(new ParserBlockFrame(forSection));
                break;
            case "FOREACH":
                var foreachSection =
                    new ForeachStatementTemplateSection(header);
                sections.Add(foreachSection);
                blocks.Push(new ParserBlockFrame(foreachSection));
                break;
            case "ENDFOR":
                RequireEmptyPayload(header);
                CloseLoop(sections, blocks, header);
                break;
            case "INCLUDE":
                sections.Add(new IncludeStatementTemplateSection(header));
                break;
            case "TOC":
                sections.Add(new TocStatementTemplateSection(header, indentation));
                break;
            default:
                throw new TemplateParseException(
                    $"Unsupported template statement '{header.Keyword}'.",
                    header.KeywordLocation);
        }
    }

    /// <summary>
    /// Links the previous conditional branch to one new condition.
    /// </summary>
    private static void ProcessElseIf(
        List<TemplateSection> sections,
        Stack<ParserBlockFrame> blocks,
        TemplateStatementHeader header)
    {
        var frame = RequireFrame(blocks, "ELSEIF", header.KeywordLocation);
        if (frame.ElseSeen)
            throw new TemplateParseException(
                "Template statement 'ELSEIF' cannot follow 'ELSE'.",
                header.KeywordLocation);

        frame.BranchJumps.Add(new JumpTemplateSection(
            header.KeywordLocation));
        sections.Add(frame.BranchJumps[^1]);
        var branch = new IfStatementTemplateSection(header);
        frame.LastConditional!.FalseTarget = sections.Count;
        sections.Add(branch);
        frame.LastConditional = branch;
        frame.Conditions.Add(branch);
    }

    /// <summary>
    /// Links the last condition to an optional ELSE body.
    /// </summary>
    private static void ProcessElse(
        List<TemplateSection> sections,
        Stack<ParserBlockFrame> blocks,
        TemplateStatementHeader header)
    {
        var frame = RequireFrame(blocks, "ELSE", header.KeywordLocation);
        if (frame.ElseSeen)
            throw new TemplateParseException(
                "Conditional block cannot contain more than one 'ELSE'.",
                header.KeywordLocation);
        if (!string.IsNullOrWhiteSpace(header.Payload))
            throw new TemplateParseException(
                "Template statement 'ELSE' cannot contain operands.",
                header.KeywordLocation);

        frame.BranchJumps.Add(new JumpTemplateSection(
            header.KeywordLocation));
        sections.Add(frame.BranchJumps[^1]);
        frame.LastConditional!.FalseTarget = sections.Count;
        frame.ElseSeen = true;
    }

    /// <summary>
    /// Resolves all branch targets for one conditional block.
    /// </summary>
    private static void CloseConditional(
        List<TemplateSection> sections,
        Stack<ParserBlockFrame> blocks,
        TemplateStatementHeader header)
    {
        var frame = RequireFrame(blocks, "ENDIF", header.KeywordLocation);
        var end = sections.Count;
        if (!frame.ElseSeen)
            frame.LastConditional!.FalseTarget = end;
        foreach (var jump in frame.BranchJumps)
            jump.Target = end;
        foreach (var condition in frame.Conditions)
        {
            condition.ClosingKeywordLocation = header.KeywordLocation;
            condition.EndTarget = end;
        }
        blocks.Pop();
    }

    /// <summary>
    /// Adds one linked loop terminator.
    /// </summary>
    private static void CloseLoop(
        List<TemplateSection> sections,
        Stack<ParserBlockFrame> blocks,
        TemplateStatementHeader header)
    {
        var frame = blocks.Count == 0 ? null : blocks.Peek();
        if (frame?.Opener is not (ForStatementTemplateSection or
            ForeachStatementTemplateSection))
            throw UnexpectedBoundary(
                header,
                frame?.Opener.ClosingKeyword);

        var opener = frame.Opener;
        sections.Add(new LoopEndStatementTemplateSection(
            header,
            opener));
        opener.ClosingKeywordLocation = header.KeywordLocation;
        opener.EndTarget = sections.Count;
        blocks.Pop();
    }

    /// <summary>
    /// Requires a matching conditional parser frame.
    /// </summary>
    private static ParserBlockFrame RequireFrame(
        Stack<ParserBlockFrame> blocks,
        string keyword,
        SourceLocation location)
    {
        var frame = blocks.Count == 0 ? null : blocks.Peek();
        if (frame?.Opener is not IfStatementTemplateSection)
            throw new TemplateParseException(
                blocks.Count == 0
                    ? $"Unexpected template statement keyword '{keyword}'."
                    : $"Template statement keyword '{keyword}' does not match expected '{frame!.Opener.ClosingKeyword}'.",
                location);
        return frame!;
    }

    /// <summary>
    /// Requires a boundary-only statement to have no operand.
    /// </summary>
    private static void RequireEmptyPayload(TemplateStatementHeader header)
    {
        if (!string.IsNullOrWhiteSpace(header.Payload))
            throw new TemplateParseException(
                $"Template statement '{header.Keyword}' cannot contain operands.",
                header.KeywordLocation);
    }

    /// <summary>
    /// Creates a mismatched or orphaned boundary error.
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
    /// Adds one source-ordered literal section.
    /// </summary>
    private void AddRaw(
        List<TemplateSection> sections,
        int start,
        int end)
    {
        if (end <= start)
            return;
        sections.Add(new RawTemplateSection(
            _template[start..end],
            LocationAt(start)));
    }

    /// <summary>
    /// Locates a complete standalone delimiter line and following newline.
    /// </summary>
    private (int Start, int End)? FindStandaloneEnd(int start, int end)
    {
        var lineStart = start == 0
            ? 0
            : _template.LastIndexOf('\n', start - 1) + 1;
        var lineEnd = _template.IndexOf('\n', end);
        var contentEnd = lineEnd < 0 ? _template.Length : lineEnd;
        if (!OnlyHorizontalWhitespace(lineStart, start) ||
            !OnlyHorizontalWhitespace(end, contentEnd))
            return null;

        return (lineStart, lineEnd < 0 ? _template.Length : lineEnd + 1);
    }

    /// <summary>
    /// Determines whether a slice contains line indentation only.
    /// </summary>
    private bool OnlyHorizontalWhitespace(int start, int end)
    {
        for (var index = start; index < end; index++)
            if (_template[index] is not (' ' or '\t' or '\r'))
                return false;
        return true;
    }

    /// <summary>
    /// Finds the next template delimiter.
    /// </summary>
    private int FindNextDelimiter(int start)
    {
        var result = -1;
        var comment = _template.IndexOf("{#", start, StringComparison.Ordinal);
        while (comment >= 0 && IsHeadingId(comment))
            comment = _template.IndexOf("{#", comment + 2, StringComparison.Ordinal);
        foreach (var candidate in new[]
                 {
                     _template.IndexOf("{{", start, StringComparison.Ordinal),
                     _template.IndexOf("{%", start, StringComparison.Ordinal),
                     comment
                 })
        {
            if (candidate >= 0 && (result < 0 || candidate < result))
                result = candidate;
        }
        return result;
    }

    /// <summary>Distinguishes a literal trailing heading ID from a template comment.</summary>
    private bool IsHeadingId(int start)
    {
        int end = start + 2;
        while (end < _template.Length && _template[end] is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9' or '_' or '-')
            end++;
        if (end == start + 2 || end >= _template.Length || _template[end] != '}')
            return false;
        int lineStart = start == 0 ? 0 : _template.LastIndexOf('\n', start - 1) + 1;
        int lineEnd = _template.IndexOf('\n', end);
        if (lineEnd < 0) lineEnd = _template.Length;
        string line = _template[lineStart..lineEnd].TrimEnd('\r');
        string id = _template[(start + 2)..end];
        return HasHeadingId(new MarkdownParser().Parse(line).Blocks, id);
    }

    /// <summary>Finds an explicitly identified heading in a parsed Markdown line.</summary>
    private static bool HasHeadingId(IEnumerable<MarkdownNode> nodes, string id)
    {
        foreach (var node in nodes)
        {
            if (node.Kind == MarkdownKind.Heading && node.Info == id) return true;
            if (HasHeadingId(node.Children, id)) return true;
        }
        return false;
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
                quote = character;
            else if (string.Compare(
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
