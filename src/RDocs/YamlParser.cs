using System.Text;
using System.Text.RegularExpressions;

namespace RDocs;

/// <summary>Parses the supported YAML-style document header and scalar subset.</summary>
public sealed class YamlParser
{
    private static readonly Regex KeyPattern = new("^[A-Za-z_][A-Za-z0-9_-]*$", RegexOptions.CultureInvariant);

    private const int MaximumSequenceDepth = 64;

    /// <summary>Parses a document while preserving the body exactly.</summary>
    public Document ParseDocument(string text, string? sourcePath = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.StartsWith('\uFEFF')) text = text[1..];
        var lines = new List<(string Text, int Number)>();
        int position = 0, number = 0, bodyPosition = -1;
        while (position < text.Length)
        {
            int newline = text.IndexOf('\n', position);
            int end = newline < 0 ? text.Length : newline;
            string line = text[position..end];
            if (newline >= 0 && line.EndsWith('\r')) line = line[..^1];
            position = newline < 0 ? text.Length : newline + 1;
            number++;
            if (line == "---") { bodyPosition = position; break; }
            if (string.IsNullOrWhiteSpace(line)) continue;
            int leading = 0;
            while (leading < line.Length && char.IsWhiteSpace(line[leading]))
            {
                if (line[leading] == '\t') throw Error(number, "tabs are not allowed in header indentation", sourcePath, leading + 1);
                leading++;
            }
            if (line[leading] != '#') lines.Add((line, number));
        }
        if (bodyPosition < 0) throw Error(Math.Max(number, 1), "missing required --- header separator", sourcePath);

        var metadata = new Dictionary<string, MetadataValue>(StringComparer.Ordinal);
        var includes = new List<string>();
        var locations = new List<SourceLocation>();
        bool includeSeen = false;
        int index = 0;
        while (index < lines.Count)
        {
            var (line, lineNumber) = lines[index++];
            int colon = line.IndexOf(':');
            if (colon < 1 || char.IsWhiteSpace(line[0])) throw Error(lineNumber, "invalid header entry", sourcePath);
            string key = line[..colon];
            string rest = line[(colon + 1)..];
            if (rest.Length > 0 && (rest[0] != ' ' ||
                (rest.Length > 1 && char.IsWhiteSpace(rest[1]) && !string.IsNullOrWhiteSpace(rest)) ||
                (string.IsNullOrWhiteSpace(rest) && rest.Contains('\t'))))
                throw Error(lineNumber, "expected exactly one space after ':'", sourcePath, colon + 2);
            rest = rest.Trim();
            if (key == "%INCLUDE")
            {
                if (includeSeen) throw Error(lineNumber, "duplicate %INCLUDE directive", sourcePath);
                includeSeen = true;
                if (rest.Length != 0) throw Error(lineNumber, "%INCLUDE requires a block sequence", sourcePath);
                MetadataValue sequence = ParseSequence(2, 1, key, lineNumber, true);
                includes.AddRange(sequence.Values);
            }
            else
            {
                if (!KeyPattern.IsMatch(key)) throw Error(lineNumber, $"invalid metadata key '{key}'", sourcePath);
                if (metadata.ContainsKey(key)) throw Error(lineNumber, $"duplicate metadata key '{key}'", sourcePath);
                metadata.Add(key, rest.Length == 0 ? ParseSequence(2, 1, key, lineNumber, false) :
                    new MetadataValue(false, new[] { ParseScalar(rest, lineNumber, sourcePath, colon + 3) }));
            }
        }
        return new Document(metadata, includes.ToArray(), text[bodyPosition..], sourcePath, locations.ToArray(),
            new SourceLocation(number + 1, 1));

