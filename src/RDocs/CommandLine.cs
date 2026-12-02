using System.Text;

namespace RDocs;

/// <summary>Fully resolved input and output paths for a processing run.</summary>
public sealed record CommandLinePaths(string InputPath, string OutputPath);

/// <summary>Parses command-line arguments and runs document generation.</summary>
public static class CommandLine
{
    private const string Usage = "Usage: rdocs <input.rdoc> [-o|--output <path>] [--help]\n       rdocs build <manifest.yaml>";
    private const string Help = """
        Generate HTML from an RDocs document.

        Paths:
          Relative input and explicit output paths use the working directory.
          Without -o, output is a sibling of the input with an .html extension.
          The output directory must already exist and be writable.
          %INCLUDE paths are relative to the declaring .rdoc file; absolute
          include paths are not allowed. Parent-relative paths can leave the
          document's directory; there is no project-root boundary.
          Build manifest source and output paths are relative to the manifest.
          Build output directories must already exist.

        Examples:
          rdocs docs/index.rdoc
          rdocs docs/index.rdoc --output site/index.html
          rdocs build examples/site.yaml

        Exit codes:
          0  Success or help
          1  Processing error
          2  Invalid command usage
        """;

    /// <summary>Validates arguments and generates output.</summary>
    public static int Run(string[] args, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);

        if (args.Length > 1 && args[0] == "build" && !args[1].StartsWith('-'))
        {
            if (args.Length != 2 || string.IsNullOrWhiteSpace(args[1])) return UsageError(error);
            try { return ManifestBuilder.Build(args[1], error); }
            catch (Exception ex) when (ManifestBuilder.IsProcessingError(ex))
            {
                error.WriteLine($"RDocs: {ex.Message}");
                return 1;
            }
        }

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
            output.WriteLine();
            output.WriteLine(Help);
            return 0;
        }
        if (input is null) return UsageError(error);

        try
        {
            CommandLinePaths paths = ResolvePaths(input, outputPath);
            new DocumentGenerator().Generate(paths.InputPath, paths.OutputPath);
            return 0;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or RDocsFormatException or UnauthorizedAccessException or
                                   ArgumentException or NotSupportedException or DecoderFallbackException)
        {
            error.WriteLine($"RDocs: {ex.Message}");
            return 1;
        }
    }

    /// <summary>Resolves the input and output paths using CLI conventions.</summary>
    public static CommandLinePaths ResolvePaths(string input, string? output)
    {
        string inputPath = Path.GetFullPath(input);
        string outputPath = output is null
            ? Path.ChangeExtension(inputPath, ".html")
            : Path.GetFullPath(output);
        return new CommandLinePaths(inputPath, outputPath);
    }

    /// <summary>Prints usage information and returns the usage-error exit code.</summary>
    private static int UsageError(TextWriter error)
    {
        error.WriteLine(Usage);
        return 2;
    }
}
