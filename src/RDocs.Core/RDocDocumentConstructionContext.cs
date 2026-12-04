using System;
using System.Collections.Generic;

namespace RDocs.Core;

/// <summary>
/// Coordinates canonical document identities during one eager graph construction.
/// </summary>
internal sealed class RDocDocumentConstructionContext
{
    /// <summary>
    /// Gets parsed and in-progress documents keyed by canonical path.
    /// </summary>
    public Dictionary<string, RDocDocument> Documents { get; }

    /// <summary>
    /// Initializes a construction context with the requested path comparer.
    /// </summary>
    public RDocDocumentConstructionContext(StringComparer pathComparer)
    {
        Documents = new Dictionary<string, RDocDocument>(pathComparer);
    }
}
