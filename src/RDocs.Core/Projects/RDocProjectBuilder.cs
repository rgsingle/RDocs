using System;
using System.Runtime.ExceptionServices;

namespace RDocs.Core.Projects
{
    /// <summary>Provides the original project builder API using the project-owned build pipeline.</summary>
    public sealed class RDocProjectBuilder
    {
        private readonly RDocProject _project;

        /// <summary>Creates a builder for a validated project.</summary>
        /// <param name="project">Project to build.</param>
        public RDocProjectBuilder(RDocProject project)
        {
            _project = project ?? throw new ArgumentNullException(nameof(project));
        }

        /// <summary>Renders and publishes the project, throwing the original processing error on failure.</summary>
        public void Build()
        {
            try
            {
                BuildPipeline(null);
            }
            catch (RDocProjectBuildException exception)
            {
                Exception original = exception.InnerException!;
                if (exception.CleanupError is not null)
                {
                    original.Data["RDocs.CleanupError"] = exception.CleanupError;
                    original.Data["RDocs.TemporaryPath"] = exception.TemporaryPath;
                }
                foreach (string key in new[] { "RDocs.RenderCleanupError", "RDocs.RenderTemporaryPath", "RDocs.DisposeCleanupError", "RDocs.DisposeTemporaryPath" })
                    if (exception.Data.Contains(key))
                        original.Data[key] = exception.Data[key];
                if (!original.Data.Contains("RDocs.CleanupError") && exception.Data["RDocs.RenderCleanupError"] is Exception renderCleanup)
                {
                    original.Data["RDocs.CleanupError"] = renderCleanup;
                    original.Data["RDocs.TemporaryPath"] = exception.Data["RDocs.RenderTemporaryPath"];
                }
                ExceptionDispatchInfo.Capture(original).Throw();
            }
        }

        /// <summary>Renders and publishes the project, reporting completed operations immediately.</summary>
        /// <param name="writeOutput">Receives the operation kind, source, destination, and optional output mode.</param>
        public void Build(Action<string, string, string, string?> writeOutput)
        {
            ArgumentNullException.ThrowIfNull(writeOutput);
            BuildPipeline(writeOutput);
        }

        /// <summary>Runs the project stages on an independent snapshot and disposes it without masking failures.</summary>
        private void BuildPipeline(Action<string, string, string, string?>? writeOutput)
        {
            RDocProject project = _project.CreateBuildCopy();
            Exception? primary = null;
            try
            {
                project.Render(writeOutput);
                project.Build(writeOutput);
            }
            catch (Exception exception)
            {
                primary = exception;
                throw;
            }
            finally
            {
                string? temporaryPath = project.TemporaryDirectory;
                try
                {
                    project.Dispose();
                }
                catch (Exception cleanupException)
                {
                    if (primary is null)
                        throw new RDocProjectBuildException("temporary render cleanup", project.ProjectPath, temporaryPath, cleanupException, cleanupException, temporaryPath);
                    primary.Data["RDocs.DisposeCleanupError"] = cleanupException;
                    primary.Data["RDocs.DisposeTemporaryPath"] = temporaryPath;
                }
            }
        }
    }
}
