using System;

namespace RDocs.Core.Parsing.Templates;

/// <summary>
/// Represents literal template text.
/// </summary>
public sealed class RawTemplateSection : TemplateSection
{
    /// <summary>
    /// Gets the literal section content.
    /// </summary>
    public string Content { get; }

    /// <summary>
    /// Initializes a raw template section.
    /// </summary>
    public RawTemplateSection(string content, SourceLocation location)
        : base(location)
    {
        Content = content ?? throw new ArgumentNullException(nameof(content));
    }

}
