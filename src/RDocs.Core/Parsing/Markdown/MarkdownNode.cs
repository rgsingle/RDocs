using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace RDocs.Core.Parsing.Markdown
{
    /// <summary>
    /// Represents one immutable Markdown syntax node.
    /// </summary>
    public sealed class MarkdownNode
    {
        /// <summary>Gets the syntax category.</summary>
        public MarkdownKind Kind { get; }
        /// <summary>Gets the node's source-relative span and one-based location.</summary>
        public MarkdownSpan Span { get; }
        /// <summary>Gets nested syntax nodes in source order.</summary>
        public IReadOnlyList<MarkdownNode> Children { get; }
        /// <summary>Gets text, code, target, footnote label, or emoji shortcode, where applicable.</summary>
        public string? Value { get; }
        /// <summary>Gets a heading ID, code-fence info, or table-column alignment, where applicable.</summary>
        public string? Info { get; }
        /// <summary>Gets a heading level or an ordered list's starting number.</summary>
        public int Level { get; }
        /// <summary>Gets a task-list item's checked state, or null for a normal item.</summary>
        public bool? IsChecked { get; }

        /// <summary>
        /// Creates a node with immutable children and optional syntax-specific metadata.
        /// </summary>
        internal MarkdownNode(
            MarkdownKind kind,
            MarkdownSpan span,
            IEnumerable<MarkdownNode>? children = null,
            string? value = null,
            string? info = null,
            int level = 0,
            bool? isChecked = null
        )
        {
            Kind = kind;
            Span = span;
            Children = new ReadOnlyCollection<MarkdownNode>(
                new List<MarkdownNode>(children ?? Array.Empty<MarkdownNode>()));
            Value = value;
            Info = info;
            Level = level;
            IsChecked = isChecked;
        }
    }
}
