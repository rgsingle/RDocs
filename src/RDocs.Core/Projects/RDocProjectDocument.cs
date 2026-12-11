namespace RDocs.Core.Projects
{
    /// <summary>A document's resolved input and output paths and optional HTML shell.</summary>
    public sealed class RDocProjectDocument
    {
        /// <summary>Gets the absolute RDoc input path.</summary>
        public string InputPath { get; }
        /// <summary>Gets the absolute destination path.</summary>
        public string OutputPath { get; }
        /// <summary>Gets the HTML shell filename, or null for non-HTML output.</summary>
        public string? Template { get; }
        internal ProjectToc? Toc { get; }

        /// <summary>Creates a resolved document declaration.</summary>
        internal RDocProjectDocument(string inputPath, string outputPath, string? template, ProjectToc? toc = null)
        {
            InputPath = inputPath;
            OutputPath = outputPath;
            Template = template;
            Toc = toc;
        }
    }
}
