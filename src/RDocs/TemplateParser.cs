using System.Text.RegularExpressions;

namespace RDocs;

/// <summary>Identifies the supported template token types.</summary>
public enum TemplateTokenKind { Text, Variable, Import, If, ElseIf, Else, EndIf, For, EndFor, Foreach, EndForeach, IfDefined }

/// <summary>Maps a caller variable to a name in an imported template.</summary>
public sealed record ImportArgument(string Source, string Alias);

/// <summary>A parsed template token with its source location.</summary>
public sealed record TemplateToken(
    TemplateTokenKind Kind, string Value, IReadOnlyList<ImportArgument>? Arguments, SourceLocation Location);

/// <summary>Parses template syntax without evaluating it.</summary>
public sealed class TemplateParser
{
    private static readonly Regex ImportPattern = new(
        @"\AIMPORT\s+(?<name>[^\s{}%]+)(?:\s+WITH\s+(?<args>.+))?\z",
        RegexOptions.CultureInvariant | RegexOptions.Singleline);
    private static readonly Regex ArgumentPattern = new(
        @"\A(?<source>[^\s{},%]+)(?:\s+AS\s+(?<alias>[^\s{},%]+))?\z",
        RegexOptions.CultureInvariant);
    internal static readonly Regex VariablePattern = new(@"\A[A-Za-z_][A-Za-z0-9_-]*\z", RegexOptions.CultureInvariant);
    private static readonly Regex ReferencePattern = new(@"\A[A-Za-z_][A-Za-z0-9_-]*(?:\.[A-Za-z_][A-Za-z0-9_-]*)?\z", RegexOptions.CultureInvariant);
    private static readonly Regex LoopPattern = new(
        @"\A(?<variable>[A-Za-z_][A-Za-z0-9_-]*)\s+IN\s+(?<source>\S+)\z",
        RegexOptions.CultureInvariant);
    private static readonly Regex RangePattern = new(@"\A-?[0-9]+\.\.-?[0-9]+\z", RegexOptions.CultureInvariant);

    /// <summary>Parses a body into source-located tokens and validates block nesting.</summary>
    public IReadOnlyList<TemplateToken> Parse(string content, string? sourcePath = null, SourceLocation? start = null) =>
        ParseProgram(content, sourcePath, start).Tokens;

    /// <summary>Parses tokens and their nested program once for evaluation.</summary>
    internal (IReadOnlyList<TemplateToken> Tokens, IReadOnlyList<TemplateNode> Nodes) ParseProgram(
        string content, string? sourcePath, SourceLocation? start)
    {
        var tokens = new List<TemplateToken>();
        foreach (TemplateLexeme lexeme in new TemplateLexer(content, sourcePath, start).Lex())
        {
            if (lexeme.Kind == TemplateLexemeKind.Text)
            {
                tokens.Add(new TemplateToken(TemplateTokenKind.Text, lexeme.Value, null, lexeme.Location));
                continue;
            }
            if (lexeme.Kind == TemplateLexemeKind.Variable)
            {
                if (!ReferencePattern.IsMatch(lexeme.Value)) throw Error(sourcePath, lexeme.Location, "Invalid interpolation.");
                tokens.Add(new TemplateToken(TemplateTokenKind.Variable, lexeme.Value, null, lexeme.Location));
                continue;
            }
            tokens.Add(ParseDirective(lexeme, sourcePath));
        }
        return (tokens, new TemplateProgramParser(tokens, sourcePath).Parse());
    }

    // Validate a directive and retain its operands for the block parser.
    private static TemplateToken ParseDirective(TemplateLexeme lexeme, string? path)
    {
        string expression = lexeme.Value;
        Match import = ImportPattern.Match(expression);
        if (import.Success)
        {
            List<ImportArgument>? arguments = null;
            if (import.Groups["args"].Success)
            {
                arguments = new List<ImportArgument>();
                var aliases = new HashSet<string>(StringComparer.Ordinal);
                foreach (string part in import.Groups["args"].Value.Split(','))
                {
                    Match argument = ArgumentPattern.Match(part.Trim());
                    if (!argument.Success) throw Error(path, lexeme.Location, "Invalid import argument.");
                    string source = argument.Groups["source"].Value;
                    string alias = argument.Groups["alias"].Success ? argument.Groups["alias"].Value : source;
                    if (!ReferencePattern.IsMatch(source) || !VariablePattern.IsMatch(alias))
                        throw Error(path, lexeme.Location, "Import variable names must match the metadata key format.");
                    if (!aliases.Add(alias)) throw Error(path, lexeme.Location, $"Duplicate import alias '{alias}'.");
                    arguments.Add(new ImportArgument(source, alias));
                }
            }
            return new TemplateToken(TemplateTokenKind.Import, import.Groups["name"].Value, arguments, lexeme.Location);
        }
        string[] parts = expression.Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries);
        string command = parts.Length == 0 ? "" : parts[0];
        string operand = parts.Length == 2 ? parts[1].Trim() : "";
        TemplateTokenKind kind = command switch
        {
            "IF" => TemplateTokenKind.If, "IFDEFINED" => TemplateTokenKind.IfDefined, "ELSEIF" => TemplateTokenKind.ElseIf,
            "ELSE" => TemplateTokenKind.Else, "ENDIF" => TemplateTokenKind.EndIf,
            "FOR" => TemplateTokenKind.For, "ENDFOR" => TemplateTokenKind.EndFor,
            "FOREACH" => TemplateTokenKind.Foreach, "ENDFOREACH" => TemplateTokenKind.EndForeach,
            _ => throw Error(path, lexeme.Location, "Invalid or unsupported template directive.")
        };
        if (kind is TemplateTokenKind.If or TemplateTokenKind.IfDefined or TemplateTokenKind.ElseIf)
        {
            if (!ReferencePattern.IsMatch(operand))
                throw Error(path, lexeme.Location, "A condition must be a variable name.");
        }
        else if (kind is TemplateTokenKind.For or TemplateTokenKind.Foreach)
        {
            Match loop = LoopPattern.Match(operand);
            if (!loop.Success || (kind == TemplateTokenKind.For
                ? !RangePattern.IsMatch(loop.Groups["source"].Value)
                : !ReferencePattern.IsMatch(loop.Groups["source"].Value)))
                throw Error(path, lexeme.Location, "Invalid loop syntax.");
            // A loop's arguments encode the bound variable and source for the block parser.
            return new TemplateToken(kind, loop.Groups["source"].Value,
                new[] { new ImportArgument(loop.Groups["variable"].Value, loop.Groups["variable"].Value) }, lexeme.Location);
        }
        else if (operand.Length != 0)
            throw Error(path, lexeme.Location, $"Unexpected argument to {command}.");
        return new TemplateToken(kind, operand, null, lexeme.Location);
    }

    // Construct a source-located syntax diagnostic.
    internal static RDocsFormatException Error(string? path, SourceLocation location, string message) =>
        new(message, path, location.Line, location.Column);
}
