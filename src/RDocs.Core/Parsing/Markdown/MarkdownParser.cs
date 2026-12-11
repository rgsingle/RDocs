using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace RDocs.Core.Parsing.Markdown
{
    /// <summary>
    /// Parses the documented Markdown subset into an RDocs-owned syntax tree.
    /// </summary>
    public sealed class MarkdownParser
    {
        private readonly string _source;
        private readonly List<int> _lineStarts = new() { 0 };
        private readonly List<MarkdownDiagnostic> _diagnostics = new();
        private static readonly Regex _heading = new(@"^ {0,3}(#{1,6})[ \t]+(.*)$", RegexOptions.CultureInvariant);
        private static readonly Regex _headingId = new(@"[ \t]+\{#([A-Za-z0-9_-]+)\}[ \t]*$", RegexOptions.CultureInvariant);
        private static readonly Regex _fence = new(@"^ {0,3}(`{3,}|~{3,})(.*)$", RegexOptions.CultureInvariant);
        private static readonly Regex _rule = new(@"^ {0,3}(?:(?:\*[ \t]*){3,}|(?:-[ \t]*){3,}|(?:_[ \t]*){3,})$", RegexOptions.CultureInvariant);
        private static readonly Regex _quote = new(@"^ {0,3}> ?(.*)$", RegexOptions.CultureInvariant);
        private static readonly Regex _listMarker = new(@"^( {0,3})(?:([-+*])|([0-9]{1,9})[.)])[ \t]+(.*)$", RegexOptions.CultureInvariant);
        private static readonly Regex _footnote = new(@"^ {0,3}\[\^([A-Za-z0-9_-]+)\]:[ \t]*(.*)$", RegexOptions.CultureInvariant);
        private static readonly Regex _definition = new(@"^ {0,3}:[ \t]+(.*)$", RegexOptions.CultureInvariant);
        private static readonly Regex _tableSeparator = new(@"^:?-{3,}:?$", RegexOptions.CultureInvariant);
        private static readonly Regex _extensionMarker = new(@"^ {0,3}:::([A-Za-z][A-Za-z0-9-]*)(?:[ \t]+(.*?))?[ \t]*$", RegexOptions.CultureInvariant);
        private static readonly Dictionary<string, ExtensionDefinition> _extensions = new(StringComparer.Ordinal)
        {
            ["procedure"] = new("procedure", null, false),
            ["step"] = new("step", "procedure", true)
        };
        private static readonly (string Token, MarkdownKind Kind)[] _delimiters = {
            ("**", MarkdownKind.Bold), ("__", MarkdownKind.Bold), ("~~", MarkdownKind.Strikethrough),
            ("==", MarkdownKind.Highlight), ("*", MarkdownKind.Italic), ("_", MarkdownKind.Italic),
            ("~", MarkdownKind.Subscript), ("^", MarkdownKind.Superscript)
        };
        private const int MaxDepth = 64;

        /// Gets the source lines used by the block parser.
        private List<MarkdownLine> Lines { get; }

        /// <summary>
        /// Creates a reusable Markdown parser.
        /// </summary>
        public MarkdownParser() : this(string.Empty)
        {
        }

        /// <summary>
        /// Creates per-call state while retaining original line offsets and endings.
        /// </summary>
        private MarkdownParser(string source)
        {
            _source = source;
            Lines = new List<MarkdownLine>();
            int start = 0;
            for (int i = 0; i < source.Length; i++)
            {
                if (source[i] != '\n' && source[i] != '\r') continue;
                int end = i;
                if (source[i] == '\r' && i + 1 < source.Length && source[i + 1] == '\n') i++;
                Lines.Add(new MarkdownLine(start, end));
                start = i + 1;
                _lineStarts.Add(start);
            }
            if (start < source.Length) Lines.Add(new MarkdownLine(start, source.Length));
        }

        /// <summary>
        /// Parses source using independent per-call state.
        /// </summary>
        public MarkdownDocument Parse(string source)
        {
            ArgumentNullException.ThrowIfNull(source);
            var parser = new MarkdownParser(source);
            var blocks = parser.ParseBlocks(parser.Lines, 0);
            return new MarkdownDocument(source, blocks, parser._diagnostics);
        }

        /// <summary>
        /// Parses consecutive blocks, recursively parsing quoted and list content.
        /// </summary>
        private List<MarkdownNode> ParseBlocks(List<MarkdownLine> lines, int depth, bool allowExtensions = true)
        {
            var result = new List<MarkdownNode>();
            int i = 0;
            int suppressExtensionsBefore = 0;
            while (i < lines.Count)
            {
                MarkdownLine line = lines[i];
                string text = Text(line);
                if (string.IsNullOrWhiteSpace(text)) { i++; continue; }
                Match match = _fence.Match(text);
                if (match.Success)
                {
                    string marker = match.Groups[1].Value;
                    string info = match.Groups[2].Value.Trim();
                    i++;
                    var content = new StringBuilder();
                    while (i < lines.Count && !IsClosingFence(Text(lines[i]), marker))
                    {
                        MarkdownLine codeLine = lines[i++];
                        content.Append(Text(codeLine));
                        if (codeLine.End < _source.Length && _source[codeLine.End] == '\r')
                            content.Append('\r');
                        int newline = codeLine.End + (codeLine.End < _source.Length && _source[codeLine.End] == '\r' ? 1 : 0);
                        if (newline < _source.Length && _source[newline] == '\n') content.Append('\n');
                    }
                    int end = i < lines.Count ? lines[i++].End : lines[^1].End;
                    result.Add(Node(MarkdownKind.FencedCode, line.Start, end,
                        value: content.ToString(), info: info));
                    continue;
                }
                match = _extensionMarker.Match(text);
                if (allowExtensions && depth < MaxDepth && i >= suppressExtensionsBefore &&
                    match.Success && _extensions.TryGetValue(match.Groups[1].Value, out var extension) &&
                    extension.Parent == null)
                {
                    if (TryParseExtension(lines, i, depth, extension, out MarkdownNode? container, out int end, out string error))
                    {
                        result.Add(container!);
                        i = end;
                        continue;
                    }
                    var span = Node(MarkdownKind.Text, line.Start, line.End).Span;
                    _diagnostics.Add(new MarkdownDiagnostic(error, span));
                    suppressExtensionsBefore = end;
                }
                match = _heading.Match(text);
                if (match.Success)
                {
                    Group content = match.Groups[2];
                    Match id = _headingId.Match(content.Value);
                    int contentEnd = content.Index + (id.Success ? id.Index : content.Length);
                    result.Add(Node(MarkdownKind.Heading, line.Start, line.End,
                        ParseInline(line.Start + content.Index, line.Start + contentEnd, 0),
                        info: id.Success ? id.Groups[1].Value : null, level: match.Groups[1].Length));
                    i++;
                    continue;
                }
                if (_rule.IsMatch(text))
                {
                    result.Add(Node(MarkdownKind.ThematicBreak, line.Start, line.End));
                    i++;
                    continue;
                }
                match = _footnote.Match(text);
                if (match.Success)
                {
                    Group body = match.Groups[2];
                    result.Add(Node(MarkdownKind.FootnoteDefinition, line.Start, line.End,
                        ParseInline(line.Start + body.Index, line.End, 0), value: match.Groups[1].Value));
                    i++;
                    continue;
                }
                if (depth < MaxDepth && _quote.IsMatch(text))
                {
                    int start = i;
                    var inner = new List<MarkdownLine>();
                    while (i < lines.Count && (match = _quote.Match(Text(lines[i]))).Success)
                    {
                        inner.Add(new MarkdownLine(lines[i].Start + match.Groups[1].Index, lines[i].End));
                        i++;
                    }
                    result.Add(Node(MarkdownKind.BlockQuote, lines[start].Start, lines[i - 1].End,
                        ParseBlocks(inner, depth + 1, allowExtensions && start >= suppressExtensionsBefore)));
                    continue;
                }
                if (depth < MaxDepth && _listMarker.IsMatch(text))
                {
                    result.Add(ParseList(lines, ref i, depth, allowExtensions && i >= suppressExtensionsBefore));
                    continue;
                }
                if (i + 1 < lines.Count && TryTable(lines[i + 1], out var alignments) &&
                    SplitCells(line).Count == alignments.Count)
                {
                    int start = i;
                    var rows = new List<MarkdownNode> { ParseRow(line, alignments) };
                    i += 2;
                    while (i < lines.Count && Text(lines[i]).Contains('|') &&
                        !string.IsNullOrWhiteSpace(Text(lines[i])))
                        rows.Add(ParseRow(lines[i++], alignments));
                    result.Add(Node(MarkdownKind.Table, lines[start].Start, lines[i - 1].End, rows));
                    continue;
                }
                if (i + 1 < lines.Count && _definition.IsMatch(Text(lines[i + 1])))
                {
                    int start = i;
                    var items = new List<MarkdownNode> {
                        Node(MarkdownKind.DefinitionTerm, line.Start, line.End, ParseInline(line.Start, line.End, 0))
                    };
                    i++;
                    while (i < lines.Count && (match = _definition.Match(Text(lines[i]))).Success)
                    {
                        MarkdownLine current = lines[i++];
                        items.Add(Node(MarkdownKind.DefinitionDescription, current.Start, current.End,
                            ParseInline(current.Start + match.Groups[1].Index, current.End, 0)));
                    }
                    result.Add(Node(MarkdownKind.DefinitionList, lines[start].Start, lines[i - 1].End, items));
                    continue;
                }
                int paragraphStart = i++;
                while (i < lines.Count && !string.IsNullOrWhiteSpace(Text(lines[i])) &&
                    !StartsBlock(lines, i, depth, allowExtensions && i >= suppressExtensionsBefore)) i++;
                var inline = new List<MarkdownNode>();
                for (int j = paragraphStart; j < i; j++)
                {
                    inline.AddRange(ParseInline(lines[j].Start, lines[j].End, 0));
                    if (j + 1 < i)
                    {
                        int newlineEnd = lines[j].End;
                        if (newlineEnd < _source.Length && _source[newlineEnd] == '\r') newlineEnd++;
                        if (newlineEnd < _source.Length && _source[newlineEnd] == '\n') newlineEnd++;
                        inline.Add(Node(MarkdownKind.Text, lines[j].End, newlineEnd,
                            value: _source.Substring(lines[j].End, newlineEnd - lines[j].End)));
                    }
                }
                result.Add(Node(MarkdownKind.Paragraph, lines[paragraphStart].Start, lines[i - 1].End, inline));
            }
            return result;
        }

        /// <summary>Describes a registered container and the parent in which it can appear.</summary>
        private sealed record ExtensionDefinition(string Name, string? Parent, bool AllowsBody);

        /// <summary>Tracks a container's source boundaries and ordered contents while parsing.</summary>
        private sealed class ExtensionFrame
        {
            /// <summary>Gets the registered container definition.</summary>
            internal ExtensionDefinition Definition { get; }
            /// <summary>Gets the opening directive's line index.</summary>
            internal int Start { get; }
            /// <summary>Gets or sets the closing directive's line index.</summary>
            internal int End { get; set; }
            /// <summary>Gets body lines and nested containers in source order.</summary>
            internal List<(MarkdownLine? Line, ExtensionFrame? Child)> Parts { get; } = new();

            /// <summary>Creates a frame for an opening directive.</summary>
            internal ExtensionFrame(ExtensionDefinition definition, int start)
            {
                Definition = definition;
                Start = start;
            }
        }

        /// <summary>Parses registered extension containers using a stack and recovers at a later root.</summary>
        private bool TryParseExtension(
            List<MarkdownLine> lines, int start, int depth, ExtensionDefinition definition,
            out MarkdownNode? container, out int end, out string error)
        {
            container = null;
            end = lines.Count;
            error = $"Unclosed {definition.Name} in evaluated Markdown.";
            var stack = new Stack<ExtensionFrame>();
            stack.Push(new ExtensionFrame(definition, start));
            string? fence = null;
            int listPrefix = 0;
            for (int i = start + 1; i < lines.Count; i++)
            {
                ExtensionFrame current = stack.Peek();
                string text = Text(lines[i]);
                if (fence != null)
                {
                    current.Parts.Add((lines[i], null));
                    string fenceText = listPrefix > 0 && text.Length >= listPrefix ? text.Substring(listPrefix) : text;
                    if (IsClosingFence(fenceText, fence)) fence = null;
                    continue;
                }
                if (current.Definition.AllowsBody)
                {
                    if (listPrefix > 0)
                    {
                        int spaces = text.TakeWhile(character => character == ' ').Count();
                        if (string.IsNullOrWhiteSpace(text) || spaces < listPrefix) listPrefix = 0;
                    }
                    string nestedText = listPrefix > 0 ? text.Substring(listPrefix) : text;
                    Match code = _fence.Match(nestedText);
                    if (code.Success)
                    {
                        fence = code.Groups[1].Value;
                        current.Parts.Add((lines[i], null));
                        continue;
                    }
                    if (listPrefix > 0)
                    {
                        current.Parts.Add((lines[i], null));
                        continue;
                    }
                    Match list = _listMarker.Match(text);
                    if (list.Success)
                    {
                        listPrefix = list.Groups[4].Index;
                        current.Parts.Add((lines[i], null));
                        continue;
                    }
                }
                Match marker = _extensionMarker.Match(text);
                string name = marker.Success ? marker.Groups[1].Value : string.Empty;
                bool hasTitle = marker.Success && marker.Groups[2].Success &&
                    !string.IsNullOrWhiteSpace(marker.Groups[2].Value);
                if (_extensions.TryGetValue(name, out ExtensionDefinition? opening))
                {
                    if (opening.Parent != current.Definition.Name || stack.Count + depth >= MaxDepth)
                    {
                        end = opening.Parent == null ? i : i + 1;
                        error = opening.Parent == null
                            ? $"The {definition.Name} is unclosed or contains a nested {opening.Name} in evaluated Markdown."
                            : $"Unexpected :::{opening.Name} in {current.Definition.Name}.";
                        return false;
                    }
                    stack.Push(new ExtensionFrame(opening, i));
                    listPrefix = 0;
                    continue;
                }
                if (name == "end" + current.Definition.Name)
                {
                    if (hasTitle)
                    { error = $"Unexpected :::end{current.Definition.Name} with a title."; end = i + 1; return false; }
                    current.End = i;
                    if (!ValidateExtension(current, lines, out string validationError))
                    { error = validationError; end = i + 1; return false; }
                    stack.Pop();
                    if (stack.Count == 0)
                    {
                        container = BuildExtension(current, lines, depth, out bool nestedProcedure);
                        end = i + 1;
                        if (nestedProcedure)
                        { container = null; error = "Nested procedures are not supported."; return false; }
                        return true;
                    }
                    stack.Peek().Parts.Add((null, current));
                    listPrefix = 0;
                    continue;
                }
                if (name.StartsWith("end", StringComparison.Ordinal) && _extensions.ContainsKey(name.Substring(3)))
                {
                    error = $"Unexpected :::{name} in {current.Definition.Name}.";
                    end = i + 1;
                    return false;
                }
                if (current.Definition.AllowsBody) current.Parts.Add((lines[i], null));
                else if (!string.IsNullOrWhiteSpace(text))
                { error = $"Only registered child containers are allowed inside {current.Definition.Name}."; end = i + 1; return false; }
            }
            return false;
        }

        /// <summary>Validates extension-specific content after its matching closer is found.</summary>
        private bool ValidateExtension(ExtensionFrame frame, List<MarkdownLine> lines, out string error)
        {
            if (frame.Definition.Name == "step" &&
                string.IsNullOrWhiteSpace(_extensionMarker.Match(Text(lines[frame.Start])).Groups[2].Value) &&
                frame.Parts.All(part => part.Line is MarkdownLine line && string.IsNullOrWhiteSpace(Text(line))))
            {
                error = "A procedure step must have a title or body.";
                return false;
            }
            if (frame.Definition.Name == "procedure" && !frame.Parts.Any(part => part.Child != null))
            {
                error = "Incomplete or empty procedure.";
                return false;
            }
            error = string.Empty;
            return true;
        }

        /// <summary>Builds source-located extension nodes and parses their ordinary Markdown bodies.</summary>
        private MarkdownExtensionContainerNode BuildExtension(
            ExtensionFrame frame, List<MarkdownLine> lines, int depth, out bool nestedProcedure)
        {
            var children = new List<MarkdownNode>();
            AddExtensionTitle(children, lines[frame.Start], frame.Definition.Name);
            var body = new List<MarkdownLine>();
            nestedProcedure = false;
            foreach (var part in frame.Parts)
            {
                if (part.Line is MarkdownLine line) { body.Add(line); continue; }
                if (body.Count > 0)
                {
                    var blocks = ParseBlocks(body, depth + 1);
                    nestedProcedure |= ContainsProcedure(blocks);
                    children.AddRange(blocks);
                    body.Clear();
                }
                MarkdownExtensionContainerNode child = BuildExtension(part.Child!, lines, depth + 1, out bool nested);
                nestedProcedure |= nested;
                children.Add(child);
            }
            if (body.Count > 0)
            {
                var blocks = ParseBlocks(body, depth + 1);
                nestedProcedure |= ContainsProcedure(blocks);
                children.AddRange(blocks);
            }
            MarkdownLine opening = lines[frame.Start], closing = lines[frame.End];
            MarkdownSpan span = Span(opening.Start, closing.End);
            MarkdownSpan openingSpan = Span(opening.Start, opening.End), closingSpan = Span(closing.Start, closing.End);
            return frame.Definition.Name == "procedure"
                ? new MarkdownProcedureNode(span, openingSpan, closingSpan, children)
                : new MarkdownExtensionContainerNode(frame.Definition.Name == "step"
                        ? MarkdownKind.ProcedureStep : MarkdownKind.ExtensionContainer,
                    frame.Definition.Name, span, openingSpan, closingSpan, children);
        }

        /// <summary>Creates an optional inline title from a directive line.</summary>
        private void AddExtensionTitle(List<MarkdownNode> children, MarkdownLine line, string name)
        {
            Match marker = _extensionMarker.Match(Text(line));
            Group title = marker.Groups[2];
            if (title.Success && !string.IsNullOrWhiteSpace(title.Value))
                children.Add(Node(name == "procedure" || name == "step" ? MarkdownKind.ProcedureTitle : MarkdownKind.ExtensionTitle,
                    line.Start + title.Index, line.Start + title.Index + title.Length,
                    ParseInline(line.Start + title.Index, line.Start + title.Index + title.Length, 0)));
        }

        /// <summary>Finds procedures inside parsed child containers.</summary>
        private static bool ContainsProcedure(IEnumerable<MarkdownNode> nodes)
        {
            foreach (MarkdownNode node in nodes)
                if (node.Kind == MarkdownKind.Procedure || ContainsProcedure(node.Children)) return true;
            return false;
        }

        /// <summary>
        /// Parses a run of same-kind list items and their indented child blocks.
        /// </summary>
        private MarkdownNode ParseList(List<MarkdownLine> lines, ref int i, int depth, bool allowExtensions)
        {
            int start = i;
            Match first = _listMarker.Match(Text(lines[i]));
            bool ordered = first.Groups[3].Success;
            int level = ordered ? int.Parse(first.Groups[3].Value, CultureInfo.InvariantCulture) : 0;
            var items = new List<MarkdownNode>();
            while (i < lines.Count)
            {
                Match marker = _listMarker.Match(Text(lines[i]));
                if (!marker.Success || marker.Groups[3].Success != ordered) break;
                int itemStart = i;
                int prefix = marker.Groups[4].Index;
                var inner = new List<MarkdownLine>();
                int bodyStart = lines[i].Start + prefix;
                bool? isChecked = null;
                string body = marker.Groups[4].Value;
                if (body.Length >= 4 && body[0] == '[' && body[2] == ']' &&
                    body[3] == ' ' && (body[1] == ' ' || body[1] == 'x' || body[1] == 'X'))
                {
                    isChecked = body[1] != ' ';
                    bodyStart += 4;
                }
                inner.Add(new MarkdownLine(bodyStart, lines[i++].End));
                while (i < lines.Count && !string.IsNullOrWhiteSpace(Text(lines[i])))
                {
                    string continuation = Text(lines[i]);
                    int spaces = 0;
                    while (spaces < continuation.Length && continuation[spaces] == ' ') spaces++;
                    if (spaces < prefix) break;
                    inner.Add(new MarkdownLine(lines[i].Start + prefix, lines[i].End));
                    i++;
                }
                items.Add(Node(MarkdownKind.ListItem, lines[itemStart].Start, lines[i - 1].End,
                    ParseBlocks(inner, depth + 1, allowExtensions), isChecked: isChecked));
            }
            return Node(ordered ? MarkdownKind.OrderedList : MarkdownKind.UnorderedList,
                lines[start].Start, lines[i - 1].End, items, level: level);
        }

        /// <summary>
        /// Parses inline constructs, leaving unmatched or unsupported syntax as text.
        /// </summary>
        private List<MarkdownNode> ParseInline(int start, int end, int depth)
        {
            var result = new List<MarkdownNode>();
            int i = start;
            int literalStart = start;
            while (i < end && depth < MaxDepth)
            {
                int finish = -1;
                MarkdownNode? node = null;
                if (_source[i] == '\\' && i + 1 < end && IsAsciiPunctuation(_source[i + 1]))
                {
                    finish = i + 2;
                    node = Node(MarkdownKind.Text, i, finish, value: _source.Substring(i + 1, 1));
                }
                else if (_source[i] == '`')
                {
                    int run = RunLength(i, end, '`');
                    int close = FindRun(i + run, end, '`', run);
                    if (close >= 0)
                    {
                        finish = close + run;
                        node = Node(MarkdownKind.InlineCode, i, finish, value: _source.Substring(i + run, close - i - run));
                    }
                }
                else if (_source[i] == '[' || (_source[i] == '!' && i + 1 < end && _source[i + 1] == '['))
                {
                    bool image = _source[i] == '!';
                    int open = i + (image ? 1 : 0);
                    int close = FindUnescaped(']', open + 1, end);
                    if (!image && open + 2 < end && _source[open + 1] == '^' && close > open + 2)
                    {
                        string label = _source.Substring(open + 2, close - open - 2);
                        if (Regex.IsMatch(label, @"^[A-Za-z0-9_-]+$"))
                        {
                            finish = close + 1;
                            node = Node(MarkdownKind.FootnoteReference, i, finish, value: label);
                        }
                    }
                    else if (close >= 0 && close + 1 < end && _source[close + 1] == '(')
                    {
                        int targetEnd = FindUnescaped(')', close + 2, end);
                        if (targetEnd >= 0)
                        {
                            finish = targetEnd + 1;
                            node = Node(image ? MarkdownKind.Image : MarkdownKind.Link, i, finish,
                                ParseInline(open + 1, close, depth + 1),
                                value: _source.Substring(close + 2, targetEnd - close - 2));
                        }
                    }
                }
                else if (_source[i] == ':')
                {
                    int close = i + 1;
                    while (close < end && IsShortcodeCharacter(_source[close])) close++;
                    if (close > i + 1 && close < end && _source[close] == ':')
                    {
                        finish = close + 1;
                        node = Node(MarkdownKind.Emoji, i, finish, value: _source.Substring(i, finish - i));
                    }
                }
                if (node == null)
                {
                    foreach (var delimiter in _delimiters)
                    {
                        string token = delimiter.Token;
                        if (i + token.Length > end || !_source.AsSpan(i, token.Length).SequenceEqual(token.AsSpan())) continue;
                        int close = FindDelimiter(token, i + token.Length, end);
                        if (close <= i + token.Length) continue;
                        finish = close + token.Length;
                        node = Node(delimiter.Kind, i, finish, ParseInline(i + token.Length, close, depth + 1));
                        break;
                    }
                }
                if (node == null) { i++; continue; }
                if (literalStart < i) result.Add(Node(MarkdownKind.Text, literalStart, i, value: _source.Substring(literalStart, i - literalStart)));
                result.Add(node);
                i = finish;
                literalStart = i;
            }
            if (literalStart < end) result.Add(Node(MarkdownKind.Text, literalStart, end, value: _source.Substring(literalStart, end - literalStart)));
            return result;
        }

        /// <summary>
        /// Recognizes the ASCII punctuation characters eligible for backslash escaping.
        /// </summary>
        private static bool IsAsciiPunctuation(char character) =>
            (character >= '!' && character <= '/') || (character >= ':' && character <= '@') ||
            (character >= '[' && character <= '`') || (character >= '{' && character <= '~');

        /// <summary>
        /// Recognizes the supported ASCII emoji shortcode characters.
        /// </summary>
        private static bool IsShortcodeCharacter(char character) =>
            (character >= 'A' && character <= 'Z') || (character >= 'a' && character <= 'z') ||
            (character >= '0' && character <= '9') || character == '_' || character == '+' || character == '-';

        /// <summary>
        /// Finds an unescaped closing delimiter, accounting for nested single emphasis.
        /// </summary>
        private int FindDelimiter(string token, int start, int end)
        {
            for (int i = start; i + token.Length <= end; i++)
            {
                if (_source[i] == '\\') { i++; continue; }
                if (!_source.AsSpan(i, token.Length).SequenceEqual(token.AsSpan())) continue;
                if (token.Length == 2 && (token[0] == '*' || token[0] == '_') &&
                    i + 2 < end && _source[i + 2] == token[0]) return i + 1;
                return i;
            }
            return -1;
        }

        /// <summary>
        /// Finds a matching unescaped punctuation character.
        /// </summary>
        private int FindUnescaped(char target, int start, int end)
        {
            for (int i = start; i < end; i++)
            {
                if (_source[i] == '\\') { i++; continue; }
                if (_source[i] == target) return i;
            }
            return -1;
        }

        /// <summary>
        /// Finds a delimiter run of exactly the requested length.
        /// </summary>
        private int FindRun(int start, int end, char character, int length)
        {
            for (int i = start; i < end;)
            {
                if (_source[i] != character) { i++; continue; }
                int run = RunLength(i, end, character);
                if (run == length) return i;
                i += run;
            }
            return -1;
        }

        /// <summary>
        /// Counts consecutive copies of a delimiter.
        /// </summary>
        private int RunLength(int start, int end, char character)
        {
            int i = start;
            while (i < end && _source[i] == character) i++;
            return i - start;
        }

        /// <summary>
        /// Checks whether a line closes a fence of the same kind and length.
        /// </summary>
        private static bool IsClosingFence(string text, string marker)
        {
            string trimmed = text.Trim();
            return trimmed.Length >= marker.Length && trimmed.All(character => character == marker[0]);
        }

        /// <summary>
        /// Determines whether a line starts a new block instead of continuing a paragraph.
        /// </summary>
        private bool StartsBlock(List<MarkdownLine> lines, int i, int depth, bool allowExtensions)
        {
            string text = Text(lines[i]);
            Match extension = _extensionMarker.Match(text);
            return (allowExtensions && depth < MaxDepth && extension.Success &&
                    _extensions.TryGetValue(extension.Groups[1].Value, out var definition) && definition.Parent == null) ||
                _heading.IsMatch(text) || _fence.IsMatch(text) || _rule.IsMatch(text) ||
                _footnote.IsMatch(text) || (depth < MaxDepth && (_quote.IsMatch(text) || _listMarker.IsMatch(text))) ||
                (i + 1 < lines.Count && (_definition.IsMatch(Text(lines[i + 1])) ||
                    (TryTable(lines[i + 1], out var alignment) && SplitCells(lines[i]).Count == alignment.Count)));
        }

        /// <summary>
        /// Reads table alignment markers when every separator cell is valid.
        /// </summary>
        private bool TryTable(MarkdownLine line, out List<string> alignments)
        {
            alignments = new List<string>();
            if (!Text(line).Contains('|')) return false;
            foreach (MarkdownLine cell in SplitCells(line))
            {
                string value = Text(cell).Trim();
                if (!_tableSeparator.IsMatch(value)) return false;
                alignments.Add(value.StartsWith(':') && value.EndsWith(':') ? "center" :
                    value.StartsWith(':') ? "left" : value.EndsWith(':') ? "right" : "none");
            }
            return alignments.Count > 0;
        }

        /// <summary>
        /// Splits a table row on unescaped pipes and trims cell whitespace.
        /// </summary>
        private List<MarkdownLine> SplitCells(MarkdownLine line)
        {
            var cells = new List<MarkdownLine>();
            int begin = line.Start;
            int end = line.End;
            while (begin < end && char.IsWhiteSpace(_source[begin])) begin++;
            while (end > begin && char.IsWhiteSpace(_source[end - 1])) end--;
            if (begin < end && _source[begin] == '|') begin++;
            if (end > begin && _source[end - 1] == '|' && (end < 2 || _source[end - 2] != '\\')) end--;
            int cellStart = begin;
            for (int i = begin; i <= end; i++)
            {
                if (i < end && _source[i] == '\\' && i + 1 < end) { i++; continue; }
                if (i < end && _source[i] != '|') continue;
                int left = cellStart, right = i;
                while (left < right && char.IsWhiteSpace(_source[left])) left++;
                while (right > left && char.IsWhiteSpace(_source[right - 1])) right--;
                cells.Add(new MarkdownLine(left, right));
                cellStart = i + 1;
            }
            return cells;
        }

        /// <summary>
        /// Parses a table row and its inline cell contents.
        /// </summary>
        private MarkdownNode ParseRow(MarkdownLine line, List<string> alignments)
        {
            var cells = new List<MarkdownNode>();
            foreach (MarkdownLine cell in SplitCells(line))
            {
                string alignment = cells.Count < alignments.Count ? alignments[cells.Count] : "none";
                cells.Add(Node(MarkdownKind.TableCell, cell.Start, cell.End,
                    ParseInline(cell.Start, cell.End, 0), info: alignment));
            }
            return Node(MarkdownKind.TableRow, line.Start, line.End, cells);
        }

        /// <summary>
        /// Creates a node with a source offset and one-based line and column.
        /// </summary>
        private MarkdownNode Node(
            MarkdownKind kind,
            int start,
            int end,
            IEnumerable<MarkdownNode>? children = null,
            string? value = null,
            string? info = null,
            int level = 0,
            bool? isChecked = null
        )
        {
            return new MarkdownNode(kind, Span(start, end), children, value, info, level, isChecked);
        }

        /// <summary>Creates a source span with a one-based line and column.</summary>
        private MarkdownSpan Span(int start, int end)
        {
            int line = _lineStarts.BinarySearch(start);
            if (line < 0) line = ~line - 1;
            return new MarkdownSpan(start, end - start, line + 1, start - _lineStarts[line] + 1);
        }

        /// <summary>
        /// Returns the original text within a line slice.
        /// </summary>
        private string Text(MarkdownLine line) => _source.Substring(line.Start, line.End - line.Start);
    }
}
