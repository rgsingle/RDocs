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
    /// Gets the absolute file path supplied when the document was created.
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
    /// Initializes a parsed document from an absolute file path and supplied raw text.
    /// </summary>
    public RDocDocument(string filePath, string rawText)
    {
        ValidateAbsolutePath(filePath);
        ArgumentNullException.ThrowIfNull(rawText);

        Initialize(filePath, rawText);
    }

    /// <summary>
    /// Loads and parses a document from an absolute file path.
    /// </summary>
    public RDocDocument(string filePath)
    {
        ValidateAbsolutePath(filePath);

        Initialize(filePath, File.ReadAllText(filePath));
    }

    /// <summary>
    /// Parses sections and eagerly constructs direct imported documents.
    /// </summary>
    private void Initialize(string filePath, string rawText)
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
        var data = new Dictionary<string, object?>(yaml.Data, StringComparer.Ordinal);
        var declarations = new List<(string Path, SourceLocation Location)>();
        foreach (var directive in yaml.Directives)
        {
            if (!string.Equals(directive.Name, "%IMPORT", StringComparison.Ordinal))
            {
                if (!data.TryAdd(directive.Name, directive.Value))
                    throw new DocumentParseException($"Duplicate YAML mapping key '{directive.Name}'.", directive.Location);
                continue;
            }

            if (directive.Value is not List<object?> paths)
                throw new DocumentParseException("%IMPORT must contain a YAML sequence of relative paths.", directive.ValueLocation);

            if (paths.Count == 0)
                throw new DocumentParseException("%IMPORT must contain at least one relative path.", directive.Location);

            for (var index = 0; index < paths.Count; index++)
            {
                var location = directive.ItemLocations[index];
                if (paths[index] is not string path || string.IsNullOrWhiteSpace(path))
                    throw new DocumentParseException("Each %IMPORT entry must be a non-empty string path.", location);

                declarations.Add((path, location));
            }
        }

        Data = new ReadOnlyDictionary<string, object?>(data);
        var imports = new List<RDocDocument>();
        foreach (var import in declarations)
        {
            var importedPath = ResolveImport(filePath, import.Path, import.Location);
            try
            {
                imports.Add(new RDocDocument(importedPath));
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException or
                ArgumentException or NotSupportedException)
            {
                throw new DocumentParseException(
                    $"Unable to read imported document '{importedPath}'.",
                    import.Location,
                    exception);
            }
        }

        Imports = new ReadOnlyCollection<RDocDocument>(imports);
        _templateSections = new TemplateParser().Parse(
            Template,
            filePath,
            framed.TemplateOffset,
            framed.TemplateLine);
    }

    /// <summary>
    /// Resolves a relative import path against its containing document.
    /// </summary>
    private static string ResolveImport(string importingPath, string path, SourceLocation location)
    {
        if (Path.IsPathRooted(path))
            throw new DocumentParseException("%IMPORT paths must be relative.", location);

        try
        {
            var directory = Path.GetDirectoryName(importingPath) ?? Directory.GetCurrentDirectory();
            return Path.GetFullPath(Path.Combine(directory, path));
        }
        catch (Exception exception) when (
            exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new DocumentParseException(
                $"Invalid %IMPORT path '{path}'.",
                location,
                exception);
        }
    }

    /// <summary>
    /// Validates an absolute document path and reports relative paths as source-located parse errors.
    /// </summary>
    private static void ValidateAbsolutePath(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        if (!Path.IsPathRooted(filePath) || !Path.IsPathFullyQualified(filePath))
            throw new DocumentParseException(
                "RDocDocument file paths must be absolute.",
                new SourceLocation(filePath, 0, 1, 1));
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
}
