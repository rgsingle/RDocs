using System.Text;

namespace RDocs;

/// <summary>Reads strict UTF-8 documents using the YAML header parser.</summary>
public sealed class DocumentReader
{
    private static readonly Encoding Utf8 = new UTF8Encoding(false, true);
    private readonly IFileSystem fileSystem;
    private readonly YamlParser parser;

    /// <summary>Creates a reader using the physical file system.</summary>
    public DocumentReader() : this(PhysicalFileSystem.Instance, new YamlParser()) { }

    /// <summary>Creates a reader with its file-system and parser dependencies.</summary>
    internal DocumentReader(IFileSystem fileSystem, YamlParser parser)
    {
        this.fileSystem = fileSystem ?? throw new ArgumentNullException(nameof(fileSystem));
        this.parser = parser ?? throw new ArgumentNullException(nameof(parser));
    }

    /// <summary>Reads a document from disk using strict UTF-8.</summary>
    public Document Read(string path)
    {
        string fullPath = Path.GetFullPath(path);
        byte[] bytes = fileSystem.ReadAllBytes(fullPath);
        try { return parser.ParseDocument(Utf8.GetString(bytes), fullPath); }
        catch (DecoderFallbackException ex)
        {
            throw new RDocsFormatException("Input is not valid UTF-8.", fullPath, inner: ex);
        }
    }

    /// <summary>Parses decoded document text.</summary>
    public Document Parse(string text, string? sourcePath = null) => parser.ParseDocument(text, sourcePath);
}
