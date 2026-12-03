using RDocs.Core.Parsing.Yaml;
using RDocs.Core.Parsing.Templates;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace RDocs.Core.Documents;

/// <summary>
/// Represents an immutable parsed RDocs document ready for pre-render processing.
/// </summary>
public sealed class RDocDocument
{
    private readonly IReadOnlyList<TemplateSection> _sections;

    /// <summary>
    /// Gets the file path or logical source name supplied when the document was created.
    /// </summary>
    public string FilePath { get; }

    /// <summary>
    /// Gets the unmodified document text.
    /// </summary>
    public string RawText { get; }

    /// <summary>
    /// Gets the raw YAML header.
    /// </summary>
    public string Yaml { get; }

    /// <summary>
    /// Gets the raw framed source.
    /// </summary>
    public RDocSource Source { get; }

    /// <summary>
    /// Gets the source name.
    /// </summary>
    public string SourceName => FilePath;

    /// <summary>
    /// Gets the parsed effective data.
    /// </summary>
    public IReadOnlyDictionary<string, object?> Data { get; }

    /// <summary>
    /// Gets the raw template section.
    /// </summary>
    public string Template { get; }

    /// <summary>
    /// Gets the lexically parsed template sections in source order.
    /// </summary>
    public IReadOnlyList<TemplateSection> Sections => _sections;

    /// <summary>
    /// Gets the ordered direct import references.
    /// </summary>
    public IReadOnlyList<RDocSource> Imports { get; }

    /// <summary>
    /// Gets the parsed include directives separately from YAML metadata.
    /// </summary>
    public IReadOnlyList<RDocSource> IncludeDirectives => Imports;

    /// <summary>
    /// Initializes a parsed document from a file path and raw text.
    /// </summary>
    public RDocDocument(string filePath, string rawText)
        : this(filePath, rawText, null)
    {
    }

    /// <summary>
    /// Initializes and optionally preserves a compatibility source object.
    /// </summary>
    private RDocDocument(string filePath, string rawText, RDocSource? source)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentNullException.ThrowIfNull(rawText);

        var framed = Split(rawText, filePath);
        FilePath = filePath;
        RawText = rawText;
        Yaml = framed.Yaml;
        Template = framed.Template;
        Source = source ?? new RDocSource(rawText, filePath);

        var yaml = string.IsNullOrWhiteSpace(Yaml)
            ? new YamlDeserializationResult(new Dictionary<string, object?>(), [])
            : new SimpleYamlDeserializer(Yaml, filePath).Deserialize();
        Data = CreateData(yaml.Data);
        Imports = new ReadOnlyCollection<RDocSource>(new List<RDocSource>(yaml.IncludeDirectives));
        _sections = new TemplateParser().Parse(
            Template,
            filePath,
            framed.TemplateOffset,
            framed.TemplateLine);
    }

    /// <summary>
    /// Initializes a parsed document from a compatibility source object.
    /// </summary>
    public RDocDocument(RDocSource source)
        : this(
            source?.Path ?? throw new ArgumentNullException(nameof(source)),
            source.Content,
            source)
    {
    }

    /// <summary>
    /// Initializes a parsed document with graph-merged data.
    /// </summary>
    private RDocDocument(RDocDocument document, IReadOnlyDictionary<string, object?> data)
    {
        FilePath = document.FilePath;
        RawText = document.RawText;
        Yaml = document.Yaml;
        Source = document.Source;
        Template = document.Template;
        _sections = document.Sections;
        Data = CreateData(data);
        Imports = document.Imports;
    }

    /// <summary>
    /// Returns an immutable document using data merged by an import graph.
    /// </summary>
    internal RDocDocument WithData(IReadOnlyDictionary<string, object?> data) =>
        new(this, data);

    /// <summary>
    /// Copies parsed data into a read-only mapping.
    /// </summary>
    private static ReadOnlyDictionary<string, object?> CreateData(IReadOnlyDictionary<string, object?> data) =>
        new(new Dictionary<string, object?>(data, StringComparer.Ordinal));

    /// <summary>
    /// Splits raw document text into YAML and template sections.
    /// </summary>
    private static (string Yaml, string Template, int TemplateOffset, int TemplateLine) Split(
        string content,
        string sourceName)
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

                return (yaml, template, templateOffset, line + (newline < 0 ? 0 : 1));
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
