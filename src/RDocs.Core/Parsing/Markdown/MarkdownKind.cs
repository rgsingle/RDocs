namespace RDocs.Core.Parsing.Markdown
{
    /// <summary>Identifies a supported Markdown block or inline syntax node.</summary>
    public enum MarkdownKind
    {
        /// <summary>A block of consecutive prose lines.</summary>
        Paragraph,
        /// <summary>An ATX heading introduced by one to six # characters.</summary>
        Heading,
        /// <summary>A block of lines introduced by &gt;.</summary>
        BlockQuote,
        /// <summary>A list introduced by numbered markers followed by . or ).</summary>
        OrderedList,
        /// <summary>A list introduced by -, +, or * markers.</summary>
        UnorderedList,
        /// <summary>An item within an ordered or unordered list.</summary>
        ListItem,
        /// <summary>A thematic break made from at least three *, -, or _ characters.</summary>
        ThematicBreak,
        /// <summary>A code block delimited by backtick or tilde fences.</summary>
        FencedCode,
        /// <summary>A table with a header and pipe-separated columns.</summary>
        Table,
        /// <summary>A header or body row within a table.</summary>
        TableRow,
        /// <summary>A cell within a table row.</summary>
        TableCell,
        /// <summary>A footnote definition introduced by [^label]:.</summary>
        FootnoteDefinition,
        /// <summary>A term followed by one or more definition descriptions.</summary>
        DefinitionList,
        /// <summary>The term in a definition list.</summary>
        DefinitionTerm,
        /// <summary>A definition introduced by a colon and whitespace.</summary>
        DefinitionDescription,
        /// <summary>Literal text within an inline or block construct.</summary>
        Text,
        /// <summary>Strong emphasis delimited by ** or __.</summary>
        Bold,
        /// <summary>Emphasis delimited by * or _.</summary>
        Italic,
        /// <summary>Inline code delimited by matching backtick runs.</summary>
        InlineCode,
        /// <summary>An inline link in [text](target) form.</summary>
        Link,
        /// <summary>An inline image in ![alt](target) form.</summary>
        Image,
        /// <summary>A footnote reference in [^label] form.</summary>
        FootnoteReference,
        /// <summary>Strikethrough text delimited by ~~.</summary>
        Strikethrough,
        /// <summary>Highlighted text delimited by ==.</summary>
        Highlight,
        /// <summary>Subscript text delimited by ~.</summary>
        Subscript,
        /// <summary>Superscript text delimited by ^.</summary>
        Superscript,
        /// <summary>An emoji shortcode in :name: form.</summary>
        Emoji,
        /// <summary>A sequence of procedure steps.</summary>
        Procedure,
        /// <summary>One step in a procedure.</summary>
        ProcedureStep,
        /// <summary>An optional procedure or step title.</summary>
        ProcedureTitle,
        /// <summary>A registered RDocs extension container without a specialized kind.</summary>
        ExtensionContainer,
        /// <summary>An optional title belonging to a generic extension container.</summary>
        ExtensionTitle,
        /// <summary>A validated interactive input within a procedure step.</summary>
        ProcedureInput
    }
}
