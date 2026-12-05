namespace RDocs.Core.Parsing.Templates
{
    /// <summary>Represents a table of contents with one list expression.</summary>
    public sealed class TocStatementTemplateSection : StatementTemplateSection
    {
        /// <summary>Gets the expression that supplies the contents entries.</summary>
        public TemplateExpressionReference Entries { get; }

        /// <summary>Gets the number of leading spaces before the standalone statement.</summary>
        public int Indentation { get; }

        /// <summary>Initializes and validates a TOC statement.</summary>
        internal TocStatementTemplateSection(TemplateStatementHeader header, int indentation) : base(header)
        {
            if (header.ExpressionReferences.Count != 1)
                throw new TemplateParseException("TOC requires one list expression.", header.KeywordLocation);
            Entries = header.ExpressionReferences[0];
            Indentation = indentation;
        }
    }
}
