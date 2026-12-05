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
        /// <summary>
        /// Creates a node with immutable children and optional syntax-specific metadata.
        /// </summary>
        internal MarkdownNode(MarkdownKind kind, MarkdownSpan span, IEnumerable<MarkdownNode>? children = null, string? value = null, string? info = null, int level = 0, bool? isChecked = null)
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

        /// Gets the syntax category.
        public MarkdownKind Kind { get; }
        /// Gets the node's source-relative span and one-based location.
        public MarkdownSpan Span { get; }
        /// Gets nested syntax nodes in source order.
        public IReadOnlyList<MarkdownNode> Children { get; }
        /// Gets text, code, target, footnote label, or emoji shortcode, where applicable.
        public string? Value { get; }
        /// Gets a heading ID, code-fence info, or table-column alignment, where applicable.
        public string? Info { get; }
        /// Gets a heading level or an ordered list's starting number.
        public int Level { get; }
        /// Gets a task-list item's checked state, or null for a normal item.
        public bool? IsChecked { get; }
    }
}
