using System.Text;

namespace RDocs;

/// <summary>Fully resolved input and output paths for a processing run.</summary>
public sealed record CommandLinePaths(string InputPath, string OutputPath);

/// <summary>Parses command-line arguments and runs the Phase 1 processing shell.</summary>
public static class CommandLine
{
    private const string Usage = "Usage: rdocs <input.rdoc> [-o|--output <path>] [--help]";

    /// <summary>Validates arguments, reads the input, and resolves its includes.</summary>
    public static int Run(string[] args, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);

        string? input = null;
        string? outputPath = null;
        bool help = false;
        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            if (arg == "--help")
            {
                if (help) return UsageError(error);
                help = true;
            }
            else if (arg is "-o" or "--output")
            {
                if (outputPath is not null || i + 1 >= args.Length ||
                    string.IsNullOrWhiteSpace(args[i + 1]) || args[i + 1].StartsWith('-'))
                    return UsageError(error);
                outputPath = args[++i];
            }
            else if (arg.StartsWith('-') || input is not null || string.IsNullOrWhiteSpace(arg))
                return UsageError(error);
            else
                input = arg;
        }
        if (help)
        {
            output.WriteLine(Usage);
            return 0;
        }
        if (input is null) return UsageError(error);

        try
        {
            CommandLinePaths paths = ResolvePaths(input, outputPath);
            Document document = DocumentReader.Read(paths.InputPath);
            _ = TemplateResolver.Resolve(paths.InputPath, document);
            error.WriteLine("Rendering is not implemented; no output was written.");
            return 1;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or RDocsFormatException or UnauthorizedAccessException or
                                   ArgumentException or NotSupportedException or DecoderFallbackException)
        {
            error.WriteLine($"RDocs: {ex.Message}");
            return 1;
        }
    }

    /// <summary>Resolves the input and future output paths using CLI conventions.</summary>
    public static CommandLinePaths ResolvePaths(string input, string? output)
    {
        string inputPath = Path.GetFullPath(input);
        string outputPath = output is null
            ? Path.ChangeExtension(inputPath, ".html")
            : Path.GetFullPath(output);
        return new CommandLinePaths(inputPath, outputPath);
    }

    // Report invalid command-line arguments.
    private static int UsageError(TextWriter error)
    {
        error.WriteLine(Usage);
        return 2;
    }
}
