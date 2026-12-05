using System.IO;

namespace RDocs.Core.SiteGenerator
{
    /// <summary>Describes a site page and its resolved input, output, and page template.</summary>
    public sealed class SitePage
    {
        /// <summary>Gets the absolute RDoc source path.</summary>
        public string SourcePath { get; }

        /// <summary>Gets the absolute HTML destination path.</summary>
        public string DestinationPath { get; }

        /// <summary>Gets the absolute page-template path.</summary>
        public string TemplatePath { get; }

        /// <summary>Gets the page-template filename within the template directory.</summary>
        public string TemplateFilename => Path.GetFileName(TemplatePath);

        /// <summary>Creates a validated site page declaration.</summary>
        internal SitePage(string sourcePath, string destinationPath, string templatePath)
        {
            SourcePath = sourcePath;
            DestinationPath = destinationPath;
            TemplatePath = templatePath;
        }
    }
}
