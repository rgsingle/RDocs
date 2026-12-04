namespace RDocs.Core.Parsing.Markdown
{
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
}
