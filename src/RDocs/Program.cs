namespace RDocs;

/// <summary>Starts the RDocs command-line application.</summary>
public static class Program
{
    /// <summary>Runs the command with the process console streams.</summary>
    public static int Main(string[] args) => CommandLine.Run(args, Console.Out, Console.Error);
}
