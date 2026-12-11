using RDocs.Core.Parsing.Templates;
using RDocs.Core.Parsing.Markdown;
using RDocs.Core.Rendering.HTML;
using RDocs.Core.Projects;
using RDocs.Dynamic;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq.Expressions;
using System.Runtime.CompilerServices;
using System.Text;

namespace RDocs.Core;

/// <summary>
/// Provides the entry point for rendering a parsed document with data overrides.
/// </summary>
public sealed class RDocRenderer
{
    /// <summary>
    /// Gets the parsed document retained by this renderer.
    /// </summary>
    public RDocDocument Document { get; }

    /// <summary>
    /// Gets the shallow, case-sensitive snapshot of the supplied override entries.
    /// </summary>
    /// <remarks>
    /// During rendering, these entries replace same-named document data values,
    /// including null values, and may introduce new keys. Nested objects remain shared
    /// with the caller; document data is not modified.
    /// </remarks>
    public ReadOnlyDictionary<string, object?> Overrides { get; }

    /// <summary>
    /// Initializes a renderer, retaining the document and shallow-copying override entries.
    /// </summary>
    /// <exception cref="ArgumentNullException">
    /// The document or overrides argument is null.
    /// </exception>
    public RDocRenderer(RDocDocument document, ReadOnlyDictionary<string, object?> overrides)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(overrides);

