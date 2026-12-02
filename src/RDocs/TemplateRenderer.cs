using System.Net;
using System.Text;

namespace RDocs;

/// <summary>Evaluates parsed templates against document context.</summary>
public static class TemplateRenderer
{
    /// <summary>Renders the raw document body and its named imports.</summary>
    public static string Render(Document document, IReadOnlyDictionary<string, Template> templates)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(templates);
        var templateRegistry = new Dictionary<string, Template>(StringComparer.Ordinal);
        foreach (var entry in templates)
        {
            if (!string.Equals(entry.Key, entry.Value.Name, StringComparison.Ordinal))
                throw new ArgumentException($"Template key '{entry.Key}' does not match its declared name '{entry.Value.Name}'.", nameof(templates));
            templateRegistry.Add(entry.Key, entry.Value);
        }
        var documentContext = new Dictionary<string, MetadataValue>(StringComparer.Ordinal);
        foreach (var entry in document.Metadata)
            documentContext.Add(entry.Key, entry.Value);

        var parsed = new Dictionary<string, IReadOnlyList<TemplateToken>>(StringComparer.Ordinal);
        foreach (var template in templateRegistry.Values)
            parsed.Add(template.Name, TemplateParser.Parse(template.Content, template.Path, template.BodyLocation));
        var body = TemplateParser.Parse(document.Body, document.SourcePath, document.BodyLocation);
        var result = new StringBuilder();
        RenderTokens(body, documentContext, document.SourcePath, templateRegistry, parsed, new List<string>(), result);
        return result.ToString();
    }

    // Expand tokens using a stack that detects cycles without forbidding repeated imports.
    private static void RenderTokens(
        IReadOnlyList<TemplateToken> tokens, IReadOnlyDictionary<string, MetadataValue> context, string? path,
        IReadOnlyDictionary<string, Template> templates, IReadOnlyDictionary<string, IReadOnlyList<TemplateToken>> parsed,
        List<string> stack, StringBuilder output)
    {
        foreach (TemplateToken token in tokens)
        {
            if (token.Kind == TemplateTokenKind.Text)
            {
                output.Append(token.Value);
                continue;
            }
            if (token.Kind == TemplateTokenKind.Variable)
            {
                if (!context.TryGetValue(token.Value, out MetadataValue? value))
                    throw Error(path, token, $"Missing variable '{token.Value}'.");
                if (value.IsSequence || value.Values.Count != 1)
                    throw Error(path, token, $"Variable '{token.Value}' is not a string.");
                output.Append(WebUtility.HtmlEncode(value.Values[0]));
                continue;
            }
            if (!templates.TryGetValue(token.Value, out Template? template))
                throw Error(path, token, $"Unknown template '{token.Value}'.");
            if (stack.Contains(token.Value, StringComparer.Ordinal))
                throw Error(path, token, $"Import cycle: {string.Join(" -> ", stack.Append(token.Value))}.");

            IReadOnlyDictionary<string, MetadataValue> childContext = context;
            if (token.Arguments is not null)
            {
                var selected = new Dictionary<string, MetadataValue>(StringComparer.Ordinal);
                foreach (ImportArgument argument in token.Arguments)
                {
                    if (!context.TryGetValue(argument.Source, out MetadataValue? value))
                        throw Error(path, token, $"Missing variable '{argument.Source}'.");
                    selected.Add(argument.Alias, value);
                }
                childContext = selected;
            }
            stack.Add(token.Value);
            RenderTokens(parsed[token.Value], childContext, template.Path, templates, parsed, stack, output);
            stack.RemoveAt(stack.Count - 1);
        }
    }

    // Report an evaluation error at the originating token.
    private static RDocsFormatException Error(string? path, TemplateToken token, string message) =>
        new(message, path, token.Location.Line, token.Location.Column);
}
