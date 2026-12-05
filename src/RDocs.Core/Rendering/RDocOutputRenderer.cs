using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using RDocs.Core.Parsing.Markdown;
using RDocs.Core.Projects;
using RDocs.Core.Rendering.HTML;

namespace RDocs.Core.Rendering
{
    /// <summary>Renders an RDoc as raw text or, for an HTML destination, as a page.</summary>
    public static class RDocOutputRenderer
    {
        /// <summary>Evaluates a document and selects the output format from the destination extension.</summary>
        /// <param name="inputPath">Path of the input document.</param>
        /// <param name="outputPath">Final output path, used to select the format.</param>
        /// <param name="overrides">Shallow, case-sensitive data overrides.</param>
        /// <param name="templateDirectory">Directory containing HTML templates, required for HTML.</param>
        /// <param name="template">Optional HTML page template filename.</param>
        /// <param name="assetBasePath">Relative URL prefix for assets in HTML page templates.</param>
        /// <returns>The rendered output.</returns>
        public static string Render(string inputPath, string outputPath, IReadOnlyDictionary<string, object?> overrides, string? templateDirectory = null, string? template = null, string assetBasePath = "")
            => RenderCore(inputPath, outputPath, overrides, templateDirectory, template, assetBasePath, null);

        /// <summary>Renders a project document with its explicitly configured sidebar data.</summary>
        /// <param name="inputPath">Path of the input document.</param>
        /// <param name="outputPath">Final output path, used to select the format.</param>
        /// <param name="overrides">Shallow, case-sensitive data overrides.</param>
        /// <param name="templateDirectory">Directory containing HTML templates, required for HTML.</param>
        /// <param name="template">Optional HTML page template filename.</param>
        /// <param name="sidebarNavigation">Validated, immutable project sidebar entries.</param>
        /// <returns>The rendered output.</returns>
        internal static string RenderProject(string inputPath, string outputPath, IReadOnlyDictionary<string, object?> overrides, string? templateDirectory, string? template, IReadOnlyList<SidebarNavigationItem> sidebarNavigation)
            => RenderProject(inputPath, outputPath, overrides, templateDirectory, template, sidebarNavigation, string.Empty);

        /// <summary>Renders a project document with sidebar data and a relative asset prefix.</summary>
        internal static string RenderProject(string inputPath, string outputPath, IReadOnlyDictionary<string, object?> overrides, string? templateDirectory, string? template, IReadOnlyList<SidebarNavigationItem> sidebarNavigation, string assetBasePath)
            => RenderCore(inputPath, outputPath, overrides, templateDirectory, template, assetBasePath, sidebarNavigation);

        /// <summary>Evaluates an RDoc and applies HTML rendering when selected by the destination.</summary>
        private static string RenderCore(string inputPath, string outputPath, IReadOnlyDictionary<string, object?> overrides, string? templateDirectory, string? template, string assetBasePath, IReadOnlyList<SidebarNavigationItem>? sidebarNavigation)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(inputPath);
            ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);
            ArgumentNullException.ThrowIfNull(overrides);
            var data = new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>(overrides, StringComparer.Ordinal));
            string result = new RDocRenderer(new RDocDocument(Path.GetFullPath(inputPath)), data).Render();
            if (!string.Equals(Path.GetExtension(outputPath), ".html", StringComparison.OrdinalIgnoreCase))
                return result;

            ArgumentException.ThrowIfNullOrWhiteSpace(templateDirectory);
            return new MarkdownRenderer(
                new MarkdownParser().Parse(result),
                templateDirectory,
                title: null,
                pageTemplateFilename: template ?? "page.html",
                assetBasePath,
                sidebarNavigation).Render();
        }
    }
}
