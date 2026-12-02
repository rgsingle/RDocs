using System.Text;

namespace RDocs;

/// <summary>One source and explicit destination in a build manifest.</summary>
internal sealed record BuildEntry(string Source, string Output);

/// <summary>Reads the deliberately small YAML subset supported by build manifests.</summary>
internal static class BuildManifest
{
    /// <summary>Reads and validates a UTF-8 manifest and resolves its paths.</summary>
    internal static IReadOnlyList<BuildEntry> Read(string path)
    {
        string fullPath = Path.GetFullPath(path);
        string text;
        try { text = new UTF8Encoding(false, true).GetString(File.ReadAllBytes(fullPath)); }
        catch (DecoderFallbackException ex)
        {
            throw new RDocsFormatException("Manifest is not valid UTF-8.", fullPath, inner: ex);
        }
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
    private static string ResolvePath(string value, string directory, string manifest, int line, int column)
    {
        string path = DocumentReader.ParseScalar(value, line, manifest, column);
        if (string.IsNullOrWhiteSpace(path) || Path.IsPathRooted(path) ||
            path.StartsWith('/') || path.StartsWith('\\') ||
            (path.Length >= 2 && char.IsAsciiLetter(path[0]) && path[1] == ':'))
            throw new RDocsFormatException("Manifest paths must be nonempty and relative.", manifest, line, column);
        return Path.GetFullPath(path, directory);
    }
}
