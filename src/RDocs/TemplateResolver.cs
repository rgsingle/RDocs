using System.Text;

namespace RDocs;

/// <summary>An included template and its case-sensitive registration name.</summary>
public sealed record Template(string Name, string Path, string Content, SourceLocation? BodyLocation = null);

/// <summary>Resolves and reads templates relative to the declaring document.</summary>
public static class TemplateResolver
{
    private static readonly Encoding Utf8 = new UTF8Encoding(false, true);

    /// <summary>Loads included files and registers their named definitions.</summary>
    public static IReadOnlyDictionary<string, Template> Resolve(string documentPath, Document document) =>
        Resolve(documentPath, document, PhysicalFileSystem.Instance);

    /// <summary>Loads included files through the supplied file-system boundary.</summary>
    internal static IReadOnlyDictionary<string, Template> Resolve(
        string documentPath, Document document, IFileSystem fileSystem)
    {
        ArgumentException.ThrowIfNullOrEmpty(documentPath);
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(fileSystem);
        string directory = Path.GetDirectoryName(Path.GetFullPath(documentPath))!;
        var templates = new Dictionary<string, Template>(StringComparer.Ordinal);
        for (int i = 0; i < document.Includes.Count; i++)
        {
            string include = document.Includes[i];
            SourceLocation? location = document.IncludeLocations is not null && i < document.IncludeLocations.Count
                ? document.IncludeLocations[i] : null;
            if (string.IsNullOrWhiteSpace(include) || Path.IsPathRooted(include) ||
                include.StartsWith('/') || include.StartsWith('\\') ||
                (include.Length >= 2 && char.IsAsciiLetter(include[0]) && include[1] == ':'))
            {
                throw new RDocsFormatException($"Include path must be relative: '{include}'.",
                    Path.GetFullPath(documentPath), location?.Line, location?.Column);
            }
            string path = Path.GetFullPath(include, directory);
            if (!string.Equals(Path.GetExtension(path), ".html", StringComparison.OrdinalIgnoreCase))
            {
                throw new RDocsFormatException($"Template file must have an .html extension: '{include}'.",
                    Path.GetFullPath(documentPath), location?.Line, location?.Column);
            }
            byte[] bytes;
            try { bytes = fileSystem.ReadAllBytes(path); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                throw new RDocsFormatException($"Cannot read included template '{include}' (resolved to '{path}'): {ex.Message}",
                    Path.GetFullPath(documentPath), location?.Line, location?.Column, ex);
            }
            string content;
            try { content = Utf8.GetString(bytes); }
            catch (DecoderFallbackException ex)
            {
                throw new RDocsFormatException("Template is not valid UTF-8.", path, inner: ex);
            }
            if (content.StartsWith('\uFEFF')) content = content[1..];
            ReadDefinitions(path, content, templates);
        }
        return templates;
    }

    // Locate definition boundaries without interpreting the templates' bodies.
    private static void ReadDefinitions(string path, string content, Dictionary<string, Template> templates)
    {
        int position = 0;
        int bodyStart = 0;
        int definitionStart = 0;
        int definitions = 0;
        string? name = null;
        while (position < content.Length)
        {
            int tag = content.IndexOf("{%", position, StringComparison.Ordinal);
            int comment = content.IndexOf("{#", position, StringComparison.Ordinal);
            int next = tag < 0 ? comment : comment < 0 ? tag : Math.Min(tag, comment);
            if (next < 0)
            {
                if (name is null && !string.IsNullOrWhiteSpace(content[position..]))
                    throw Error(path, content, position, "Text outside a template definition.");
                break;
            }
            if (name is null && !string.IsNullOrWhiteSpace(content[position..next]))
                throw Error(path, content, position, "Text outside a template definition.");
            if (next == comment)
            {
                int commentEnd = content.IndexOf("#}", next + 2, StringComparison.Ordinal);
                if (commentEnd < 0) throw Error(path, content, next, "Unterminated template comment.");
                int nestedComment = content.IndexOf("{#", next + 2, StringComparison.Ordinal);
                if (nestedComment >= 0 && nestedComment < commentEnd)
                    throw Error(path, content, nestedComment, "Nested template comments are not supported.");
                position = commentEnd + 2;
                continue;
            }

            int tagEnd = content.IndexOf("%}", next + 2, StringComparison.Ordinal);
            if (tagEnd < 0) throw Error(path, content, next, "Unterminated template tag.");
            string[] parts = content[(next + 2)..tagEnd].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            string command = parts.Length == 0 ? "" : parts[0];
            if (command == "DEFINE")
            {
                if (name is not null) throw Error(path, content, next, "Nested template definition.");
                if (parts.Length != 2 || parts[1].IndexOfAny(new[] { '{', '}', '%' }) >= 0)
                    throw Error(path, content, next, "Invalid template definition.");
                name = parts[1];
                definitionStart = next;
                bodyStart = tagEnd + 2;
            }
            else if (command == "ENDDEFINE")
            {
                if (name is null || parts.Length != 1)
                    throw Error(path, content, next, "Unexpected ENDDEFINE.");
                if (!templates.TryAdd(name, new Template(name, path, content[bodyStart..next], Location(content, bodyStart))))
                    throw Error(path, content, definitionStart, $"Duplicate template name: '{name}'.");
                definitions++;
                name = null;
            }
            else if (name is null)
                throw Error(path, content, next, "Unexpected template tag outside a definition.");
            position = tagEnd + 2;
        }
        if (name is not null) throw Error(path, content, definitionStart, $"Unterminated template definition '{name}'.");
        if (definitions == 0) throw Error(path, content, 0, "Included file contains no template definitions.");
    }

    // Compute a one-based location from a character offset.
    private static RDocsFormatException Error(string path, string content, int offset, string message)
    {
        SourceLocation location = Location(content, offset);
        return new RDocsFormatException(message, path, location.Line, location.Column);
    }

    // Locate the start of a definition body or an error.
    private static SourceLocation Location(string content, int offset)
    {
        int line = 1, column = 1;
        for (int i = 0; i < offset; i++)
        {
            if (content[i] == '\n') { line++; column = 1; }
            else column++;
        }
        return new SourceLocation(line, column);
    }
}
