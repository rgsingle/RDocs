using System.Net;
using System.Text;
using System.Globalization;

namespace RDocs;

/// <summary>Evaluates parsed templates against document context.</summary>
public sealed class TemplateRenderer
{
    private const int MaximumIterations = 100000;
    private const int MaximumImportDepth = 64;
    private const int MaximumRenderDepth = 256;
    private readonly TemplateParser parser = new();
    /// <summary>Renders the raw document body and its named imports.</summary>
    public string Render(Document document, IReadOnlyDictionary<string, Template> templates)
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

        var parsed = new Dictionary<string, IReadOnlyList<TemplateNode>>(StringComparer.Ordinal);
        foreach (var template in templateRegistry.Values)
            parsed.Add(template.Name, ParseProgram(template.Content, template.Path, template.BodyLocation));
        var body = ParseProgram(document.Body, document.SourcePath, document.BodyLocation);
        var result = new StringBuilder();
        int iterations = 0;
        RenderNodes(body, documentContext, document.SourcePath, templateRegistry, parsed, new List<ImportFrame>(), result, ref iterations, 0);
        return result.ToString();
    }

    // Construct a nested program after lexical and syntactic validation.
    private IReadOnlyList<TemplateNode> ParseProgram(string content, string? path, SourceLocation? start) =>
        parser.ParseProgram(content, path, start).Nodes;

    // Evaluate nested blocks using isolated loop scopes and a shared import stack.
    private static void RenderNodes(
        IReadOnlyList<TemplateNode> nodes, IReadOnlyDictionary<string, MetadataValue> context, string? path,
        IReadOnlyDictionary<string, Template> templates, IReadOnlyDictionary<string, IReadOnlyList<TemplateNode>> parsed,
        List<ImportFrame> stack, StringBuilder output, ref int iterations, int depth)
    {
        if (depth > MaximumRenderDepth && nodes.Count > 0)
            throw Error(path, nodes[0].Token, "Render nesting limit exceeded.");
        foreach (TemplateNode node in nodes)
        {
            TemplateToken token = node.Token;
            if (token.Kind == TemplateTokenKind.Text)
            {
                output.Append(token.Value);
                continue;
            }
            if (token.Kind == TemplateTokenKind.Variable)
            {
                if (!TryResolve(context, token.Value, out MetadataValue? value))
                    throw Error(path, token, $"Missing variable '{token.Value}'.");
                if (value!.IsSequence || value.Values.Count != 1)
                    throw Error(path, token, $"Variable '{token.Value}' is not a string.");
                output.Append(WebUtility.HtmlEncode(value.Values[0]));
                continue;
            }
            if (token.Kind is TemplateTokenKind.If or TemplateTokenKind.IfDefined)
            {
                foreach (TemplateBranch branch in node.Branches!)
                {
                    if (branch.Condition is null ||
                        (branch.Condition.Kind == TemplateTokenKind.IfDefined
                            ? TryResolve(context, branch.Condition.Value, out _)
                            : IsTrue(context, branch.Condition.Value)))
                    {
                        RenderNodes(branch.Body, context, path, templates, parsed, stack, output, ref iterations, depth + 1);
                        break;
                    }
                }
                continue;
            }
            if (token.Kind is TemplateTokenKind.For or TemplateTokenKind.Foreach)
            {
                IEnumerable<MetadataValue> values;
                if (token.Kind == TemplateTokenKind.Foreach)
                {
                    if (!TryResolve(context, token.Value, out MetadataValue? sequence))
                        throw Error(path, token, $"Missing variable '{token.Value}'.");
                    if (!sequence!.IsSequence) throw Error(path, token, $"Variable '{token.Value}' is not a sequence.");
                    values = sequence.ObjectValues is not null
                        ? sequence.ObjectValues.Select(item => new MetadataValue(false, Array.Empty<string>()) { ObjectValues = new[] { item } })
                        : sequence.Objects is null
                        ? sequence.Values.Select(value => new MetadataValue(false, new[] { value }))
                        : sequence.Objects.Select(item => new MetadataValue(false, Array.Empty<string>()) { Objects = new[] { item } });
                }
                else
                {
                    string[] bounds = token.Value.Split("..", StringSplitOptions.None);
                    if (!int.TryParse(bounds[0], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int lower) ||
                        !int.TryParse(bounds[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int upper))
                        throw Error(path, token, "Range bounds must be 32-bit integers.");
                    long count = Math.Max(0L, (long)upper - lower);
                    if (count > MaximumIterations) throw Error(path, token, "Loop iteration limit exceeded.");
                    values = Enumerable.Range(lower, (int)count).Select(value =>
                        new MetadataValue(false, new[] { value.ToString(CultureInfo.InvariantCulture) }));
                }
                foreach (MetadataValue value in values)
                {
                    if (++iterations > MaximumIterations) throw Error(path, token, "Loop iteration limit exceeded.");
                    var local = new Dictionary<string, MetadataValue>(context, StringComparer.Ordinal)
                    {
                        [token.Arguments![0].Source] = value
                    };
                    RenderNodes(node.Body!, local, path, templates, parsed, stack, output, ref iterations, depth + 1);
                }
                continue;
            }
            if (!templates.TryGetValue(token.Value, out Template? template))
                throw Error(path, token, $"Unknown template '{token.Value}'.");
            var childContext = template.Defaults is null
                ? new Dictionary<string, MetadataValue>(StringComparer.Ordinal)
                : new Dictionary<string, MetadataValue>(template.Defaults, StringComparer.Ordinal);
            if (token.Arguments is not null)
            {
                foreach (ImportArgument argument in token.Arguments)
                {
                    if (!TryResolve(context, argument.Source, out MetadataValue? value))
                        throw Error(path, token, $"Missing variable '{argument.Source}'.");
                    childContext[argument.Alias] = value!;
                }
            }
            else
                foreach (var entry in context) childContext[entry.Key] = entry.Value;
            ImportFrame? previous = stack.LastOrDefault(frame => frame.Name == token.Value);
            if (previous is not null && (token.Arguments is null ||
                !token.Arguments.Any(argument => IsDescendant(previous.Context.Values, childContext[argument.Alias]))))
                throw Error(path, token, $"Import cycle: {string.Join(" -> ", stack.Select(frame => frame.Name).Append(token.Value))}.");
            if (stack.Count >= MaximumImportDepth)
                throw Error(path, token, "Import depth limit exceeded.");
            stack.Add(new ImportFrame(token.Value, childContext));
            RenderNodes(parsed[token.Value], childContext, template.Path, templates, parsed, stack, output, ref iterations, depth + 1);
            stack.RemoveAt(stack.Count - 1);
        }
    }

    // Missing and empty strings or sequences are false; object bindings are true.
    private static bool IsTrue(IReadOnlyDictionary<string, MetadataValue> context, string name) =>
        TryResolve(context, name, out MetadataValue? value) &&
        (value!.IsSequence ? (value.ObjectValues?.Count ?? value.Objects?.Count ?? value.Values.Count) > 0 :
            value.ObjectValues is { Count: 1 } || value.Objects is { Count: 1 } || value.Values.Count == 1 && value.Values[0].Length > 0);

    /// <summary>Resolves a scalar or a field on the current object item.</summary>
    private static bool TryResolve(IReadOnlyDictionary<string, MetadataValue> context, string name, out MetadataValue? value)
    {
        string[] parts = name.Split('.');
        if (!context.TryGetValue(parts[0], out value)) return false;
        for (int i = 1; i < parts.Length; i++)
        {
            if (value is not null && !value.IsSequence && value.ObjectValues is { Count: 1 } &&
                value.ObjectValues[0].TryGetValue(parts[i], out MetadataValue? nested))
                value = nested;
            else if (value is not null && !value.IsSequence && value.Objects is { Count: 1 } &&
                value.Objects[0].TryGetValue(parts[i], out string? field))
                value = new MetadataValue(false, new[] { field });
            else
            {
                value = null;
                return false;
            }
        }
        return true;
    }

    /// <summary>Tracks the context of an active import for cycle checks.</summary>
    private sealed record ImportFrame(string Name, IReadOnlyDictionary<string, MetadataValue> Context);

    /// <summary>Checks that a recursive argument is a strict nested sequence descendant.</summary>
    private static bool IsDescendant(IEnumerable<MetadataValue> roots, MetadataValue target)
    {
        if (!target.IsSequence) return false;
        var rootValues = roots.ToArray();
        if (rootValues.Any(root => ReferenceEquals(root, target))) return false;
        var seen = new HashSet<MetadataValue>(ReferenceEqualityComparer.Instance);
        var pending = new Stack<MetadataValue>(rootValues);
        while (pending.Count > 0)
        {
            MetadataValue value = pending.Pop();
            if (!seen.Add(value) || value.ObjectValues is null) continue;
            foreach (var item in value.ObjectValues)
                foreach (MetadataValue field in item.Values)
                {
                    if (ReferenceEquals(field, target)) return true;
                    pending.Push(field);
                }
        }
        return false;
    }

    // Report an evaluation error at the originating token.
    private static RDocsFormatException Error(string? path, TemplateToken token, string message) =>
        new(message, path, token.Location.Line, token.Location.Column);
}
