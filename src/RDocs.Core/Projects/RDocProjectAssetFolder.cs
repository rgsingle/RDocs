namespace RDocs.Core.Projects
{
    /// <summary>A recursively copied asset directory.</summary>
    public sealed class RDocProjectAssetFolder
    {
        /// <summary>Gets the absolute asset source directory.</summary>
        public string SourceDirectory { get; }
        /// <summary>Gets the absolute asset destination directory.</summary>
        public string DestinationDirectory { get; }

        /// <summary>Creates a resolved asset declaration.</summary>
        internal RDocProjectAssetFolder(string sourceDirectory, string destinationDirectory)
        {
            SourceDirectory = sourceDirectory;
            DestinationDirectory = destinationDirectory;
        }
    }
}
