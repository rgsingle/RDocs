using RDocs.Dynamic;
using System.Linq.Expressions;

namespace RDocs.Tests.Dynamic;

[TestClass]
public sealed class NumberParserTests
{
    /// <summary>
    /// Parses and validates integer literal valid literal returns expected type and value.
    /// </summary>
    [TestMethod]
    [DataRow("42", typeof(int), 42)]
    [DataRow("42U", typeof(uint), 42U)]
    [DataRow("42L", typeof(long), 42L)]
    [DataRow("0xFF", typeof(int), 255)]
    [DataRow("0b101010", typeof(int), 42)]
    [DataRow("0b101010U", typeof(uint), 42U)]
    [DataRow("0b101010L", typeof(long), 42L)]
    [DataRow("-42", typeof(int), -42)]
    [DataRow("-42L", typeof(long), -42L)]
    [DataRow("-2147483648", typeof(int), -2147483648)]
    [DataRow("2147483648", typeof(uint), 2147483648U)]
    public void ParseIntegerLiteral_ValidLiteral_ReturnsExpectedTypeAndValue(
        string literal,
        Type expectedType,
        object expected
    )
    {
        var expression = NumberParser.ParseIntegerLiteral(0, literal);

        Assert.AreEqual(expectedType, expression.Type);
        Assert.AreEqual(expected, expression.Value);
    }

    /// <summary>
    /// Parses and validates real literal valid literal returns expected type and value.
    /// </summary>
    [TestMethod]
    [DataRow("1.5", 'd', typeof(double), 1.5d)]
    [DataRow("1.5", 'f', typeof(float), 1.5f)]
    [DataRow("1e3", 'd', typeof(double), 1000d)]
    public void ParseRealLiteral_ValidLiteral_ReturnsExpectedTypeAndValue(
        string literal,
        char qualifier,
        Type expectedType,
        object expected
    )
    {
        var expression = NumberParser.ParseRealLiteral(0, literal, false, qualifier);

        Assert.AreEqual(expectedType, expression.Type);
        Assert.AreEqual(expected, expression.Value);
    }

    /// <summary>
    /// Parses and validates real literal decimal qualifier returns decimal value.
    /// </summary>
    [TestMethod]
    public void ParseRealLiteral_DecimalQualifier_ReturnsDecimalValue()
    {
        var expression = NumberParser.ParseRealLiteral(0, "1.5", false, 'm');

        Assert.AreEqual(typeof(decimal), expression.Type);
        Assert.AreEqual(1.5m, expression.Value);
    }

    /// <summary>
    /// Verifies an explicit decimal suffix rejects values outside the decimal range.
    /// </summary>
    [TestMethod]
    public void ParseRealLiteral_DecimalQualifierOutOfRange_ThrowsExpressionParseException()
    {
        Assert.ThrowsExactly<ExpressionParseException>(() =>
            NumberParser.ParseRealLiteral(6, "79228162514264337593543950336", false, 'm'));
    }

    /// <summary>
    /// Parses and validates real literal qualified literal strips suffix.
    /// </summary>
    [TestMethod]
    public void ParseRealLiteral_QualifiedLiteral_StripsSuffix()
    {
        var expression = NumberParser.ParseRealLiteral(0, "12.5F", true);

        Assert.AreEqual(typeof(float), expression.Type);
        Assert.AreEqual(12.5f, expression.Value);
    }

    /// <summary>
    /// Parses and validates integer literal negative float suffix preserves sign and type.
    /// </summary>
    [TestMethod]
    public void ParseIntegerLiteral_NegativeFloatSuffix_PreservesSignAndType()
    {
        var expression = NumberParser.ParseIntegerLiteral(0, "-12.5F");

        Assert.AreEqual(typeof(float), expression.Type);
        Assert.AreEqual(-12.5f, expression.Value);
    }

    /// <summary>
    /// Parses and validates integer literal negative decimal suffix preserves sign and type.
    /// </summary>
    [TestMethod]
    public void ParseIntegerLiteral_NegativeDecimalSuffix_PreservesSignAndType()
    {
        var expression = NumberParser.ParseIntegerLiteral(0, "-12.5M");

        Assert.AreEqual(typeof(decimal), expression.Type);
        Assert.AreEqual(-12.5m, expression.Value);
    }

    /// <summary>
    /// Parses and validates integer literal out of range literal throws expression parse exception.
    /// </summary>
    [TestMethod]
    [DataRow("4294967296U")]
    [DataRow("9223372036854775808L")]
    [DataRow("18446744073709551616")]
    [DataRow("0b11111111111111111111111111111111111111111111111111111111111111111")]
    public void ParseIntegerLiteral_OutOfRangeLiteral_ThrowsExpressionParseException(string literal)
    {
        var exception = Assert.ThrowsExactly<ExpressionParseException>(
            () => NumberParser.ParseIntegerLiteral(3, literal));

        Assert.AreEqual(3, exception.Position);
    }

    /// <summary>
    /// Parses and validates integer literal empty text throws argument null exception.
    /// </summary>
    [TestMethod]
    [DataRow("", 0)]
    [DataRow(" ", 0)]
    public void ParseIntegerLiteral_EmptyText_ThrowsArgumentNullException(string literal, int position)
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => NumberParser.ParseIntegerLiteral(position, literal));
    }

    /// <summary>
    /// Parses and validates integer literal invalid literal throws expression parse exception.
    /// </summary>
    [TestMethod]
    [DataRow("0b102")]
    [DataRow("not-a-number")]
    [DataRow("12FM")]
    public void ParseIntegerLiteral_InvalidLiteral_ThrowsExpressionParseException(string literal)
    {
        Assert.ThrowsExactly<ExpressionParseException>(() => NumberParser.ParseIntegerLiteral(7, literal));
    }

    /// <summary>
    /// Parses and validates real literal repeated qualifier throws expression parse exception.
    /// </summary>
    [TestMethod]
    public void ParseRealLiteral_RepeatedQualifier_ThrowsExpressionParseException()
    {
        Assert.ThrowsExactly<ExpressionParseException>(() =>
            NumberParser.ParseRealLiteral(2, "1.5FM", true));
    }

    /// <summary>
    /// Parses and validates number valid value for type returns parsed value.
    /// </summary>
    [TestMethod]
    [DataRow("42", typeof(byte), (byte)42)]
    [DataRow("-7", typeof(short), (short)-7)]
    [DataRow("12.5", typeof(double), 12.5d)]
    public void ParseNumber_ValidValueForType_ReturnsParsedValue(string text, Type type, object expected)
    {
        var actual = NumberParser.ParseNumber(text, type);

        Assert.AreEqual(expected, actual);
    }

    /// <summary>
    /// Parses and validates number invalid value or unsupported type returns null.
    /// </summary>
    [TestMethod]
    [DataRow("256", typeof(byte))]
    [DataRow("invalid", typeof(int))]
    [DataRow("1", typeof(string))]
    public void ParseNumber_InvalidValueOrUnsupportedType_ReturnsNull(string text, Type type)
    {
        var actual = NumberParser.ParseNumber(text, type);

        Assert.IsNull(actual);
    }
}
