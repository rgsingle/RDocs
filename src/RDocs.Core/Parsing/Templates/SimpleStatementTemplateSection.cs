namespace RDocs.Core.Parsing.Templates;

/// <summary>
/// Represents a statement that does not own a nested template body.
/// </summary>
public sealed class SimpleStatementTemplateSection : StatementTemplateSection
{
    /// <summary>
    /// Initializes a non-block statement from a parsed header.
    /// </summary>
    internal SimpleStatementTemplateSection(TemplateStatementHeader header)
        : base(header)
    {
    }
}
