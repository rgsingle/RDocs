using System.Text.RegularExpressions;

namespace RDocs;

/// <summary>Parses the supported YAML-style document header and scalar subset.</summary>
public sealed class YamlParser
{
    private static readonly Regex KeyPattern = new("^[A-Za-z_][A-Za-z0-9_-]*$", RegexOptions.CultureInvariant);

    /// <summary>Parses a document while preserving the body exactly.</summary>
    public Document ParseDocument(string text, string? sourcePath = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.StartsWith('\uFEFF'))
            text = text[1..];

        var metadata = new Dictionary<string, MetadataValue>(StringComparer.Ordinal);
        var includes = new List<string>();
        var includeLocations = new List<SourceLocation>();
        string? pendingKey = null;
        int pendingLine = 0;
        var pendingValues = new List<string>();
        var pendingObjects = new List<IReadOnlyDictionary<string, string>>();
        Dictionary<string, string>? currentObject = null;
        bool includeSeen = false;
        int position = 0;
        int lineNumber = 0;

        /* Commits a completed sequence before parsing the next entry. */
        void CompleteSequence()
        {
            if (pendingKey is null) return;
            if (pendingValues.Count == 0 && pendingObjects.Count == 0)
                throw Error(pendingLine, $"'{pendingKey}' requires at least one sequence item", sourcePath);
            if (pendingKey == "%INCLUDE")
                includes.AddRange(pendingValues);
            else
                metadata.Add(pendingKey, new MetadataValue(true, pendingValues.ToArray())
                {
                    Objects = pendingObjects.Count == 0 ? null : pendingObjects.ToArray()
                });
            pendingKey = null;
            pendingValues.Clear();
            pendingObjects.Clear();
            currentObject = null;
        }

        while (position < text.Length)
        {
            int newline = text.IndexOf('\n', position);
            int end = newline < 0 ? text.Length : newline;
            string line = text[position..end];
            if (newline >= 0 && line.EndsWith('\r')) line = line[..^1];
            position = newline < 0 ? text.Length : newline + 1;
            lineNumber++;
            if (line == "---")
            {
                CompleteSequence();
                return new Document(metadata, includes.ToArray(), text[position..], sourcePath, includeLocations.ToArray(),
                    new SourceLocation(lineNumber + 1, 1));
            }
            if (string.IsNullOrWhiteSpace(line))
                continue;
            int leading = 0;
            while (leading < line.Length && char.IsWhiteSpace(line[leading]))
            {
                if (line[leading] == '\t') throw Error(lineNumber, "tabs are not allowed in header indentation", sourcePath, leading + 1);
                leading++;
            }
            if (line[leading] == '#') continue;
            if (line.StartsWith("    ", StringComparison.Ordinal) && currentObject is not null)
            {
                AddObjectField(currentObject, line[4..], lineNumber, sourcePath, 5);
                continue;
            }
            if (line.StartsWith("  - ", StringComparison.Ordinal))
            {
                if (pendingKey is null) throw Error(lineNumber, "unexpected sequence item", sourcePath);
                if (line.Length > 4 && char.IsWhiteSpace(line[4]))
                    throw Error(lineNumber, "expected exactly one space after '-'", sourcePath, 5);
                string itemText = line[4..];
                int itemColon = itemText.IndexOf(':');
                if (itemColon > 0 && KeyPattern.IsMatch(itemText[..itemColon]) &&
                    itemColon + 2 < itemText.Length && itemText[itemColon + 1] == ' ' &&
                    !char.IsWhiteSpace(itemText[itemColon + 2]))
                {
                    if (pendingKey == "%INCLUDE" || pendingValues.Count != 0)
                        throw Error(lineNumber, "cannot mix scalar and object sequence items", sourcePath);
                    currentObject = new Dictionary<string, string>(StringComparer.Ordinal);
                    AddObjectField(currentObject, itemText, lineNumber, sourcePath, 5);
                    pendingObjects.Add(currentObject);
                    continue;
                }
                if (pendingObjects.Count != 0)
                    throw Error(lineNumber, "cannot mix scalar and object sequence items", sourcePath);
                string item = ParseScalar(itemText, lineNumber, sourcePath, 5);
                if (pendingKey == "%INCLUDE" && item.Length == 0)
                    throw Error(lineNumber, "include path cannot be empty", sourcePath, 5);
                if (pendingKey == "%INCLUDE")
                    includeLocations.Add(new SourceLocation(lineNumber, 5));
                pendingValues.Add(item);
                continue;
            }

            CompleteSequence();
            int colon = line.IndexOf(':');
            if (colon < 1 || char.IsWhiteSpace(line[0]))
                throw Error(lineNumber, "invalid header entry", sourcePath);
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
                pendingKey = key;
                pendingLine = lineNumber;
            }
            else
            {
                if (!KeyPattern.IsMatch(key)) throw Error(lineNumber, $"invalid metadata key '{key}'", sourcePath);
                if (metadata.ContainsKey(key)) throw Error(lineNumber, $"duplicate metadata key '{key}'", sourcePath);
                if (rest.Length == 0)
                {
                    pendingKey = key;
                    pendingLine = lineNumber;
                }
                else
                    metadata.Add(key, new MetadataValue(false, new[] { ParseScalar(rest, lineNumber, sourcePath, colon + 3) }));
            }
        }
        throw Error(Math.Max(lineNumber, 1), "missing required --- header separator", sourcePath);
    }

    /// <summary>Parses one scalar field of a sequence item mapping.</summary>
    private void AddObjectField(Dictionary<string, string> fields, string text, int line, string? path, int column)
    {
        int colon = text.IndexOf(':');
        if (colon < 1 || !KeyPattern.IsMatch(text[..colon]) || colon + 2 > text.Length ||
            text[colon + 1] != ' ' || (colon + 2 < text.Length && char.IsWhiteSpace(text[colon + 2])))
            throw Error(line, "expected an object field with a scalar value", path, column);
        string key = text[..colon];
        string value = ParseScalar(text[(colon + 2)..], line, path, column + colon + 2);
        if (!fields.TryAdd(key, value))
            throw Error(line, $"duplicate object field '{key}'", path, column);
    }

    /// <summary>Validates and decodes a scalar in the supported YAML subset.</summary>
    internal string ParseScalar(string value, int line, string? sourcePath, int column)
    {
        value = value.Trim();
        if (value.Length == 0) throw Error(line, "empty value must be quoted", sourcePath, column);
        if (value[0] == '"')
        {
            if (value.Length < 2 || value[^1] != '"' ||
                value[1..^1].IndexOfAny(new[] { '"', '\\' }) >= 0)
                throw Error(line, "invalid quoted string", sourcePath, column);
            return value[1..^1];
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
