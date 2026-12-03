using System;

namespace RDocs.Core;

/// <summary>
/// Identifies a position in an .rdoc source document.
/// </summary>
public readonly record struct SourceLocation
{
    /// <summary>
    /// Gets the source name value.
    /// </summary>
    public string SourceName { get; }

    /// <summary>
    /// Gets the offset value.
    /// </summary>
    public int Offset { get; }

    /// <summary>
    /// Gets the line value.
    /// </summary>
    public int Line { get; }

    /// <summary>
    /// Gets the column value.
    /// </summary>
    public int Column { get; }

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

    /// <summary>
    /// Provides the standard to string behavior for this type.
    /// </summary>
    public override string ToString() => $"{SourceName}:{Line}:{Column}";
}
