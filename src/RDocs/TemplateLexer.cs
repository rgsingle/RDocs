namespace RDocs;

/// <summary>Identifies the lexical forms in a template.</summary>
internal enum TemplateLexemeKind { Text, Variable, Directive }

/// <summary>A raw template fragment and its source location.</summary>
internal sealed record TemplateLexeme(TemplateLexemeKind Kind, string Value, SourceLocation Location);

/// <summary>Scans template text into source-located lexemes without interpreting directives.</summary>
internal sealed class TemplateLexer
{
    private readonly string content;
    private readonly string? path;
    private readonly SourceLocation start;
    private readonly List<int> lineStarts = new() { 0 };

    /// <summary>Creates a lexer for a template body.</summary>
    public TemplateLexer(string content, string? path, SourceLocation? start)
    {
        ArgumentNullException.ThrowIfNull(content);
        this.content = content;
        this.path = path;
        this.start = start ?? new SourceLocation(1, 1);
        for (int i = 0; i < content.Length; i++)
            if (content[i] == '\n') lineStarts.Add(i + 1);
    }

    /// <summary>Returns all non-comment lexemes, reporting malformed delimiters.</summary>
    public IReadOnlyList<TemplateLexeme> Lex()
    {
        var lexemes = new List<TemplateLexeme>();
        int position = 0;
        while (position < content.Length)
        {
            int next = position;
            while (next + 1 < content.Length &&
                   (content[next] != '{' || content[next + 1] is not ('%' or '{' or '#')))
                next++;
            if (next + 1 >= content.Length) next = content.Length;
            if (next > position)
                lexemes.Add(new TemplateLexeme(TemplateLexemeKind.Text, content[position..next], Locate(position)));
            if (next == content.Length) break;
            SourceLocation location = Locate(next);
            char marker = content[next + 1];
            if (marker == '#')
            {
                int end = content.IndexOf("#}", next + 2, StringComparison.Ordinal);
                if (end < 0) throw Error(location, "Unterminated template comment.");
                int nested = content.IndexOf("{#", next + 2, StringComparison.Ordinal);
                if (nested >= 0 && nested < end)
                    throw Error(Locate(nested), "Nested template comments are not supported.");
                position = end + 2;
                continue;
            }
            bool variable = marker == '{';
            int close = content.IndexOf(variable ? "}}" : "%}", next + 2, StringComparison.Ordinal);
            if (close < 0) throw Error(location, $"Unterminated {(variable ? "interpolation" : "directive")}.");
            lexemes.Add(new TemplateLexeme(variable ? TemplateLexemeKind.Variable : TemplateLexemeKind.Directive,
                content[(next + 2)..close].Trim(), location));
            position = close + 2;
        }
        return lexemes;
    }

    // Convert an offset to a one-based location relative to the original source.
    private SourceLocation Locate(int offset)
    {
        int index = lineStarts.BinarySearch(offset);
        if (index < 0) index = ~index - 1;
        return new SourceLocation(start.Line + index, offset - lineStarts[index] + (index == 0 ? start.Column : 1));
    }

    // Associate a lexer error with its source.
    private RDocsFormatException Error(SourceLocation location, string message) =>
        new(message, path, location.Line, location.Column);
}
