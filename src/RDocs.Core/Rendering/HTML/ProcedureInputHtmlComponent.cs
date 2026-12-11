using System;
using System.Collections.Generic;
using System.Text.Json;
using RDocs.Core.Parsing.Markdown;

namespace RDocs.Core.Rendering.HTML
{
    /// <summary>Renders accessible procedure controls with encoded, non-executable validation metadata.</summary>
    internal static class ProcedureInputHtmlComponent
    {
        private static readonly JsonSerializerOptions _jsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

        /// <summary>Renders one input component using collision-free identifiers.</summary>
        internal static string Render(
            MarkdownProcedureInputNode input,
            HtmlTemplateSource templates,
            MarkdownNodeRenderer.HtmlRenderContext context)
        {
            ArgumentNullException.ThrowIfNull(input);
            ArgumentNullException.ThrowIfNull(templates);
            ArgumentNullException.ThrowIfNull(context);

            string controlId = context.NextId("rdoc-procedure-input-");
            string statusId = context.NextId("rdoc-procedure-status-");
            string type = input.InputType switch
            {
                ProcedureInputType.Checkbox => "checkbox",
                ProcedureInputType.Number => "number",
                ProcedureInputType.String => "string",
                ProcedureInputType.File => "file",
                _ => throw new InvalidOperationException($"Unsupported procedure input type: {input.InputType}.")
            };
            string config = CreateConfig(input, type);
            string controlType = type == "string" ? "text" : type;
            string accept = input.InputType == ProcedureInputType.File ? " accept=\".txt,.log,text/plain\"" : string.Empty;
            string maxLength = input.InputType == ProcedureInputType.String ? " maxlength=\"65536\"" : string.Empty;
            string step = input.InputType == ProcedureInputType.Number ? " step=\"any\"" : string.Empty;
            string required = input.Required ? " required aria-required=\"true\"" : " aria-required=\"false\"";
            string control = $"<input id=\"{MarkdownNodeRenderer.Escape(controlId)}\" type=\"{controlType}\" data-rdocs-control aria-describedby=\"{MarkdownNodeRenderer.Escape(statusId)}\"{required}{accept}{maxLength}{step}>";
            return MarkdownNodeRenderer.Component(templates, "procedure-input.html",
                ("controlId", MarkdownNodeRenderer.Escape(controlId)),
                ("label", MarkdownNodeRenderer.Escape(input.Label)),
                ("requiredText", input.Required ? "<span class=\"rdoc-procedure-input-required\">Required</span>" :
                    "<span class=\"rdoc-procedure-input-optional\">Optional</span>"),
                ("control", control),
                ("statusId", MarkdownNodeRenderer.Escape(statusId)),
                ("configAttribute", MarkdownNodeRenderer.Attribute("data-rdocs-config", config)));
        }

        /// <summary>Serializes only the validated rules and plain metadata required by the browser runtime.</summary>
        private static string CreateConfig(MarkdownProcedureInputNode input, string type)
        {
            JsonElement? numericRule = input.NumericRuleJson is null ? null : ReadRule(input.NumericRuleJson);
            var config = new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["type"] = type,
                ["required"] = input.Required,
                ["name"] = input.Name,
                ["sourceLine"] = input.Span.Line,
                ["sourceColumn"] = input.Span.Column,
                ["numericRule"] = numericRule,
                ["pass"] = input.PassPattern,
                ["fail"] = input.FailPattern,
                ["flags"] = input.RegexFlags
            };
            return JsonSerializer.Serialize(config, _jsonOptions);
        }

        /// <summary>Reads and clones a validated rule tree before disposing its document.</summary>
        private static JsonElement ReadRule(string json)
        {
            using JsonDocument document = JsonDocument.Parse(json);
            return document.RootElement.Clone();
        }
    }
}
