using System;
using System.IO;

namespace RDocs.Core.Projects
{
    /// <summary>Owns the temporary rendered documents produced for one project.</summary>
    public sealed class RDocProjectRender : IDisposable
    {
        internal RDocProject Project { get; }
        private bool _disposed;

        /// <summary>Gets the absolute path of the project used to create this render.</summary>
        public string ProjectPath => Project.ProjectPath;
        /// <summary>Gets the temporary directory containing rendered documents.</summary>
        public string TemporaryDirectory { get; }

        /// <summary>Creates a temporary render workspace.</summary>
        internal RDocProjectRender(RDocProject project, string temporaryDirectory)
        {
            Project = project;
            TemporaryDirectory = temporaryDirectory;
        }

        /// <summary>Gets the staged document path corresponding to a final output path.</summary>
        internal string GetRenderedPath(string outputPath)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            string relative = Path.GetRelativePath(Project.OutputDirectory, outputPath);
            return Path.GetFullPath(Path.Combine(TemporaryDirectory, relative));
        }

        /// <summary>Removes the temporary rendered documents.</summary>
        public void Dispose()
        {
            if (_disposed)
                return;
            if (Directory.Exists(TemporaryDirectory))
                Directory.Delete(TemporaryDirectory, true);
            _disposed = true;
        }
    }
}
