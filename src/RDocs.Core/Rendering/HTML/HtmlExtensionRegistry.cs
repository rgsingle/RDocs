using System;
using System.Collections.Generic;
using RDocs.Core.Parsing.Markdown;

namespace RDocs.Core.Rendering.HTML
{
    /// <summary>Dispatches extension containers to their HTML renderers.</summary>
    internal static class HtmlExtensionRegistry
    {
        /// <summary>Renders an extension through its registered component.</summary>
        internal static string Render(MarkdownExtensionContainerNode node, HtmlTemplateSource templates,
            MarkdownNodeRenderer.HtmlRenderContext context, Func<IEnumerable<MarkdownNode>, string> renderChildren) =>
            node.Name switch
            {
                "procedure" => ProcedureHtmlComponent.Render(node, templates, context, renderChildren),
                "step" => ProcedureHtmlComponent.RenderStep(node, templates, context, renderChildren),
                _ => throw new InvalidOperationException($"Unsupported Markdown extension: {node.Name}")
            };
    }
}
