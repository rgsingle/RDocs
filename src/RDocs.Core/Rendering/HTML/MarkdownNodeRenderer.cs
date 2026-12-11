using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using RDocs.Core.Parsing.Markdown;

namespace RDocs.Core.Rendering.HTML
{
    /// <summary>Renders parsed Markdown as an HTML fragment using trusted component templates.</summary>
    public sealed class MarkdownNodeRenderer
    {
        private readonly HtmlTemplateSource _templates;
        private static readonly Dictionary<string, string[]> _placeholders = new(StringComparer.Ordinal)
        {
            ["paragraph.html"] = new[] { "children" }, ["heading.html"] = new[] { "level", "idAttribute", "children" },
            ["blockquote.html"] = new[] { "children" }, ["ordered-list.html"] = new[] { "start", "children" },
            ["unordered-list.html"] = new[] { "children" }, ["list-item.html"] = new[] { "children" },
            ["task-item.html"] = new[] { "checkedAttribute", "children" }, ["thematic-break.html"] = Array.Empty<string>(),
            ["fenced-code.html"] = new[] { "languageAttribute", "text" }, ["table.html"] = new[] { "head", "body" },
            ["table-row.html"] = new[] { "children" }, ["table-header-cell.html"] = new[] { "alignmentAttribute", "children" },
            ["table-cell.html"] = new[] { "alignmentAttribute", "children" }, ["footnote-definition.html"] = new[] { "label", "children" },
            ["definition-list.html"] = new[] { "children" }, ["definition-term.html"] = new[] { "children" },
            ["definition-description.html"] = new[] { "children" }, ["text.html"] = new[] { "text" },
            ["bold.html"] = new[] { "children" }, ["italic.html"] = new[] { "children" },
            ["inline-code.html"] = new[] { "text" }, ["link.html"] = new[] { "destinationAttribute", "children" },
            ["image.html"] = new[] { "destinationAttribute", "alt" }, ["footnote-reference.html"] = new[] { "label" },
            ["strikethrough.html"] = new[] { "children" }, ["highlight.html"] = new[] { "children" },
            ["subscript.html"] = new[] { "children" }, ["superscript.html"] = new[] { "children" },
            ["emoji.html"] = new[] { "text" }
        };

        /// <summary>Configures the directory containing trusted component templates.</summary>
        /// <param name="templateDirectory">Directory containing trusted component overrides.</param>
        public MarkdownNodeRenderer(string templateDirectory)
            : this(new HtmlTemplateSource(templateDirectory ?? throw new ArgumentNullException(nameof(templateDirectory))))
        {
        }

        /// <summary>Configures a shared trusted template source.</summary>
        internal MarkdownNodeRenderer(HtmlTemplateSource templates)
        {
            _templates = templates ?? throw new ArgumentNullException(nameof(templates));
        }

        /// <summary>Renders one node and its descendants without a page wrapper.</summary>
        /// <param name="node">The parsed Markdown node.</param>
        /// <returns>The rendered HTML fragment.</returns>
        public string Render(MarkdownNode node)
        {
            ArgumentNullException.ThrowIfNull(node);
            return RenderNodes(new[] { node });
        }

