using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using RDocs.Dynamic;
namespace RDocs.Core.Parsing.Yaml;

/// <summary>
/// Deserializes the intentionally small YAML subset supported by RDocs without external dependencies.
/// </summary>
public sealed class SimpleYamlDeserializer
{
    /// <summary>
    /// Stores the source name used for diagnostic locations.
    /// </summary>
    private readonly string _sourceName;

    /// <summary>
    /// Stores the YAML source lines.
    /// </summary>
    private readonly List<YamlLine> _lines;

    /// <summary>
    /// Stores the ordered root directives.
    /// </summary>
    private readonly List<YamlDirective> _directives;
    private readonly Dictionary<object, Dictionary<string, SourceLocation>> _locations = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// Tracks the first ordinary root mapping key.
    /// </summary>
    private SourceLocation? _firstDataLocation;

    /// <summary>
    /// Tracks the current source-line index.
    /// </summary>
    private int _index;

    /// <summary>
    /// Initializes a YAML deserializer.
    /// </summary>
    public SimpleYamlDeserializer(string content, string sourceName)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceName);

        _sourceName = sourceName;
        _lines = CreateLines(content);
        _directives = new List<YamlDirective>();
    }

    /// <summary>
    /// Deserializes the YAML section as a root mapping.
    /// </summary>
    public YamlDeserializationResult Deserialize()
    {
        SkipIgnorableLines();
        if (_index >= _lines.Count)
            throw Failure("The YAML data section is not a mapping.", 0, 1);

        if (GetIndent(_index) != 0)
            throw Failure("The root YAML mapping must start at indentation zero.", _index, 1);

        var root = ParseNode(0);
        SkipIgnorableLines();
        if (_index < _lines.Count)
            throw Failure("Unexpected YAML content after the root mapping.", _index, 1);

        if (root.Value is not Dictionary<string, object?> data)
            throw new DocumentParseException("The YAML data section must be a mapping.", root.Location);

        var result = new YamlDeserializationResult(data, _directives, _firstDataLocation);
        result.SetLocations(_locations, data);
        return result;
    }

    /// <summary>
    /// Creates source lines while retaining source offsets and line numbers.
    /// </summary>
    private static List<YamlLine> CreateLines(string content)
    {
        var lines = new List<YamlLine>();
        var offset = 0;
        var number = 1;

        while (offset < content.Length)
        {
            var newline = content.IndexOf('\n', offset);
            var end = newline < 0 ? content.Length : newline;
            var text = content[offset..end];
            if (text.EndsWith('\r'))
                text = text[..^1];

            lines.Add(new YamlLine(text, number, offset, newline >= 0));
            if (newline < 0)
                break;

            offset = newline + 1;
            number++;
        }

        return lines;
    }

    /// <summary>
    /// Parses a mapping, sequence, or scalar at the requested indentation.
    /// </summary>
    private YamlNode ParseNode(int indent)
    {
        SkipIgnorableLines();
        if (_index >= _lines.Count)
            throw Failure("Expected a YAML value.", _index - 1, 1);

        var actualIndent = GetIndent(_index);
        if (actualIndent != indent)
            throw Failure($"Expected YAML indentation {indent}, but found {actualIndent}.", _index, actualIndent + 1);

        var content = GetContent(_index);
        if (IsSequenceEntry(content))
            return ParseSequence(indent);

        if (FindMappingColon(content) >= 0)
            return ParseMapping(indent, 0, null);

        var location = GetLocation(_index, indent);
        _index++;
        return new YamlNode(ParseScalar(content, location), location);
    }

    /// <summary>
    /// Parses a block mapping.
    /// </summary>
    private YamlNode ParseMapping(int indent, int inlineColumn, string? inlineContent)
    {
        var data = new Dictionary<string, object?>(StringComparer.Ordinal);
        SourceLocation? location = null;

        if (inlineContent is not null)
        {
            var lineIndex = _index - 1;
            location = AddMappingEntry(data, indent, inlineColumn, inlineContent, lineIndex);
        }

        while (true)
        {
            SkipIgnorableLines();
            if (_index >= _lines.Count)
                break;

            var actualIndent = GetIndent(_index);
            if (actualIndent < indent)
                break;

            if (actualIndent > indent)
            {
                throw Failure("Unexpected indentation before a mapping entry.", _index, actualIndent + 1);
            }

            var content = GetContent(_index);
            if (FindMappingColon(content) < 0)
                break;

            location ??= GetLocation(_index, actualIndent);
            AddMappingEntry(data, indent, actualIndent, content, _index);
        }

        return new YamlNode(data, location ?? GetLocation(Math.Max(0, _index - 1), indent));
    }

    /// <summary>
    /// Parses one mapping entry and adds it to the mapping.
    /// </summary>
    private SourceLocation AddMappingEntry(
        Dictionary<string, object?> data,
        int mappingIndent,
        int keyColumn,
        string content,
        int lineIndex
    )
    {
        var colon = FindMappingColon(content);
        if (colon <= 0)
            throw Failure("A YAML mapping key cannot be empty.", lineIndex, keyColumn + 1);

        var keyText = content[..colon].TrimEnd();
        var keyLocation = GetLocation(lineIndex, keyColumn);
        if (ParseScalar(keyText, keyLocation) is not string key || string.IsNullOrWhiteSpace(key))
            throw new DocumentParseException("A YAML mapping key must be a non-empty string.", keyLocation);

        if (mappingIndent == 0 && ExpressionParser.IsReservedVariableName(key))
            throw new DocumentParseException($"Reserved YAML data name '{key}'.", keyLocation);

        var rawValue = content[(colon + 1)..].TrimStart();
        var valueColumn = keyColumn + colon + 2;
        _index = lineIndex + 1;
        var value = ParseMappingValue(rawValue, mappingIndent, lineIndex, valueColumn);

        if (mappingIndent == 0 && key.StartsWith('%'))
        {
            var itemLocations = value.Value is YamlSequenceValue sequence
                ? sequence.Items.ConvertAll(item => item.Location)
                : new List<SourceLocation>();
            _directives.Add(new YamlDirective(
                key, Materialize(value.Value), keyLocation, value.Location, itemLocations));
            return keyLocation;
        }

        if (!data.TryAdd(key, Materialize(value.Value)))
            throw new DocumentParseException($"Duplicate YAML mapping key '{key}'.", keyLocation);
        if (!_locations.TryGetValue(data, out var locations))
            _locations.Add(data, locations = new Dictionary<string, SourceLocation>(StringComparer.Ordinal));
        locations.Add(key, keyLocation);
        if (mappingIndent == 0)
            _firstDataLocation ??= keyLocation;

        return keyLocation;
    }

    /// <summary>
    /// Parses the value following a mapping separator.
    /// </summary>
    private YamlNode ParseMappingValue(string rawValue, int mappingIndent, int lineIndex, int valueColumn)
    {
        var location = GetLocation(lineIndex, valueColumn);
        if (rawValue.Length == 0)
        {
            var next = GetNextSignificantLine();
            if (next < 0 || GetIndent(next) <= mappingIndent)
                return new YamlNode(null, location);

            return ParseNode(GetIndent(next));
        }

        if (IsBlockIndicator(rawValue))
            return ParseBlockScalar(mappingIndent, rawValue, location);

        return new YamlNode(ParseScalar(rawValue, location), location);
    }

    /// <summary>
    /// Parses a block sequence.
    /// </summary>
    private YamlNode ParseSequence(int indent)
    {
        var items = new List<YamlNode>();
        var location = GetLocation(_index, indent);

        while (true)
        {
            SkipIgnorableLines();
            if (_index >= _lines.Count || GetIndent(_index) != indent)
                break;

            var content = GetContent(_index);
            if (!IsSequenceEntry(content))
                break;

            var lineIndex = _index;
            var remainder = content[1..].TrimStart();
            var itemColumn = indent + (content.Length - remainder.Length) + 1;
            var itemLocation = GetLocation(lineIndex, itemColumn - 1);
            _index++;

            if (remainder.Length == 0)
            {
                var next = GetNextSignificantLine();
                if (next < 0 || GetIndent(next) <= indent)
                    items.Add(new YamlNode(null, itemLocation));
                else
                    items.Add(ParseNode(GetIndent(next)));

                continue;
            }

            if (FindMappingColon(remainder) >= 0)
            {
                var mapping = ParseMapping(indent + 2, indent + 2, remainder);
                items.Add(mapping);
            }
            else if (IsBlockIndicator(remainder))
            {
                items.Add(ParseBlockScalar(indent, remainder, itemLocation));
            }
            else
            {
                items.Add(new YamlNode(ParseScalar(remainder, itemLocation), itemLocation));
            }
        }

        return new YamlNode(new YamlSequenceValue(items), location);
    }

    /// <summary>
    /// Parses a literal or folded block scalar.
    /// </summary>
    private YamlNode ParseBlockScalar(int parentIndent, string indicator, SourceLocation location)
    {
        var folded = indicator[0] == '>';
        var end = _index;
        var firstContent = -1;
        var blockIndent = -1;

        while (end < _lines.Count)
        {
            var line = _lines[end];
            if (string.IsNullOrWhiteSpace(line.Text))
            {
                end++;
                continue;
            }

            var indent = GetIndent(end);
            if (indent <= parentIndent)
                break;

            if (firstContent < 0)
            {
                firstContent = end;
                blockIndent = indent;
            }
            else if (indent < blockIndent)
            {
                throw Failure("A block scalar line has inconsistent indentation.", end, indent + 1);
            }

            end++;
        }

        var values = new List<string>();
        var lineBreaks = new List<bool>();
        for (var index = _index; index < end; index++)
        {
            var line = _lines[index].Text;
            if (string.IsNullOrWhiteSpace(line))
                values.Add(string.Empty);
            else
                values.Add(line.Length >= blockIndent ? line[blockIndent..] : string.Empty);
            lineBreaks.Add(_lines[index].HasLineBreak);
        }

        _index = end;
        var chomp = indicator[^1];
        var text = BuildBlockScalar(values, lineBreaks, folded);
        if (chomp == '-')
            text = text.TrimEnd('\n');
        else if (chomp != '+' && lineBreaks.Count > 0 && lineBreaks[^1])
        {
            text = text.TrimEnd('\n') + "\n";
        }

        return new YamlNode(text, location);
    }

    /// <summary>
    /// Builds a literal or folded block scalar while retaining source line-break counts.
    /// </summary>
    private static string BuildBlockScalar(IReadOnlyList<string> lines, IReadOnlyList<bool> lineBreaks, bool folded)
    {
        var builder = new StringBuilder();
        for (var index = 0; index < lines.Count; index++)
        {
            builder.Append(lines[index]);
            if (!lineBreaks[index])
                continue;

            var adjacentTextLines = index + 1 < lines.Count &&
                lines[index].Length > 0 &&
                lines[index + 1].Length > 0;
            builder.Append(folded && adjacentTextLines ? ' ' : '\n');
        }

        return builder.ToString();
    }

    /// <summary>
    /// Converts parser-only sequence values into public list values.
    /// </summary>
    private object? Materialize(object? value) =>
        value switch
        {
            YamlSequenceValue sequence => MaterializeSequence(sequence),
            Dictionary<string, object?> mapping => mapping,
            _ => value
        };

    /// <summary>Materializes a sequence while retaining each item's source location.</summary>
    private List<object?> MaterializeSequence(YamlSequenceValue sequence)
    {
        var result = new List<object?>(sequence.Items.Count);
        var locations = new Dictionary<string, SourceLocation>(StringComparer.Ordinal);
        foreach (YamlNode item in sequence.Items)
        {
            locations.Add(result.Count.ToString(CultureInfo.InvariantCulture), item.Location);
            result.Add(Materialize(item.Value));
        }
        _locations.Add(result, locations);
        return result;
    }

    /// <summary>
    /// Parses an inline YAML value, including empty sequences and scalar conversion.
    /// </summary>
    private object? ParseScalar(string text, SourceLocation location)
    {
        var value = text.Trim();
        if (value.Length == 0)
            return null;

        if (value[0] == '\'')
            return ParseSingleQuoted(value, location);

        if (value[0] == '"')
            return ParseDoubleQuoted(value, location);

        if (value[0] == '[' && value[^1] == ']' && string.IsNullOrWhiteSpace(value[1..^1]))
            return new YamlSequenceValue(new List<YamlNode>());

        if (value is "~" or "null" or "Null" or "NULL")
            return null;

        if (value is "true" or "True" or "TRUE")
            return true;

        if (value is "false" or "False" or "FALSE")
            return false;

        if (IsTimestamp(value))
        {
            if (HasExplicitOffset(value))
            {
                if (DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var offset))
                    return offset;
            }
            else if (DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var timestamp))
            {
                return DateTime.SpecifyKind(timestamp, DateTimeKind.Unspecified);
            }

            throw new DocumentParseException($"Invalid YAML timestamp '{value}'.", location);
        }

        if (TryParseNumber(value, out var number))
            return number;

        if (LooksLikeNumber(value))
            throw new DocumentParseException($"Invalid or out-of-range YAML number '{value}'.", location);

        return value;
    }

    /// <summary>
    /// Parses a single-quoted YAML scalar.
    /// </summary>
    private static string ParseSingleQuoted(string text, SourceLocation location)
    {
        var builder = new StringBuilder();
        for (var index = 1; index < text.Length; index++)
        {
            if (text[index] != '\'')
            {
                builder.Append(text[index]);
                continue;
            }

            if (index + 1 < text.Length && text[index + 1] == '\'')
            {
                builder.Append('\'');
                index++;
                continue;
            }

            if (index != text.Length - 1)
                throw new DocumentParseException("A single-quoted YAML string must end with a matching quote.", location);

            return builder.ToString();
        }

        throw new DocumentParseException("Unterminated single-quoted YAML string.", location);
    }

    /// <summary>
    /// Parses a double-quoted YAML scalar.
    /// </summary>
    private static string ParseDoubleQuoted(string text, SourceLocation location)
    {
        var builder = new StringBuilder();
        for (var index = 1; index < text.Length; index++)
        {
            var character = text[index];
            if (character == '"')
            {
                if (!string.IsNullOrWhiteSpace(text[(index + 1)..]))
                    throw new DocumentParseException("Unexpected text after a double-quoted YAML string.", location);

                return builder.ToString();
            }

            if (character != '\\')
            {
                builder.Append(character);
                continue;
            }

            index++;
            if (index >= text.Length)
                throw new DocumentParseException("Unterminated escape in a double-quoted YAML string.", location);

            switch (text[index])
            {
                case 'x':
                    builder.Append(ParseHexEscape(text, ref index, 2, location));
                    break;
                case 'u':
                    builder.Append(ParseHexEscape(text, ref index, 4, location));
                    break;
                case 'U':
                    AppendUnicodeEscape(builder, text, ref index, location);
                    break;
                case '0':
                    builder.Append('\0');
                    break;
                case 'a':
                    builder.Append('\a');
                    break;
                case 'b':
                    builder.Append('\b');
                    break;
                case 't':
                    builder.Append('\t');
                    break;
                case 'n':
                    builder.Append('\n');
                    break;
                case 'v':
                    builder.Append('\v');
                    break;
                case 'f':
                    builder.Append('\f');
                    break;
                case 'r':
                    builder.Append('\r');
                    break;
                case 'e':
                    builder.Append('\u001b');
                    break;
                case ' ':
                    builder.Append(' ');
                    break;
                case '"':
                    builder.Append('"');
                    break;
                case '/':
                    builder.Append('/');
                    break;
                case '\\':
                    builder.Append('\\');
                    break;
                case 'N':
                    builder.Append('\u0085');
                    break;
                case '_':
                    builder.Append('\u00a0');
                    break;
                case 'L':
                    builder.Append('\u2028');
                    break;
                case 'P':
                    builder.Append('\u2029');
                    break;
                default:
                    throw new DocumentParseException($"Unsupported YAML escape '\\{text[index]}'.", location);
            }
        }

        throw new DocumentParseException("Unterminated double-quoted YAML string.", location);
    }

    /// <summary>
    /// Parses a fixed-width hexadecimal escape.
    /// </summary>
    private static char ParseHexEscape(string text, ref int index, int length, SourceLocation location)
    {
        if (index + length >= text.Length)
            throw new DocumentParseException("Incomplete hexadecimal YAML escape.", location);

        var digits = text[(index + 1)..(index + 1 + length)];
        if (!uint.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value) ||
            value > char.MaxValue)
            throw new DocumentParseException("Invalid hexadecimal YAML escape.", location);

        index += length;
        return (char)value;
    }

    /// <summary>
    /// Appends a Unicode scalar escape as one or two UTF-16 code units.
    /// </summary>
    private static void AppendUnicodeEscape(StringBuilder builder, string text, ref int index, SourceLocation location)
    {
        const int length = 8;
        if (index + length >= text.Length)
            throw new DocumentParseException("Incomplete hexadecimal YAML escape.", location);

        var digits = text[(index + 1)..(index + 1 + length)];
        if (!uint.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value) ||
            value > 0x10FFFF ||
            value is >= 0xD800 and <= 0xDFFF)
        {
            throw new DocumentParseException("Invalid Unicode scalar YAML escape.", location);
        }

        index += length;
        builder.Append(char.ConvertFromUtf32((int)value));
    }

    /// <summary>
    /// Parses supported decimal and radix integer numeric forms.
    /// </summary>
    private static bool TryParseNumber(string text, out object value)
    {
        var normalized = text.Replace("_", string.Empty, StringComparison.Ordinal);
        var sign = normalized.StartsWith('-') ? -1 : 1;
        var unsigned = normalized.StartsWith('-') || normalized.StartsWith('+') ? normalized[1..] : normalized;
        var radix = 10;
        var digits = unsigned;

        if (unsigned.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            radix = 16;
            digits = unsigned[2..];
        }
        else if (unsigned.StartsWith("0o", StringComparison.OrdinalIgnoreCase))
        {
            radix = 8;
            digits = unsigned[2..];
        }
        else if (unsigned.StartsWith("0b", StringComparison.OrdinalIgnoreCase))
        {
            radix = 2;
            digits = unsigned[2..];
        }

        if (radix != 10)
        {
            try
            {
                var parsed = Convert.ToInt64(digits, radix) * sign;
                if (parsed <= int.MaxValue && parsed >= int.MinValue)
                    value = (int)parsed;
                else
                    value = parsed;

                return true;
            }
            catch (FormatException)
            {
                value = string.Empty;
                return false;
            }
            catch (OverflowException)
            {
                value = string.Empty;
                return false;
            }
        }

        if (!normalized.Contains('.') && !normalized.Contains('e') && !normalized.Contains('E'))
        {
            if (long.TryParse(normalized, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var integer))
            {
                if (integer <= int.MaxValue && integer >= int.MinValue)
                    value = (int)integer;
                else
                    value = integer;

                return true;
            }

            value = string.Empty;
            return false;
        }

        if (double.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out var floatingPoint) &&
            double.IsFinite(floatingPoint))
        {
            value = floatingPoint;
            return true;
        }

        value = string.Empty;
        return false;
    }

    /// <summary>
    /// Determines whether an unquoted scalar is intended to use a supported numeric form.
    /// </summary>
    private static bool LooksLikeNumber(string text)
    {
        var unsigned = text.StartsWith('-') || text.StartsWith('+') ? text[1..] : text;
        if (unsigned.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ||
            unsigned.StartsWith("0o", StringComparison.OrdinalIgnoreCase) ||
            unsigned.StartsWith("0b", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (unsigned.Length == 0 || !char.IsDigit(unsigned[0]))
            return false;

        return unsigned.All(character =>
            char.IsDigit(character) ||
            character is '.' or '+' or '-' or 'e' or 'E' or '_');
    }

    /// <summary>
    /// Determines whether a scalar resembles an ISO timestamp.
    /// </summary>
    private static bool IsTimestamp(string text)
    {
        if (text.Length < 10 || text[4] != '-' || text[7] != '-')
            return false;

        for (var index = 0; index < 10; index++)
        {
            if (index is 4 or 7)
                continue;

            if (!char.IsDigit(text[index]))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Determines whether a timestamp contains an explicit time-zone offset.
    /// </summary>
    private static bool HasExplicitOffset(string text)
    {
        if (text.EndsWith('Z') || text.EndsWith('z'))
            return true;

        var timeStart = text.IndexOfAny(['T', 't', ' ']);
        var sign = timeStart >= 0 ? text.IndexOfAny(['+', '-'], timeStart + 1) : -1;
        return sign >= 0;
    }

    /// <summary>
    /// Determines whether a scalar is a block indicator.
    /// </summary>
    private static bool IsBlockIndicator(string text) =>
        text is "|" or "|-" or "|+" or ">" or ">-" or ">+";

    /// <summary>
    /// Determines whether content begins a sequence entry.
    /// </summary>
    private static bool IsSequenceEntry(string content) =>
        content == "-" || content.StartsWith("- ", StringComparison.Ordinal);

    /// <summary>
    /// Gets a line's content without comments or surrounding insignificant whitespace.
    /// </summary>
    private string GetContent(int lineIndex)
    {
        var indent = GetIndent(lineIndex);
        var text = _lines[lineIndex].Text[indent..];
        var comment = FindComment(text);
        if (comment >= 0)
            text = text[..comment];

        return text.TrimEnd();
    }

    /// <summary>
    /// Finds an unquoted YAML comment marker.
    /// </summary>
    private static int FindComment(string text)
    {
        var single = false;
        var doubled = false;
        var backslashRun = 0;
        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];
            if (character == '\'' && !doubled)
            {
                if (single && index + 1 < text.Length && text[index + 1] == '\'')
                {
                    index++;
                    backslashRun = 0;
                    continue;
                }

                single = !single;
            }
            else if (character == '"' && !single && backslashRun % 2 == 0)
            {
                doubled = !doubled;
            }
            else if (character == '#' && !single && !doubled && (index == 0 || char.IsWhiteSpace(text[index - 1])))
            {
                return index;
            }

            backslashRun = character == '\\' ? backslashRun + 1 : 0;
        }

        return -1;
    }

    /// <summary>
    /// Finds the key/value separator outside quoted strings.
    /// </summary>
    private static int FindMappingColon(string text)
    {
        var single = false;
        var doubled = false;
        var backslashRun = 0;
        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];
            if (character == '\'' && !doubled)
            {
                if (single && index + 1 < text.Length && text[index + 1] == '\'')
                {
                    index++;
                    backslashRun = 0;
                    continue;
                }

                single = !single;
            }
            else if (character == '"' && !single && backslashRun % 2 == 0)
            {
                doubled = !doubled;
            }
            else if (character == ':' && !single && !doubled && (index + 1 == text.Length || char.IsWhiteSpace(text[index + 1])))
            {
                return index;
            }

            backslashRun = character == '\\' ? backslashRun + 1 : 0;
        }

        return -1;
    }

    /// <summary>
    /// Skips blank and comment-only lines.
    /// </summary>
    private void SkipIgnorableLines()
    {
        while (_index < _lines.Count && GetContent(_index).Length == 0)
            _index++;
    }

    /// <summary>
    /// Finds the next nonblank line without changing the parser position.
    /// </summary>
    private int GetNextSignificantLine()
    {
        var index = _index;
        while (index < _lines.Count && GetContent(index).Length == 0)
            index++;

        return index < _lines.Count ? index : -1;
    }

    /// <summary>
    /// Gets a line's leading-space indentation.
    /// </summary>
    private int GetIndent(int lineIndex)
    {
        if (lineIndex < 0 || lineIndex >= _lines.Count)
            return 0;

        var text = _lines[lineIndex].Text;
        var index = 0;
        while (index < text.Length && text[index] == ' ')
            index++;

        if (index < text.Length && text[index] == '\t')
            throw Failure("Tabs are not supported for YAML indentation.", lineIndex, index + 1);

        return index;
    }

    /// <summary>
    /// Gets a source location for a line and zero-based column.
    /// </summary>
    private SourceLocation GetLocation(int lineIndex, int column)
    {
        if (lineIndex < 0 || lineIndex >= _lines.Count)
        {
            var last = _lines.Count > 0 ? _lines[^1] : new YamlLine(string.Empty, 1, 0, false);
            return new SourceLocation(_sourceName, last.Offset + last.Text.Length, last.Number + (last.Text.Length == 0 ? 0 : 0), 1);
        }

        var line = _lines[lineIndex];
        return new SourceLocation(_sourceName, line.Offset + column, line.Number, column + 1);
    }

    /// <summary>
    /// Creates a source-located parsing exception.
    /// </summary>
    private DocumentParseException Failure(string message, int lineIndex, int column) =>
        new(message, GetLocation(lineIndex, Math.Max(0, column - 1)));
}
