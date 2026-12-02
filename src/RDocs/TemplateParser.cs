using System.Text.RegularExpressions;

namespace RDocs;

/// <summary>Identifies the supported template token types.</summary>
public enum TemplateTokenKind { Text, Variable, Import }

/// <summary>Maps a caller variable to a name in an imported template.</summary>
public sealed record ImportArgument(string Source, string Alias);

/// <summary>A parsed template token with its source location.</summary>
public sealed record TemplateToken(
    TemplateTokenKind Kind, string Value, IReadOnlyList<ImportArgument>? Arguments, SourceLocation Location);

/// <summary>Parses comments, interpolation, and import directives without evaluating them.</summary>
public static class TemplateParser
{
    private static readonly Regex ImportPattern = new(
        @"\AIMPORT\s+(?<name>[^\s{}%]+)(?:\s+WITH\s+(?<args>.+))?\z",
        RegexOptions.CultureInvariant | RegexOptions.Singleline);
    private static readonly Regex ArgumentPattern = new(
        @"\A(?<source>[^\s{},%]+)(?:\s+AS\s+(?<alias>[^\s{},%]+))?\z",
        RegexOptions.CultureInvariant);
    private static readonly Regex VariablePattern = new(@"\A[A-Za-z_][A-Za-z0-9_-]*\z", RegexOptions.CultureInvariant);

    /// <summary>Parses a body or definition into source-located tokens.</summary>
    public static IReadOnlyList<TemplateToken> Parse(string content, string? sourcePath = null, SourceLocation? start = null)
    {
        ArgumentNullException.ThrowIfNull(content);
        start ??= new SourceLocation(1, 1);
        var lineStarts = new List<int> { 0 };
        for (int i = 0; i < content.Length; i++)
            if (content[i] == '\n') lineStarts.Add(i + 1);
        var tokens = new List<TemplateToken>();
        int position = 0;
        while (position < content.Length)
        {
            int next = position;
            while (next + 1 < content.Length &&
                   (content[next] != '{' || content[next + 1] is not ('%' or '{' or '#')))
                next++;
            if (next + 1 >= content.Length) next = content.Length;
            if (next > position)
                tokens.Add(new TemplateToken(TemplateTokenKind.Text, content[position..next], null, Locate(lineStarts, position, start)));
            if (next == content.Length) break;
            SourceLocation location = Locate(lineStarts, next, start);
            bool isVariable = content[next + 1] == '{';
            if (content[next + 1] == '#')
            {
                int end = content.IndexOf("#}", next + 2, StringComparison.Ordinal);
                if (end < 0) throw Error(sourcePath, location, "Unterminated template comment.");
                int nested = content.IndexOf("{#", next + 2, StringComparison.Ordinal);
                if (nested >= 0 && nested < end)
                    throw Error(sourcePath, Locate(lineStarts, nested, start), "Nested template comments are not supported.");
                position = end + 2;
                continue;
            }
            string closing = isVariable ? "}}" : "%}";
            int close = content.IndexOf(closing, next + 2, StringComparison.Ordinal);
            if (close < 0) throw Error(sourcePath, location, $"Unterminated {(isVariable ? "interpolation" : "directive")}.");
            string expression = content[(next + 2)..close].Trim();
            if (isVariable)
            {
                if (!VariablePattern.IsMatch(expression))
                    throw Error(sourcePath, location, "Invalid interpolation.");
                tokens.Add(new TemplateToken(TemplateTokenKind.Variable, expression, null, location));
            }
            else
            {
                Match match = ImportPattern.Match(expression);
                if (!match.Success) throw Error(sourcePath, location, "Invalid or unsupported template directive.");
                IReadOnlyList<ImportArgument>? arguments = null;
                if (match.Groups["args"].Success)
                {
                    var selected = new List<ImportArgument>();
                    var aliases = new HashSet<string>(StringComparer.Ordinal);
                    foreach (string part in match.Groups["args"].Value.Split(','))
                    {
                        Match argument = ArgumentPattern.Match(part.Trim());
                        if (!argument.Success) throw Error(sourcePath, location, "Invalid import argument.");
                        string source = argument.Groups["source"].Value;
                        string alias = argument.Groups["alias"].Success ? argument.Groups["alias"].Value : source;
                        if (!VariablePattern.IsMatch(source) || !VariablePattern.IsMatch(alias))
                            throw Error(sourcePath, location, "Import variable names must match the metadata key format.");
                        if (!aliases.Add(alias)) throw Error(sourcePath, location, $"Duplicate import alias '{alias}'.");
                        selected.Add(new ImportArgument(source, alias));
                    }
                    arguments = selected;
                }
                tokens.Add(new TemplateToken(TemplateTokenKind.Import, match.Groups["name"].Value, arguments, location));
            }
            position = close + 2;
        }
        return tokens;
    }

    // Convert a token offset to its original source location.
    private static SourceLocation Locate(List<int> lineStarts, int offset, SourceLocation start)
    {
        int index = lineStarts.BinarySearch(offset);
        if (index < 0) index = ~index - 1;
        int column = offset - lineStarts[index] + (index == 0 ? start.Column : 1);
        return new SourceLocation(start.Line + index, column);
    }

    // Construct a structured parser diagnostic.
    private static RDocsFormatException Error(string? path, SourceLocation location, string message) =>
        new(message, path, location.Line, location.Column);
}
