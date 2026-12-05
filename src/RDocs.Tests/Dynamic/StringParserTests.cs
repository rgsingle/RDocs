using RDocs.Dynamic;

namespace RDocs.Tests.Dynamic;

[TestClass]
public sealed class StringParserTests
{
    /// <summary>
    /// Parses and validates string and unescape valid string returns unescaped value.
    /// </summary>
    [TestMethod]
    [DataRow("\"RDocs\"", "RDocs")]
    [DataRow("'R'", "R")]
    [DataRow("\"line\\nnext\"", "line\nnext")]
    [DataRow("\"tab\\tvalue\"", "tab\tvalue")]
    [DataRow("\"quoted: \\\"value\\\"\"", "quoted: \"value\"")]
    [DataRow("'\\''", "'")]
    [DataRow("\"\\U00000041\"", "A")]
    [DataRow("\"\\U0001F600\"", "\U0001F600")]
    [DataRow("\"\\U0010FFFF\"", "\U0010FFFF")]
    [DataRow("\"\\\\U00000041\"", "\\U00000041")]
    [DataRow("\"line\\n\\U00000041\\tend\"", "line\nA\tend")]
    [DataRow("\"\\x4\"", "\u0004")]
    [DataRow("\"\\x41Z\"", "AZ")]
    [DataRow("\"\\x12345\"", "\u12345")]
    [DataRow("\"\\u0041\"", "A")]
    public void ParseStringAndUnescape_ValidString_ReturnsUnescapedValue(string text, string expected)
    {
        var actual = StringParser.ParseStringAndUnescape(text, 0);

        Assert.AreEqual(expected, actual);
    }

    /// <summary>
    /// Verifies Unicode escapes can represent individual UTF-16 surrogate code units.
    /// </summary>
    [TestMethod]
    public void ParseStringAndUnescape_SurrogateEscape_ReturnsCodeUnit()
    {
        var actual = StringParser.ParseStringAndUnescape("\"\\U0000D800\"", 0);

        Assert.AreEqual(1, actual.Length);
        Assert.AreEqual('\uD800', actual[0]);
    }

    /// <summary>
    /// Parses and validates string and unescape text too short throws expression parse exception.
    /// </summary>
    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("x")]
    public void ParseStringAndUnescape_TextTooShort_ThrowsExpressionParseException(string? text)
    {
        var exception = Assert.ThrowsExactly<ExpressionParseException>(
            () => StringParser.ParseStringAndUnescape(text!, 4));

        Assert.AreEqual(4, exception.Position);
    }

    /// <summary>
    /// Parses and validates string and unescape missing opening quote throws expression parse exception.
    /// </summary>
    [TestMethod]
    public void ParseStringAndUnescape_MissingOpeningQuote_ThrowsExpressionParseException()
    {
        Assert.ThrowsExactly<ExpressionParseException>(
            () => StringParser.ParseStringAndUnescape("text\"", 0));
    }

    /// <summary>
    /// Parses and validates string and unescape unclosed string throws expression parse exception.
    /// </summary>
    [TestMethod]
    public void ParseStringAndUnescape_UnclosedString_ThrowsExpressionParseException()
    {
        Assert.ThrowsExactly<ExpressionParseException>(
            () => StringParser.ParseStringAndUnescape("\"text'", 0));
    }

    /// <summary>
    /// Parses and validates string and unescape invalid escape sequence throws expression parse exception.
    /// </summary>
    [TestMethod]
    public void ParseStringAndUnescape_InvalidEscapeSequence_ThrowsExpressionParseException()
    {
        var exception = Assert.ThrowsExactly<ExpressionParseException>(
            () => StringParser.ParseStringAndUnescape("\"\\q\"", 9));

        Assert.AreEqual(9, exception.Position);
        Assert.IsNotNull(exception.InnerException);
    }

    /// <summary>
    /// Verifies hexadecimal escapes require at least one valid digit.
    /// </summary>
    [TestMethod]
    public void ParseStringAndUnescape_EmptyHexEscape_ThrowsExpressionParseException()
    {
        Assert.ThrowsExactly<ExpressionParseException>(
            () => StringParser.ParseStringAndUnescape("\"\\x\"", 2));
    }

    /// <summary>
    /// Verifies malformed Unicode escapes report the literal source position.
    /// </summary>
    [TestMethod]
    [DataRow("\"\\U0000004\"")]
    [DataRow("\"\\U0000004G\"")]
    [DataRow("\"\\U00110000\"")]
    [DataRow("\"\\UFFFFFFFF\"")]
    public void ParseStringAndUnescape_InvalidUnicodeEscape_ThrowsExpressionParseException(string literal)
    {
        var exception = Assert.ThrowsExactly<ExpressionParseException>(
            () => StringParser.ParseStringAndUnescape(literal, 9));

        Assert.AreEqual(9, exception.Position);
    }
}
