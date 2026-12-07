using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RDocs.Core.Rendering.HTML
{
    /// <summary>Reads trusted HTML templates from a directory or the embedded kit.</summary>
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

        /// <summary>Identifies a template in validation diagnostics.</summary>
        internal string Describe(string filename) =>
            _directory is null ? $"embedded:{filename}" : Path.Combine(_directory, filename);

        /// <summary>Reads a named template without falling back between sources.</summary>
        internal string Read(string filename, string role)
        {
            if (_directory is not null)
                return MarkdownNodeRenderer.ReadTemplate(Path.Combine(_directory, filename), role);

            string resourceName = $"RDocs.HtmlTemplates.{filename}";
            using Stream stream = typeof(HtmlTemplateSource).Assembly.GetManifestResourceStream(resourceName)
                ?? throw new FileNotFoundException($"Markdown HTML {role} template '{Describe(filename)}' was not found.", resourceName);
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }

        /// <summary>Lists all files in the embedded HTML and CSS kit.</summary>
        internal static IReadOnlyList<string> BuiltInFiles()
        {
            const string prefix = "RDocs.HtmlTemplates.";
            string[] files = typeof(HtmlTemplateSource).Assembly.GetManifestResourceNames()
                .Where(name => name.StartsWith(prefix, StringComparison.Ordinal))
                .Select(name => name.Substring(prefix.Length))
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToArray();
            if (!files.Contains("page.html", StringComparer.Ordinal) ||
                !files.Contains("rdocs.css", StringComparer.Ordinal))
                throw new FileNotFoundException("The built-in HTML/CSS kit is incomplete.");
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
