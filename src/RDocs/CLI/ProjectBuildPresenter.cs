using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RDocs.Core.Projects;

namespace RDocs.CLI
{
    /// <summary>Presents project build outcomes without exposing rendered content.</summary>
    internal sealed class ProjectBuildPresenter
    {
        /// <summary>Writes a successful build summary.</summary>
        public void WriteSuccess(IConsole console, RDocProjectBuildReport report)
        {
            TextWriter output = console.Out;
            WriteContext(output, report);
            foreach (var item in report.Documents)
                WriteItem(output, "published document", item);
            if (report.Project.Assets is not null)
                output.WriteLine($"Asset directories prepared: {report.AssetDirectories.Count}; asset files copied (bytes preserved): {report.AssetFiles.Count}.");
            output.WriteLine($"Completed: {report.Documents.Count} documents, {report.AssetFiles.Count} asset files.");
        }

        /// <summary>Writes a failure with all known completed and unattempted work.</summary>
        public void WriteFailure(IConsole console, RDocProjectBuildReport report)
        {
            TextWriter output = console.Error;
            output.WriteLine($"Error: Unable to build project '{report.Project.ProjectPath}': {report.FailureStage} failed: {report.Error!.Message}");
            if (report.FailureSource is not null)
                output.WriteLine($"  Source: {report.FailureSource}");
            if (report.FailureDestination is not null)
                output.WriteLine($"  Destination: {report.FailureDestination}");
            var failedDocument = report.Documents.FirstOrDefault(item => item.Attempted && !item.Completed && item.Source == report.FailureSource && item.Destination == report.FailureDestination);
            if (failedDocument is not null)
                output.WriteLine($"  Output mode: {failedDocument.Mode}");
            if (report.CleanupError is not null)
            {
                string label = ReferenceEquals(report.CleanupError, report.Error) ? "Temporary output cleanup failed" : "Temporary output cleanup also failed";
                output.WriteLine($"  {label}: {report.TemporaryPath}: {report.CleanupError.Message}");
                output.WriteLine("  The temporary file may remain; inspect it before removing it.");
            }
            WriteContext(output, report);
            WriteItems(output, "Completed", report.Documents, report.AssetDirectories, report.AssetFiles, true);
            WriteItems(output, "Not attempted", report.Documents, report.AssetDirectories, report.AssetFiles, false);
            if (!report.AssetEnumerationComplete)
                output.WriteLine("Asset enumeration incomplete; total asset files and directories are unknown.");
            output.WriteLine("Earlier completed outputs and directories remain; the failed destination's state may be unknown.");
        }

        /// <summary>Writes resolved project context.</summary>
        private static void WriteContext(TextWriter output, RDocProjectBuildReport report)
        {
            output.WriteLine($"Project: {report.Project.ProjectPath}");
            output.WriteLine($"Output root: {report.Project.OutputDirectory}");
        }

        /// <summary>Writes all matching known work, grouped by type.</summary>
        private static void WriteItems(TextWriter output, string heading, IReadOnlyList<RDocProjectBuildItem> documents, IReadOnlyList<RDocProjectBuildItem> directories, IReadOnlyList<RDocProjectBuildItem> files, bool completed)
        {
            output.WriteLine($"{heading}:");
            bool any = false;
            foreach (var item in documents.Where(item => completed ? item.Completed : !item.Attempted))
            {
                WriteItem(output, completed ? "published document" : "document", item);
                any = true;
            }
            foreach (var item in directories.Where(item => completed ? item.Completed : !item.Attempted))
            {
                WriteItem(output, completed ? "prepared asset directory" : "asset directory", item);
                any = true;
            }
            foreach (var item in files.Where(item => completed ? item.Completed : !item.Attempted))
            {
                WriteItem(output, completed ? "copied asset" : "asset", item);
                any = true;
            }
            if (!any)
                output.WriteLine("  none known");
        }

        /// <summary>Writes one source-to-destination outcome.</summary>
        private static void WriteItem(TextWriter output, string label, RDocProjectBuildItem item)
        {
            string mode = item.Mode is null ? string.Empty : $" [{item.Mode}]";
            output.WriteLine($"  {label}: {item.Source} -> {item.Destination}{mode}");
        }
    }
}
