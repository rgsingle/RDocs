namespace RDocs.Dynamic
{
    /// <summary>
    /// Token
    /// </summary>
    internal struct Token
    {
        /// <summary>
        /// The TokenId.
        /// </summary>
        public TokenId Id { get; set; }

        /// <summary>
        /// The text.
        /// </summary>
        public string Text { get; set; }

        /// <summary>
        /// The position.
        /// </summary>
        public int Pos { get; set; }
    }
}
