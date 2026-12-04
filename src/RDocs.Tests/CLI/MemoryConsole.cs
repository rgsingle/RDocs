using RDocs.CLI;
using System.IO;

namespace RDocs.Tests.CLI;

/// <summary>
/// Captures standard output and error in memory for command-line tests.
/// </summary>
internal sealed class MemoryConsole : IConsole
{
    /// <summary>
    /// Gets the captured standard output writer and contents.
    /// </summary>
    public StringWriter Out { get; } = new();

    /// <summary>
    /// Gets the captured standard error writer and contents.
    /// </summary>
    public StringWriter Error { get; } = new();

    /// <summary>
    /// Gets the standard output as the console abstraction requires.
    /// </summary>
    TextWriter IConsole.Out => Out;

    /// <summary>
    /// Gets the standard error as the console abstraction requires.
    /// </summary>
    TextWriter IConsole.Error => Error;
}
