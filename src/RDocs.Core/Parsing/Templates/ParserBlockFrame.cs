using System.Collections.Generic;

namespace RDocs.Core.Parsing.Templates;

/// <summary>
/// Tracks one open statement block during iterative parsing.
/// </summary>
internal sealed class ParserBlockFrame
{
    /// <summary>
    /// Initializes a parser frame for a non-conditional block.
    /// </summary>
    public ParserBlockFrame(BlockStatementTemplateSection opener)
        : this(opener, null, false)
    {
    }

    /// <summary>
    /// Initializes a parser frame and optional current conditional branch.
    /// </summary>
    public ParserBlockFrame(
        BlockStatementTemplateSection opener,
        IfStatementTemplateSection? lastConditional,
        bool elseSeen)
    {
        Opener = opener;
        LastConditional = lastConditional;
        ElseSeen = elseSeen;
        if (lastConditional is not null)
            Conditions.Add(lastConditional);
    }

    /// <summary>
    /// Gets the opening section for mismatch diagnostics.
    /// </summary>
    public BlockStatementTemplateSection Opener { get; }

    /// <summary>
    /// Gets or sets the current IF or ELSEIF section.
    /// </summary>
    public IfStatementTemplateSection? LastConditional { get; set; }

    /// <summary>
    /// Gets or sets whether this conditional has consumed ELSE.
    /// </summary>
    public bool ElseSeen { get; set; }

    /// <summary>
    /// Gets synthetic branch-exit jumps awaiting the block end target.
    /// </summary>
    public List<JumpTemplateSection> BranchJumps { get; } = [];

    /// <summary>
    /// Gets all IF and ELSEIF sections in this conditional block.
    /// </summary>
    public List<IfStatementTemplateSection> Conditions { get; } = [];
}
