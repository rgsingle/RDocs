namespace RDocs.Core.SiteGenerator
{
    /// <summary>Describes the source and destination directories for site assets.</summary>
    public sealed class SiteAssetFolder
    {
        /// <summary>Gets the absolute asset source directory.</summary>
        public string SourceDirectory { get; }

        /// <summary>Gets the absolute asset destination directory.</summary>
        public string DestinationDirectory { get; }

        /// <summary>Creates a validated asset folder declaration.</summary>
        internal SiteAssetFolder(string sourceDirectory, string destinationDirectory)
        {
            SourceDirectory = sourceDirectory;
            DestinationDirectory = destinationDirectory;
        }
    }
}
