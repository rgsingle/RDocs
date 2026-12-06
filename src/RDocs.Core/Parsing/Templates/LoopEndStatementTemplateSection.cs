namespace RDocs.Core.Parsing.Templates;

/// <summary>
/// Represents an ENDFOR statement.
/// </summary>
public sealed class LoopEndStatementTemplateSection : StatementTemplateSection
{
    /// <summary>
    /// Initializes a loop terminator.
    /// </summary>
    internal LoopEndStatementTemplateSection(
        RDocTemplate template,
        string content,
        int significantStart,
        string keyword
    )
        : base(template, content, significantStart, keyword) { }
}
