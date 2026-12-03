using System;
using System.Collections.Generic;

namespace RDocs.Core;

/// <summary>
/// Represents the data and template sections of an .rdoc source document.
/// </summary>
public sealed class RDocDocument
{
    /// <summary>
    /// Initializes a parsed document contract. The template is compiled by later engine phases.
    /// </summary>
    public RDocDocument(
        string sourceName,
        IReadOnlyDictionary<string, object?> data,
        string template)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceName);
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(template);

        SourceName = sourceName;
        Data = data;
        Template = template;
    }

    public string SourceName { get; }

    public IReadOnlyDictionary<string, object?> Data { get; }

    public string Template { get; }
}
