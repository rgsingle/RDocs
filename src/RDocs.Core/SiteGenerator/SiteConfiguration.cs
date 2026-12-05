using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace RDocs.Core.SiteGenerator
{
    /// <summary>Captures the validated configuration for a site.</summary>
    public sealed class SiteConfiguration
    {
        /// <summary>Gets the absolute manifest path.</summary>
        public string ManifestPath { get; }

        /// <summary>Gets the absolute document source directory.</summary>
        public string DocumentSourceDirectory { get; }

        /// <summary>Gets the absolute flat template directory.</summary>
        public string TemplateDirectory { get; }

        /// <summary>Gets the absolute output directory.</summary>
        public string OutputDirectory { get; }

        /// <summary>Gets the ordered page declarations.</summary>
        public IReadOnlyList<SitePage> Pages { get; }

        /// <summary>Gets the optional asset folder declaration.</summary>
        public SiteAssetFolder? Assets { get; }

        /// <summary>Creates a validated configuration snapshot.</summary>
        internal SiteConfiguration(string manifestPath, string documentSourceDirectory, string templateDirectory, string outputDirectory, IList<SitePage> pages, SiteAssetFolder? assets)
        {
            ManifestPath = manifestPath;
            DocumentSourceDirectory = documentSourceDirectory;
            TemplateDirectory = templateDirectory;
            OutputDirectory = outputDirectory;
            Pages = new ReadOnlyCollection<SitePage>(new List<SitePage>(pages));
            Assets = assets;
        }
    }
}
