using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace RDocs.Core;

/// <summary>
/// Provides the entry point for rendering a parsed document with data overrides.
/// </summary>
public sealed class RDocRenderer
{
    /// <summary>
    /// Gets the parsed document retained by this renderer.
    /// </summary>
    public RDocDocument Document { get; }

    /// <summary>
    /// Gets the shallow, case-sensitive snapshot of the supplied override entries.
    /// </summary>
    /// <remarks>
    /// When rendering is implemented, these entries will replace same-named document
    /// data values, including null values, and may introduce new keys. Nested objects
    /// remain shared with the caller; document data is not modified.
    /// </remarks>
    public ReadOnlyDictionary<string, object?> Overrides { get; }

    /// <summary>
    /// Initializes a renderer, retaining the document and shallow-copying override entries.
    /// </summary>
    /// <exception cref="ArgumentNullException">
    /// The document or overrides argument is null.
    /// </exception>
    public RDocRenderer(
        RDocDocument document,
        ReadOnlyDictionary<string, object?> overrides)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(overrides);

        Document = document;
        Overrides = new ReadOnlyDictionary<string, object?>(
            new Dictionary<string, object?>(overrides, StringComparer.Ordinal));
    }

    /// <summary>
    /// Renders the document as template text once rendering is implemented.
    /// </summary>
    /// <exception cref="NotImplementedException">
    /// Template rendering is not implemented.
    /// </exception>
    public string Render() =>
        throw new NotImplementedException("Template rendering is not implemented.");
}
