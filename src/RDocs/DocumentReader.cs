using System.Text;
using System.Text.RegularExpressions;

namespace RDocs;

/// <summary>Reads UTF-8 documents and parses the supported header subset.</summary>
public static class DocumentReader
{
    private static readonly Regex KeyPattern = new("^[A-Za-z_][A-Za-z0-9_-]*$", RegexOptions.CultureInvariant);
    private static readonly Encoding Utf8 = new UTF8Encoding(false, true);

    /// <summary>Reads a document from disk using strict UTF-8.</summary>
    public static Document Read(string path) => Read(path, PhysicalFileSystem.Instance);

    /// <summary>Reads a document through the supplied file-system boundary.</summary>
    internal static Document Read(string path, IFileSystem fileSystem)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        string fullPath = Path.GetFullPath(path);
        byte[] bytes = fileSystem.ReadAllBytes(fullPath);
        try { return Parse(Utf8.GetString(bytes), fullPath); }
        catch (DecoderFallbackException ex)
        {
            throw new RDocsFormatException("Input is not valid UTF-8.", fullPath, inner: ex);
        }
    }

    /// <summary>Parses a document while preserving the body exactly.</summary>
    public static Document Parse(string text, string? sourcePath = null)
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
        bool includeSeen = false;
        int position = 0;
        int lineNumber = 0;

        /* Commits a completed sequence before parsing the next entry. */
        void CompleteSequence()
        {
            if (pendingKey is null) return;
            if (pendingValues.Count == 0)
                throw Error(pendingLine, $"'{pendingKey}' requires at least one sequence item", sourcePath);
            if (pendingKey == "%INCLUDE")
                includes.AddRange(pendingValues);
            else
                metadata.Add(pendingKey, new MetadataValue(true, pendingValues.ToArray()));
            pendingKey = null;
            pendingValues.Clear();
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
            if (line.StartsWith("  - ", StringComparison.Ordinal))
            {
                if (pendingKey is null) throw Error(lineNumber, "unexpected sequence item", sourcePath);
                if (line.Length > 4 && char.IsWhiteSpace(line[4]))
                    throw Error(lineNumber, "expected exactly one space after '-'", sourcePath, 5);
                string item = ParseScalar(line[4..], lineNumber, sourcePath, 5);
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

    /// <summary>Validates and decodes a scalar in the supported YAML subset.</summary>
    internal static string ParseScalar(string value, int line, string? sourcePath, int column)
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

    /// <summary>Creates a format error annotated with the source location.</summary>
    private static RDocsFormatException Error(int line, string message, string? sourcePath, int column = 1) =>
        new(message, sourcePath, line, column);
}
