using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace RDocs.Core.Parsing.Markdown
{
    /// <summary>
    /// Holds the original source and the document's top-level Markdown nodes.
    /// </summary>
    public sealed class MarkdownDocument
    {
        /// <summary>
        /// Initializes a document with a source snapshot and its parsed blocks.
        /// </summary>
        internal MarkdownDocument(string source, IEnumerable<MarkdownNode> blocks)
        {
            Source = source;
            Blocks = new ReadOnlyCollection<MarkdownNode>(new List<MarkdownNode>(blocks));
        }

        /// Gets the original Markdown text.
        public string Source { get; }
        /// Gets the parsed top-level blocks.
        public IReadOnlyList<MarkdownNode> Blocks { get; }
    }
}
