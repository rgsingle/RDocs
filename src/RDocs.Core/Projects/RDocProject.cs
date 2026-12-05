using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace RDocs.Core.Projects
{
    /// <summary>A validated project with resolved paths and ordered declarations.</summary>
    public sealed class RDocProject
    {
        /// <summary>Gets the absolute project file path.</summary>
        public string ProjectPath { get; }
        /// <summary>Gets the absolute document source directory.</summary>
        public string SourceDirectory { get; }
        /// <summary>Gets the optional absolute HTML template directory.</summary>
        public string? TemplateDirectory { get; }
        /// <summary>Gets the absolute output directory.</summary>
        public string OutputDirectory { get; }
        /// <summary>Gets the ordered documents.</summary>
        public IReadOnlyList<RDocProjectDocument> Documents { get; }
        /// <summary>Gets the shallow project-level data overrides.</summary>
        public IReadOnlyDictionary<string, object?> Data { get; }
        /// <summary>Gets the optional asset declaration.</summary>
        public RDocProjectAssetFolder? Assets { get; }

        /// <summary>Creates a validated project snapshot.</summary>
        internal RDocProject(string projectPath, string sourceDirectory, string? templateDirectory, string outputDirectory, IList<RDocProjectDocument> documents, IDictionary<string, object?> data, RDocProjectAssetFolder? assets)
        {
            ProjectPath = projectPath;
            SourceDirectory = sourceDirectory;
            TemplateDirectory = templateDirectory;
            OutputDirectory = outputDirectory;
            Documents = new ReadOnlyCollection<RDocProjectDocument>(new List<RDocProjectDocument>(documents));
            Data = new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>(data, System.StringComparer.Ordinal));
            Assets = assets;
        }
    }
}
