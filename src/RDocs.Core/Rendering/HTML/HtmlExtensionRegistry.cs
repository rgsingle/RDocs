using System;
using System.Collections.Generic;
using RDocs.Core.Parsing.Markdown;

namespace RDocs.Core.Rendering.HTML
{
    /// <summary>Maps extension containers and their component templates to HTML renderers.</summary>
    internal static class HtmlExtensionRegistry
    {
        private static readonly Dictionary<string, Func<MarkdownExtensionContainerNode, HtmlTemplateSource,
            MarkdownNodeRenderer.HtmlRenderContext, Func<IEnumerable<MarkdownNode>, string>, string>> _renderers =
            new(StringComparer.Ordinal)
            {
                ["procedure"] = ProcedureHtmlComponent.Render,
                ["step"] = ProcedureHtmlComponent.RenderStep
            };
        private static readonly Dictionary<string, string[]> _placeholders = new(StringComparer.Ordinal)
        {
            ["procedure.html"] = new[] { "title", "children" },
            ["procedure-step.html"] = new[] { "idAttribute", "title", "children", "next" },
            ["procedure-title.html"] = new[] { "children" },
            ["procedure-step-title.html"] = new[] { "children" },
            ["procedure-next.html"] = new[] { "targetId" }
        };

        /// <summary>Renders an extension through its registered component.</summary>
        internal static string Render(MarkdownExtensionContainerNode node, HtmlTemplateSource templates,
            MarkdownNodeRenderer.HtmlRenderContext context, Func<IEnumerable<MarkdownNode>, string> renderChildren)
        {
            if (!_renderers.TryGetValue(node.Name, out var renderer))
                throw new InvalidOperationException($"Unsupported Markdown extension: {node.Name}");
            return renderer(node, templates, context, renderChildren);
        }

        /// <summary>Looks up the allowed placeholders for an extension component.</summary>
        internal static bool TryGetPlaceholders(string filename, out string[]? allowed) =>
            _placeholders.TryGetValue(filename, out allowed);
    }
}
