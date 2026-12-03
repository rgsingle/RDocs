namespace RDocs.Dynamic
{
    /// <summary>
    /// TokenId which defines the text which is parsed.
    /// </summary>
    internal enum TokenId
    {
        Unknown,
        End,

        Identifier,

        StringLiteral,
        IntegerLiteral,
        RealLiteral,

        // !
        Exclamation,

        // % (Modulus Operator)
        Percent,

        // &
        Ampersand,

        // ^
        Caret,

        // (
        OpenParen,

        // )
        CloseParen,

        // {
        OpenCurlyParen,

        // }
        CloseCurlyParen,

        // *
        Asterisk,

        // +
        Plus,

        // ,
        Comma,

        // -
        Minus,

        // .
        Dot,

        // /
        Slash,

        // :
        Colon,

        // <
        LessThan,

        // =
        Equal,

        // >
        GreaterThan,

        // ?
        Question,

        // [
        OpenBracket,

        // ]
        CloseBracket,

        // |
        Bar,

        // !=
        ExclamationEqual,

        // &&
        DoubleAmpersand,

        // <=
        LessThanEqual,

        // <>
        LessGreater,

        // ==
        DoubleEqual,

        // >=
        GreaterThanEqual,

        // ||
        DoubleBar,

        // >> (Shift Operator)
        DoubleGreaterThan,

        // << (Shift Operator)
        DoubleLessThan,

        // ??
        NullCoalescing,

        // =>
        Lambda,

        // ?.
        NullPropagation
    }

    internal static class TokenIdExtensions
    {
        /// <summary>
        /// Determines whether equality operator applies.
        /// </summary>
        internal static bool IsEqualityOperator(this TokenId tokenId) =>
            tokenId is TokenId.Equal or TokenId.DoubleEqual or TokenId.ExclamationEqual or TokenId.LessGreater;

        /// <summary>
        /// Determines whether comparison operator applies.
        /// </summary>
        internal static bool IsComparisonOperator(this TokenId tokenId) =>
            tokenId is TokenId.Equal or TokenId.DoubleEqual or TokenId.ExclamationEqual or TokenId.LessGreater or
                TokenId.GreaterThan or TokenId.GreaterThanEqual or TokenId.LessThan or TokenId.LessThanEqual;
    }
}
