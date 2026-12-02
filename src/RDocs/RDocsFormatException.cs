namespace RDocs;

/// <summary>Reports a format error with its source location when available.</summary>
public sealed class RDocsFormatException : Exception
{
    /// <summary>Creates a source-located format error.</summary>
    public RDocsFormatException(string message, string? sourcePath, int? line = null, int? column = null, Exception? inner = null)
        : base(FormatMessage(message, sourcePath, line, column), inner)
    {
        SourcePath = sourcePath;
        Line = line;
        Column = column;
    }

    /// <summary>The source file containing the error, if known.</summary>
    public string? SourcePath { get; }
    /// <summary>The one-based source line, if known.</summary>
    public int? Line { get; }
    /// <summary>The one-based source column, if known.</summary>
    public int? Column { get; }

    /// <summary>Formats the diagnostic while retaining location data in separate properties.</summary>
    private static string FormatMessage(string message, string? path, int? line, int? column) =>
        line.HasValue ? $"{path ?? "<input>"}({line},{column ?? 1}): {message}" :
        path is null ? message : $"{path}: {message}";
}
