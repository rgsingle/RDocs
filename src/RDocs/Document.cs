namespace RDocs;

/// <summary>A metadata value, preserving whether it was a scalar or sequence.</summary>
public sealed record MetadataValue(bool IsSequence, IReadOnlyList<string> Values)
{
    /// <summary>Mapping items in a sequence, or the single mapping bound by a loop.</summary>
    public IReadOnlyList<IReadOnlyDictionary<string, string>>? Objects { get; init; }

    /// <summary>Object items with scalar or sequence fields, or one bound object.</summary>
    public IReadOnlyList<IReadOnlyDictionary<string, MetadataValue>>? ObjectValues { get; init; }
}

/// <summary>A one-based source line and column.</summary>
public sealed record SourceLocation(int Line, int Column);

/// <summary>A parsed RDocs header and its unmodified body.</summary>
public sealed record Document(
    IReadOnlyDictionary<string, MetadataValue> Metadata,
    IReadOnlyList<string> Includes,
    string Body,
    string? SourcePath = null,
    IReadOnlyList<SourceLocation>? IncludeLocations = null,
    SourceLocation? BodyLocation = null);
