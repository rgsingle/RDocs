namespace RDocs.Core.Parsing.Templates;


/// <summary>
/// Provides a common source location for a lexically parsed template section.
/// </summary>
public abstract class TemplateSection
{
    /// <summary>
    /// Gets the section content location in the original RDocs source.
    /// </summary>
    public SourceLocation Location { get; }

    /// <summary>
    /// Initializes a located template section.
    /// </summary>
    protected TemplateSection(SourceLocation location)
    {
        Location = location;
    }

    /// <summary>
    /// Gets the immutable section index assigned by flat parsing.
    /// </summary>
    public int Index { get; internal set; } = -1;

}
