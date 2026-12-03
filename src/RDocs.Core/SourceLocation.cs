using System;

namespace RDocs.Core;

/// <summary>
/// Identifies a position in an .rdoc source document.
/// </summary>
public readonly record struct SourceLocation
{
    /// <summary>
    /// Initializes a source location.
    /// </summary>
    /// <param name="sourceName">The source path or logical source name.</param>
    /// <param name="offset">The zero-based character offset.</param>
    /// <param name="line">The one-based line number.</param>
    /// <param name="column">The one-based column number.</param>
    public SourceLocation(string sourceName, int offset, int line, int column)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceName);

        if (offset < 0)
            throw new ArgumentOutOfRangeException(nameof(offset));

        if (line < 1)
            throw new ArgumentOutOfRangeException(nameof(line));

        if (column < 1)
            throw new ArgumentOutOfRangeException(nameof(column));

        SourceName = sourceName;
        Offset = offset;
        Line = line;
        Column = column;
    }

    public string SourceName { get; }

    public int Offset { get; }

    public int Line { get; }

    public int Column { get; }

    public override string ToString() => $"{SourceName}:{Line}:{Column}";
}
