using System.Collections.Generic;

namespace RDocs.Core.Parsing.Templates;

/// <summary>
/// Defines the statement keywords supported by the template language.
/// </summary>
internal static class TemplateStatementKeywords
{
    private static readonly HashSet<string> Known =
    [
        "IF",
        "ELSEIF",
        "ELSE",
        "ENDIF",
        "FOR",
        "FOREACH",
        "ENDFOR",
        "INCLUDE",
        "DEFINE",
        "ENDDEFINE",
        "CALL"
    ];
    private static readonly HashSet<string> BlockBoundaries =
    [
        "ELSEIF",
        "ELSE",
        "ENDIF",
        "ENDFOR",
        "ENDDEFINE"
    ];

    /// <summary>
    /// Determines whether a keyword is defined by the template language.
    /// </summary>
    public static bool Contains(string keyword) => Known.Contains(keyword);

    /// <summary>
    /// Determines whether a keyword closes or branches an open block.
    /// </summary>
    public static bool IsBlockBoundary(string keyword) =>
        BlockBoundaries.Contains(keyword);
}
