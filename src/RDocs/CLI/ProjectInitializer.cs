using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using RDocs.Core.Parsing.Templates;
using RDocs.Core.Projects;
using RDocs.Core.Rendering.HTML;

namespace RDocs.CLI
{
    /// <summary>Creates a runnable project while preserving existing filesystem content.</summary>
    internal static class ProjectInitializer
    {
        private const string ProjectYaml =
            "sourceDirectory: content\ntemplateDirectory: html-templates\noutputDirectory: output\n" +
            "documents:\n  - input: index.rdoc\n    output: index.html\n" +
            "assets:\n  source: ../assets\n  destination: assets\n";
        private const string ExampleDocument =
            "title: \"Welcome\"\n---\n# {{ title }}\n\nYour RDocs project is ready.\n";

        /// <summary>Creates an example project in a new or existing empty directory.</summary>
        internal static string Create(string directory) => Create(directory, null);

        /// <summary>Creates a project and reports entries published into an existing directory.</summary>
        internal static string Create(string directory, Action<string>? afterEntryPublished)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(directory);
            string target = Path.GetFullPath(directory);
            string? parent = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(target));
            if (parent is null || !Directory.Exists(parent))
                throw new DirectoryNotFoundException($"Project parent directory for '{target}' does not exist.");
            ProjectPaths.CheckPath(target);
            if (File.Exists(target))
                throw new IOException($"Project path '{target}' is an existing file.");
            bool existing = Directory.Exists(target);
            if (existing && Directory.EnumerateFileSystemEntries(target).Any())
                throw new IOException($"Project directory '{target}' is not empty.");

            string stage = Path.Combine(parent, $".rdocs-init-{Guid.NewGuid():N}");
            var createdFiles = new List<string>();
            var createdDirectories = new List<string>();
            bool publishedPartial = false;
            Exception? failure = null;
            try
            {
                if (File.Exists(stage) || Directory.Exists(stage))
                    throw new IOException($"Staging path '{stage}' already exists.");
                Directory.CreateDirectory(stage);
                createdDirectories.Add(stage);
                string templates = Path.Combine(stage, "html-templates");
                string content = Path.Combine(stage, "content");
                string procedureIncludes = Path.Combine(content, "_includes");
                string assets = Path.Combine(stage, "assets");
                foreach (string path in new[] { templates, content, procedureIncludes, assets })
                {
                    Directory.CreateDirectory(path);
                    createdDirectories.Add(path);
                }
                foreach (string filename in HtmlTemplateSource.BuiltInFiles())
                    Write(Path.Combine(filename == "style.css" || filename == "rdocs.js" ? assets : templates, filename),
                        HtmlTemplateSource.ReadBuiltInBytes(filename), createdFiles);
                Write(Path.Combine(procedureIncludes, "procedure.rdoc"),
                    ProcedureTemplateSource.ReadBuiltInBytes(), createdFiles);
                Write(Path.Combine(content, "index.rdoc"), Encoding.UTF8.GetBytes(ExampleDocument), createdFiles);
                Write(Path.Combine(stage, "project.yaml"), Encoding.UTF8.GetBytes(ProjectYaml), createdFiles);

                ProjectPaths.CheckPath(target);
                if (!existing)
                {
                    Directory.Move(stage, target);
                    createdFiles.Clear();
                    createdDirectories.Clear();
                    return target;
                }

                var moved = new HashSet<string>(ProjectPaths.Comparer);
                foreach (string name in new[] { "project.yaml", "content", "html-templates", "assets" })
                {
                    ProjectPaths.CheckPath(target);
                    if (!Directory.Exists(target) ||
                        Directory.EnumerateFileSystemEntries(target).Any(path => !moved.Contains(Path.GetFileName(path))))
                        throw new IOException($"Project directory '{target}' changed during initialization; existing content was preserved.");
                    string source = Path.Combine(stage, name);
                    string destination = Path.Combine(target, name);
                    if (Directory.Exists(source))
                        Directory.Move(source, destination);
                    else
                        File.Move(source, destination);
                    moved.Add(name);
                    publishedPartial = true;
                    createdFiles.RemoveAll(path => ProjectPaths.IsWithin(path, source));
                    createdDirectories.RemoveAll(path => ProjectPaths.IsWithin(path, source));
                    afterEntryPublished?.Invoke(name);
                }
                return target;
            }
            catch (Exception exception)
            {
                failure = exception;
                if (publishedPartial)
                    exception.Data["RDocs.InitPartialTarget"] = target;
                throw;
            }
            finally
            {
                try
                {
                    foreach (string file in createdFiles)
                        if (File.Exists(file))
                            File.Delete(file);
                    for (int i = createdDirectories.Count - 1; i >= 0; i--)
                        if (Directory.Exists(createdDirectories[i]))
                            Directory.Delete(createdDirectories[i]);
                }
                catch (Exception cleanupException)
                {
                    if (failure is null)
                        throw;
                    failure.Data["RDocs.InitCleanupError"] = cleanupException;
                }
            }
        }

        /// <summary>Writes a new staged file and records it for cleanup.</summary>
        private static void Write(string path, byte[] bytes, List<string> createdFiles)
        {
            using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            createdFiles.Add(path);
            stream.Write(bytes);
        }
    }
}
