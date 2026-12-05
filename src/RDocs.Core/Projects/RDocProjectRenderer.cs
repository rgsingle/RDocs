using System;
using System.IO;
using System.Security;
using System.Text;
using RDocs.Core;
using RDocs.Core.Rendering;

namespace RDocs.Core.Projects
{
    /// <summary>Renders project documents into an isolated temporary directory.</summary>
    internal static class RDocProjectRenderer
    {
        /// <summary>Renders each declared document before project outputs are published.</summary>
        internal static RDocProjectRender Render(RDocProject project, Action<string, string, string, string?>? writeOutput)
        {
            string temporaryDirectory = Path.Combine(Path.GetTempPath(), $"rdocs-render-{Guid.NewGuid():N}");
            string stage = "document render";
            string? source = project.ProjectPath;
            string? destination = temporaryDirectory;
            bool created = false;
            try
            {
                Directory.CreateDirectory(temporaryDirectory);
                created = true;
                foreach (var document in project.Documents)
                {
                    source = document.InputPath;
                    destination = document.OutputPath;
                    string stagedPath = GetStagedPath(project.OutputDirectory, document.OutputPath, temporaryDirectory);
                    ProjectPaths.CheckPath(document.InputPath);
                    if (document.Template is not null)
                    {
                        ProjectPaths.CheckPath(project.TemplateDirectory!);
                        ProjectPaths.CheckPath(Path.Combine(project.TemplateDirectory!, document.Template));
                    }
                    string assetBasePath = document.Template is not null && project.Assets is not null
                        ? RDocProjectBuilder.GetAssetBasePath(Path.GetDirectoryName(document.OutputPath)!, project.Assets.DestinationDirectory)
                        : string.Empty;
                    string rendered = RDocOutputRenderer.Render(document.InputPath, document.OutputPath, project.Data, project.TemplateDirectory, document.Template, assetBasePath);
                    Directory.CreateDirectory(Path.GetDirectoryName(stagedPath)!);
                    using (var stream = new FileStream(stagedPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
                        writer.Write(rendered);
                    writeOutput?.Invoke("rendered document", document.InputPath, document.OutputPath, document.Template is null ? "raw" : "HTML");
                }
                return new RDocProjectRender(project, temporaryDirectory);
            }
            catch (Exception exception)
            {
                Exception? cleanupError = null;
                if (created)
                {
                    try
                    {
                        Directory.Delete(temporaryDirectory, true);
                    }
                    catch (Exception cleanupException)
                    {
                        cleanupError = cleanupException;
                        exception.Data["RDocs.TemporaryPath"] = temporaryDirectory;
                        exception.Data["RDocs.CleanupError"] = cleanupException;
                    }
                }
                if (IsProcessingException(exception))
                    throw new RDocProjectBuildException(stage, source, destination, exception, cleanupError, cleanupError is null ? null : temporaryDirectory);
                throw;
            }
        }

        /// <summary>Maps a final document destination into its temporary render workspace.</summary>
        private static string GetStagedPath(string outputDirectory, string outputPath, string temporaryDirectory)
        {
            string relative = Path.GetRelativePath(outputDirectory, outputPath);
            return Path.GetFullPath(Path.Combine(temporaryDirectory, relative));
        }

        /// <summary>Determines whether an exception is a supported project processing failure.</summary>
        private static bool IsProcessingException(Exception exception) =>
            exception is IOException or InvalidDataException or RDocException or UnauthorizedAccessException or
                ArgumentException or NotSupportedException or SecurityException or FormatException;
    }
}
