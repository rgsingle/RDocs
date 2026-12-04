using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace RDocs.Core.Parsing.Templates;

/// <summary>
/// Represents an IF block and its conditional branches.
/// </summary>
public sealed class IfStatementTemplateSection : BlockStatementTemplateSection
{
    private static readonly HashSet<string> BranchBoundaries =
    [
        "ELSEIF",
        "ELSE",
        "ENDIF"
    ];
    private static readonly HashSet<string> EndBoundary =
    [
        "ENDIF"
    ];
    private IReadOnlyList<TemplateStatementBranch> _elseIfBranches =
        Array.Empty<TemplateStatementBranch>();
    private TemplateStatementBranch? _elseBranch;

    /// <summary>
    /// Initializes an IF statement from a parsed header.
    /// </summary>
    internal IfStatementTemplateSection(TemplateStatementHeader header)
        : base(header)
    {
    }

    /// <inheritdoc />
    public override string ClosingKeyword => "ENDIF";

    /// <summary>
    /// Gets the ordered ELSEIF branches.
    /// </summary>
    public IReadOnlyList<TemplateStatementBranch> ElseIfBranches =>
        _elseIfBranches;

    /// <summary>
    /// Gets the optional ELSE branch.
    /// </summary>
    public TemplateStatementBranch? ElseBranch => _elseBranch;

    /// <summary>
    /// Parses IF bodies and consumes its branches and terminator.
    /// </summary>
    internal override void ParseBody(TemplateParser parser)
    {
        var result = parser.ParseUntil(BranchBoundaries, ClosingKeyword);
        if (result.Boundary is null)
            throw MissingTerminator();

        SetBody(result.Sections);
        var branches = new List<TemplateStatementBranch>();
        var boundary = result.Boundary;
        while (boundary.Keyword == "ELSEIF")
        {
            parser.AdvanceTo(boundary.EndOffset);
            var branchResult = parser.ParseUntil(
                BranchBoundaries,
                ClosingKeyword);
            if (branchResult.Boundary is null)
                throw MissingTerminator();

            branches.Add(new TemplateStatementBranch(
                boundary,
                branchResult.Sections));
            boundary = branchResult.Boundary;
        }

        _elseIfBranches = new ReadOnlyCollection<TemplateStatementBranch>(
            branches);
        if (boundary.Keyword == "ELSE")
        {
            parser.AdvanceTo(boundary.EndOffset);
            var elseResult = parser.ParseUntil(
                EndBoundary,
                ClosingKeyword);
            if (elseResult.Boundary is null)
                throw MissingTerminator();

            _elseBranch = new TemplateStatementBranch(
                boundary,
                elseResult.Sections);
            boundary = elseResult.Boundary;
        }

        CompleteBoundary(parser, boundary);
    }
}
