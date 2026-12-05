namespace RDocs.Core.Projects
{
    /// <summary>Describes one known project output or asset directory.</summary>
    public sealed class RDocProjectBuildItem
    {
        /// <summary>Gets the input file or asset directory.</summary>
        public string Source { get; }
        /// <summary>Gets the destination file or directory.</summary>
        public string Destination { get; }
        /// <summary>Gets the document output mode, or null for assets.</summary>
        public string? Mode { get; }
        /// <summary>Gets whether processing this item began after preflight.</summary>
        public bool Attempted { get; internal set; }
        /// <summary>Gets whether publication or directory preparation completed.</summary>
        public bool Completed { get; internal set; }

        /// <summary>Creates an initially unattempted item.</summary>
        internal RDocProjectBuildItem(string source, string destination, string? mode = null)
        {
            Source = source;
            Destination = destination;
            Mode = mode;
        }
    }
}
