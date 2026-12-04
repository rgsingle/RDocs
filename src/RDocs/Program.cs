using RDocs.CLI;

namespace RDocs;

/// <summary>
/// Provides the process entry point and default application wiring.
/// </summary>
public static class Program
{
    /// <summary>
    /// Runs the command-line application and returns its process exit code.
    /// </summary>
    public static int Main(string[] args)
    {
        var application = new RDocApplication(
            new CommandLineParser(),
            new DiagnosticPresenter(),
            new SystemConsole());

        return application.Run(args);
    }
}
