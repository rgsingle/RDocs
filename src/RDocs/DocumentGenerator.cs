using System.Text;

namespace RDocs;

/// <summary>A document and its resolved templates, ready for rendering.</summary>
internal sealed record PreparedDocument(Document Document, IReadOnlyDictionary<string, Template> Templates,
    IReadOnlyList<string> IncludedPaths);

/// <summary>Generates an HTML output file from an RDocs document.</summary>
public sealed class DocumentGenerator
{
    private readonly IFileSystem fileSystem;
    private readonly DocumentReader reader;
    private readonly TemplateResolver resolver;
    private readonly TemplateRenderer renderer = new();

    /// <summary>Creates a generator using the physical file system.</summary>
    public DocumentGenerator() : this(PhysicalFileSystem.Instance) { }

    /// <summary>Creates a generator using the supplied file-system boundary.</summary>
    internal DocumentGenerator(IFileSystem fileSystem)
    {
        this.fileSystem = fileSystem ?? throw new ArgumentNullException(nameof(fileSystem));
        reader = new DocumentReader(fileSystem, new YamlParser());
        resolver = new TemplateResolver(fileSystem);
    }

    /// <summary>Renders fully before replacing the output with UTF-8 without a BOM.</summary>
    public void Generate(string inputPath, string outputPath)
    {
        PreparedDocument prepared = Prepare(inputPath);
        string destination = Path.GetFullPath(outputPath);
        string comparisonDestination = fileSystem.ResolveSymbolicLinks(destination);
        var protectedPaths = new[] { inputPath }.Concat(prepared.IncludedPaths);
        StringComparison comparison = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        if (protectedPaths.Any(path =>
                string.Equals(fileSystem.ResolveSymbolicLinks(path), comparisonDestination, comparison)))
            throw new RDocsFormatException("Output path cannot replace the input document or an included template.", destination);
        Write(prepared, destination);
    }

    /// <summary>Reads the source and all of its named templates before rendering.</summary>
    internal PreparedDocument Prepare(string inputPath)
    {
        Document document = reader.Read(inputPath);
        var templates = resolver.Resolve(inputPath, document, out var includedPaths);
        return new PreparedDocument(document, templates, includedPaths);
    }

    /// <summary>Renders and atomically replaces a validated destination.</summary>
    internal void Write(PreparedDocument prepared, string outputPath)
    {
        string destination = Path.GetFullPath(outputPath);
        string rendered = renderer.Render(prepared.Document, prepared.Templates);
        string directory = Path.GetDirectoryName(destination)!;
        string temporary = Path.Combine(directory, $".rdocs-{Guid.NewGuid():N}.tmp");
        bool ownsTemporary = false;
        try
        {
            Stream stream = fileSystem.CreateNew(temporary);
            ownsTemporary = true;
            using (stream)
            using (var writer = new StreamWriter(stream, new UTF8Encoding(false, true)))
                writer.Write(rendered);
            fileSystem.Move(temporary, destination, true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new IOException($"Cannot write output '{destination}'. Ensure output directory '{directory}' exists and is writable, and the output path is a writable file: {ex.Message}", ex);
        }
        finally
        {
            if (ownsTemporary && fileSystem.Exists(temporary)) fileSystem.Delete(temporary);
        }
    }
}
