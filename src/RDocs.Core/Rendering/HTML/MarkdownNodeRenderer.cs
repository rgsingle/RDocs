using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using RDocs.Core.Parsing.Markdown;

namespace RDocs.Core.Rendering.HTML
{
    /// <summary>Renders parsed Markdown as an HTML fragment with optional trusted component overrides.</summary>
    public sealed class MarkdownNodeRenderer
    {
        private readonly Dictionary<string, string> _defaults;
        private readonly Dictionary<string, string[]> _placeholders = new(StringComparer.Ordinal)
        {
            ["paragraph"] = new[] { "children" }, ["heading"] = new[] { "level", "idAttribute", "children" },
            ["blockquote"] = new[] { "children" }, ["ordered-list"] = new[] { "start", "children" },
            ["unordered-list"] = new[] { "children" }, ["list-item"] = new[] { "children" },
            ["task-item"] = new[] { "checkedAttribute", "children" }, ["thematic-break"] = Array.Empty<string>(),
            ["fenced-code"] = new[] { "languageAttribute", "text" }, ["table"] = new[] { "head", "body" },
            ["table-row"] = new[] { "children" }, ["table-header-cell"] = new[] { "alignmentAttribute", "children" },
            ["table-cell"] = new[] { "alignmentAttribute", "children" }, ["footnote-definition"] = new[] { "label", "children" },
            ["definition-list"] = new[] { "children" }, ["definition-term"] = new[] { "children" },
            ["definition-description"] = new[] { "children" }, ["text"] = new[] { "text" },
            ["bold"] = new[] { "children" }, ["italic"] = new[] { "children" },
            ["inline-code"] = new[] { "text" }, ["link"] = new[] { "destinationAttribute", "children" },
            ["image"] = new[] { "destinationAttribute", "alt" }, ["footnote-reference"] = new[] { "label" },
            ["strikethrough"] = new[] { "children" }, ["highlight"] = new[] { "children" },
            ["subscript"] = new[] { "children" }, ["superscript"] = new[] { "children" },
            ["emoji"] = new[] { "text" }
        };

        /// <summary>Loads and validates component templates once for reuse.</summary>
        /// <param name="templateDirectory">Optional directory of trusted component overrides.</param>
        public MarkdownNodeRenderer(string? templateDirectory = null)
        {
            _defaults = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var component in _placeholders)
            {
                string template = LoadDefaultTemplate(component.Key);
                ValidateTemplate(template, component.Value, $"embedded component '{component.Key}'");
                _defaults.Add(component.Key, template);
            }
            if (templateDirectory != null)
            {
                if (!Directory.Exists(templateDirectory))
                    throw new DirectoryNotFoundException($"Markdown HTML template directory not found: {templateDirectory}");
                foreach (string path in Directory.EnumerateFiles(templateDirectory, "*.html"))
                {
                    string name = Path.GetFileNameWithoutExtension(path);
                    if (!_placeholders.TryGetValue(name, out string[]? allowed))
                        throw new FormatException($"Unknown Markdown HTML component override: {path}");
                    string template;
                    try { template = File.ReadAllText(path); }
                    catch (IOException ex) { throw new IOException($"Could not read Markdown HTML component override '{path}'.", ex); }
                    catch (UnauthorizedAccessException ex) { throw new UnauthorizedAccessException($"Could not read Markdown HTML component override '{path}'.", ex); }
                    ValidateTemplate(template, allowed, path);
                    _defaults[name] = template;
                }
            }
        }

        /// <summary>Loads one default component, reporting a missing assembly resource.</summary>
        internal static string LoadDefaultTemplate(string component)
        {
            string resource = $"RDocs.Core.Rendering.HTML.Templates.{component}.html";
            using Stream stream = typeof(MarkdownNodeRenderer).Assembly.GetManifestResourceStream(resource)
                ?? throw new InvalidOperationException($"Missing embedded Markdown HTML component resource '{resource}'.");
            using var reader = new StreamReader(stream, Encoding.UTF8, true);
            return reader.ReadToEnd();
        }

        /// <summary>Renders one node and its descendants without a page wrapper.</summary>
        /// <param name="node">The parsed Markdown node.</param>
        /// <returns>The rendered HTML fragment.</returns>
        public string Render(MarkdownNode node)
        {
            ArgumentNullException.ThrowIfNull(node);
            return RenderNode(node, _defaults);
        }