        /// <summary>Renders a document's nodes with shared, collision-free procedure IDs.</summary>
        internal string RenderNodes(IEnumerable<MarkdownNode> nodes)
        {
            var items = new List<MarkdownNode>(nodes);
            var context = new HtmlRenderContext(items);
            return RenderNodes(items, _templates, context);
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

        /// <summary>Renders nodes in source order using the configured directory.</summary>
        private static string RenderNodes(IEnumerable<MarkdownNode> nodes, HtmlTemplateSource templates, HtmlRenderContext context)
        {
            var result = new StringBuilder();
            foreach (MarkdownNode node in nodes) result.Append(RenderNode(node, templates, context));
            return result.ToString();
        }

        /// <summary>Renders one syntax node and its nested nodes.</summary>
        private static string RenderNode(MarkdownNode node, HtmlTemplateSource templates, HtmlRenderContext context)
        {
            if (node is MarkdownExtensionContainerNode extension)
                return HtmlExtensionRegistry.Render(extension, templates, context,
                    children => RenderNodes(children, templates, context));
            string children = node.Kind == MarkdownKind.Table || node.Kind == MarkdownKind.Image
                ? string.Empty : RenderNodes(node.Children, templates, context);
            string text = Escape(node.Value ?? string.Empty);
            switch (node.Kind)
            {
                case MarkdownKind.Paragraph: return Component(templates, "paragraph.html", ("children", children));
                case MarkdownKind.Heading: return Component(templates, "heading.html", ("level", node.Level.ToString(CultureInfo.InvariantCulture)), ("idAttribute", Attribute("id", node.Info)), ("children", children));
                case MarkdownKind.BlockQuote: return Component(templates, "blockquote.html", ("children", children));
                case MarkdownKind.OrderedList: return Component(templates, "ordered-list.html", ("start", node.Level.ToString(CultureInfo.InvariantCulture)), ("children", children));
                case MarkdownKind.UnorderedList: return Component(templates, "unordered-list.html", ("children", children));
                case MarkdownKind.ListItem:
                    return node.IsChecked.HasValue
                        ? Component(templates, "task-item.html", ("checkedAttribute", node.IsChecked.Value ? " checked" : ""), ("children", children))
                        : Component(templates, "list-item.html", ("children", children));
                case MarkdownKind.ThematicBreak: return Component(templates, "thematic-break.html");
                case MarkdownKind.FencedCode:
                    return Component(templates, "fenced-code.html", ("languageAttribute", Attribute("class", string.IsNullOrEmpty(node.Info) ? null : "language-" + node.Info)), ("text", text));
                case MarkdownKind.Table:
                    var head = new StringBuilder();
                    var body = new StringBuilder();
                    for (int i = 0; i < node.Children.Count; i++)
                    {
                        var cells = new StringBuilder();
                        foreach (MarkdownNode cell in node.Children[i].Children)
                            cells.Append(RenderCell(cell, templates, context, i == 0));
                        string row = Component(templates, "table-row.html", ("children", cells.ToString()));
                        if (i == 0) head.Append(row); else body.Append(row);
                    }
                    return Component(templates, "table.html", ("head", head.ToString()), ("body", body.ToString()));
                case MarkdownKind.TableRow: return Component(templates, "table-row.html", ("children", children));
                case MarkdownKind.TableCell: return RenderCell(node, templates, context, false);
                case MarkdownKind.FootnoteDefinition: return Component(templates, "footnote-definition.html", ("label", text), ("children", children));
                case MarkdownKind.DefinitionList: return Component(templates, "definition-list.html", ("children", children));
                case MarkdownKind.DefinitionTerm: return Component(templates, "definition-term.html", ("children", children));
                case MarkdownKind.DefinitionDescription: return Component(templates, "definition-description.html", ("children", children));
                case MarkdownKind.Text: return Component(templates, "text.html", ("text", text));
                case MarkdownKind.Bold: return Component(templates, "bold.html", ("children", children));
                case MarkdownKind.Italic: return Component(templates, "italic.html", ("children", children));
                case MarkdownKind.InlineCode: return Component(templates, "inline-code.html", ("text", text));
                case MarkdownKind.Link: return Component(templates, "link.html", ("destinationAttribute", DestinationAttribute("href", node.Value, false)), ("children", children));
                case MarkdownKind.Image: return Component(templates, "image.html", ("destinationAttribute", DestinationAttribute("src", node.Value, true)), ("alt", Escape(PlainText(node.Children))));
                case MarkdownKind.FootnoteReference: return Component(templates, "footnote-reference.html", ("label", text));
                case MarkdownKind.Strikethrough: return Component(templates, "strikethrough.html", ("children", children));
                case MarkdownKind.Highlight: return Component(templates, "highlight.html", ("children", children));
                case MarkdownKind.Subscript: return Component(templates, "subscript.html", ("children", children));
                case MarkdownKind.Superscript: return Component(templates, "superscript.html", ("children", children));
                case MarkdownKind.Emoji: return Component(templates, "emoji.html", ("text", text));
                case MarkdownKind.ProcedureTitle: return children;
                case MarkdownKind.ExtensionTitle: return children;
                default: throw new InvalidOperationException($"Unsupported Markdown node kind: {node.Kind}");
            }
        }

        /// <summary>Renders a table cell using the header or body component.</summary>
        private static string RenderCell(MarkdownNode node, HtmlTemplateSource templates, HtmlRenderContext context, bool header)
        {
            string? alignment = node.Info == "left" || node.Info == "right" || node.Info == "center" ? node.Info : null;
            return Component(templates, header ? "table-header-cell.html" : "table-cell.html",
                ("alignmentAttribute", Attribute("align", alignment)), ("children", RenderNodes(node.Children, templates, context)));
        }

        /// <summary>Allocates unique extension IDs while preserving explicit heading IDs.</summary>
        internal sealed class HtmlRenderContext
        {
            private readonly HashSet<string> _ids = new(StringComparer.Ordinal);
            private readonly Dictionary<string, int> _next = new(StringComparer.Ordinal);

            /// <summary>Reserves existing heading IDs in the rendered tree.</summary>
            internal HtmlRenderContext(IEnumerable<MarkdownNode> nodes) => Reserve(nodes);

            /// <summary>Reserves heading IDs recursively.</summary>
            private void Reserve(IEnumerable<MarkdownNode> nodes)
            {
                foreach (MarkdownNode node in nodes)
                {
                    if (node.Kind == MarkdownKind.Heading && node.Info != null) _ids.Add(node.Info);
                    Reserve(node.Children);
                }
            }

            /// <summary>Allocates the next unused deterministic ID with the supplied prefix.</summary>
            internal string NextId(string prefix)
            {
                string id;
                _next.TryGetValue(prefix, out int next);
                do { id = prefix + (++next).ToString(CultureInfo.InvariantCulture); }
                while (!_ids.Add(id));
                _next[prefix] = next;
                return id;
            }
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
        internal static string Escape(string value) => WebUtility.HtmlEncode(value);

        /// <summary>Produces a complete escaped attribute when its value is present.</summary>
        internal static string Attribute(
            string name,
            string? value
        ) => value == null ? "" : " " + name + "=\"" + Escape(value) + "\"";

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

        /// <summary>Loads and substitutes a required component template.</summary>
        internal static string Component(HtmlTemplateSource templates, string filename, params (string Name, string Value)[] values)
        {
            string template = templates.Read(filename, $"component '{filename}'", out string path);
            if (!_placeholders.TryGetValue(filename, out string[]? allowed) &&
                !HtmlExtensionRegistry.TryGetPlaceholders(filename, out allowed))
                throw new InvalidOperationException($"Unregistered Markdown HTML component: {filename}");
            ValidateTemplate(template, allowed!, path);
            return Substitute(template, values);
        }

        /// <summary>Reads a required template and preserves its path in I/O errors.</summary>
        internal static string ReadTemplate(string path, string role)
        {
            try { return File.ReadAllText(path, new UTF8Encoding(false, true)); }
            catch (DecoderFallbackException ex) { throw new FormatException($"Markdown HTML {role} template '{path}' is not valid UTF-8.", ex); }
            catch (FileNotFoundException ex) { throw new FileNotFoundException($"Markdown HTML {role} template '{path}' was not found.", path, ex); }
            catch (DirectoryNotFoundException ex) { throw new DirectoryNotFoundException($"Markdown HTML {role} template directory for '{path}' was not found.", ex); }
            catch (IOException ex) { throw new IOException($"Could not read Markdown HTML {role} template '{path}'.", ex); }
            catch (UnauthorizedAccessException ex) { throw new UnauthorizedAccessException($"Could not read Markdown HTML {role} template '{path}'.", ex); }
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
