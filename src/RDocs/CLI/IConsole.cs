using System.IO;

namespace RDocs.CLI;

/// <summary>
/// Abstracts standard output streams for deterministic CLI presentation and tests.
/// </summary>
public interface IConsole
{
    /// <summary>
    /// Gets the standard output writer.
    /// </summary>
    TextWriter Out { get; }

    /// <summary>
    /// Gets the standard error writer.
    /// </summary>
    TextWriter Error { get; }
}
