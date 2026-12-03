using RDocs.Dynamic;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq.Expressions;
using System.Text;

namespace RDocs.Core.Parsing;

/// <summary>
/// Renders pre-parsed template programs and resolves template component references.
/// </summary>
public sealed class RDocRenderer
{
    /// <summary>
    /// Defines the maximum active template-include depth.
    /// </summary>
    private const int MaximumIncludeDepth = 64;

    private readonly Dictionary<StatementTemplateSection, RDocDocument> _includedDocuments = [];
    private readonly List<string> _preloadStack = [];
    private readonly HashSet<StatementTemplateSection> _callStack = [];
    private static readonly StringComparer PathComparer =
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    /// <summary>
    /// Renders a parsed document with optional root data overrides.
    /// </summary>
    public string Render(
        RDocDocument document,
        IReadOnlyDictionary<string, object?>? overrides = null)
    {
        ArgumentNullException.ThrowIfNull(document);

        var variables = new Dictionary<string, object?>(document.Data, StringComparer.Ordinal);
        if (overrides is not null)
            foreach (var pair in overrides)
                variables[pair.Key] = pair.Value;

        _includedDocuments.Clear();
        _preloadStack.Clear();
        _callStack.Clear();
        PreloadDocument(document, document.Source.Location);
        return RenderDocument(document, variables, document.TemplateProgram.Definitions);
    }

    /// <summary>
    /// Preloads and validates all static includes before rendering begins.
    /// </summary>
    private void PreloadDocument(RDocDocument document, SourceLocation referenceLocation)
    {
        if (_preloadStack.Count > MaximumIncludeDepth)
            throw new TemplateReferenceException(
                $"Template include depth exceeds the maximum of {MaximumIncludeDepth}.",
                referenceLocation);

        if (_preloadStack.Exists(path => PathComparer.Equals(path, document.AbsolutePath)))
            throw new TemplateReferenceException(
                $"Template include cycle detected: {string.Join(" -> ", _preloadStack)} -> {document.AbsolutePath}.",
                referenceLocation);

        _preloadStack.Add(document.AbsolutePath);
        try
        {
            PreloadSections(document.TemplateProgram.Sections, document);
            foreach (var definition in document.TemplateProgram.Definitions.Values)
                PreloadSections(definition.Body, document);
        }
        finally
        {
            _preloadStack.RemoveAt(_preloadStack.Count - 1);
        }
    }

    /// <summary>
    /// Preloads includes contained in a nested template section graph.
    /// </summary>
    private void PreloadSections(IReadOnlyList<TemplateSection> sections, RDocDocument document)
    {
        foreach (var section in sections)
        {
            if (section is not StatementTemplateSection statement)
                continue;

            if (statement.Kind == TemplateStatementKind.Include)
            {
                var path = ResolveRelativePath(document, statement.Reference!, statement.Location);
                if (!File.Exists(path))
                    throw new TemplateReferenceException(
                        $"Unable to include document '{statement.Reference}'.",
                        statement.Location);

                try
                {
                    var included = new RDocImportGraphLoader().Load(path);
                    _includedDocuments[statement] = included;
                    PreloadDocument(included, statement.Location);
                }
                catch (TemplateReferenceException)
                {
                    throw;
                }
            }

            if (statement.Kind == TemplateStatementKind.Call &&
                !document.TemplateProgram.Definitions.ContainsKey(statement.Reference!))
                throw new TemplateReferenceException(
                    $"Template definition '{statement.Reference}' was not found.",
                    statement.Location);

            PreloadSections(statement.Body, document);
            foreach (var branch in statement.AlternativeBranches)
                PreloadSections(branch.Body, document);
        }
    }

    /// <summary>
    /// Renders a fully validated document graph.
    /// </summary>
    private string RenderDocument(
        RDocDocument document,
        IReadOnlyDictionary<string, object?> variables,
        IReadOnlyDictionary<string, StatementTemplateSection> definitions)
    {
        var output = new StringBuilder();
        RenderSections(document.TemplateProgram.Sections, variables, definitions, output, document);
        return output.ToString();
    }

