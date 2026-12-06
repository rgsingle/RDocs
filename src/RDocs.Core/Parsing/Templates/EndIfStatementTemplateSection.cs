namespace RDocs.Core.Parsing.Templates;

/// <summary>
/// Represents an ENDIF statement.
/// </summary>
public sealed class EndIfStatementTemplateSection : StatementTemplateSection
{
    /// <summary>
    /// Initializes a conditional terminator.
    /// </summary>
    internal EndIfStatementTemplateSection(RDocTemplate template, string content, int significantStart, string keyword)
        : base(template, content, significantStart, keyword) { }
}
