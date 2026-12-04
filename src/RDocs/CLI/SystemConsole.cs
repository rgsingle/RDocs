using System;
using System.IO;

namespace RDocs.CLI;

/// <summary>
/// Provides command-line access to the process standard output streams.
/// </summary>
public sealed class SystemConsole : IConsole
{
    /// <summary>
    /// Initializes a console that writes to the process standard streams.
    /// </summary>
    public SystemConsole()
        : this(Console.Out, Console.Error)
    {
    }

    /// <summary>
    /// Initializes a console with explicitly supplied output streams.
    /// </summary>
    public SystemConsole(TextWriter output, TextWriter error)
    {
        Out = output ?? throw new ArgumentNullException(nameof(output));
        Error = error ?? throw new ArgumentNullException(nameof(error));
    }

    /// <summary>
    /// Gets the standard output writer.
    /// </summary>
    public TextWriter Out { get; }

    /// <summary>
    /// Gets the standard error writer.
    /// </summary>
    public TextWriter Error { get; }
}
