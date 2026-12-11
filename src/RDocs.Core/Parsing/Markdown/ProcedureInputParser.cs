using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace RDocs.Core.Parsing.Markdown
{
    /// <summary>Parses and validates the attributes of one evaluated procedure input directive.</summary>
    internal static class ProcedureInputParser
    {
        private static readonly Regex _namePattern = new(@"^[A-Za-z][A-Za-z0-9_-]{0,63}$", RegexOptions.CultureInvariant);
        /// <summary>Parses a directive's attribute text and preserves its evaluated-source spans.</summary>
        internal static MarkdownProcedureInputNode Parse(
            string attributes, MarkdownSpan directiveSpan, int attributesStart, int attributesColumn)
        {
            var parsed = ReadAttributes(attributes, directiveSpan.Line, attributesStart, attributesColumn);
            Require(parsed, "type", directiveSpan);
            Require(parsed, "label", directiveSpan);
            string typeText = parsed["type"].Value;
            ProcedureInputType type = typeText switch
            {
                "checkbox" => ProcedureInputType.Checkbox,
                "number" => ProcedureInputType.Number,
                "string" => ProcedureInputType.String,
                "file" => ProcedureInputType.File,
                _ => throw Error($"Unsupported procedure input type '{typeText}'.", parsed["type"].Span)
            };

            string label = parsed["label"].Value;
            if (string.IsNullOrWhiteSpace(label))
                throw Error("Input label must not be empty.", parsed["label"].Span);
            if (label.Length > 256)
                throw Error("Input label exceeds the 256-character limit.", parsed["label"].Span);

            string? name = parsed.TryGetValue("name", out var nameAttribute) ? nameAttribute.Value : null;
            if (name != null && !_namePattern.IsMatch(name))
                throw Error("Input name must start with an ASCII letter and contain at most 64 letters, digits, underscores, or hyphens.", nameAttribute.Span);

            bool required = true;
            if (parsed.TryGetValue("required", out var requiredAttribute))
            {
                if (requiredAttribute.Value is not ("true" or "false"))
                    throw Error("Input required must be either 'true' or 'false'.", requiredAttribute.Span);
                required = requiredAttribute.Value == "true";
            }

            string? numericRule = null;
            string? pass = null;
            string? fail = null;
            string flags = parsed.TryGetValue("flags", out var flagsAttribute) ? flagsAttribute.Value : string.Empty;
            switch (type)
            {
                case ProcedureInputType.Checkbox:
                    Reject(parsed, new[] { "validate", "pass", "fail", "flags" });
                    break;
                case ProcedureInputType.Number:
                    Require(parsed, "validate", directiveSpan);
                    Reject(parsed, new[] { "pass", "fail", "flags" });
                    if (parsed["validate"].Value.Length > 256)
                        throw Error("Numeric expression exceeds the 256-character limit.", parsed["validate"].Span);
                    numericRule = NumericInputExpressionParser.ParseJson(parsed["validate"].Value, parsed["validate"].Span);
                    break;
                case ProcedureInputType.String:
                case ProcedureInputType.File:
                    Reject(parsed, new[] { "validate" });
                    if (!parsed.ContainsKey("pass") && !parsed.ContainsKey("fail"))
                        throw Error("String and file inputs require a pass or fail pattern.", directiveSpan);
                    if (parsed.TryGetValue("pass", out var passAttribute))
                    {
                        if (passAttribute.Value.Length == 0)
                            throw Error("Pass pattern must not be empty.", passAttribute.Span);
                        if (passAttribute.Value.Length > 512)
                            throw Error("Pass pattern exceeds the 512-character limit.", passAttribute.Span);
                        pass = passAttribute.Value;
                    }
                    if (parsed.TryGetValue("fail", out var failAttribute))
                    {
                        if (failAttribute.Value.Length == 0)
                            throw Error("Fail pattern must not be empty.", failAttribute.Span);
                        if (failAttribute.Value.Length > 512)
                            throw Error("Fail pattern exceeds the 512-character limit.", failAttribute.Span);
                        fail = failAttribute.Value;
                    }
                    ValidateFlags(flags, parsed.TryGetValue("flags", out var f) ? f.Span : directiveSpan);
                    break;
            }

            var spans = parsed.ToDictionary(pair => pair.Key, pair => pair.Value.Span, StringComparer.Ordinal);
            return new MarkdownProcedureInputNode(directiveSpan, type, name, label, required, numericRule, pass, fail, flags, spans);
        }

        /// <summary>Reads quoted key-value attributes while retaining each source location.</summary>
        private static Dictionary<string, (string Value, MarkdownSpan Span)> ReadAttributes(
            string text, int line, int absoluteStart, int column)
        {
            var attributes = new Dictionary<string, (string Value, MarkdownSpan Span)>(StringComparer.Ordinal);
            int position = 0;
            while (position < text.Length)
            {
                while (position < text.Length && char.IsWhiteSpace(text[position])) position++;
                if (position == text.Length) break;
                int start = position;
                while (position < text.Length && IsAttributeName(text[position])) position++;
                if (start == position)
                    throw Error("Expected a lowercase input attribute name.", At(line, absoluteStart + position, column + position, 1));
                string name = text.Substring(start, position - start);
                while (position < text.Length && char.IsWhiteSpace(text[position])) position++;
                if (position == text.Length || text[position] != '=')
                    throw Error($"Input attribute '{name}' requires '=' and a quoted value.", At(line, absoluteStart + start, column + start, position - start));
                position++;
                while (position < text.Length && char.IsWhiteSpace(text[position])) position++;
                if (position == text.Length || text[position] != '"')
                    throw Error($"Input attribute '{name}' must use a double-quoted value.", At(line, absoluteStart + start, column + start, position - start));
                int valueStart = position++;
                bool escaped = false;
                while (position < text.Length)
                {
                    char character = text[position++];
                    if (escaped) { escaped = false; continue; }
                    if (character == '\\') { escaped = true; continue; }
                    if (character == '"') break;
                }
                if (position > text.Length || text[position - 1] != '"')
                    throw Error($"Input attribute '{name}' has an unterminated quoted value.", At(line, absoluteStart + valueStart, column + valueStart, position - valueStart));
                string quoted = text.Substring(valueStart, position - valueStart);
                string value;
                try
                {
                    value = JsonSerializer.Deserialize<string>(quoted)
                        ?? throw new JsonException("Attribute values cannot be null.");
                }
                catch (JsonException exception)
                {
                    throw Error($"Input attribute '{name}' has an invalid quoted value: {exception.Message}", At(line, absoluteStart + valueStart, column + valueStart, position - valueStart));
                }
                if (position < text.Length && !char.IsWhiteSpace(text[position]))
                    throw Error($"Input attribute '{name}' must be followed by whitespace.", At(line, absoluteStart + position, column + position, 1));
                MarkdownSpan span = At(line, absoluteStart + start, column + start, position - start);
                if (!attributes.TryAdd(name, (value, span)))
                    throw Error($"Duplicate input attribute '{name}'.", span);
                if (!IsKnownAttribute(name))
                    throw Error($"Unknown input attribute '{name}'.", span);
            }
            return attributes;
        }

        /// <summary>Requires an attribute and reports its directive location when absent.</summary>
        private static void Require(
            IReadOnlyDictionary<string, (string Value, MarkdownSpan Span)> attributes,
            string name,
            MarkdownSpan directiveSpan)
        {
            if (!attributes.ContainsKey(name))
                throw Error($"Procedure input requires a '{name}' attribute.", directiveSpan);
        }

        /// <summary>Rejects attributes that do not apply to a particular input type.</summary>
        private static void Reject(
            IReadOnlyDictionary<string, (string Value, MarkdownSpan Span)> attributes,
            IEnumerable<string> names)
        {
            foreach (string name in names)
                if (attributes.TryGetValue(name, out var attribute))
                    throw Error($"Input attribute '{name}' is not valid for this input type.", attribute.Span);
        }

        /// <summary>Checks that regex flags are a unique supported ECMAScript subset.</summary>
        private static void ValidateFlags(string flags, MarkdownSpan span)
        {
            if (flags.Any(flag => flag is not ('i' or 'm' or 'u')) || flags.Distinct().Count() != flags.Length)
                throw Error("Regex flags may contain each of 'i', 'm', and 'u' at most once.", span);
        }

        /// <summary>Identifies supported attribute-name characters.</summary>
        private static bool IsAttributeName(char character) =>
            character is >= 'a' and <= 'z';

        /// <summary>Checks the full attribute allowlist.</summary>
        private static bool IsKnownAttribute(string name) =>
            name is "type" or "name" or "label" or "required" or "validate" or "pass" or "fail" or "flags";

        /// <summary>Creates a source span on the evaluated Markdown directive's line.</summary>
        private static MarkdownSpan At(int line, int start, int column, int length) =>
            new(start, Math.Max(0, length), line, Math.Max(1, column));

        /// <summary>Creates a parse exception carrying its precise evaluated source span.</summary>
        private static ProcedureInputParseException Error(string message, MarkdownSpan span) =>
            new(message, span);
    }

    /// <summary>Reports a malformed procedure input and its evaluated Markdown source location.</summary>
    internal sealed class ProcedureInputParseException : FormatException
    {
        /// <summary>Gets the offending evaluated source span.</summary>
        internal MarkdownSpan Span { get; }

        /// <summary>Creates an input error with a source span.</summary>
        internal ProcedureInputParseException(string message, MarkdownSpan span) : base(message) => Span = span;
    }
}