        /// <summary>Validates placeholder syntax and component-specific names.</summary>
        internal static void ValidateTemplate(string template, string[] allowed, string path)
        {
            int position = 0;
            while (position < template.Length)
            {
                int open = template.IndexOf("{{", position, StringComparison.Ordinal);
                int strayClose = template.IndexOf("}}", position, StringComparison.Ordinal);
                if (strayClose >= 0 && (open < 0 || strayClose < open))
                    throw new FormatException($"Invalid placeholder in Markdown HTML component '{path}'.");
                if (open < 0) return;
                int close = template.IndexOf("}}", open + 2, StringComparison.Ordinal);
                if (close < 0)
                    throw new FormatException($"Unclosed placeholder in Markdown HTML component '{path}'.");
                string name = template.Substring(open + 2, close - open - 2);
                if (Array.IndexOf(allowed, name) < 0)
                    throw new FormatException($"Unknown or invalid placeholder '{{{{{name}}}}}' in Markdown HTML component '{path}'.");
                position = close + 2;
            }
        }

        /// <summary>Renders nodes in source order using the call's component set.</summary>
        private static string RenderNodes(IEnumerable<MarkdownNode> nodes, Dictionary<string, string> templates)
        {
            var result = new StringBuilder();
            foreach (MarkdownNode node in nodes) result.Append(RenderNode(node, templates));
            return result.ToString();
        }

        /// <summary>Renders one syntax node and its nested nodes.</summary>
        private static string RenderNode(MarkdownNode node, Dictionary<string, string> templates)
        {
            string children = node.Kind == MarkdownKind.Table || node.Kind == MarkdownKind.Image
                ? string.Empty : RenderNodes(node.Children, templates);
            string text = Escape(node.Value ?? string.Empty);
            switch (node.Kind)
            {
                case MarkdownKind.Paragraph: return Component(templates, "paragraph", ("children", children));
                case MarkdownKind.Heading: return Component(templates, "heading", ("level", node.Level.ToString(CultureInfo.InvariantCulture)), ("idAttribute", Attribute("id", node.Info)), ("children", children));
                case MarkdownKind.BlockQuote: return Component(templates, "blockquote", ("children", children));
                case MarkdownKind.OrderedList: return Component(templates, "ordered-list", ("start", node.Level.ToString(CultureInfo.InvariantCulture)), ("children", children));
                case MarkdownKind.UnorderedList: return Component(templates, "unordered-list", ("children", children));
                case MarkdownKind.ListItem:
                    return node.IsChecked.HasValue
                        ? Component(templates, "task-item", ("checkedAttribute", node.IsChecked.Value ? " checked" : ""), ("children", children))
                        : Component(templates, "list-item", ("children", children));
                case MarkdownKind.ThematicBreak: return Component(templates, "thematic-break");
                case MarkdownKind.FencedCode:
                    return Component(templates, "fenced-code", ("languageAttribute", Attribute("class", string.IsNullOrEmpty(node.Info) ? null : "language-" + node.Info)), ("text", text));
                case MarkdownKind.Table:
                    var head = new StringBuilder();
                    var body = new StringBuilder();
                    for (int i = 0; i < node.Children.Count; i++)
                    {
                        var cells = new StringBuilder();
                        foreach (MarkdownNode cell in node.Children[i].Children)
                            cells.Append(RenderCell(cell, templates, i == 0));
                        string row = Component(templates, "table-row", ("children", cells.ToString()));
                        if (i == 0) head.Append(row); else body.Append(row);
                    }
                    return Component(templates, "table", ("head", head.ToString()), ("body", body.ToString()));
                case MarkdownKind.TableRow: return Component(templates, "table-row", ("children", children));
                case MarkdownKind.TableCell: return RenderCell(node, templates, false);
                case MarkdownKind.FootnoteDefinition: return Component(templates, "footnote-definition", ("label", text), ("children", children));
                case MarkdownKind.DefinitionList: return Component(templates, "definition-list", ("children", children));
                case MarkdownKind.DefinitionTerm: return Component(templates, "definition-term", ("children", children));
                case MarkdownKind.DefinitionDescription: return Component(templates, "definition-description", ("children", children));
                case MarkdownKind.Text: return Component(templates, "text", ("text", text));
                case MarkdownKind.Bold: return Component(templates, "bold", ("children", children));
                case MarkdownKind.Italic: return Component(templates, "italic", ("children", children));
                case MarkdownKind.InlineCode: return Component(templates, "inline-code", ("text", text));
                case MarkdownKind.Link: return Component(templates, "link", ("destinationAttribute", DestinationAttribute("href", node.Value, false)), ("children", children));
                case MarkdownKind.Image: return Component(templates, "image", ("destinationAttribute", DestinationAttribute("src", node.Value, true)), ("alt", Escape(PlainText(node.Children))));
                case MarkdownKind.FootnoteReference: return Component(templates, "footnote-reference", ("label", text));
                case MarkdownKind.Strikethrough: return Component(templates, "strikethrough", ("children", children));
                case MarkdownKind.Highlight: return Component(templates, "highlight", ("children", children));
                case MarkdownKind.Subscript: return Component(templates, "subscript", ("children", children));
                case MarkdownKind.Superscript: return Component(templates, "superscript", ("children", children));
                case MarkdownKind.Emoji: return Component(templates, "emoji", ("text", text));
                default: throw new InvalidOperationException($"Unsupported Markdown node kind: {node.Kind}");
            }
        }

