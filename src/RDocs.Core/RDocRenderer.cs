using RDocs.Core.Parsing.Templates;
using RDocs.Core.Parsing.Markdown;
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
    public RDocRenderer(
        RDocDocument document,
        ReadOnlyDictionary<string, object?> overrides)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(overrides);

        Document = document;
        Overrides = new ReadOnlyDictionary<string, object?>(
            new Dictionary<string, object?>(overrides, StringComparer.Ordinal));
    }

    /// <summary>
    /// Renders the document, including referenced documents, while omitting comments.
    /// </summary>
    /// <exception cref="RDocRenderException">
    /// An expression, control statement, or include cannot be evaluated.
    /// </exception>
    public string Render() => Render(new HashSet<string>(
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal), string.Empty);

    private string Render(HashSet<string> activeIncludes, string prefix)
    {
        var path = Path.GetFullPath(Document.FilePath);
        activeIncludes.Add(path);
        try
        {
            return RenderDocument(activeIncludes, prefix);
        }
        finally
        {
            activeIncludes.Remove(path);
        }
    }

    private string RenderDocument(HashSet<string> activeIncludes, string prefix)
    {
        var data = new Dictionary<string, object?>(Document.Data, StringComparer.Ordinal);
        foreach (var entry in Overrides)
            data[entry.Key] = entry.Value;

        var output = new StringBuilder();
        var sections = Document.TemplateSections;
        var loops = new Stack<LoopState>();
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
                    case IfStatementTemplateSection conditional:
                        var condition = EvaluateExpression(conditional.Condition.Expression, conditional.Condition.Location, data);
                        if (condition is not bool result)
                            throw new RDocRenderException("IF and ELSEIF conditions must be boolean.", conditional.Condition.Location);
                        index = result ? index + 1 : conditional.FalseTarget;
                        break;
                    case JumpTemplateSection jump:
                        index = jump.Target;
                        break;
                    case ForStatementTemplateSection forLoop:
                        var bound = GetBound(EvaluateExpression(forLoop.Bound.Expression, forLoop.Bound.Location, data), forLoop.Bound.Location);
                        loops.Push(new LoopState(forLoop, Range(bound).GetEnumerator(), data));
                        index = loops.Peek().MoveNext(data) ? index + 1 : FinishLoop(loops, data);
                        break;
                    case ForeachStatementTemplateSection foreachLoop:
                        var source = EvaluateExpression(foreachLoop.Source.Expression, foreachLoop.Source.Location, data);
                        if (source is not IEnumerable enumerable)
                            throw new RDocRenderException("FOREACH source must be enumerable.", foreachLoop.Source.Location);
                        loops.Push(new LoopState(foreachLoop, enumerable.GetEnumerator(), data));
                        index = loops.Peek().MoveNext(data) ? index + 1 : FinishLoop(loops, data);
                        break;
                    case LoopEndStatementTemplateSection end:
                        var loop = loops.Peek();
                        if (loop.Opener != end.Opener)
                            throw new InvalidOperationException("Loop section links are inconsistent.");
                        index = loop.MoveNext(data) ? loop.Opener.Index + 1 : FinishLoop(loops, data);
                        break;
                    case IncludeStatementTemplateSection include:
                        output.Append(RenderInclude(include, data, activeIncludes, prefix + output));
                        index++;
                        break;
                    case TocStatementTemplateSection toc:
                        AppendToc(output, prefix, toc, data);
                        index++;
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

    private string RenderInclude(
        IncludeStatementTemplateSection include,
        IReadOnlyDictionary<string, object?> data,
        HashSet<string> activeIncludes,
        string prefix)
    {
        if (string.IsNullOrWhiteSpace(include.Target) || Path.IsPathRooted(include.Target))
            throw new RDocRenderException("INCLUDE requires a non-empty relative path.", include.KeywordLocation);

        string path;
        try
        {
            path = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Document.FilePath)!, include.Target));
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new RDocRenderException($"Invalid INCLUDE path '{include.Target}'.", include.KeywordLocation, exception);
        }

        if (activeIncludes.Contains(path))
            throw new RDocRenderException($"Circular INCLUDE reference to '{path}'.", include.KeywordLocation);

        var overrides = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var mapping in include.Mappings)
            overrides.Add(mapping.Target, EvaluateExpression(mapping.Source.Expression, mapping.Source.Location, data));

        RDocDocument document;
        try
        {
            document = new RDocDocument(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new RDocRenderException($"Unable to read included document '{path}'.", include.KeywordLocation, exception);
        }

        return new RDocRenderer(document, new ReadOnlyDictionary<string, object?>(overrides)).Render(activeIncludes, prefix);
    }

    /// <summary>Validates and emits an explicit contents list as a standalone Markdown block.</summary>
    private static void AppendToc(StringBuilder output, string prefix, TocStatementTemplateSection toc, IReadOnlyDictionary<string, object?> data)
    {
        var value = EvaluateExpression(toc.Entries.Expression, toc.Entries.Location, data);
        if (value is not IList entries)
            throw new RDocRenderException("TOC expression must evaluate to a list.", toc.Entries.Location);

        var list = new StringBuilder();
        foreach (var item in entries)
        {
            if (item is not IReadOnlyDictionary<string, object?> entry ||
                !entry.TryGetValue("label", out var labelValue) || labelValue is not string label ||
                string.IsNullOrWhiteSpace(label) || ContainsControl(label) ||
                !entry.TryGetValue("anchor", out var anchorValue) || anchorValue is not string anchor ||
                string.IsNullOrEmpty(anchor) || !IsHeadingId(anchor))
                throw new RDocRenderException("TOC entries require a nonempty single-line label and an anchor containing only ASCII letters, digits, '_' or '-'.", toc.Entries.Location);

            list.Append("- [");
            foreach (char character in label)
            {
                if (IsMarkdownPunctuation(character)) list.Append('\\');
                list.Append(character);
            }
            list.Append("](#").Append(anchor).Append(")\n");
        }

        string before = prefix + output;
        if (MarkdownParser.EndsInsideFence(before) ||
            (toc.Indentation > 0 && MarkdownParser.EndsInsideList(before, toc.Indentation)))
            throw new RDocRenderException("TOC must be a top-level Markdown block, not inside a code fence or list.", toc.KeywordLocation);

        if (list.Length == 0) return;
        if (before.Length > 0)
        {
            if (before[^1] != '\n') output.Append('\n');
            if (!before.EndsWith("\n\n", StringComparison.Ordinal) &&
                !before.EndsWith("\n\r\n", StringComparison.Ordinal))
                output.Append('\n');
        }
        output.Append(list).Append('\n');
    }

    /// <summary>Checks for control characters that would break a Markdown list item.</summary>
    private static bool ContainsControl(string value)
    {
        foreach (char character in value)
            if (char.IsControl(character)) return true;
        return false;
    }

    /// <summary>Checks the syntax accepted by explicit Markdown heading IDs.</summary>
    private static bool IsHeadingId(string value)
    {
        foreach (char character in value)
            if (!(character is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9' or '_' or '-'))
                return false;
        return true;
    }

    /// <summary>Identifies punctuation escaped by the Markdown inline parser.</summary>
    private static bool IsMarkdownPunctuation(char character) =>
        character is >= '!' and <= '/' or >= ':' and <= '@' or >= '[' and <= '`' or >= '{' and <= '~';

    private static string? FormatExpression(ExpressionTemplateSection section, IReadOnlyDictionary<string, object?> data)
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
        return loop.Opener.EndTarget;
    }

    private sealed class LoopState : IDisposable
    {
        private readonly IEnumerator _enumerator;
        private readonly Dictionary<string, (bool Exists, object? Value)> _previous = new(StringComparer.Ordinal);
        private ulong _index;

        public BlockStatementTemplateSection Opener { get; }

        public LoopState(BlockStatementTemplateSection opener, IEnumerator enumerator, Dictionary<string, object?> data)
        {
            Opener = opener;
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
