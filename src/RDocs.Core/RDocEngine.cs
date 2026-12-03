using RDocs.Core.Parsing;
using RDocs.Core.Documents;
using System;
using System.Collections.Generic;

namespace RDocs.Core;

/// <summary>
/// Loads and parses immutable RDocs documents without an external parser dependency.
/// </summary>
public sealed class RDocEngine : IRDocEngine
{
    /// <summary>
    /// Loads and parses a document from its path.
    /// </summary>
    public RDocDocument Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        return new RDocImportGraphLoader().Load(path);
    }

    /// <summary>
    /// Parses source content and resolves imports relative to the supplied source name.
    /// </summary>
    public RDocDocument Parse(string content, string sourceName)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceName);

        return new RDocImportGraphLoader().Parse(content, sourceName);
    }

    /// <summary>
    /// Rendering is reserved for a later implementation phase.
    /// </summary>
    public string Render(RDocDocument document, IReadOnlyDictionary<string, object?>? overrides = null)
    {
        ArgumentNullException.ThrowIfNull(document);

        throw new NotSupportedException("Template rendering is not implemented in this phase.");
    }

    /// <summary>
    /// Loads a document path and delegates to the explicitly unsupported renderer.
    /// </summary>
    public string RenderPath(string path, IReadOnlyDictionary<string, object?>? overrides = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        return Render(Load(path), overrides);
    }
}
