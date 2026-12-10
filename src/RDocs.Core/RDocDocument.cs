using RDocs.Core.Parsing.Yaml;
using System;
using System.IO;
using System.Text;

namespace RDocs.Core;

/// <summary>
/// Represents an immutable parsed RDocs document ready for pre-render processing.
/// </summary>
public sealed class RDocDocument
{
    /// <summary>
    /// Gets the absolute file path supplied when the document was created.
    /// </summary>
    public string FilePath { get; private set; } = string.Empty;

    /// <summary>
    /// Gets the unmodified document text.
    /// </summary>
    public string RawText { get; private set; } = string.Empty;

    /// <summary>
    /// Gets the parsed YAML header and its effective data.
    /// </summary>
    public RDocHeader Header { get; private set; } = null!;

    /// <summary>
    /// Gets the parsed and validated template.
    /// </summary>
    public RDocTemplate Template { get; private set; } = null!;

    /// <summary>
    /// Loads and parses a document from an absolute file path.
    /// </summary>
    public RDocDocument(string filePath) : this(filePath, null)
    {
    }

    /// <summary>Loads a document and records attempted dependencies.</summary>
    internal RDocDocument(string filePath, Action<string>? dependency)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        if (!Path.IsPathRooted(filePath) || !Path.IsPathFullyQualified(filePath))
            throw new DocumentParseException("RDocDocument file paths must be absolute.", new SourceLocation(filePath, 0, 1, 1));

        FilePath = filePath;
        Dependency = dependency;
        dependency?.Invoke(filePath);
        RawText = Encoding.UTF8.GetString(File.ReadAllBytes(filePath));

        var framed = Split(RawText, filePath);

        Header = new RDocHeader(framed.RawYAML, filePath, dependency);
        Header.ResolveAndValidateImports();
        Header.LoadEffectiveData();

        Template = new RDocTemplate(framed.RawTemplate, dependency);
        int templateOffset = RawText.Length - framed.RawTemplate.Length;
        int templateLine = 1;
        foreach (char character in RawText.AsSpan(0, templateOffset))
            if (character == '\n')
                templateLine++;
        Template.SetOrigin(templateOffset, templateLine);
        Template.Parse(filePath);
        Template.Validate();
    }

    /// <summary>Gets the optional dependency observer for nested includes.</summary>
    internal Action<string>? Dependency { get; }

    /// <summary>
    /// Splits raw document text into YAML and template sections.
    /// </summary>
    internal static (string RawYAML, string RawTemplate) Split(string content, string sourceName)
    {
        var line = 1;
        var lineStart = 0;

        while (lineStart <= content.Length)
        {
            var newline = content.IndexOf('\n', lineStart);
            var lineEnd = newline < 0 ? content.Length : newline;
            var lineText = content.AsSpan(lineStart, lineEnd - lineStart).TrimEnd('\r');
            if (lineText.StartsWith("---".AsSpan(), StringComparison.Ordinal))
            {
                var location = new SourceLocation(sourceName, lineStart, line, 1);
                var templateOffset = newline < 0 ? content.Length : lineEnd + 1;
                var template = newline < 0 ? string.Empty : content[templateOffset..];
                var yaml = content[..lineStart];

                if (string.IsNullOrWhiteSpace(yaml))
                {
                    if (line != 1)
                        throw new DocumentParseException("The separator must be the first line when YAML data is omitted.", location);

                    yaml = string.Empty;
                }

                return (yaml, template);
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