    /// <summary>
    /// Renders an ordered section collection.
    /// </summary>
    private void RenderSections(
        IReadOnlyList<TemplateSection> sections,
        IReadOnlyDictionary<string, object?> variables,
        IReadOnlyDictionary<string, StatementTemplateSection> definitions,
        StringBuilder output,
        RDocDocument document)
    {
        foreach (var section in sections)
        {
            switch (section)
            {
                case RawTemplateSection raw:
                    output.Append(raw.Content);
                    break;
                case ExpressionTemplateSection expression:
                    output.Append(Format(Evaluate(expression.Expression, variables, expression.Location)));
                    break;
                case StatementTemplateSection statement:
                    RenderStatement(statement, variables, definitions, output, document);
                    break;
                default:
                    throw new TemplateRenderException("Unknown parsed template section.", section.Location);
            }
        }
    }

    /// <summary>
    /// Renders one parsed statement.
    /// </summary>
    private void RenderStatement(
        StatementTemplateSection section,
        IReadOnlyDictionary<string, object?> variables,
        IReadOnlyDictionary<string, StatementTemplateSection> definitions,
        StringBuilder output,
        RDocDocument document)
    {
        switch (section.Kind)
        {
            case TemplateStatementKind.If:
                RenderConditional(section, variables, definitions, output, document);
                break;
            case TemplateStatementKind.For:
                RenderFor(section, variables, definitions, output, document);
                break;
            case TemplateStatementKind.ForEach:
                RenderForEach(section, variables, definitions, output, document);
                break;
            case TemplateStatementKind.Include:
                RenderInclude(section, variables, output, document);
                break;
            case TemplateStatementKind.Define:
                break;
            case TemplateStatementKind.Call:
                RenderCall(section, variables, definitions, output, document);
                break;
            default:
                throw new TemplateRenderException("Unsupported parsed template statement.", section.Location);
        }
    }

    /// <summary>
    /// Renders the first matching branch of a conditional.
    /// </summary>
    private void RenderConditional(
        StatementTemplateSection section,
        IReadOnlyDictionary<string, object?> variables,
        IReadOnlyDictionary<string, StatementTemplateSection> definitions,
        StringBuilder output,
        RDocDocument document)
    {
        if (Evaluate<bool>(section.Expression!, variables, section.Location))
        {
            RenderSections(section.Body, variables, definitions, output, document);
            return;
        }

        foreach (var branch in section.AlternativeBranches)
        {
            if (branch.Expression is not null && !Evaluate<bool>(branch.Expression, variables, branch.Location))
                continue;

            RenderSections(branch.Body, variables, definitions, output, document);
            return;
        }
    }

    /// <summary>
    /// Renders a bounded, zero-based numeric loop.
    /// </summary>
    private void RenderFor(
        StatementTemplateSection section,
        IReadOnlyDictionary<string, object?> variables,
        IReadOnlyDictionary<string, StatementTemplateSection> definitions,
        StringBuilder output,
        RDocDocument document)
    {
        var rawCount = Evaluate(section.Expression!, variables, section.Location);
        if (!TryConvertInteger(rawCount, out var count))
            throw new TemplateRenderException("FOR bound must evaluate to an integer.", section.Location);

        if (count < 0)
            throw new TemplateRenderException("FOR bound cannot be negative.", section.Location);

        for (var index = 0; index < count; index++)
        {
            var scope = CopyScope(variables);
            scope[section.Variables[0]] = index;
            RenderSections(section.Body, scope, definitions, output, document);
        }
    }

    /// <summary>
    /// Renders a loop over an enumerable value.
    /// </summary>
    private void RenderForEach(
        StatementTemplateSection section,
        IReadOnlyDictionary<string, object?> variables,
        IReadOnlyDictionary<string, StatementTemplateSection> definitions,
        StringBuilder output,
        RDocDocument document)
    {
        if (Evaluate(section.Expression!, variables, section.Location) is not IEnumerable values)
            throw new TemplateRenderException("FOREACH source must implement IEnumerable.", section.Location);

        var index = 0;
        foreach (var item in values)
        {
            var scope = CopyScope(variables);
            AssignLoopVariables(section, item, scope);
            if (section.IndexVariable is not null)
                scope[section.IndexVariable] = index;

            RenderSections(section.Body, scope, definitions, output, document);
            index++;
        }
    }

    /// <summary>
    /// Assigns one or more loop variables from an enumerable item.
    /// </summary>
    private static void AssignLoopVariables(
        StatementTemplateSection section,
        object? item,
        IDictionary<string, object?> scope)
    {
        if (section.Variables.Count == 1)
        {
            scope[section.Variables[0]] = item;
            return;
        }

        var members = GetDestructuredMembers(item);
        if (members.Count != section.Variables.Count)
            throw new TemplateRenderException(
                $"FOREACH expected {section.Variables.Count} values but the item contains {members.Count}.",
                section.Location);

        for (var index = 0; index < members.Count; index++)
            scope[section.Variables[index]] = members[index];
    }

