using System.Text;

namespace RDocs;

/// <summary>Generates an HTML output file from an RDocs document.</summary>
public static class DocumentGenerator
{
    /// <summary>Renders fully before replacing the output with UTF-8 without a BOM.</summary>
    public static void Generate(string inputPath, string outputPath)
    {
        Document document = DocumentReader.Read(inputPath);
        var templates = TemplateResolver.Resolve(inputPath, document);
        string destination = Path.GetFullPath(outputPath);
        var protectedPaths = new[] { Path.GetFullPath(inputPath) }.Concat(templates.Values.Select(template => Path.GetFullPath(template.Path)));
        StringComparison comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (protectedPaths.Any(path => string.Equals(path, destination, comparison)))
            throw new RDocsFormatException("Output path cannot replace the input document or an included template.", destination);
        string rendered = TemplateRenderer.Render(document, templates);
        string directory = Path.GetDirectoryName(destination)!;
        string temporary = Path.Combine(directory, $".rdocs-{Guid.NewGuid():N}.tmp");
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(stream, new UTF8Encoding(false, true)))
                writer.Write(rendered);
            File.Move(temporary, destination, true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }
}
