using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace RDocs.Core.Projects
{
    /// <summary>Describes completed, attempted, and known unattempted work for one project build.</summary>
    public sealed class RDocProjectBuildReport
    {
        private readonly List<RDocProjectBuildItem> _documents = new();
        private readonly List<RDocProjectBuildItem> _assetFiles = new();
        private readonly List<RDocProjectBuildItem> _assetDirectories = new();

        /// <summary>Gets the validated project used for this build.</summary>
        public RDocProject Project { get; }
        /// <summary>Gets the ordered document outcomes.</summary>
        public IReadOnlyList<RDocProjectBuildItem> Documents { get; }
        /// <summary>Gets the known asset file outcomes in enumeration order.</summary>
        public IReadOnlyList<RDocProjectBuildItem> AssetFiles { get; }
        /// <summary>Gets the known asset directory outcomes in enumeration order.</summary>
        public IReadOnlyList<RDocProjectBuildItem> AssetDirectories { get; }
        /// <summary>Gets whether asset enumeration finished, or was unnecessary.</summary>
        public bool AssetEnumerationComplete { get; internal set; }
        /// <summary>Gets the failure stage, if the build failed.</summary>
        public string? FailureStage { get; internal set; }
        /// <summary>Gets the source associated with the failure, when known.</summary>
        public string? FailureSource { get; internal set; }
        /// <summary>Gets the destination associated with the failure, when known.</summary>
        public string? FailureDestination { get; internal set; }
        /// <summary>Gets the original build error, or null on success.</summary>
        public Exception? Error { get; internal set; }
        /// <summary>Gets an error removing a temporary file, when one occurred.</summary>
        public Exception? CleanupError { get; internal set; }
        /// <summary>Gets the staging path whose cleanup failed, when known.</summary>
        public string? TemporaryPath { get; internal set; }

        /// <summary>Creates a report for the validated declarations.</summary>
        internal RDocProjectBuildReport(RDocProject project)
        {
            Project = project;
            Documents = new ReadOnlyCollection<RDocProjectBuildItem>(_documents);
            AssetFiles = new ReadOnlyCollection<RDocProjectBuildItem>(_assetFiles);
            AssetDirectories = new ReadOnlyCollection<RDocProjectBuildItem>(_assetDirectories);
            foreach (var document in project.Documents)
                _documents.Add(new RDocProjectBuildItem(document.InputPath, document.OutputPath, document.Template is null ? "raw" : "HTML"));
            AssetEnumerationComplete = project.Assets is null;
        }

        /// <summary>Adds an enumerated asset file.</summary>
        internal void AddAssetFile(string source, string destination) => _assetFiles.Add(new RDocProjectBuildItem(source, destination));

        /// <summary>Adds an enumerated asset directory.</summary>
        internal void AddAssetDirectory(string source, string destination) => _assetDirectories.Add(new RDocProjectBuildItem(source, destination));
    }
}
