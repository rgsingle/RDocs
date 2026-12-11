using System.Collections.Generic;

namespace RDocs.Core.Parsing.Markdown
{
    /// <summary>Represents a named RDocs extension container with explicit boundaries.</summary>
    public class MarkdownExtensionContainerNode : MarkdownNode
    {
        /// <summary>Gets the registered extension name.</summary>
        public string Name { get; }
        /// <summary>Gets the opening directive's source span.</summary>
        public MarkdownSpan OpeningSpan { get; }
        /// <summary>Gets the closing directive's source span.</summary>
        public MarkdownSpan ClosingSpan { get; }

        /// <summary>Creates an extension container with source-located boundaries.</summary>
        internal MarkdownExtensionContainerNode(
            MarkdownKind kind, string name, MarkdownSpan span, MarkdownSpan openingSpan,
            MarkdownSpan closingSpan, IEnumerable<MarkdownNode> children)
            : base(kind, span, children)
        {
            Name = name;
            OpeningSpan = openingSpan;
            ClosingSpan = closingSpan;
        }
    }
}
