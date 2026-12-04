using RDocs.Core.Parsing.Yaml;
using RDocs.Core.Parsing.Templates;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;

namespace RDocs.Core;

/// <summary>
/// Represents an immutable parsed RDocs document ready for pre-render processing.
/// </summary>
public sealed class RDocDocument
{
    private IReadOnlyList<TemplateSection> _templateSections = Array.Empty<TemplateSection>();

    /// <summary>
    /// Gets the file path or logical source name supplied when the document was created.
    /// </summary>
    public string FilePath { get; private set; } = string.Empty;

    /// <summary>
    /// Gets the unmodified document text.
    /// </summary>
    public string RawText { get; private set; } = string.Empty;

    /// <summary>
    /// Gets the raw YAML header.
    /// </summary>
    public string Yaml { get; private set; } = string.Empty;

    /// <summary>
    /// Gets the document separator location.
    /// </summary>
    public SourceLocation SeparatorLocation { get; private set; }

    /// <summary>
    /// Gets the parsed effective data.
    /// </summary>
    public IReadOnlyDictionary<string, object?> Data { get; private set; } =
        new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>());

    /// <summary>
    /// Gets the raw template section.
    /// </summary>
    public string Template { get; private set; } = string.Empty;

    /// <summary>
    /// Gets the lexically parsed template sections in source order.
    /// </summary>
    public IReadOnlyList<TemplateSection> TemplateSections => _templateSections;

    /// <summary>
    /// Gets the ordered direct import references.
    /// </summary>
    public IReadOnlyList<RDocDocument> Imports { get; private set; } =
        Array.Empty<RDocDocument>();

    /// <summary>
    /// Initializes a parsed document from a file path and raw text.
    /// </summary>
    public RDocDocument(string filePath, string rawText)
        : this(filePath, rawText, [])
    {
    }

    /// <summary>
    /// Initializes an imported child using the parent's active path chain.
    /// </summary>
    private RDocDocument(string filePath, string rawText, List<string> activePaths)
    {
        Construct(filePath, rawText, activePaths);
    }

    /// <summary>
    /// Constructs a document while checking only the current recursive import path.
    /// </summary>
    private void Construct(string filePath, string rawText, List<string> activePaths)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentNullException.ThrowIfNull(rawText);

        var canonicalPath = GetCanonicalPath(filePath, new SourceLocation(filePath, 0, 1, 1));
        activePaths.Add(canonicalPath);
        try
        {
            Initialize(filePath, rawText, canonicalPath, activePaths);
        }
        finally
        {
            activePaths.RemoveAt(activePaths.Count - 1);
        }
    }

    /// <summary>
    /// Loads and constructs a document graph from a file path.
    /// </summary>
    public static RDocDocument Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var location = new SourceLocation(path, 0, 1, 1);
        var canonicalPath = GetCanonicalPath(path, location);
        var content = ReadDocument(canonicalPath, path, null);
        return new RDocDocument(path, content);
    }

    /// <summary>
    /// Parses sections and eagerly constructs direct imported documents.
    /// </summary>
    private void Initialize(
        string filePath,
        string rawText,
        string canonicalPath,
        List<string> activePaths)
    {
        var framed = Split(rawText, filePath);
        FilePath = filePath;
        RawText = rawText;
        Yaml = framed.Yaml;
        Template = framed.Template;
        SeparatorLocation = framed.Location;

        var yaml = string.IsNullOrWhiteSpace(Yaml)
            ? new YamlDeserializationResult(new Dictionary<string, object?>(), [])
            : new SimpleYamlDeserializer(Yaml, filePath).Deserialize();
        Data = CreateData(yaml.Data);
        var imports = new List<RDocDocument>();
        foreach (var import in yaml.Imports)
        {
            var importedPath = ResolveImport(canonicalPath, import);
            var cycleIndex = activePaths.FindIndex(path => PathComparer.Equals(path, importedPath));
            if (cycleIndex >= 0)
            {
                var cycle = activePaths.GetRange(cycleIndex, activePaths.Count - cycleIndex);
                cycle.Add(importedPath);
                throw new DocumentParseException(
                    $"Import cycle detected: {string.Join(" -> ", cycle)}.",
                    import.Location);
            }

            var content = ReadDocument(importedPath, importedPath, import.Location);
            imports.Add(ConstructChild(importedPath, content, activePaths));
        }

        Imports = new ReadOnlyCollection<RDocDocument>(imports);
        _templateSections = new TemplateParser().Parse(
            Template,
            filePath,
            framed.TemplateOffset,
            framed.TemplateLine);
    }

    /// <summary>
    /// Constructs an imported child with the current active path chain.
    /// </summary>
    private static RDocDocument ConstructChild(
        string filePath,
        string rawText,
        List<string> activePaths)
    {
        return new RDocDocument(filePath, rawText, activePaths);
    }

    /// <summary>
    /// Copies parsed data into a read-only mapping.
    /// </summary>
    private static ReadOnlyDictionary<string, object?> CreateData(IReadOnlyDictionary<string, object?> data) =>
        new(new Dictionary<string, object?>(data, StringComparer.Ordinal));

    /// <summary>
    /// Resolves a relative import path against its containing document.
    /// </summary>
    private static string ResolveImport(string importingPath, RDocImport import)
    {
        if (Path.IsPathRooted(import.FilePath))
            throw new DocumentParseException("%IMPORT paths must be relative.", import.Location);

        try
        {
            var directory = Path.GetDirectoryName(importingPath) ?? Directory.GetCurrentDirectory();
            return Path.GetFullPath(Path.Combine(directory, import.FilePath));
        }
        catch (Exception exception) when (
            exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new DocumentParseException(
                $"Invalid %IMPORT path '{import.FilePath}'.",
                import.Location,
                exception);
        }
    }

    /// <summary>
    /// Reads a document while retaining source-located I/O diagnostics.
    /// </summary>
    private static string ReadDocument(
        string canonicalPath,
        string displayName,
        SourceLocation? referenceLocation)
    {
        try
        {
            return File.ReadAllText(canonicalPath);
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or
            ArgumentException or NotSupportedException)
        {
            var location = referenceLocation ?? new SourceLocation(displayName, 0, 1, 1);
            throw new DocumentParseException(
                $"Unable to read imported document '{canonicalPath}'.",
                location,
                exception);
        }
    }

    /// <summary>
    /// Converts a document path into the graph's canonical identity.
    /// </summary>
    private static string GetCanonicalPath(string path, SourceLocation location)
    {
        try
        {
            return Path.GetFullPath(path);
        }
        catch (Exception exception) when (
            exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new DocumentParseException(
                $"Invalid document path '{path}'.",
                location,
                exception);
        }
    }

    /// <summary>
    /// Splits raw document text into YAML and template sections.
    /// </summary>
    private static (string Yaml, string Template, int TemplateOffset, int TemplateLine, SourceLocation Location) Split(string content, string sourceName)
    {
        var line = 1;
        var lineStart = 0;

        while (lineStart <= content.Length)
        {
            var newline = content.IndexOf('\n', lineStart);
            var lineEnd = newline < 0 ? content.Length : newline;
            var lineText = content.AsSpan(lineStart, lineEnd - lineStart).TrimEnd('\r');
            var hasBom = lineStart == 0 && lineText.StartsWith("\uFEFF".AsSpan(), StringComparison.Ordinal);
            var candidate = hasBom ? lineText[1..] : lineText;

            if (candidate.StartsWith("---".AsSpan(), StringComparison.Ordinal))
            {
                var location = new SourceLocation(sourceName, lineStart + (hasBom ? 1 : 0), line, hasBom ? 2 : 1);
                var templateOffset = newline < 0 ? content.Length : lineEnd + 1;
                var template = newline < 0 ? string.Empty : content[templateOffset..];
                var yaml = content[..lineStart];

                if (string.IsNullOrWhiteSpace(yaml))
                {
                    if (line != 1)
                        throw new DocumentParseException("The separator must be the first line when YAML data is omitted.", location);

                    yaml = string.Empty;
                }

                return (
                    yaml,
                    template,
                    templateOffset,
                    line + (newline < 0 ? 0 : 1),
                    location);
            }

            if (newline < 0)
                break;

            lineStart = newline + 1;
            line++;
        }

        throw new DocumentParseException(
            "The document is missing a '---' separator.",
            new SourceLocation(sourceName, content.Length, line, 1));
    }

    /// <summary>
    /// Gets the comparer appropriate for canonical file-system paths.
    /// </summary>
    private static StringComparer PathComparer =>
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
}
