using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace RDocs.Core.Parsing.Markdown;

/// <summary>
/// Identifies a supported Markdown block or inline syntax node.
/// </summary>
public enum MarkdownKind
{
    Paragraph, Heading, BlockQuote, OrderedList, UnorderedList, ListItem,
    ThematicBreak, FencedCode, Table, TableRow, TableCell, FootnoteDefinition,
    DefinitionList, DefinitionTerm, DefinitionDescription, Text, Bold, Italic,
    InlineCode, Link, Image, FootnoteReference, Strikethrough, Highlight,
    Subscript, Superscript, Emoji
}

/// <summary>
/// Describes a half-open character span within the original Markdown source.
/// </summary>
public readonly record struct MarkdownSpan(int Start, int Length, int Line, int Column);

/// <summary>
/// Represents one immutable Markdown syntax node.
/// </summary>
public sealed class MarkdownNode
{
    /// <summary>
    /// Creates a node with immutable children and optional syntax-specific metadata.
    /// </summary>
    internal MarkdownNode(
        MarkdownKind kind, MarkdownSpan span, IEnumerable<MarkdownNode>? children = null,
        string? value = null, string? info = null, int level = 0, bool? isChecked = null)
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
}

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

    /// <summary>Gets the original Markdown text.</summary>
    public string Source { get; }
    /// <summary>Gets the parsed top-level blocks.</summary>
    public IReadOnlyList<MarkdownNode> Blocks { get; }
}
