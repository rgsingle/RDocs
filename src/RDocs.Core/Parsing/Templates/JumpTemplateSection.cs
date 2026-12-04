namespace RDocs.Core.Parsing.Templates;

/// <summary>
/// Represents an internal unconditional branch in the flat section list.
/// </summary>
internal sealed class JumpTemplateSection : TemplateSection
{
    /// <summary>
    /// Initializes an unresolved synthetic branch jump.
    /// </summary>
    public JumpTemplateSection(SourceLocation location)
        : base(location)
    {
    }

    /// <summary>
    /// Gets or sets the linked target section index.
    /// </summary>
    public int Target { get; set; } = -1;
}
