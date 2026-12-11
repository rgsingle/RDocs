using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using RDocs.Core.Parsing.Markdown;

namespace RDocs.Core.Rendering.HTML
{
    /// <summary>Renders procedures through independently overridable HTML components.</summary>
    internal static class ProcedureHtmlComponent
    {
        private const string StepIdPrefix = "rdoc-procedure-step-";

        /// <summary>Renders ordered steps and navigation targets within one procedure.</summary>
        internal static string Render(MarkdownExtensionContainerNode node, HtmlTemplateSource templates,
            MarkdownNodeRenderer.HtmlRenderContext context, Func<IEnumerable<MarkdownNode>, string> renderChildren)
        {
            var steps = new List<MarkdownNode>();
            string title = "";
            foreach (MarkdownNode child in node.Children)
            {
                if (child.Kind == MarkdownKind.ProcedureTitle)
                    title = MarkdownNodeRenderer.Component(templates, "procedure-title.html",
                        ("children", renderChildren(child.Children)));
                else if (child.Kind == MarkdownKind.ProcedureStep) steps.Add(child);
            }
            var ids = new List<string>();
            foreach (MarkdownNode step in steps) ids.Add(context.NextId(StepIdPrefix));
            var rendered = new StringBuilder();
            for (int i = 0; i < steps.Count; i++)
            {
                var blocks = new List<MarkdownNode>();
                string stepTitle = "";
                foreach (MarkdownNode child in steps[i].Children)
                    if (child.Kind == MarkdownKind.ProcedureTitle)
                        stepTitle = MarkdownNodeRenderer.Component(templates, "procedure-step-title.html",
                            ("children", renderChildren(child.Children)));
                    else blocks.Add(child);
                string next = i + 1 < steps.Count
                    ? MarkdownNodeRenderer.Component(templates, "procedure-next.html",
                        ("targetId", MarkdownNodeRenderer.Escape(ids[i + 1])),
                        ("disabledAttribute", steps[i].Children.Any(child => child is MarkdownProcedureInputNode) ? " disabled" : ""))
                    : "";
                rendered.Append(MarkdownNodeRenderer.Component(templates, "procedure-step.html",
                    ("idAttribute", MarkdownNodeRenderer.Attribute("id", ids[i])), ("title", stepTitle),
                    ("children", renderChildren(blocks)), ("next", next)));
            }
            return MarkdownNodeRenderer.Component(templates, "procedure.html",
                ("title", title), ("children", rendered.ToString()));
        }

        /// <summary>Renders an isolated step without navigation.</summary>
        internal static string RenderStep(MarkdownExtensionContainerNode node, HtmlTemplateSource templates,
            MarkdownNodeRenderer.HtmlRenderContext context, Func<IEnumerable<MarkdownNode>, string> renderChildren) =>
            MarkdownNodeRenderer.Component(templates, "procedure-step.html",
                ("idAttribute", MarkdownNodeRenderer.Attribute("id", context.NextId(StepIdPrefix))),
                ("title", ""), ("children", renderChildren(node.Children)), ("next", ""));
    }
}
