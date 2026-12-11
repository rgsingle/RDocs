using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace RDocs.Core.Parsing.Markdown
{
    /// <summary>
    /// Holds the original source and the document's top-level Markdown nodes.
    /// </summary>
    public sealed class MarkdownDocument
    {
        /// <summary>Gets the original Markdown text.</summary>
        public string Source { get; }
        /// <summary>Gets the parsed top-level blocks.</summary>
        public IReadOnlyList<MarkdownNode> Blocks { get; }
        /// <summary>Gets source-located errors encountered while parsing extensions.</summary>
        public IReadOnlyList<MarkdownDiagnostic> Diagnostics { get; }

        /// <summary>
        /// Initializes a document with a source snapshot and its parsed blocks.
        /// </summary>
        internal MarkdownDocument(string source, IEnumerable<MarkdownNode> blocks, IEnumerable<MarkdownDiagnostic> diagnostics)
        {
            Source = source;
            Blocks = new ReadOnlyCollection<MarkdownNode>(new List<MarkdownNode>(blocks));
            Diagnostics = new ReadOnlyCollection<MarkdownDiagnostic>(new List<MarkdownDiagnostic>(diagnostics));
        }
    }
}
