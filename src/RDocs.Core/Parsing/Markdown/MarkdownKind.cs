namespace RDocs.Core.Parsing.Markdown
{
    /// Identifies a supported Markdown block or inline syntax node.
    public enum MarkdownKind
    {
        /// A block of consecutive prose lines.
        Paragraph,
        /// An ATX heading introduced by one to six # characters.
        Heading,
        /// A block of lines introduced by >.
        BlockQuote,
        /// A list introduced by numbered markers followed by . or ).
        OrderedList,
        /// A list introduced by -, +, or * markers.
        UnorderedList,
        /// An item within an ordered or unordered list.
        ListItem,
        /// A thematic break made from at least three *, -, or _ characters.
        ThematicBreak,
        /// A code block delimited by backtick or tilde fences.
        FencedCode,
        /// A table with a header and pipe-separated columns.
        Table,
        /// A header or body row within a table.
        TableRow,
        /// A cell within a table row.
        TableCell,
        /// A footnote definition introduced by [^label]:.
        FootnoteDefinition,
        /// A term followed by one or more definition descriptions.
        DefinitionList,
        /// The term in a definition list.
        DefinitionTerm,
        /// A definition introduced by a colon and whitespace.
        DefinitionDescription,
        /// Literal text within an inline or block construct.
        Text,
        /// Strong emphasis delimited by ** or __.
        Bold,
        /// Emphasis delimited by * or _.
        Italic,
        /// Inline code delimited by matching backtick runs.
        InlineCode,
        /// An inline link in [text](target) form.
        Link,
        /// An inline image in ![alt](target) form.
        Image,
        /// A footnote reference in [^label] form.
        FootnoteReference,
        /// Strikethrough text delimited by ~~.
        Strikethrough,
        /// Highlighted text delimited by ==.
        Highlight,
        /// Subscript text delimited by ~.
        Subscript,
        /// Superscript text delimited by ^.
        Superscript,
        /// An emoji shortcode in :name: form.
        Emoji
    }
}
