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
    /// Parses the document's data and template sections.
    /// </summary>
    private void Initialize(string filePath, string rawText)
    {
        ValidateImports(filePath, rawText);
        var framed = Split(rawText, filePath);
        FilePath = filePath;
        RawText = rawText;
        Yaml = framed.Yaml;
        Template = framed.Template;
        SeparatorLocation = framed.Location;

        Data = new ReadOnlyDictionary<string, object?>(LoadData(Yaml, filePath));
        _templateSections = new TemplateParser().Parse(
            Template,
            filePath,
            framed.TemplateOffset,
            framed.TemplateLine);
    }

    /// <summary>
    /// Checks the import graph without loading data or parsing templates.
    /// </summary>
    private static void ValidateImports(string filePath, string rawText)
    {
        var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var active = new HashSet<string>(comparer);
        var completed = new HashSet<string>(comparer);
        var stack = new Stack<(string Path, List<(string Path, SourceLocation Location)> Imports, int Index)>();
        var rootPath = Path.GetFullPath(filePath);
        var rootImports = ParseData(Split(rawText, filePath).Yaml, filePath).Imports;
        active.Add(rootPath);
        stack.Push((rootPath, rootImports, 0));

        while (stack.Count > 0)
        {
            var frame = stack.Pop();
            if (frame.Index == frame.Imports.Count)
            {
                active.Remove(frame.Path);
                completed.Add(frame.Path);
                continue;
            }

            var import = frame.Imports[frame.Index];
            stack.Push((frame.Path, frame.Imports, frame.Index + 1));
            var path = ResolveImport(frame.Path, import.Path, import.Location);
            if (active.Contains(path))
                throw new DocumentParseException($"Circular %IMPORT reference to '{path}'.", import.Location);
            if (completed.Contains(path))
                continue;

            var content = ReadImport(path, import.Location);
            var imports = ParseData(Split(content, path).Yaml, path).Imports;
            active.Add(path);
            stack.Push((path, imports, 0));
        }
    }

    /// <summary>
    /// Parses local data and ordered import directives without loading dependencies.
    /// </summary>
    private static (Dictionary<string, object?> Local, List<(string Path, SourceLocation Location)> Imports) ParseData(string yamlText, string filePath)
    {
        var yaml = string.IsNullOrWhiteSpace(yamlText)
            ? new YamlDeserializationResult(new Dictionary<string, object?>(), [])
            : new SimpleYamlDeserializer(yamlText, filePath).Deserialize();
        var local = new Dictionary<string, object?>(yaml.Data, StringComparer.Ordinal);
        var imports = new List<(string Path, SourceLocation Location)>();
        var firstDataOffset = yaml.FirstDataLocation?.Offset ?? int.MaxValue;

        foreach (var directive in yaml.Directives)
        {
            if (!string.Equals(directive.Name, "%IMPORT", StringComparison.Ordinal))
            {
                firstDataOffset = Math.Min(firstDataOffset, directive.Location.Offset);
                if (!local.TryAdd(directive.Name, directive.Value))
                    throw new DocumentParseException($"Duplicate YAML mapping key '{directive.Name}'.", directive.Location);
                continue;
            }

            if (directive.Location.Offset > firstDataOffset)
                throw new DocumentParseException("%IMPORT directives must precede all YAML data.", directive.Location);
            if (directive.Value is not List<object?> paths || paths.Count == 0)
                throw new DocumentParseException("%IMPORT must contain a non-empty sequence of relative paths.", directive.ValueLocation);
            for (var index = 0; index < paths.Count; index++)
            {
                var location = directive.ItemLocations[index];
                if (paths[index] is not string path || string.IsNullOrWhiteSpace(path))
                    throw new DocumentParseException("Each %IMPORT entry must be a non-empty string path.", location);
                imports.Add((path, location));
            }
        }

        return (local, imports);
    }

    /// <summary>
    /// Loads imported data in order before applying local values.
    /// </summary>
    private static Dictionary<string, object?> LoadData(string yamlText, string filePath)
    {
        var (local, imports) = ParseData(yamlText, filePath);
        var data = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var import in imports)
        {
            var path = ResolveImport(filePath, import.Path, import.Location);
            var content = ReadImport(path, import.Location);
            var importedYaml = Split(content, path).Yaml;
            foreach (var entry in LoadData(importedYaml, path))
                data[entry.Key] = entry.Value;
        }

        foreach (var entry in local)
            data[entry.Key] = entry.Value;
        return data;
    }

    /// <summary>
    /// Reads an import and locates file access failures at its declaration.
    /// </summary>
    private static string ReadImport(string path, SourceLocation location)
    {
        try
        {
            return File.ReadAllText(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new DocumentParseException($"Unable to read imported document '{path}'.", location, exception);
        }
    }

    /// <summary>
    /// Resolves an import relative to its declaring document.
    /// </summary>
    private static string ResolveImport(string filePath, string path, SourceLocation location)
    {
        if (Path.IsPathRooted(path))
            throw new DocumentParseException("%IMPORT paths must be relative.", location);
        try
        {
            return Path.GetFullPath(Path.Combine(Path.GetDirectoryName(filePath)!, path));
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new DocumentParseException($"Invalid %IMPORT path '{path}'.", location, exception);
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
