using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Net;
using System.Text;
using RDocs.Core.Parsing.Markdown;
using RDocs.Core.Projects;

namespace RDocs.Core.Rendering.HTML
{
    /// <summary>Renders one parsed Markdown document as a complete HTML page.</summary>
    public sealed class MarkdownRenderer
    {
        private readonly MarkdownDocument _document;
        private readonly MarkdownNodeRenderer _nodeRenderer;
        private readonly string _pageTemplatePath;
        private readonly string _title;
        private readonly string _assetBasePath;
        private readonly IReadOnlyList<SidebarNavigationItem> _sidebarNavigation;

        /// <summary>Captures the document and its directory-based template configuration.</summary>
        /// <param name="document">The parsed Markdown document.</param>
        /// <param name="templateDirectory">Directory containing trusted HTML templates.</param>
        /// <param name="title">Explicit page title, or null to derive it from the first heading.</param>
        /// <param name="pageTemplateFilename">Page template filename within the directory.</param>
        /// <param name="assetBasePath">Relative URL prefix for assets referenced by the page template.</param>
        public MarkdownRenderer(MarkdownDocument document, string templateDirectory, string? title = null, string pageTemplateFilename = "page.html", string assetBasePath = "")
            : this(document, templateDirectory, title, pageTemplateFilename, assetBasePath, null)
        {
        }

        /// <summary>Captures the document and an optional immutable project sidebar context.</summary>
        /// <param name="document">The parsed Markdown document.</param>
        /// <param name="templateDirectory">Directory containing trusted HTML templates.</param>
        /// <param name="title">Explicit page title, or null to derive it from the first heading.</param>
        /// <param name="pageTemplateFilename">Page template filename within the directory.</param>
        /// <param name="assetBasePath">Relative URL prefix for assets referenced by the page template.</param>
        /// <param name="sidebarNavigation">Validated project sidebar entries.</param>
        internal MarkdownRenderer(MarkdownDocument document, string templateDirectory, string? title, string pageTemplateFilename, string assetBasePath, IReadOnlyList<SidebarNavigationItem>? sidebarNavigation)
        {
            ArgumentNullException.ThrowIfNull(document);
            ArgumentException.ThrowIfNullOrWhiteSpace(templateDirectory);
            ArgumentException.ThrowIfNullOrWhiteSpace(pageTemplateFilename);
            ArgumentNullException.ThrowIfNull(assetBasePath);
            if (!IsValidPageTemplateFilename(pageTemplateFilename))
                throw new ArgumentException("Page template must be a single filename with a lowercase .html extension.", nameof(pageTemplateFilename));
            _document = document;
            string directory = Path.GetFullPath(templateDirectory);
            _nodeRenderer = new MarkdownNodeRenderer(directory);
            _pageTemplatePath = Path.Combine(directory, pageTemplateFilename);
            _title = title ?? FindTitle(document.Blocks) ?? "Untitled";
            _assetBasePath = assetBasePath;
            _sidebarNavigation = sidebarNavigation is null
                ? Array.Empty<SidebarNavigationItem>()
                : new ReadOnlyCollection<SidebarNavigationItem>(new List<SidebarNavigationItem>(sidebarNavigation));
        }

        /// <summary>Checks that a page template name cannot escape its directory.</summary>
        internal static bool IsValidPageTemplateFilename(string filename) =>
            !string.IsNullOrWhiteSpace(filename) && filename is not "." and not ".." &&
            filename.IndexOfAny(new[] { '/', '\\', ':' }) < 0 &&
            filename.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 &&
            !Path.IsPathRooted(filename) &&
            string.Equals(Path.GetExtension(filename), ".html", StringComparison.Ordinal);

        /// <summary>Validates the required placeholders of a trusted page template.</summary>
        internal static void ValidatePageTemplate(string template, string source)
        {
            MarkdownNodeRenderer.ValidateTemplate(template, new[] { "title", "body", "assetBasePath", "sidebarNavigation" }, source);
            if (!template.Contains("{{title}}", StringComparison.Ordinal) || !template.Contains("{{body}}", StringComparison.Ordinal))
                throw new FormatException($"Markdown HTML page template '{source}' must contain both '{{{{title}}}}' and '{{{{body}}}}'.");
        }

        /// <summary>Renders the captured document into its page shell.</summary>
        /// <returns>The complete HTML document.</returns>
        public string Render()
        {
            string pageTemplate = MarkdownNodeRenderer.ReadTemplate(_pageTemplatePath, "page");
            ValidatePageTemplate(pageTemplate, _pageTemplatePath);
            var body = new StringBuilder();
            foreach (MarkdownNode node in _document.Blocks) body.Append(_nodeRenderer.Render(node));
            string sidebarNavigation = pageTemplate.Contains("{{sidebarNavigation}}", StringComparison.Ordinal) && _sidebarNavigation.Count > 0
                ? new SidebarNavigationRenderer(Path.GetDirectoryName(_pageTemplatePath)!, _sidebarNavigation).Render()
                : string.Empty;
            return MarkdownNodeRenderer.Substitute(
                pageTemplate,
                ("title", WebUtility.HtmlEncode(_title)),
                ("body", body.ToString()),
                ("assetBasePath", WebUtility.HtmlEncode(_assetBasePath)),
                ("sidebarNavigation", sidebarNavigation));
        }

        /// <summary>Finds the first heading in document order and extracts its plain text.</summary>
        private static string? FindTitle(IEnumerable<MarkdownNode> nodes)
        {
            foreach (MarkdownNode node in nodes)
            {
                if (node.Kind == MarkdownKind.Heading)
                {
                    string title = MarkdownNodeRenderer.PlainText(node.Children).Trim();
                    return string.IsNullOrWhiteSpace(title) ? "Untitled" : title;
                }
                string? nested = FindTitle(node.Children);
                if (nested != null) return nested;
            }
            return null;
        }
    }
}