        /* Reads a sequence and its object fields at the exact required indentation. */
        MetadataValue ParseSequence(int indent, int depth, string key, int startLine, bool isInclude)
        {
            if (depth > MaximumSequenceDepth) throw Error(startLine, "sequence nesting limit exceeded", sourcePath);
            var scalars = new List<string>();
            var objects = new List<IReadOnlyDictionary<string, MetadataValue>>();
            string prefix = new string(' ', indent) + "- ";
            while (index < lines.Count && lines[index].Text.StartsWith(prefix, StringComparison.Ordinal))
            {
                var (line, lineNumber) = lines[index++];
                string item = line[prefix.Length..];
                int column = prefix.Length + 1;
                if (item.Length > 0 && char.IsWhiteSpace(item[0]))
                    throw Error(lineNumber, "expected exactly one space after '-'", sourcePath, column);
                int colon = item.IndexOf(':');
                bool objectItem = colon > 0 && KeyPattern.IsMatch(item[..colon]) &&
                    ((colon + 2 < item.Length && item[colon + 1] == ' ' && !char.IsWhiteSpace(item[colon + 2])) ||
                     (colon == item.Length - 1 && index < lines.Count &&
                      lines[index].Text.StartsWith(new string(' ', indent + 4) + "- ", StringComparison.Ordinal)));
                if (objectItem)
                {
                    if (isInclude || scalars.Count != 0) throw Error(lineNumber, "cannot mix scalar and object sequence items", sourcePath);
                    var fields = new Dictionary<string, MetadataValue>(StringComparer.Ordinal);
                    AddField(fields, item, lineNumber, column, indent + 2, depth);
                    while (index < lines.Count && lines[index].Text.StartsWith(new string(' ', indent + 2), StringComparison.Ordinal))
                    {
                        var (fieldLine, fieldNumber) = lines[index++];
                        AddField(fields, fieldLine[(indent + 2)..], fieldNumber, indent + 3, indent + 2, depth);
                    }
                    objects.Add(fields);
                }
                else
                {
                    if (objects.Count != 0) throw Error(lineNumber, "cannot mix scalar and object sequence items", sourcePath);
                    string value = ParseScalar(item, lineNumber, sourcePath, column);
                    if (isInclude && value.Length == 0) throw Error(lineNumber, "include path cannot be empty", sourcePath, column);
                    if (isInclude) locations.Add(new SourceLocation(lineNumber, column));
                    scalars.Add(value);
                }
            }
            if (scalars.Count == 0 && objects.Count == 0)
                throw Error(startLine, $"'{key}' requires at least one sequence item", sourcePath);
            if (objects.Count == 0) return new MetadataValue(true, scalars.ToArray());
            var legacy = objects.Select(fields => (IReadOnlyDictionary<string, string>)fields
                .Where(field => !field.Value.IsSequence && field.Value.Values.Count == 1)
                .ToDictionary(field => field.Key, field => field.Value.Values[0], StringComparer.Ordinal)).ToArray();
            return new MetadataValue(true, Array.Empty<string>()) { Objects = legacy, ObjectValues = objects.ToArray() };
        }

