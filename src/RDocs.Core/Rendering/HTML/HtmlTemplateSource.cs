using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RDocs.Core.Rendering.HTML
{
    /// <summary>Reads trusted HTML templates from an optional override directory and the embedded kit.</summary>
    internal sealed class HtmlTemplateSource
    {
        private readonly string? _directory;

        /// <summary>Creates a template source; null selects the embedded kit.</summary>
        internal HtmlTemplateSource(string? templateDirectory)
        {
            if (templateDirectory is not null)
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(templateDirectory);
                _directory = Path.GetFullPath(templateDirectory);
            }
        }

        /// <summary>Reads an override when present, otherwise the corresponding embedded file.</summary>
        internal string Read(string filename, string role, out string source)
        {
            if (_directory is not null)
            {
                string path = Path.Combine(_directory, filename);
                ValidateDirectory(_directory, path, role);
                bool present;
                try
                {
                    File.GetAttributes(path);
                    present = true;
                }
                catch (FileNotFoundException)
                {
                    present = DirectoryContainsEntry(_directory, filename, path, role);
                }
                catch (DirectoryNotFoundException exception)
                {
                    throw new DirectoryNotFoundException($"Markdown HTML {role} template directory for '{path}' was not found.", exception);
                }
                if (present)
                {
                    source = path;
                    return MarkdownNodeRenderer.ReadTemplate(path, role);
                }
            }

            source = $"embedded:{filename}";
            string resourceName = $"RDocs.HtmlTemplates.{filename}";
            using Stream stream = typeof(HtmlTemplateSource).Assembly.GetManifestResourceStream(resourceName)
                ?? throw new FileNotFoundException($"Markdown HTML {role} template '{source}' was not found.", resourceName);
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }

        /// <summary>Checks that the supplied override directory remains accessible.</summary>
        private static void ValidateDirectory(string directory, string path, string role)
        {
            try
            {
                using IEnumerator<string> entries = Directory.EnumerateFileSystemEntries(directory).GetEnumerator();
                entries.MoveNext();
            }
            catch (DirectoryNotFoundException exception)
            {
                throw new DirectoryNotFoundException($"Markdown HTML {role} template directory for '{path}' was not found.", exception);
            }
            catch (UnauthorizedAccessException exception)
            {
                throw new UnauthorizedAccessException($"Could not access Markdown HTML {role} template directory '{directory}'.", exception);
            }
        }

        /// <summary>Validates an override directory and detects entries such as dangling links.</summary>
        private static bool DirectoryContainsEntry(string directory, string filename, string path, string role)
        {
            try
            {
                StringComparison comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
                foreach (string entry in Directory.EnumerateFileSystemEntries(directory))
                    if (string.Equals(Path.GetFileName(entry), filename, comparison))
                        return true;
                return false;
            }
            catch (DirectoryNotFoundException exception)
            {
                throw new DirectoryNotFoundException($"Markdown HTML {role} template directory for '{path}' was not found.", exception);
            }
        }

        /// <summary>Lists all files in the embedded HTML and asset kit.</summary>
        internal static IReadOnlyList<string> BuiltInFiles()
        {
            const string prefix = "RDocs.HtmlTemplates.";
            string[] files = typeof(HtmlTemplateSource).Assembly.GetManifestResourceNames()
                .Where(name => name.StartsWith(prefix, StringComparison.Ordinal))
                .Select(name => name.Substring(prefix.Length))
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToArray();
            if (!files.Contains("page.html", StringComparer.Ordinal) ||
                !files.Contains("style.css", StringComparer.Ordinal) ||
                !files.Contains("rdocs.js", StringComparer.Ordinal))
                throw new FileNotFoundException("The built-in HTML kit is incomplete.");
            return files;
        }

        /// <summary>Reads an embedded kit file without changing its bytes.</summary>
        internal static byte[] ReadBuiltInBytes(string filename)
        {
            string resourceName = $"RDocs.HtmlTemplates.{filename}";
            using Stream stream = typeof(HtmlTemplateSource).Assembly.GetManifestResourceStream(resourceName)
                ?? throw new FileNotFoundException($"Built-in template '{filename}' was not found.", resourceName);
            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            return buffer.ToArray();
        }
    }
}
