using System.Text;

namespace RDocs;

/// <summary>Preflights a manifest and generates independent document outputs.</summary>
internal static class ManifestBuilder
{
    /// <summary>Builds all pages, reporting preparation and rendering errors to the supplied stream.</summary>
    internal static int Build(string manifestPath, TextWriter error)
    {
        IFileSystem fileSystem = PhysicalFileSystem.Instance;
        var generator = new DocumentGenerator(fileSystem);
        string manifest = Path.GetFullPath(manifestPath);
        IReadOnlyList<BuildEntry> entries = new BuildManifest().Read(manifest);
        StringComparer comparer = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
            ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var sources = new HashSet<string>(comparer);
        var outputs = new HashSet<string>(comparer);
        var protectedPaths = new HashSet<string>(comparer) { fileSystem.ResolveSymbolicLinks(manifest) };
        foreach (BuildEntry entry in entries)
        {
            string source = fileSystem.ResolveSymbolicLinks(entry.Source);
            string destination = fileSystem.ResolveSymbolicLinks(entry.Output);
            if (!sources.Add(source))
                throw new RDocsFormatException($"Duplicate source '{entry.Source}'.", manifest);
            if (!outputs.Add(destination))
                throw new RDocsFormatException($"Duplicate output '{entry.Output}'.", manifest);
            protectedPaths.Add(source);
        }
        if (outputs.Overlaps(protectedPaths))
            throw new RDocsFormatException("An output would replace the manifest or a source document.", manifest);

        var prepared = new List<(BuildEntry Entry, PreparedDocument Document)>();
        bool failed = false;
        foreach (BuildEntry entry in entries)
        {
            try
            {
                PreparedDocument document = generator.Prepare(entry.Source);
                prepared.Add((entry, document));
                foreach (string path in document.IncludedPaths)
                    protectedPaths.Add(fileSystem.ResolveSymbolicLinks(path));
            }
            catch (Exception ex) when (IsProcessingError(ex))
            {
                error.WriteLine($"RDocs: {entry.Source}: {ex.Message}");
                failed = true;
            }
        }
        if (failed) return 1;
        if (outputs.Overlaps(protectedPaths))
            throw new RDocsFormatException("An output would replace an included template.", manifest);

        foreach ((BuildEntry entry, PreparedDocument document) in prepared)
        {
            try { generator.Write(document, entry.Output); }
            catch (Exception ex) when (IsProcessingError(ex))
            {
                error.WriteLine($"RDocs: {entry.Source}: {ex.Message}");
                failed = true;
            }
        }
        return failed ? 1 : 0;
    }

    /// <summary>Identifies expected document and file processing failures.</summary>
    internal static bool IsProcessingError(Exception ex) =>
        ex is IOException or InvalidDataException or RDocsFormatException or UnauthorizedAccessException or
            ArgumentException or NotSupportedException or DecoderFallbackException;
}
