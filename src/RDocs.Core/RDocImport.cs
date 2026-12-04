using System;

namespace RDocs.Core;

/// <summary>
/// Represents an import path and its declaration location in an RDocs document.
/// </summary>
public sealed class RDocImport
{
    /// <summary>
    /// Gets the declared import path.
    /// </summary>
    public string FilePath { get; }

    /// <summary>
    /// Gets the import declaration location.
    /// </summary>
    public SourceLocation Location { get; }

    /// <summary>
    /// Initializes a source-located import declaration.
    /// </summary>
    public RDocImport(string filePath, SourceLocation location)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        FilePath = filePath;
        Location = location;
    }
}