        /* Adds one scalar or nested sequence field, preserving duplicate diagnostics. */
        void AddField(Dictionary<string, MetadataValue> fields, string field, int line, int column, int indent, int depth)
        {
            int colon = field.IndexOf(':');
            if (colon < 1 || !KeyPattern.IsMatch(field[..colon]))
                throw Error(line, "expected an object field with a scalar value", sourcePath, column);
            string key = field[..colon];
            if (fields.ContainsKey(key)) throw Error(line, $"duplicate object field '{key}'", sourcePath, column);
            string rest = field[(colon + 1)..];
            MetadataValue value;
            if (rest.Length == 0)
                value = ParseSequence(indent + 2, depth + 1, key, line, false);
            else
            {
                if (rest[0] != ' ' || (rest.Length > 1 && char.IsWhiteSpace(rest[1])))
                    throw Error(line, "expected an object field with a scalar value", sourcePath, column);
                value = new MetadataValue(false, new[] { ParseScalar(rest[1..], line, sourcePath, column + colon + 2) });
            }
            fields.Add(key, value);
        }
    }

    /// <summary>Validates and decodes a scalar in the supported YAML subset.</summary>
    internal string ParseScalar(string value, int line, string? sourcePath, int column)
    {
        column += value.Length - value.TrimStart().Length;
        value = value.Trim();
        if (value.Length == 0) throw Error(line, "empty value must be quoted", sourcePath, column);
        if (value[0] == '"')
        {
            var decoded = new StringBuilder();
            for (int i = 1; i < value.Length; i++)
            {
                if (value[i] == '"')
                {
                    if (i != value.Length - 1) throw Error(line, "invalid quoted string", sourcePath, column + i);
                    return decoded.ToString();
                }
                if (value[i] == '\\')
                {
                    if (i + 1 == value.Length) throw Error(line, "unfinished escape in quoted string", sourcePath, column + i);
                    char escaped = value[++i];
                    if (escaped != '"' && escaped != '\\')
                        throw Error(line, "unsupported escape in quoted string", sourcePath, column + i - 1);
                    decoded.Append(escaped);
                }
                else decoded.Append(value[i]);
            }
            throw Error(line, "invalid quoted string: missing closing quote", sourcePath, column);
        }
        if ("'[{&*!|>@`#%".Contains(value[0]) ||
            value.StartsWith("- ", StringComparison.Ordinal) ||
            Regex.IsMatch(value, @":\s") ||
            Regex.IsMatch(value, @"\s#") ||
            value.Contains('"'))
            throw Error(line, "unsupported scalar syntax", sourcePath, column);
        return value;
    }

    /// <summary>Parses a build manifest and resolves its paths relative to its source.</summary>
    internal IReadOnlyList<BuildEntry> ParseManifest(string text, string fullPath)
    {
        if (text.StartsWith('\uFEFF')) text = text[1..];
        string directory = Path.GetDirectoryName(fullPath)!;
        var entries = new List<BuildEntry>();
        string? source = null;
        string? output = null;
        bool header = false;
        int entryLine = 0;
        string[] lines = text.Split('\n');

        /* Completes an entry before beginning the next one. */
        void CompleteEntry()
        {
            if (source is null) return;
            if (output is null) throw new RDocsFormatException("Each document requires an output.", fullPath, entryLine, 1);
            entries.Add(new BuildEntry(source, output));
            source = null;
            output = null;
        }

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].TrimEnd('\r');
            int number = i + 1;
            if (string.IsNullOrWhiteSpace(line)) continue;
            if (line.TrimStart(' ').StartsWith('#')) continue;
            if (!header)
            {
                if (line != "documents:")
                    throw new RDocsFormatException("Expected 'documents:'.", fullPath, number, 1);
                header = true;
                continue;
            }
            if (line.StartsWith("  - source: ", StringComparison.Ordinal))
            {
                CompleteEntry();
                entryLine = number;
                source = ResolvePath(line[12..], directory, fullPath, number, 13);
            }
            else if (line.StartsWith("    output: ", StringComparison.Ordinal))
            {
                if (source is null || output is not null)
                    throw new RDocsFormatException("Unexpected or duplicate output.", fullPath, number, 1);
                output = ResolvePath(line[12..], directory, fullPath, number, 13);
            }
            else throw new RDocsFormatException("Expected '  - source: <path>' or '    output: <path>'.", fullPath, number, 1);
        }
        CompleteEntry();
        if (!header || entries.Count == 0)
            throw new RDocsFormatException("Manifest requires at least one document.", fullPath, 1, 1);
        return entries;
    }

    /// <summary>Resolves a nonempty relative scalar against the manifest directory.</summary>
    private string ResolvePath(string value, string directory, string manifest, int line, int column)
    {
        string path = ParseScalar(value, line, manifest, column);
        if (string.IsNullOrWhiteSpace(path) || Path.IsPathRooted(path) ||
            path.StartsWith('/') || path.StartsWith('\\') ||
            (path.Length >= 2 && (path[0] is >= 'A' and <= 'Z' or >= 'a' and <= 'z') && path[1] == ':'))
            throw new RDocsFormatException("Manifest paths must be nonempty and relative.", manifest, line, column);
        return Path.GetFullPath(path, directory);
    }

    /// <summary>Creates a format error annotated with the source location.</summary>
    private static RDocsFormatException Error(int line, string message, string? sourcePath, int column = 1) =>
        new(message, sourcePath, line, column);
}