        /// <summary>Renders a table cell using the header or body component.</summary>
        private static string RenderCell(MarkdownNode node, Dictionary<string, string> templates, bool header)
        {
            string? alignment = node.Info == "left" || node.Info == "right" || node.Info == "center" ? node.Info : null;
            return Component(templates, header ? "table-header-cell" : "table-cell",
                ("alignmentAttribute", Attribute("align", alignment)), ("children", RenderNodes(node.Children, templates)));
        }

        /// <summary>Collects inline content as text rather than HTML for image alternatives.</summary>
        internal static string PlainText(IEnumerable<MarkdownNode> nodes)
        {
            var result = new StringBuilder();
            foreach (MarkdownNode node in nodes)
            {
                if (node.Kind == MarkdownKind.FootnoteReference) result.Append("[^").Append(node.Value).Append(']');
                else if (node.Value != null && (node.Kind == MarkdownKind.Text || node.Kind == MarkdownKind.InlineCode || node.Kind == MarkdownKind.Emoji)) result.Append(node.Value);
                else result.Append(PlainText(node.Children));
            }
            return result.ToString();
        }

        /// <summary>Encodes source data for HTML text and quoted attributes.</summary>
        private static string Escape(string value) => WebUtility.HtmlEncode(value);

        /// <summary>Produces a complete escaped attribute when its value is present.</summary>
        private static string Attribute(string name, string? value) => value == null ? "" : " " + name + "=\"" + Escape(value) + "\"";

        /// <summary>Allows relative URLs and a small set of explicit destination schemes.</summary>
        private static string DestinationAttribute(string name, string? destination, bool image)
        {
            if (destination == null) return "";
            foreach (char character in destination)
                if (char.IsControl(character) || char.IsWhiteSpace(character) || character == '\\') return "";
            int colon = destination.IndexOf(':');
            int delimiter = destination.IndexOfAny(new[] { '/', '?', '#' });
            if (colon >= 0 && (delimiter < 0 || colon < delimiter))
            {
                string scheme = destination.Substring(0, colon);
                if (!scheme.Equals("http", StringComparison.OrdinalIgnoreCase) &&
                    !scheme.Equals("https", StringComparison.OrdinalIgnoreCase) &&
                    (image || !scheme.Equals("mailto", StringComparison.OrdinalIgnoreCase))) return "";
            }
            return Attribute(name, destination);
        }

        /// <summary>Substitutes validated placeholders once, without reinterpreting inserted values.</summary>
        private static string Component(Dictionary<string, string> templates, string name, params (string Name, string Value)[] values)
        {
            return Substitute(templates[name], values);
        }

        /// <summary>Substitutes placeholders without reinterpreting inserted values.</summary>
        internal static string Substitute(string template, params (string Name, string Value)[] values)
        {
            var result = new StringBuilder();
            int position = 0;
            while (position < template.Length)
            {
                int open = template.IndexOf("{{", position, StringComparison.Ordinal);
                if (open < 0) { result.Append(template, position, template.Length - position); break; }
                result.Append(template, position, open - position);
                int close = template.IndexOf("}}", open + 2, StringComparison.Ordinal);
                string placeholder = template.Substring(open + 2, close - open - 2);
                foreach (var value in values)
                    if (value.Name == placeholder) { result.Append(value.Value); break; }
                position = close + 2;
            }
            return result.ToString();
        }
    }
}
