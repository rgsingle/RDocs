namespace RDocs;

/// <summary>A parsed template operation and its nested blocks.</summary>
internal sealed record TemplateNode(
    TemplateToken Token, IReadOnlyList<TemplateNode>? Body = null, IReadOnlyList<TemplateBranch>? Branches = null);

/// <summary>A conditional branch; a null condition denotes ELSE.</summary>
internal sealed record TemplateBranch(TemplateToken? Condition, IReadOnlyList<TemplateNode> Body);

/// <summary>Builds a nested template program from validated tokens.</summary>
internal sealed class TemplateProgramParser
{
    private const int MaximumDepth = 128;
    private readonly IReadOnlyList<TemplateToken> tokens;
    private readonly string? path;
    private int position;

    /// <summary>Creates a parser for one source's tokens.</summary>
    public TemplateProgramParser(IReadOnlyList<TemplateToken> tokens, string? path)
    {
        this.tokens = tokens;
        this.path = path;
    }

    /// <summary>Parses the complete program and rejects unmatched block markers.</summary>
    public IReadOnlyList<TemplateNode> Parse()
    {
        IReadOnlyList<TemplateNode> nodes = ParseBody(0);
        if (position != tokens.Count) throw Error(tokens[position], "Unexpected block marker.");
        return nodes;
    }

    // Parse until a branch or closing marker, recursively consuming nested blocks.
    private IReadOnlyList<TemplateNode> ParseBody(int depth)
    {
        var nodes = new List<TemplateNode>();
        while (position < tokens.Count)
        {
            TemplateToken token = tokens[position];
            if (token.Kind is TemplateTokenKind.ElseIf or TemplateTokenKind.Else or TemplateTokenKind.EndIf
                or TemplateTokenKind.EndFor or TemplateTokenKind.EndForeach) break;
            position++;
            if (token.Kind is TemplateTokenKind.If or TemplateTokenKind.IfDefined or TemplateTokenKind.For or TemplateTokenKind.Foreach)
            {
                if (depth >= MaximumDepth) throw Error(token, "Template nesting limit exceeded.");
                if (token.Kind is TemplateTokenKind.If or TemplateTokenKind.IfDefined)
                {
                    var branches = new List<TemplateBranch> { new(token, ParseBody(depth + 1)) };
                    while (position < tokens.Count && tokens[position].Kind == TemplateTokenKind.ElseIf)
                    {
                        TemplateToken condition = tokens[position++];
                        branches.Add(new TemplateBranch(condition, ParseBody(depth + 1)));
                    }
                    if (position < tokens.Count && tokens[position].Kind == TemplateTokenKind.Else)
                    {
                        position++;
                        branches.Add(new TemplateBranch(null, ParseBody(depth + 1)));
                    }
                    RequireEnd(token, TemplateTokenKind.EndIf, "ENDIF");
                    nodes.Add(new TemplateNode(token, Branches: branches));
                }
                else
                {
                    IReadOnlyList<TemplateNode> body = ParseBody(depth + 1);
                    RequireEnd(token, token.Kind == TemplateTokenKind.For ? TemplateTokenKind.EndFor : TemplateTokenKind.EndForeach,
                        token.Kind == TemplateTokenKind.For ? "ENDFOR" : "ENDFOREACH");
                    nodes.Add(new TemplateNode(token, Body: body));
                }
            }
            else nodes.Add(new TemplateNode(token));
        }
        return nodes;
    }

    // Match a closing marker with its opener, including at end of input.
    private void RequireEnd(TemplateToken opening, TemplateTokenKind kind, string name)
    {
        if (position >= tokens.Count) throw Error(opening, $"Missing {name}.");
        if (tokens[position].Kind != kind) throw Error(tokens[position], $"Expected {name}.");
        position++;
    }

    // Report syntax errors at the originating token.
    private RDocsFormatException Error(TemplateToken token, string message) =>
        TemplateParser.Error(path, token.Location, message);
}
