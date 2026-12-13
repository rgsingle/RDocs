using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;
using RDocs.Core.Parsing.Markdown;
using RDocs.Core.Projects;

namespace RDocs.Core.Rendering.HTML
{
    /// <summary>Renders one parsed Markdown document as a complete HTML page.</summary>
    public sealed class MarkdownRenderer
    {
        private readonly MarkdownDocument _document;
        private readonly MarkdownNodeRenderer _nodeRenderer;
        private readonly HtmlTemplateSource _templates;
        private readonly string _pageTemplateFilename;
        private readonly string _title;
        private readonly string _assetBasePath;
        private readonly IReadOnlyList<ProjectNavigationItem> _navigation;
        private readonly ProjectToc? _toc;
        private readonly string? _outputPath;

        /// <summary>Captures the document and its directory-based template configuration.</summary>
        /// <param name="document">The parsed Markdown document.</param>
        /// <param name="templateDirectory">Directory containing trusted template overrides.</param>
        /// <param name="title">Explicit page title, or null to derive it from the first heading.</param>
        /// <param name="pageTemplateFilename">Page template filename within the directory.</param>
        /// <param name="assetBasePath">Relative URL prefix for assets referenced by the page template.</param>
        public MarkdownRenderer(
            MarkdownDocument document,
            string templateDirectory,
            string? title = null,
            string pageTemplateFilename = "page.html",
            string assetBasePath = ""
        )
            : this(document, new HtmlTemplateSource(templateDirectory ?? throw new ArgumentNullException(nameof(templateDirectory))),
                title, pageTemplateFilename, assetBasePath)
        {
        }

        /// <summary>Captures a document and its shared template source.</summary>
        internal MarkdownRenderer(
            MarkdownDocument document,
            HtmlTemplateSource templates,
            string? title = null,
            string pageTemplateFilename = "page.html",
            string assetBasePath = "",
            IReadOnlyList<ProjectNavigationItem>? navigation = null,
            ProjectToc? toc = null,
            string? outputPath = null
        )
        {
            ArgumentNullException.ThrowIfNull(document);
            ArgumentNullException.ThrowIfNull(templates);
            ArgumentException.ThrowIfNullOrWhiteSpace(pageTemplateFilename);
            ArgumentNullException.ThrowIfNull(assetBasePath);
            if (!IsValidPageTemplateFilename(pageTemplateFilename))
                throw new ArgumentException("Page template must be a single filename with a lowercase .html extension.", nameof(pageTemplateFilename));
            _document = document;
            _templates = templates;
            _nodeRenderer = new MarkdownNodeRenderer(templates);
            _pageTemplateFilename = pageTemplateFilename;
            _title = title ?? FindTitle(document.Blocks) ?? "Untitled";
            _assetBasePath = assetBasePath;
            _navigation = navigation ?? Array.Empty<ProjectNavigationItem>();
            _toc = toc;
            _outputPath = outputPath;
        }

        /// <summary>Checks that a page template name cannot escape its directory.</summary>
        internal static bool IsValidPageTemplateFilename(string filename) =>
            !string.IsNullOrWhiteSpace(filename) && filename is not "." and not ".." &&
            filename.IndexOfAny(new[] { '/', '\\', ':' }) < 0 &&
            filename.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 &&
            !Path.IsPathRooted(filename) &&
            string.Equals(Path.GetExtension(filename), ".html", StringComparison.OrdinalIgnoreCase);

        /// <summary>Validates the required placeholders of a trusted page template.</summary>
        internal static void ValidatePageTemplate(string template, string source)
        {
            MarkdownNodeRenderer.ValidateTemplate(template, new[] { "title", "body", "assetBasePath", "style", "procedureScript", "navigation", "toc" }, source);
            if (!template.Contains("{{title}}", StringComparison.Ordinal) || !template.Contains("{{body}}", StringComparison.Ordinal))
                throw new FormatException($"Markdown HTML page template '{source}' must contain both '{{{{title}}}}' and '{{{{body}}}}'.");
        }

        /// <summary>Renders the captured document into its page shell.</summary>
        /// <returns>The complete HTML document.</returns>
        public string Render()
        {
            if (_document.Diagnostics.Count > 0)
            {
                MarkdownDiagnostic diagnostic = _document.Diagnostics[0];
                throw new FormatException($"Markdown error at evaluated line {diagnostic.Span.Line}, column {diagnostic.Span.Column}: {diagnostic.Message}");
            }
            string pageTemplate = _templates.Read(_pageTemplateFilename, "page", out string source);
            ValidatePageTemplate(pageTemplate, source);
            if (_navigation.Count > 0 && !pageTemplate.Contains("{{navigation}}", StringComparison.Ordinal))
                throw new FormatException($"Markdown HTML page template '{source}' requires '{{{{navigation}}}}' when navigation is configured.");
            if (_toc?.Enabled == true && !pageTemplate.Contains("{{toc}}", StringComparison.Ordinal))
                throw new FormatException($"Markdown HTML page template '{source}' requires '{{{{toc}}}}' when the table of contents is enabled.");
            string style = pageTemplate.Contains("{{style}}", StringComparison.Ordinal)
                ? EscapeStyleEndTags(_templates.Read("style.css", "stylesheet", out _))
                : string.Empty;
            PageContents? contents = _toc?.Enabled == true ? new PageContents(_document.Blocks, _toc) : null;
            if (contents != null && contents.HeadingIds.Count > 0)
            {
                string heading = _templates.Read("heading.html", "heading", out string headingSource);
                if (!heading.Contains("{{idAttribute}}", StringComparison.Ordinal))
                    throw new FormatException($"Markdown HTML component '{headingSource}' requires '{{{{idAttribute}}}}' when the table of contents is enabled.");
            }
            string body = _nodeRenderer.RenderNodes(_document.Blocks, contents?.HeadingIds);
            string navigation = _navigation.Count > 0 ? NavigationHtml.RenderMenu(_navigation, _outputPath!, _document.Blocks, contents?.HeadingIds) : string.Empty;
            string script = pageTemplate.Contains("{{procedureScript}}", StringComparison.Ordinal) && ContainsProcedure(_document.Blocks)
                ? "<script src=\"" + WebUtility.HtmlEncode(_assetBasePath) + "rdocs.js\" defer></script>" : string.Empty;
            return MarkdownNodeRenderer.Substitute(pageTemplate, ("title", WebUtility.HtmlEncode(_title)),
                ("body", body), ("assetBasePath", WebUtility.HtmlEncode(_assetBasePath)), ("style", style),
                ("procedureScript", script), ("navigation", navigation), ("toc", contents?.Render() ?? string.Empty));
        }

        /// <summary>Finds whether the document contains a procedure.</summary>
        private static bool ContainsProcedure(IEnumerable<MarkdownNode> nodes)
        {
            foreach (MarkdownNode node in nodes)
                if (node.Kind == MarkdownKind.Procedure || ContainsProcedure(node.Children)) return true;
            return false;
        }

        /// <summary>Escapes CSS less-than signs that could terminate the surrounding style element.</summary>
        private static string EscapeStyleEndTags(string style) =>
            Regex.Replace(style, "</style", match => "\\3C " + match.Value.Substring(1),
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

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
