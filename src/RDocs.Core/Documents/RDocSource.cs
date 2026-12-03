using System;

namespace RDocs.Core.Documents;

/// <summary>
/// Stores the raw and framed sections of an RDocs source document.
/// </summary>
public sealed class RDocSource
{
    /// <summary>
    /// Gets the source path or logical source name.
    /// </summary>
    public string Path { get; }

    /// <summary>
    /// Gets the separator source location.
    /// </summary>
    public SourceLocation Location { get; }

    /// <summary>
    /// Gets the unmodified source content.
    /// </summary>
    public string Content { get; }

    /// <summary>
    /// Gets the raw YAML section.
    /// </summary>
    public string Yaml { get; }

    /// <summary>
    /// Gets the raw template section.
    /// </summary>
    public string Template { get; }

    /// <summary>
    /// Initializes a located import reference without source content.
    /// </summary>
    public RDocSource(string path, SourceLocation location)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        Path = path;
        Location = location;
        Content = string.Empty;
        Yaml = string.Empty;
        Template = string.Empty;
    }

    /// <summary>
    /// Initializes and frames supplied source content into YAML and template sections.
    /// </summary>
    public RDocSource(string content, string sourceName)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceName);

        Path = sourceName;
        Content = content;
        var line = 1;
        var lineStart = 0;

        while (lineStart <= content.Length)
        {
            var newline = content.IndexOf('\n', lineStart);
            var lineEnd = newline < 0 ? content.Length : newline;
            var lineText = content.AsSpan(lineStart, lineEnd - lineStart).TrimEnd('\r');

            if (StartsWithSeparator(lineText, lineStart))
            {
                Location = new SourceLocation(sourceName, lineStart, line, 1);
                Template = GetTemplate(content, lineEnd, newline);

                if (lineStart == 0 && content.Length > 0 && content[0] == '\uFEFF')
                {
                    Yaml = string.Empty;
                    return;
                }

                var yaml = content[..lineStart];
                if (string.IsNullOrWhiteSpace(yaml))
                {
                    if (line != 1)
                        throw new DocumentParseException("The separator must be the first line when YAML data is omitted.", Location);

                    yaml = string.Empty;
                }

                Yaml = yaml;
                return;
            }

            if (newline < 0)
                break;

            lineStart = newline + 1;
            line++;
        }

        throw new DocumentParseException("The document is missing a '---' separator.", new SourceLocation(sourceName, content.Length, line, 1));
    }

    /// <summary>
    /// Determines whether a line starts with the document separator.
    /// </summary>
    private static bool StartsWithSeparator(ReadOnlySpan<char> line, int offset) =>
        line.StartsWith("---".AsSpan(), StringComparison.Ordinal) ||
        offset == 0 && line.StartsWith("\uFEFF---".AsSpan(), StringComparison.Ordinal);

    /// <summary>
    /// Gets the template after a separator line.
    /// </summary>
    private static string GetTemplate(string content, int lineEnd, int newline) =>
        newline < 0 ? string.Empty : content[(lineEnd + 1)..];
}
