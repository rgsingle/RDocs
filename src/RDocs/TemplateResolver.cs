using System.Text;

namespace RDocs;

/// <summary>An included template and its case-sensitive registration name.</summary>
public sealed record Template(string Name, string Path, string Content, SourceLocation? BodyLocation = null,
    IReadOnlyDictionary<string, MetadataValue>? Defaults = null);

/// <summary>Resolves and reads templates relative to the declaring document.</summary>
public sealed class TemplateResolver
{
    private static readonly Encoding Utf8 = new UTF8Encoding(false, true);
    private readonly IFileSystem fileSystem;
    private readonly DocumentReader reader;

    /// <summary>Creates a resolver using the physical file system.</summary>
    public TemplateResolver() : this(PhysicalFileSystem.Instance) { }

    /// <summary>Creates a resolver using the supplied file-system boundary.</summary>
    internal TemplateResolver(IFileSystem fileSystem)
    {
        this.fileSystem = fileSystem ?? throw new ArgumentNullException(nameof(fileSystem));
        reader = new DocumentReader(fileSystem, new YamlParser());
    }

    /// <summary>Loads included files and registers their named definitions.</summary>
    public IReadOnlyDictionary<string, Template> Resolve(string documentPath, Document document) =>
        Resolve(documentPath, document, out _);

    /// <summary>Resolves definitions and records every included file for output protection.</summary>
    internal IReadOnlyDictionary<string, Template> Resolve(
        string documentPath, Document document, out IReadOnlyList<string> includedPaths)
    {
        ArgumentNullException.ThrowIfNull(documentPath);
        if (documentPath.Length == 0)
            throw new ArgumentException("The value cannot be an empty string.", nameof(documentPath));
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(fileSystem);
        var templates = new Dictionary<string, Template>(StringComparer.Ordinal);
        var paths = new List<string>();
        var active = new HashSet<string>(OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
            ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        ResolveIncludes(Path.GetFullPath(documentPath), document, templates, paths, active);
        includedPaths = paths;
        return templates;
    }

    /// <summary>Resolves includes relative to each declaring document and detects include cycles.</summary>
    private void ResolveIncludes(string documentPath, Document document,
        Dictionary<string, Template> templates, List<string> paths, HashSet<string> active)
    {
        string canonicalPath = fileSystem.ResolveSymbolicLinks(documentPath);
        if (!active.Add(canonicalPath))
            throw new RDocsFormatException("Include cycle detected.", documentPath);
        string directory = Path.GetDirectoryName(documentPath)!;
        for (int i = 0; i < document.Includes.Count; i++)
        {
            string include = document.Includes[i];
            SourceLocation? location = document.IncludeLocations is not null && i < document.IncludeLocations.Count
                ? document.IncludeLocations[i] : null;
            if (string.IsNullOrWhiteSpace(include) || Path.IsPathRooted(include) ||
                include.StartsWith('/') || include.StartsWith('\\') ||
                (include.Length >= 2 && (include[0] is >= 'A' and <= 'Z' or >= 'a' and <= 'z') && include[1] == ':'))
            {
                throw new RDocsFormatException($"Include path must be relative: '{include}'.",
                    Path.GetFullPath(documentPath), location?.Line, location?.Column);
            }
            string path = Path.GetFullPath(include, directory);
            string extension = Path.GetExtension(path);
            bool isDocument = string.Equals(extension, ".rdoc", StringComparison.OrdinalIgnoreCase);
            if (!isDocument && !string.Equals(extension, ".html", StringComparison.OrdinalIgnoreCase))
            {
                throw new RDocsFormatException($"Template file must have an .html extension or .rdoc extension: '{include}'.",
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
            paths.Add(path);
            if (isDocument)
            {
                Document included = reader.Parse(content, path);
                ResolveIncludes(path, included, templates, paths, active);
                ReadDefinitions(path, included.Body, templates, included.Metadata, included.BodyLocation,
                    included.Includes.Count > 0);
            }
            else
                ReadDefinitions(path, content, templates, null, null, false);
        }
        active.Remove(canonicalPath);
    }

    // Locate definition boundaries without interpreting the templates' bodies.
    private static void ReadDefinitions(string path, string content, Dictionary<string, Template> templates,
        IReadOnlyDictionary<string, MetadataValue>? defaults, SourceLocation? start, bool allowEmpty)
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
                    throw Error(path, content, position, "Text outside a template definition.", start);
                break;
            }
            if (name is null && !string.IsNullOrWhiteSpace(content[position..next]))
                throw Error(path, content, position, "Text outside a template definition.", start);
            if (next == comment)
            {
                int commentEnd = content.IndexOf("#}", next + 2, StringComparison.Ordinal);
                if (commentEnd < 0) throw Error(path, content, next, "Unterminated template comment.", start);
                int nestedComment = content.IndexOf("{#", next + 2, StringComparison.Ordinal);
                if (nestedComment >= 0 && nestedComment < commentEnd)
                    throw Error(path, content, nestedComment, "Nested template comments are not supported.", start);
                position = commentEnd + 2;
                continue;
            }

            int tagEnd = content.IndexOf("%}", next + 2, StringComparison.Ordinal);
            if (tagEnd < 0) throw Error(path, content, next, "Unterminated template tag.", start);
            string[] parts = content[(next + 2)..tagEnd].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            string command = parts.Length == 0 ? "" : parts[0];
            if (command == "DEFINE")
            {
                if (name is not null) throw Error(path, content, next, "Nested template definition.", start);
                if (parts.Length != 2 || parts[1].IndexOfAny(new[] { '{', '}', '%' }) >= 0)
                    throw Error(path, content, next, "Invalid template definition.", start);
                name = parts[1];
                definitionStart = next;
                bodyStart = tagEnd + 2;
            }
            else if (command == "ENDDEFINE")
            {
                if (name is null || parts.Length != 1)
                    throw Error(path, content, next, "Unexpected ENDDEFINE.", start);
                if (!templates.TryAdd(name, new Template(name, path, content[bodyStart..next], Location(content, bodyStart, start), defaults)))
                    throw Error(path, content, definitionStart, $"Duplicate template name: '{name}'.", start);
                definitions++;
                name = null;
            }
            else if (name is null)
                throw Error(path, content, next, "Unexpected template tag outside a definition.", start);
            position = tagEnd + 2;
        }
        if (name is not null) throw Error(path, content, definitionStart, $"Unterminated template definition '{name}'.", start);
        if (definitions == 0 && !allowEmpty) throw Error(path, content, 0, "Included file contains no template definitions.", start);
    }

    // Compute a one-based location from a character offset.
    private static RDocsFormatException Error(string path, string content, int offset, string message, SourceLocation? start = null)
    {
        SourceLocation location = Location(content, offset, start);
        return new RDocsFormatException(message, path, location.Line, location.Column);
    }

    // Locate the start of a definition body or an error.
    private static SourceLocation Location(string content, int offset, SourceLocation? start = null)
    {
        int line = start?.Line ?? 1, column = start?.Column ?? 1;
        for (int i = 0; i < offset; i++)
        {
            if (content[i] == '\n') { line++; column = 1; }
            else column++;
        }
        return new SourceLocation(line, column);
    }
}
