namespace RDocs.Core.Parsing.Markdown
{
    /// <summary>Describes a Markdown extension error in the evaluated Markdown source.</summary>
    public sealed class MarkdownDiagnostic
    {
        /// <summary>Gets the diagnostic message.</summary>
        public string Message { get; }
        /// <summary>Gets the location of the error.</summary>
        public MarkdownSpan Span { get; }

        /// <summary>Creates a source-located diagnostic.</summary>
        internal MarkdownDiagnostic(string message, MarkdownSpan span)
        {
            Message = message;
            Span = span;
        }
    }
}
