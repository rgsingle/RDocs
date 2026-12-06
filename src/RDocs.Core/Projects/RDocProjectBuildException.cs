using System;

namespace RDocs.Core.Projects
{
    /// <summary>Describes a project build processing failure and its operation context.</summary>
    public sealed class RDocProjectBuildException : Exception
    {
        /// <summary>Gets the failed build stage.</summary>
        public string Stage { get; }
        /// <summary>Gets the input or asset source path, if known.</summary>
        public string? InputPath { get; }
        /// <summary>Gets the destination path, if known.</summary>
        public string? Destination { get; }
        /// <summary>Gets an error that occurred while removing temporary staging output.</summary>
        public Exception? CleanupError { get; }
        /// <summary>Gets the temporary staging path whose cleanup failed.</summary>
        public string? TemporaryPath { get; }

        /// <summary>Creates a build failure with its operation and cleanup context.</summary>
        internal RDocProjectBuildException(
            string stage,
            string? source,
            string? destination,
            Exception innerException,
            Exception? cleanupError,
            string? temporaryPath
        )
            : base($"Build {stage} failed: {innerException.Message}", innerException)
        {
            Stage = stage;
            InputPath = source;
            Destination = destination;
            CleanupError = cleanupError;
            TemporaryPath = temporaryPath;
        }
    }
}
