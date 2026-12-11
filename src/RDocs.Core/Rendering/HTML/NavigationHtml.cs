using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using RDocs.Core.Parsing.Markdown;
using RDocs.Core.Projects;

namespace RDocs.Core.Rendering.HTML;

/// <summary>Builds a page's navigation and its shared heading identifier plan.</summary>
internal sealed class NavigationHtml
{
    private readonly Dictionary<MarkdownNode, string> _headingIds = new();
    private readonly List<MarkdownNode> _headings = new();

    /// <summary>Gets the assigned IDs for headings included in the contents list.</summary>
    internal IReadOnlyDictionary<MarkdownNode, string> HeadingIds => _headingIds;

    /// <summary>Plans deterministic unique IDs while reserving all explicit heading IDs.</summary>
    internal NavigationHtml(IEnumerable<MarkdownNode> nodes, ProjectToc toc)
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
    internal string RenderToc()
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

    /// <summary>Renders the project menu with progressive disclosure controls.</summary>
    internal static string RenderMenu(IReadOnlyList<ProjectNavigationItem> items, string currentPage, IEnumerable<MarkdownNode> blocks, IReadOnlyDictionary<MarkdownNode, string>? generatedIds)
    {
        if (items.Count == 0) return string.Empty;
        var output = new StringBuilder("<header class=\"rdoc-site-header\"><nav class=\"rdoc-site-nav\" aria-label=\"Main navigation\"><ul>");
        int nextId = 0;
        var headings = new List<MarkdownNode>();
        CollectHeadings(blocks, headings);
        var reserved = new HashSet<string>(headings.Where(node => node.Info != null).Select(node => node.Info!), StringComparer.Ordinal);
        if (generatedIds != null)
            foreach (string id in generatedIds.Values) reserved.Add(id);
        foreach (var item in items) RenderItem(output, item, currentPage, ref nextId, reserved);
        return output.Append("</ul></nav></header>").ToString();
    }

    /// <summary>Renders one menu item, its link and any child list.</summary>
    private static void RenderItem(StringBuilder output, ProjectNavigationItem item, string currentPage, ref int nextId, HashSet<string> reserved)
    {
        bool current = item.Page != null && item.Fragment == null && ProjectPaths.Comparer.Equals(item.Page, currentPage);
        bool active = (item.Page != null && ProjectPaths.Comparer.Equals(item.Page, currentPage)) || ContainsCurrent(item.Children, currentPage);
        output.Append("<li").Append(active ? " class=\"rdoc-nav-active\"" : "").Append(">");
        if (item.Page != null || item.Href != null)
        {
            string href = item.Page == null ? item.Href! : RelativeUrl(currentPage, item.Page, item.Fragment);
            output.Append("<a href=\"").Append(WebUtility.HtmlEncode(href)).Append('"');
            if (current) output.Append(" aria-current=\"page\"");
            output.Append('>').Append(WebUtility.HtmlEncode(item.Label)).Append("</a>");
        }
        else output.Append("<span>").Append(WebUtility.HtmlEncode(item.Label)).Append("</span>");
        if (item.Children.Count > 0)
        {
            string id;
            do { id = "rdocs-nav-" + (++nextId).ToString(CultureInfo.InvariantCulture); }
            while (!reserved.Add(id));
            output.Append("<button type=\"button\" class=\"rdoc-nav-toggle\" hidden aria-expanded=\"true\" aria-controls=\"")
                .Append(id).Append("\" aria-label=\"Toggle ").Append(WebUtility.HtmlEncode(item.Label)).Append("\"><span aria-hidden=\"true\">&#9662;</span></button>")
                .Append("<ul id=\"").Append(id).Append("\">");
            foreach (var child in item.Children) RenderItem(output, child, currentPage, ref nextId, reserved);
            output.Append("</ul>");
        }
        output.Append("</li>");
    }

    /// <summary>Finds whether a menu subtree points to the current output.</summary>
    private static bool ContainsCurrent(IEnumerable<ProjectNavigationItem> items, string currentPage) =>
        items.Any(item => (item.Page != null && ProjectPaths.Comparer.Equals(item.Page, currentPage)) || ContainsCurrent(item.Children, currentPage));

    /// <summary>Converts output paths to encoded relative URLs.</summary>
    private static string RelativeUrl(string currentPage, string target, string? fragment)
    {
        if (ProjectPaths.Comparer.Equals(currentPage, target) && fragment != null) return "#" + Uri.EscapeDataString(fragment);
        string path = Path.GetRelativePath(Path.GetDirectoryName(currentPage)!, target);
        string url = string.Join("/", path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Select(segment =>
            segment == ".." || segment == "." ? segment : Uri.EscapeDataString(segment)));
        return fragment == null ? url : url + "#" + Uri.EscapeDataString(fragment);
    }

    /// <summary>Collects headings in the same depth-first order as the renderer.</summary>
    private static void CollectHeadings(IEnumerable<MarkdownNode> nodes, List<MarkdownNode> headings)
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