    /// <summary>
    /// Reads key/value or tuple members for multi-variable FOREACH binding.
    /// </summary>
    private static IReadOnlyList<object?> GetDestructuredMembers(object? item)
    {
        if (item is null)
            return [];

        var type = item.GetType();
        var result = new List<object?>();
        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(KeyValuePair<,>))
        {
            result.Add(type.GetProperty("Key")!.GetValue(item));
            result.Add(type.GetProperty("Value")!.GetValue(item));
            return result;
        }

        if (type.FullName?.StartsWith("System.ValueTuple", StringComparison.Ordinal) == true)
        {
            for (var index = 1; index <= 7; index++)
            {
                var field = type.GetField($"Item{index}");
                if (field is null)
                    break;

                result.Add(field.GetValue(item));
            }

            return result;
        }

        return result;
    }

    /// <summary>
    /// Renders a preloaded included RDocs document.
    /// </summary>
    private void RenderInclude(
        StatementTemplateSection section,
        IReadOnlyDictionary<string, object?> variables,
        StringBuilder output,
        RDocDocument document)
    {
        if (!_includedDocuments.TryGetValue(section, out var included))
            throw new TemplateReferenceException("Included document was not preloaded.", section.Location);

        var scope = section.Mappings.Count == 0
            ? Overlay(included.Data, variables)
            : EvaluateMappings(section.Mappings, variables, section.Location);
        output.Append(RenderDocument(included, scope, included.TemplateProgram.Definitions));
    }

    /// <summary>
    /// Renders a referenced template definition.
    /// </summary>
    private void RenderCall(
        StatementTemplateSection section,
        IReadOnlyDictionary<string, object?> variables,
        IReadOnlyDictionary<string, StatementTemplateSection> definitions,
        StringBuilder output,
        RDocDocument document)
    {
        if (!definitions.TryGetValue(section.Reference!, out var definition))
            throw new TemplateReferenceException(
                $"Template definition '{section.Reference}' was not found.",
                section.Location);

        var scope = section.Mappings.Count == 0
            ? variables
            : EvaluateMappings(section.Mappings, variables, section.Location);
        if (!_callStack.Add(definition))
            throw new TemplateReferenceException(
                $"Template definition call cycle detected at '{section.Reference}'.",
                section.Location);

        if (_callStack.Count > MaximumIncludeDepth)
        {
            _callStack.Remove(definition);
            throw new TemplateReferenceException(
                $"Template definition call depth exceeds the maximum of {MaximumIncludeDepth}.",
                section.Location);
        }

        try
        {
            RenderSections(definition.Body, scope, definitions, output, document);
        }
        finally
        {
            _callStack.Remove(definition);
        }
    }

    /// <summary>
    /// Resolves an include path relative to the containing document.
    /// </summary>
    private static string ResolveRelativePath(RDocDocument document, string path, SourceLocation location)
    {
        if (Path.IsPathRooted(path))
            throw new TemplateReferenceException("Template INCLUDE paths must be relative.", location);

        try
        {
            var referencePath = string.Equals(
                location.SourceName,
                document.FilePath,
                StringComparison.Ordinal)
                ? document.AbsolutePath
                : Path.GetFullPath(location.SourceName);
            var directory = Path.GetDirectoryName(referencePath) ?? Directory.GetCurrentDirectory();
            return Path.GetFullPath(Path.Combine(directory, path));
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new TemplateReferenceException($"Invalid INCLUDE path '{path}'.", location, exception);
        }
    }

    /// <summary>
    /// Evaluates mapped expressions into a fresh template scope.
    /// </summary>
    private static IReadOnlyDictionary<string, object?> EvaluateMappings(
        IReadOnlyList<TemplateMapping> mappings,
        IReadOnlyDictionary<string, object?> variables,
        SourceLocation location)
    {
        var scope = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var mapping in mappings)
        {
            if (!scope.TryAdd(mapping.TargetName, Evaluate(mapping.SourceExpression, variables, location)))
                throw new TemplateParseException(
                    $"Duplicate WITH target '{mapping.TargetName}'.",
                    location);
        }

        return scope;
    }

    /// <summary>
    /// Evaluates an expression in the supplied variable scope.
    /// </summary>
    private static object? Evaluate(
        string expression,
        IReadOnlyDictionary<string, object?> variables,
        SourceLocation location)
    {
        try
        {
            var parsed = new ExpressionParser(expression, variables).Parse(null);
            return Expression.Lambda<Func<object?>>(Expression.Convert(parsed, typeof(object))).Compile().Invoke();
        }
        catch (RDocException)
        {
            throw;
        }
        catch (ExpressionParseException exception)
        {
            throw new TemplateRenderException(
                $"Unable to evaluate template expression '{expression}'.",
                AdjustLocation(location, expression, exception.Position),
                exception);
        }
        catch (Exception exception)
        {
            throw new TemplateRenderException(
                $"Unable to evaluate template expression '{expression}'.",
                location,
                exception);
        }
    }

    /// <summary>
    /// Evaluates and requires an expression of the requested type.
    /// </summary>
    private static T Evaluate<T>(
        string expression,
        IReadOnlyDictionary<string, object?> variables,
        SourceLocation location)
    {
        try
        {
            var parsed = new ExpressionParser(expression, variables).Parse(typeof(T));
            return Expression.Lambda<Func<T>>(parsed).Compile().Invoke();
        }
        catch (RDocException)
        {
            throw;
        }
        catch (ExpressionParseException exception)
        {
            throw new TemplateRenderException(
                $"Unable to evaluate template expression '{expression}'.",
                AdjustLocation(location, expression, exception.Position),
                exception);
        }
        catch (Exception exception)
        {
            throw new TemplateRenderException(
                $"Unable to evaluate template expression '{expression}'.",
                location,
                exception);
        }
    }

    /// <summary>
    /// Formats a rendered value with invariant culture.
    /// </summary>
    private static string Format(object? value) =>
        value switch
        {
            null => string.Empty,
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture) ?? string.Empty,
            _ => value.ToString() ?? string.Empty
        };

    /// <summary>
    /// Converts integral runtime types to an Int32 loop bound without rounding.
    /// </summary>
    private static bool TryConvertInteger(object? value, out int result)
    {
        try
        {
            switch (value)
            {
                case byte byteValue:
                    result = byteValue;
                    return true;
                case sbyte signedByteValue:
                    result = signedByteValue;
                    return true;
                case short shortValue:
                    result = shortValue;
                    return true;
                case ushort unsignedShortValue:
                    result = unsignedShortValue;
                    return true;
                case int intValue:
                    result = intValue;
                    return true;
                case uint unsignedIntValue when unsignedIntValue <= int.MaxValue:
                    result = (int)unsignedIntValue;
                    return true;
                case long longValue when longValue is >= int.MinValue and <= int.MaxValue:
                    result = (int)longValue;
                    return true;
                case ulong unsignedLongValue when unsignedLongValue <= int.MaxValue:
                    result = (int)unsignedLongValue;
                    return true;
                default:
                    result = 0;
                    return false;
            }
        }
        catch (OverflowException)
        {
            result = 0;
            return false;
        }
    }

    /// <summary>
    /// Adjusts a source location by a zero-based expression character position.
    /// </summary>
    private static SourceLocation AdjustLocation(
        SourceLocation location,
        string expression,
        int position)
    {
        var bounded = Math.Clamp(position, 0, expression.Length);
        var prefix = expression.AsSpan(0, bounded);
        var line = location.Line;
        var column = location.Column;
        var offset = location.Offset;
        for (var index = 0; index < prefix.Length; index++)
        {
            if (prefix[index] == '\n')
            {
                line++;
                column = 1;
            }
            else
            {
                column++;
            }

            offset++;
        }

        return new SourceLocation(location.SourceName, offset, line, column);
    }

    /// <summary>
    /// Copies a read-only variable scope into a mutable dictionary.
    /// </summary>
    private static Dictionary<string, object?> CopyScope(IReadOnlyDictionary<string, object?> variables) =>
        new(variables, StringComparer.Ordinal);

    /// <summary>
    /// Overlays a caller scope over document-local data.
    /// </summary>
    private static IReadOnlyDictionary<string, object?> Overlay(
        IReadOnlyDictionary<string, object?> data,
        IReadOnlyDictionary<string, object?> variables)
    {
        var scope = CopyScope(data);
        foreach (var pair in variables)
            scope[pair.Key] = pair.Value;

        return scope;
    }
}
