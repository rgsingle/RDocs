using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using RDocs.Core.Projects;

namespace RDocs.Core.Rendering.HTML
{
    /// <summary>Renders user-authored sidebar links from fixed HTML component templates.</summary>
    internal sealed class SidebarNavigationRenderer
    {
        private const string WrapperFilename = "sidebar-navigation.html";
        private const string ItemFilename = "sidebar-navigation-item.html";
        private readonly string _templateDirectory;
        private readonly IReadOnlyList<SidebarNavigationItem> _items;

        /// <summary>Creates a renderer for one page's immutable sidebar context.</summary>
        /// <param name="templateDirectory">Directory containing fixed HTML templates.</param>
        /// <param name="items">Validated sidebar entries in authored order.</param>
        internal SidebarNavigationRenderer(string templateDirectory, IReadOnlyList<SidebarNavigationItem> items)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(templateDirectory);
            ArgumentNullException.ThrowIfNull(items);
            _templateDirectory = Path.GetFullPath(templateDirectory);
            _items = items;
        }

        /// <summary>Renders the wrapper and each authored item without caching template files.</summary>
        /// <returns>The sidebar navigation fragment.</returns>
        internal string Render()
        {
            var renderedItems = new StringBuilder();
            foreach (SidebarNavigationItem item in _items)
                renderedItems.Append(RenderItem(item));

            string path = Path.Combine(_templateDirectory, WrapperFilename);
            string template = MarkdownNodeRenderer.ReadTemplate(path, $"sidebar component '{WrapperFilename}'");
            MarkdownNodeRenderer.ValidateTemplate(template, new[] { "items" }, path);
            RequirePlaceholder(template, "items", path);
            return MarkdownNodeRenderer.Substitute(template, ("items", renderedItems.ToString()));
        }

        /// <summary>Renders one label and policy-checked URL using the fixed item component.</summary>
        /// <param name="item">The validated user-authored item.</param>
        /// <returns>The rendered list item.</returns>
        private string RenderItem(SidebarNavigationItem item)
        {
            string path = Path.Combine(_templateDirectory, ItemFilename);
            string template = MarkdownNodeRenderer.ReadTemplate(path, $"sidebar component '{ItemFilename}'");
            MarkdownNodeRenderer.ValidateTemplate(template, new[] { "hrefAttribute", "label", "children" }, path);
            RequirePlaceholder(template, "hrefAttribute", path);
            RequirePlaceholder(template, "label", path);
            RequirePlaceholder(template, "children", path);

            var children = new StringBuilder();
            foreach (SidebarNavigationItem child in item.Children)
                children.Append(RenderChild(child));
            string childrenMarkup = children.Length > 0
                ? "<ul class=\"rdocs-sidebar-children\">" + children + "</ul>"
                : string.Empty;
            return MarkdownNodeRenderer.Substitute(
                template,
                ("hrefAttribute", MarkdownNodeRenderer.DestinationAttribute("href", item.Url, false)),
                ("label", MarkdownNodeRenderer.Escape(item.Label)),
                ("children", childrenMarkup));
        }

        /// <summary>Renders a child entry without allowing another nesting level.</summary>
        private string RenderChild(SidebarNavigationItem item)
        {
            string path = Path.Combine(_templateDirectory, ItemFilename);
            string template = MarkdownNodeRenderer.ReadTemplate(path, $"sidebar component '{ItemFilename}'");
            MarkdownNodeRenderer.ValidateTemplate(template, new[] { "hrefAttribute", "label", "children" }, path);
            RequirePlaceholder(template, "hrefAttribute", path);
            RequirePlaceholder(template, "label", path);
            RequirePlaceholder(template, "children", path);
            return MarkdownNodeRenderer.Substitute(
                template,
                ("hrefAttribute", MarkdownNodeRenderer.DestinationAttribute("href", item.Url, false)),
                ("label", MarkdownNodeRenderer.Escape(item.Label)),
                ("children", string.Empty));
        }

        /// <summary>Requires a component placeholder needed to preserve its output contract.</summary>
        private static void RequirePlaceholder(string template, string name, string path)
        {
            if (!template.Contains("{{" + name + "}}", StringComparison.Ordinal))
                throw new FormatException($"Markdown HTML sidebar component '{path}' must contain '{{{{{name}}}}}'.");
        }
    }
}
