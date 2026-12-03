using System;
using System.Collections.Generic;

namespace RDocs.Core;

/// <summary>
/// Represents the immutable data and template sections of an .rdoc source document.
/// </summary>
public sealed class RDocDocument
{
    /// <summary>
    /// Gets the source name value.
    /// </summary>
    public string SourceName { get; }

    /// <summary>
    /// Gets the data value.
    /// </summary>
    public IReadOnlyDictionary<string, object?> Data { get; }

    /// <summary>
    /// Gets the template value.
    /// </summary>
    public string Template { get; }

    /// <summary>
    /// Initializes a parsed document contract. The template is compiled by later engine phases.
    /// </summary>
    public RDocDocument(string sourceName, IReadOnlyDictionary<string, object?> data, string template)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceName);
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(template);

        SourceName = sourceName;
        Data = data;
        Template = template;
    }
}
