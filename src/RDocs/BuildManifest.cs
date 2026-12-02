using System.Text;

namespace RDocs;

/// <summary>One source and explicit destination in a build manifest.</summary>
internal sealed record BuildEntry(string Source, string Output);

/// <summary>Reads UTF-8 build manifests.</summary>
internal sealed class BuildManifest
{
    private readonly YamlParser parser = new();

    /// <summary>Reads and validates a UTF-8 manifest and resolves its paths.</summary>
    internal IReadOnlyList<BuildEntry> Read(string path)
    {
        string fullPath = Path.GetFullPath(path);
        string text;
        try { text = new UTF8Encoding(false, true).GetString(File.ReadAllBytes(fullPath)); }
        catch (DecoderFallbackException ex)
        {
            throw new RDocsFormatException("Manifest is not valid UTF-8.", fullPath, inner: ex);
        }
        return parser.ParseManifest(text, fullPath);
    }
}
