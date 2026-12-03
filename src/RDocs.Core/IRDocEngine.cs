using System.Collections.Generic;

namespace RDocs.Core;

/// <summary>
/// Defines the public document loading, parsing, and rendering boundary.
/// </summary>
public interface IRDocEngine
{
    RDocDocument Load(string path);

    RDocDocument Parse(string content, string sourceName);

    string Render(RDocDocument document, IReadOnlyDictionary<string, object?>? overrides = null);

    string RenderFile(string path, IReadOnlyDictionary<string, object?>? overrides = null);
}
