namespace RDocs.CLI
{
    /// <summary>
    /// Identifies the supported command-line operations.
    /// </summary>
    public enum CommandKind
    {
        /// <summary>
        /// Displays command-line usage information.
        /// </summary>
        Help,

        /// <summary>
        /// Loads and renders an RDocs document.
        /// </summary>
        Render,

        /// <summary>
        /// Renders the documents declared by a project file.
        /// </summary>
        Build,

        /// <summary>
        /// Generates a static HTML site.
        /// </summary>
        Generate
    }
}
