using System;
using System.Collections.Generic;
using System.IO;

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

        var location = new SourceLocation(path, 0, 1, 1);
        string absolutePath;
        try
        {
            absolutePath = Path.GetFullPath(path);
        }
        catch (Exception exception) when (
            exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new DocumentParseException(
                $"Invalid document path '{path}'.",
                location,
                exception);
        }

        try
        {
            return new RDocDocument(absolutePath);
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or
            ArgumentException or NotSupportedException)
        {
            throw new DocumentParseException(
                $"Unable to read document '{absolutePath}'.",
                location,
                exception);
        }
    }

    /// <summary>
    /// Parses source content and resolves imports relative to the supplied source name.
    /// </summary>
    public RDocDocument Parse(string content, string sourceName)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceName);

        var location = new SourceLocation(sourceName, 0, 1, 1);
        try
        {
            return new RDocDocument(Path.GetFullPath(sourceName), content);
        }
        catch (Exception exception) when (
            exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new DocumentParseException(
                $"Invalid document path '{sourceName}'.",
                location,
                exception);
        }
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
