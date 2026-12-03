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
    public void ParseStringAndUnescape_ValidString_ReturnsUnescapedValue(string text, string expected)
    {
        var actual = StringParser.ParseStringAndUnescape(text, 0);

        Assert.AreEqual(expected, actual);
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
}
