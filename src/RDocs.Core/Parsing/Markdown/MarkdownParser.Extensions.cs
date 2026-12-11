using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
namespace RDocs.Core.Parsing.Markdown
{
    /// <summary>Parses registered RDocs extension containers.</summary>
    public sealed partial class MarkdownParser
    {
        private static readonly Regex _extensionMarker = new(@"^ {0,3}:::([A-Za-z][A-Za-z0-9-]*)(?:[ \t]+(.*?))?[ \t]*$", RegexOptions.CultureInvariant);
        private static readonly Dictionary<string, ExtensionDefinition> _extensions = new(StringComparer.Ordinal)
        {
            ["procedure"] = new("procedure", null, false, MarkdownKind.Procedure, MarkdownKind.ProcedureTitle),
            ["step"] = new("step", "procedure", true, MarkdownKind.ProcedureStep, MarkdownKind.ProcedureTitle)
        };

        /// <summary>Describes a registered container and the parent in which it can appear.</summary>
        private sealed record ExtensionDefinition(
            string Name, string? Parent, bool AllowsBody, MarkdownKind Kind, MarkdownKind TitleKind);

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
            if (frame.Definition.Kind == MarkdownKind.ProcedureStep &&
                string.IsNullOrWhiteSpace(_extensionMarker.Match(Text(lines[frame.Start])).Groups[2].Value) &&
                frame.Parts.All(part => part.Line is MarkdownLine line && string.IsNullOrWhiteSpace(Text(line))))
            {
                error = "A procedure step must have a title or body.";
                return false;
            }
            if (frame.Definition.Kind == MarkdownKind.Procedure && !frame.Parts.Any(part => part.Child != null))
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
            AddExtensionTitle(children, lines[frame.Start], frame.Definition.TitleKind);
            var body = new List<MarkdownLine>();
            nestedProcedure = false;
            foreach (var part in frame.Parts)
            {
                if (part.Line is MarkdownLine line) { body.Add(line); continue; }
                if (body.Count > 0)
                {
                    var blocks = ParseBlocks(body, depth + 1,
                        allowProcedureInputs: frame.Definition.Kind == MarkdownKind.ProcedureStep);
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
                var blocks = ParseBlocks(body, depth + 1,
                    allowProcedureInputs: frame.Definition.Kind == MarkdownKind.ProcedureStep);
                nestedProcedure |= ContainsProcedure(blocks);
                children.AddRange(blocks);
            }
            MarkdownLine opening = lines[frame.Start], closing = lines[frame.End];
            MarkdownSpan span = Span(opening.Start, closing.End);
            MarkdownSpan openingSpan = Span(opening.Start, opening.End), closingSpan = Span(closing.Start, closing.End);
            return frame.Definition.Kind == MarkdownKind.Procedure
                ? new MarkdownProcedureNode(span, openingSpan, closingSpan, children)
                : new MarkdownExtensionContainerNode(frame.Definition.Kind, frame.Definition.Name,
                    span, openingSpan, closingSpan, children);
        }

        /// <summary>Creates an optional inline title from a directive line.</summary>
        private void AddExtensionTitle(List<MarkdownNode> children, MarkdownLine line, MarkdownKind kind)
        {
            Match marker = _extensionMarker.Match(Text(line));
            Group title = marker.Groups[2];
            if (title.Success && !string.IsNullOrWhiteSpace(title.Value))
                children.Add(Node(kind, line.Start + title.Index, line.Start + title.Index + title.Length,
                    ParseInline(line.Start + title.Index, line.Start + title.Index + title.Length, 0)));
        }

        /// <summary>Finds procedures inside parsed child containers.</summary>
        private static bool ContainsProcedure(IEnumerable<MarkdownNode> nodes)
        {
            foreach (MarkdownNode node in nodes)
                if (node.Kind == MarkdownKind.Procedure || ContainsProcedure(node.Children)) return true;
            return false;
        }

    }
}
