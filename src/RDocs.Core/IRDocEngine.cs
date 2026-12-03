using System.Collections.Generic;
using RDocs.Core.Documents;

namespace RDocs.Core;

/// <summary>
/// Defines the public document loading, parsing, and rendering boundary. Implementations are thread-safe when documents remain immutable and render scopes are local to each operation.
/// </summary>
public interface IRDocEngine
{
    /// <summary>
    /// Loads and parses a document from its path without caching the result implicitly.
    /// </summary>
    RDocDocument Load(string path);

    /// <summary>
    /// Parses source content using the supplied name for relative paths and diagnostics.
    /// </summary>
    RDocDocument Parse(string content, string sourceName);

    /// <summary>
    /// Renders a document after overlaying optional root-level data values; definitions are not overridden.
    /// </summary>
    string Render(RDocDocument document, IReadOnlyDictionary<string, object?>? overrides = null);

    /// <summary>
    /// Loads and renders a document path, returning the rendered text without writing a file.
    /// </summary>
    string RenderPath(string path, IReadOnlyDictionary<string, object?>? overrides = null);
}
