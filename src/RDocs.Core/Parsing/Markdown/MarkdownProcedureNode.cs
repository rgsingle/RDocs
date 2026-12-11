using System.Collections.Generic;

namespace RDocs.Core.Parsing.Markdown
{
    /// <summary>Represents a procedure extension and its ordered steps.</summary>
    public sealed class MarkdownProcedureNode : MarkdownExtensionContainerNode
    {
        /// <summary>Creates a procedure with its directive spans and children.</summary>
        internal MarkdownProcedureNode(
            MarkdownSpan span, MarkdownSpan openingSpan, MarkdownSpan closingSpan,
            IEnumerable<MarkdownNode> children)
            : base(MarkdownKind.Procedure, "procedure", span, openingSpan, closingSpan, children)
        {
        }
    }
}
