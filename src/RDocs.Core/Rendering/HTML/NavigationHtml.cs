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

/// <summary>Renders the project navigation menu for an HTML output.</summary>
internal static class NavigationHtml
{
    /// <summary>Renders the project menu with progressive disclosure controls.</summary>
    internal static string RenderMenu(IReadOnlyList<ProjectNavigationItem> items, string currentPage, IEnumerable<MarkdownNode> blocks, IReadOnlyDictionary<MarkdownNode, string>? generatedIds)
    {
        if (items.Count == 0) return string.Empty;
        var output = new StringBuilder("<header class=\"rdoc-site-header\"><nav class=\"rdoc-site-nav\" aria-label=\"Main navigation\"><ul>");
        int nextId = 0;
        var headings = new List<MarkdownNode>();
        PageContents.CollectHeadings(blocks, headings);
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

}