        Document = document;
        Overrides = new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>(overrides, StringComparer.Ordinal));
    }

    /// <summary>
    /// Renders the evaluated Markdown as a complete HTML page.
    /// </summary>
    /// <param name="templateDirectory">Directory containing template overrides, or null for the built-in kit.</param>
    /// <param name="template">Optional page template filename; defaults to page.html.</param>
    /// <param name="assetBasePath">Relative URL prefix for assets in the page template.</param>
    /// <returns>The rendered HTML page.</returns>
    public string RenderHTML(string? templateDirectory, string? template = null, string assetBasePath = "")
        => RenderHTML(templateDirectory, template, assetBasePath, null, null, null);

    /// <summary>Renders HTML with optional project navigation and per-output contents.</summary>
    internal string RenderHTML(string? templateDirectory, string? template, string assetBasePath,
        IReadOnlyList<ProjectNavigationItem>? navigation, ProjectToc? toc, string? outputPath)
    {
        string markdown = RenderMarkdown();
        return new MarkdownRenderer(
            new MarkdownParser().Parse(markdown),
            new HtmlTemplateSource(templateDirectory),
            pageTemplateFilename: template ?? "page.html",
            assetBasePath: assetBasePath, navigation: navigation, toc: toc, outputPath: outputPath).Render();
    }

    /// <summary>
    /// Renders the document and its includes as evaluated Markdown or other raw text.
    /// </summary>
    /// <returns>The evaluated document text.</returns>
    /// <exception cref="RDocRenderException">
    /// An expression, control statement, or include cannot be evaluated.
    /// </exception>
    public string RenderMarkdown() =>
        RenderMarkdown(new HashSet<string>(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal));

    private string RenderMarkdown(HashSet<string> activeIncludes)
    {
        var path = Path.GetFullPath(Document.FilePath);
        activeIncludes.Add(path);
        try
        {
            return RenderDocument(activeIncludes);
        }
        finally
        {
            activeIncludes.Remove(path);
        }
    }

    private string RenderDocument(HashSet<string> activeIncludes)
    {
        var data = new Dictionary<string, object?>(Document.Header.EffectiveData, StringComparer.Ordinal);
        foreach (var entry in Overrides)
            data[entry.Key] = entry.Value;

        var output = new StringBuilder();
        var sections = Document.Template.Sections;
        ValidateLoopBindings(sections, data.Keys);
        var loops = new Stack<LoopState>();
        var selectedConditionals = new Stack<int>();
        try
        {
            var index = 0;
            while (index < sections.Count)
            {
                switch (sections[index])
                {
                    case RawTemplateSection raw:
                        output.Append(raw.Content);
                        index++;
                        break;
                    case ExpressionTemplateSection expression:
                        output.Append(FormatExpression(expression, data));
                        index++;
                        break;
                    case CommentTemplateSection:
                        index++;
                        break;
                    case StatementTemplateSection statement:
                        switch (statement.Keyword)
                        {
                            case "IF":
                            case "ELSEIF":
                                if (statement.Keyword == "ELSEIF" &&
                                    selectedConditionals.Count > 0 &&
                                    selectedConditionals.Peek() == FindConditionalBoundary(sections, index, false))
                                {
                                    index = selectedConditionals.Pop() + 1;
                                    break;
                                }
                                var conditional = (IfStatementTemplateSection)statement;
                                var condition = EvaluateExpression(conditional.Condition.Expression, conditional.Condition.Location, data);
                                if (condition is not bool result)
                                    throw new RDocRenderException("IF and ELSEIF conditions must be boolean.", conditional.Condition.Location);
                                if (result)
                                {
                                    selectedConditionals.Push(FindConditionalBoundary(sections, index, false));
                                    index++;
                                }
                                else
                                {
                                    var boundary = FindConditionalBoundary(sections, index, true);
                                    var keyword = ((StatementTemplateSection)sections[boundary]).Keyword;
                                    if (keyword == "ELSE")
                                        selectedConditionals.Push(FindConditionalBoundary(sections, boundary, false));
                                    index = keyword == "ELSEIF" ? boundary : boundary + 1;
                                }
                                break;
                            case "ELSE":
                                var conditionalEnd = FindConditionalBoundary(sections, index, false);
                                if (selectedConditionals.Count > 0 && selectedConditionals.Peek() == conditionalEnd)
                                    selectedConditionals.Pop();
                                index = conditionalEnd + 1;
                                break;
                            case "ENDIF":
                                if (selectedConditionals.Count > 0 && selectedConditionals.Peek() == index)
                                    selectedConditionals.Pop();
                                index++;
                                break;
                            case "FOR":
                                var forLoop = (ForStatementTemplateSection)statement;
                                var bound = GetBound(EvaluateExpression(forLoop.Bound.Expression, forLoop.Bound.Location, data), forLoop.Bound.Location);
                                loops.Push(new LoopState(forLoop, Range(bound).GetEnumerator(), data, index, FindLoopEnd(sections, index)));
                                index = loops.Peek().MoveNext(data) ? index + 1 : FinishLoop(loops, data);
                                break;
                            case "FOREACH":
                                var foreachLoop = (ForeachStatementTemplateSection)statement;
                                var source = EvaluateExpression(foreachLoop.Source.Expression, foreachLoop.Source.Location, data);
                                if (source is not IEnumerable enumerable)
                                    throw new RDocRenderException("FOREACH source must be enumerable.", foreachLoop.Source.Location);
                                loops.Push(new LoopState(foreachLoop, enumerable.GetEnumerator(), data, index, FindLoopEnd(sections, index)));
                                index = loops.Peek().MoveNext(data) ? index + 1 : FinishLoop(loops, data);
                                break;
                            case "ENDFOR":
                                var loop = loops.Peek();
                                if (loop.EndIndex != index)
                                    throw new InvalidOperationException("Loop boundaries are inconsistent.");
                                index = loop.MoveNext(data) ? loop.StartIndex + 1 : FinishLoop(loops, data);
                                break;
                            case "INCLUDE":
                                var include = (IncludeStatementTemplateSection)statement;
                                output.Append(RenderInclude(include, include.IncludePath, data, activeIncludes));
                                index++;
                                break;
                        }
                        break;
                    default:
                        throw new NotImplementedException("Template rendering is not implemented for this section.");
                }
            }

            return output.ToString();
        }
        finally
        {
            while (loops.Count > 0)
                loops.Pop().Dispose();
        }
    }

    /// <summary>
    /// Checks loop bindings against merged data and lexically enclosing loops.
    /// </summary>
    private void ValidateLoopBindings(IReadOnlyList<TemplateSection> sections, IEnumerable<string> names)
    {
        var visibleBindings = new HashSet<string>(names, StringComparer.Ordinal);
        var scopes = new Stack<List<string>>();
        foreach (var section in sections)
        {
            if (section is not StatementTemplateSection statement)
                continue;
            if (statement.Keyword is "FOR" or "FOREACH")
            {
                var bindings = new List<string>();
                foreach (var (binding, location) in statement.GetLoopBindings(Document.Template))
                {
                    if (visibleBindings.Contains(binding))
                        throw new TemplateParseException(
                            $"{statement.Keyword} binding name '{binding}' collides with a visible variable.", location);
                    bindings.Add(binding);
                }
                foreach (var binding in bindings)
                    visibleBindings.Add(binding);
                scopes.Push(bindings);
            }
            else if (statement.Keyword == "ENDFOR")
                foreach (var binding in scopes.Pop())
                    visibleBindings.Remove(binding);
        }
    }

    /// <summary>
    /// Scans forward to the next branch or matching conditional end.
    /// </summary>
    private static int FindConditionalBoundary(IReadOnlyList<TemplateSection> sections, int start, bool includeBranches)
    {
        var depth = 0;
        for (var index = start + 1; index < sections.Count; index++)
        {
            if (sections[index] is not StatementTemplateSection statement)
                continue;
            if (statement.Keyword == "IF")
                depth++;
            else if (statement.Keyword == "ENDIF")
            {
                if (depth == 0)
                    return index;
                depth--;
            }
            else if (depth == 0 && includeBranches && statement.Keyword is ("ELSEIF" or "ELSE"))
                return index;
        }
        throw new InvalidOperationException("Validated conditional boundary was not found.");
    }

    /// <summary>
    /// Scans forward to the matching loop terminator.
    /// </summary>
    private static int FindLoopEnd(IReadOnlyList<TemplateSection> sections, int start)
    {
        var depth = 0;
        for (var index = start + 1; index < sections.Count; index++)
        {
            if (sections[index] is not StatementTemplateSection statement)
                continue;
            if (statement.Keyword is "FOR" or "FOREACH")
                depth++;
            else if (statement.Keyword == "ENDFOR")
            {
                if (depth == 0)
                    return index;
                depth--;
            }
        }
        throw new InvalidOperationException("Validated loop boundary was not found.");
    }

    private string RenderInclude(
        IncludeStatementTemplateSection include,
        string path,
        IReadOnlyDictionary<string, object?> data,
        HashSet<string> activeIncludes)
    {
        if (activeIncludes.Contains(path))
            throw new RDocRenderException($"Circular INCLUDE reference to '{path}'.", include.KeywordLocation);

        var overrides = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var mapping in include.Mappings)
            overrides.Add(mapping.Target, EvaluateExpression(mapping.Source.Expression, mapping.Source.Location, data));

        RDocDocument document;
        try
        {
            document = new RDocDocument(path, Document.Dependency);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new RDocRenderException($"Unable to read included document '{path}'.", include.KeywordLocation, exception);
        }

        return new RDocRenderer(document, new ReadOnlyDictionary<string, object?>(overrides)).RenderMarkdown(activeIncludes);
    }

    private static string? FormatExpression(
        ExpressionTemplateSection section,
        IReadOnlyDictionary<string, object?> data
    )
    {
        var result = EvaluateExpression(section.Expression, section.Location, data);
        try
        {
            return Convert.ToString(result, CultureInfo.InvariantCulture);
        }
        catch (Exception exception) when (exception is OverflowException or DivideByZeroException or
            InvalidOperationException or ArgumentException or NotSupportedException or NotImplementedException or
            IndexOutOfRangeException or KeyNotFoundException or NullReferenceException or FormatException)
        {
            throw new RDocRenderException(exception.Message, section.Location, exception);
        }
    }

    private static object? EvaluateExpression(
        string text,
        SourceLocation location,
        IReadOnlyDictionary<string, object?> data)
    {
        try
        {
            var expression = new ExpressionParser(text, data).Parse(null);
            return Expression.Lambda<Func<object?>>(
                Expression.Convert(expression, typeof(object))).Compile()();
        }
        catch (ExpressionParseException exception)
        {
            throw new RDocRenderException(exception.Message, ExpressionLocation(text, location, exception.Position), exception);
        }
        catch (Exception exception) when (exception is OverflowException or DivideByZeroException or
            InvalidOperationException or ArgumentException or NotSupportedException or NotImplementedException or
            IndexOutOfRangeException or KeyNotFoundException or NullReferenceException or FormatException)
        {
            throw new RDocRenderException(exception.Message, location, exception);
        }
    }

    private static SourceLocation ExpressionLocation(string text, SourceLocation location, int position)
    {
        var line = location.Line;
        var column = location.Column;
        var length = Math.Clamp(position, 0, text.Length);
        for (var index = 0; index < length; index++)
        {
            if (text[index] == '\n')
            {
                line++;
                column = 1;
            }
            else
            {
                column++;
            }
        }

        return new SourceLocation(location.SourceName, location.Offset + length, line, column);
    }

    private static ulong GetBound(object? value, SourceLocation location) => value switch
    {
        byte number => number,
        sbyte number when number >= 0 => (ulong)number,
        short number when number >= 0 => (ulong)number,
        ushort number => number,
        int number when number >= 0 => (ulong)number,
        uint number => number,
        long number when number >= 0 => (ulong)number,
        ulong number => number,
        _ => throw new RDocRenderException("FOR bound must be a non-negative integer.", location),
    };

    private static IEnumerable Range(ulong bound)
    {
        for (ulong index = 0; index < bound; index++)
            yield return IndexValue(index);
    }

    private static object IndexValue(ulong index)
    {
        if (index <= int.MaxValue)
            return (int)index;
        if (index <= long.MaxValue)
            return (long)index;
        return index;
    }

    private static int FinishLoop(Stack<LoopState> loops, Dictionary<string, object?> data)
    {
        var loop = loops.Pop();
        loop.Restore(data);
        loop.Dispose();
        return loop.EndIndex + 1;
    }

    private sealed class LoopState : IDisposable
    {
        private readonly IEnumerator _enumerator;
        private readonly Dictionary<string, (bool Exists, object? Value)> _previous = new(StringComparer.Ordinal);
        private ulong _index;

        /// <summary>
        /// Gets the active loop declaration.
        /// </summary>
        public StatementTemplateSection Opener { get; }
        /// <summary>
        /// Gets the opening statement index.
        /// </summary>
        public int StartIndex { get; }
        /// <summary>
        /// Gets the closing statement index.
        /// </summary>
        public int EndIndex { get; }

        /// <summary>
        /// Initializes the loop execution state.
        /// </summary>
        public LoopState(
            StatementTemplateSection opener,
            IEnumerator enumerator,
            Dictionary<string, object?> data,
            int startIndex,
            int endIndex
        )
        {
            Opener = opener;
            StartIndex = startIndex;
            EndIndex = endIndex;
            _enumerator = enumerator;
            if (opener is ForStatementTemplateSection forLoop)
                Save(forLoop.Binding, data);
            else if (opener is ForeachStatementTemplateSection foreachLoop)
            {
                foreach (var binding in foreachLoop.Bindings)
                    Save(binding, data);
                if (foreachLoop.IndexBinding is not null)
                    Save(foreachLoop.IndexBinding, data);
            }
        }

        private void Save(string binding, Dictionary<string, object?> data)
        {
            var exists = data.TryGetValue(binding, out var value);
            _previous.Add(binding, (exists, value));
        }

        public bool MoveNext(Dictionary<string, object?> data)
        {
            if (!_enumerator.MoveNext())
                return false;

            var value = _enumerator.Current;
            if (Opener is ForStatementTemplateSection forLoop)
                data[forLoop.Binding] = value;
            else if (Opener is ForeachStatementTemplateSection foreachLoop)
            {
                if (foreachLoop.Bindings.Count == 1)
                    data[foreachLoop.Bindings[0]] = value;
                else
                {
                    var values = Destructure(value, foreachLoop);
                    for (var i = 0; i < values.Length; i++)
                        data[foreachLoop.Bindings[i]] = values[i];
                }

                if (foreachLoop.IndexBinding is not null)
                    data[foreachLoop.IndexBinding] = IndexValue(_index);
                _index = checked(_index + 1);
            }

            return true;
        }

        public void Restore(Dictionary<string, object?> data)
        {
            foreach (var entry in _previous)
            {
                if (entry.Value.Exists)
                    data[entry.Key] = entry.Value.Value;
                else
                    data.Remove(entry.Key);
            }
        }

        public void Dispose() => (_enumerator as IDisposable)?.Dispose();
    }

    private static object?[] Destructure(object? value, ForeachStatementTemplateSection loop)
    {
        object?[] values;
        var type = value?.GetType();
        if (type is not null && type.IsGenericType && type.GetGenericTypeDefinition() == typeof(KeyValuePair<,>))
        {
            values = [type.GetProperty("Key")!.GetValue(value), type.GetProperty("Value")!.GetValue(value)];
        }
        else if (value is ITuple tuple && type is not null &&
            (type == typeof(ValueTuple) || (type.IsGenericType && type.FullName!.StartsWith("System.ValueTuple`", StringComparison.Ordinal))))
        {
            values = new object?[tuple.Length];
            for (var index = 0; index < tuple.Length; index++)
                values[index] = tuple[index];
        }
        else
        {
            throw new RDocRenderException("FOREACH destructuring requires a KeyValuePair or ValueTuple.", loop.KeywordLocation);
        }

        if (values.Length != loop.Bindings.Count)
            throw new RDocRenderException("FOREACH binding count does not match the element size.", loop.KeywordLocation);
        return values;
    }
}
