using RDocs.Core.Parsing;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace RDocs.Core;

/// <summary>
/// Represents an immutable parsed RDocs document ready for pre-render processing.
/// </summary>
public sealed class RDocDocument
{
    /// <summary>
    /// Gets the raw framed source.
    /// </summary>
    public RDocSource Source { get; }

    /// <summary>
    /// Gets the source name.
    /// </summary>
    public string SourceName => Source.Path;

    /// <summary>
    /// Gets the parsed effective data.
    /// </summary>
    public IReadOnlyDictionary<string, object?> Data { get; }

    /// <summary>
    /// Gets the raw template section.
    /// </summary>
    public string Template => Source.Template;

    /// <summary>
    /// Gets the ordered direct import references.
    /// </summary>
    public IReadOnlyList<RDocSource> Imports { get; }

    /// <summary>
    /// Initializes a parsed document from raw source content.
    /// </summary>
    public RDocDocument(RDocSource source)
    {
        ArgumentNullException.ThrowIfNull(source);

        var yaml = string.IsNullOrWhiteSpace(source.Yaml)
            ? new RDocYamlDocument(new Dictionary<string, object?>(), [])
            : new SimpleYamlDeserializer(source.Yaml, source.Path).Deserialize();

        Source = source;
        Data = CreateData(yaml.Data);
        Imports = new ReadOnlyCollection<RDocSource>(new List<RDocSource>(yaml.Imports));
    }

    /// <summary>
    /// Initializes a parsed document with graph-merged data.
    /// </summary>
    private RDocDocument(RDocDocument document, IReadOnlyDictionary<string, object?> data)
    {
        Source = document.Source;
        Data = CreateData(data);
        Imports = document.Imports;
    }

    /// <summary>
    /// Returns an immutable document using effective data merged by an import graph.
    /// </summary>
    internal RDocDocument WithData(IReadOnlyDictionary<string, object?> data) => new(this, data);

    /// <summary>
    /// Copies parsed data into a read-only mapping.
    /// </summary>
    private static ReadOnlyDictionary<string, object?> CreateData(IReadOnlyDictionary<string, object?> data) =>
        new(new Dictionary<string, object?>(data, StringComparer.Ordinal));
}
