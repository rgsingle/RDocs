using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using RDocs.Core.Parsing.Markdown;

namespace RDocs.Core.Rendering.HTML
{
    /// <summary>Renders one parsed Markdown document as a complete HTML page.</summary>
    public sealed class MarkdownRenderer
    {
        private readonly MarkdownDocument _document;
        private readonly MarkdownNodeRenderer _nodeRenderer;
        private readonly string _pageTemplate;
        private readonly string _title;

        /// <summary>Captures document state and snapshots an optional trusted page template.</summary>
        /// <param name="document">The parsed Markdown document.</param>
        /// <param name="title">Explicit page title, or null to derive it from the first heading.</param>
        /// <param name="nodeRenderer">Reusable fragment renderer, or null for embedded defaults.</param>
        /// <param name="pageTemplatePath">Optional trusted page template file.</param>
        public MarkdownRenderer(MarkdownDocument document, string? title = null, MarkdownNodeRenderer? nodeRenderer = null, string? pageTemplatePath = null)
        {
            ArgumentNullException.ThrowIfNull(document);
            _document = document;
            _nodeRenderer = nodeRenderer ?? new MarkdownNodeRenderer();
            _title = title ?? FindTitle(document.Blocks) ?? "Untitled";
            if (pageTemplatePath == null)
            {
                const string resource = "RDocs.Core.Rendering.HTML.Templates.Page.html";
                using Stream stream = typeof(MarkdownRenderer).Assembly.GetManifestResourceStream(resource)
                    ?? throw new InvalidOperationException($"Missing embedded Markdown HTML page resource '{resource}'.");
                using var reader = new StreamReader(stream, Encoding.UTF8, true);
                _pageTemplate = reader.ReadToEnd();
            }
            else
            {
                try { _pageTemplate = File.ReadAllText(pageTemplatePath); }
                catch (IOException ex) { throw new IOException($"Could not read Markdown HTML page template '{pageTemplatePath}'.", ex); }
                catch (UnauthorizedAccessException ex) { throw new UnauthorizedAccessException($"Could not read Markdown HTML page template '{pageTemplatePath}'.", ex); }
            }
            string source = pageTemplatePath ?? "embedded page";
            MarkdownNodeRenderer.ValidateTemplate(_pageTemplate, new[] { "title", "body" }, source);
            if (!_pageTemplate.Contains("{{title}}", StringComparison.Ordinal) || !_pageTemplate.Contains("{{body}}", StringComparison.Ordinal))
                throw new FormatException($"Markdown HTML page template '{source}' must contain both '{{{{title}}}}' and '{{{{body}}}}'.");
        }

        /// <summary>Renders the captured document into its page shell.</summary>
        /// <returns>The complete HTML document.</returns>
        public string Render()
        {
            var body = new StringBuilder();
            foreach (MarkdownNode node in _document.Blocks) body.Append(_nodeRenderer.Render(node));
            return MarkdownNodeRenderer.Substitute(_pageTemplate, ("title", WebUtility.HtmlEncode(_title)), ("body", body.ToString()));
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
