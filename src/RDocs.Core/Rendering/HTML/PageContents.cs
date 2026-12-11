using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Text;
using RDocs.Core.Parsing.Markdown;
using RDocs.Core.Projects;

namespace RDocs.Core.Rendering.HTML;

/// <summary>Plans heading IDs and renders the page contents list.</summary>
internal sealed class PageContents
{
    private readonly Dictionary<MarkdownNode, string> _headingIds = new();
    private readonly List<MarkdownNode> _headings = new();

    /// <summary>Gets the assigned IDs for headings included in the contents list.</summary>
    internal IReadOnlyDictionary<MarkdownNode, string> HeadingIds => _headingIds;

    /// <summary>Plans deterministic unique IDs while reserving all explicit heading IDs.</summary>
    internal PageContents(IEnumerable<MarkdownNode> nodes, ProjectToc toc)
    {
        var all = new List<MarkdownNode>();
        CollectHeadings(nodes, all);
        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (var node in all)
            if (node.Info != null && !used.Add(node.Info))
                throw new FormatException($"Duplicate heading ID '{node.Info}' at evaluated line {node.Span.Line}, column {node.Span.Column}.");
        foreach (var node in all)
        {
            if (node.Level < toc.MinLevel || node.Level > toc.MaxLevel) continue;
            string id = node.Info ?? Slug(MarkdownNodeRenderer.PlainText(node.Children));
            if (node.Info == null)
            {
                string candidate = id;
                int suffix = 2;
                while (!used.Add(candidate)) candidate = id + "-" + (suffix++).ToString(CultureInfo.InvariantCulture);
                id = candidate;
            }
            _headings.Add(node);
            _headingIds.Add(node, id);
        }
    }

    /// <summary>Renders the heading hierarchy as a labeled navigation landmark.</summary>
    internal string Render()
    {
        if (_headings.Count == 0) return string.Empty;
        var output = new StringBuilder("<aside class=\"rdoc-toc\"><nav aria-label=\"On this page\"><p class=\"rdoc-toc-title\">On this page</p>");
        var levels = new Stack<int>();
        foreach (var node in _headings)
        {
            while (levels.Count > 0 && node.Level < levels.Peek())
            {
                output.Append("</li></ul>");
                levels.Pop();
            }
            if (levels.Count == 0 || node.Level > levels.Peek())
            {
                output.Append("<ul>");
                levels.Push(node.Level);
            }
            else output.Append("</li>");
            string label = MarkdownNodeRenderer.PlainText(node.Children).Trim();
            if (label.Length == 0) label = "Section";
            output.Append("<li><a href=\"#").Append(WebUtility.HtmlEncode(_headingIds[node])).Append("\">")
                .Append(WebUtility.HtmlEncode(label)).Append("</a>");
        }
        while (levels.Count > 0) { output.Append("</li></ul>"); levels.Pop(); }
        return output.Append("</nav></aside>").ToString();
    }

    /// <summary>Collects headings in the same depth-first order as the renderer.</summary>
    internal static void CollectHeadings(IEnumerable<MarkdownNode> nodes, List<MarkdownNode> headings)
    {
        foreach (var node in nodes)
        {
            if (node.Kind == MarkdownKind.Heading) headings.Add(node);
            CollectHeadings(node.Children, headings);
        }
    }

    /// <summary>Creates a stable ASCII slug with a nonempty fallback.</summary>
    private static string Slug(string text)
    {
        var result = new StringBuilder();
        bool separator = false;
        foreach (char character in text.ToLowerInvariant())
        {
            if ((character >= 'a' && character <= 'z') || (character >= '0' && character <= '9'))
            {
                if (separator && result.Length > 0) result.Append('-');
                result.Append(character);
                separator = false;
            }
            else separator = true;
        }
        return result.Length == 0 ? "section" : result.ToString();
    }
}
