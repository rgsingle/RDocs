using System;

namespace RDocs.Core.Parsing.Markdown;

/// <summary>
/// Parses the documented Markdown subset into an RDocs-owned syntax tree.
/// </summary>
public sealed partial class MarkdownParser
{
    /// <summary>
    /// Parses source using independent per-call state.
    /// </summary>
    public MarkdownDocument Parse(string source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var state = new ParseState(source);
        return new MarkdownDocument(source, state.ParseBlocks(state.Lines, 0));
    }

}
