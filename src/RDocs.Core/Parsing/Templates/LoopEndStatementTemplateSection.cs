namespace RDocs.Core.Parsing.Templates;

/// <summary>
/// Represents a parsed FOR/FOREACH terminator linked to its opener.
/// </summary>
public sealed class LoopEndStatementTemplateSection
    : StatementTemplateSection
{
    /// <summary>
    /// Initializes a loop terminator from its parsed header.
    /// </summary>
    internal LoopEndStatementTemplateSection(
        TemplateStatementHeader header,
        BlockStatementTemplateSection opener)
        : base(header)
    {
        Opener = opener;
    }

    /// <summary>
    /// Gets the linked loop opener.
    /// </summary>
    internal BlockStatementTemplateSection Opener { get; }
}
