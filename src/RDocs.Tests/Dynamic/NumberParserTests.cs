using RDocs.Dynamic;
using System.Linq.Expressions;

namespace RDocs.Tests.Dynamic;

[TestClass]
public sealed class NumberParserTests
{
    [TestMethod]
    [DataRow("42", typeof(int), 42)]
    [DataRow("42U", typeof(uint), 42U)]
    [DataRow("42L", typeof(long), 42L)]
    [DataRow("0xFF", typeof(int), 255)]
    [DataRow("0b101010", typeof(int), 42)]
    [DataRow("-42", typeof(int), -42)]
    [DataRow("2147483648", typeof(uint), 2147483648U)]
    public void ParseIntegerLiteral_ValidLiteral_ReturnsExpectedTypeAndValue(string literal, Type expectedType, object expected)
    {
        var expression = NumberParser.ParseIntegerLiteral(0, literal);

        Assert.AreEqual(expectedType, expression.Type);
        Assert.AreEqual(expected, expression.Value);
    }

    [TestMethod]
    [DataRow("1.5", 'd', typeof(double), 1.5d)]
    [DataRow("1.5", 'f', typeof(float), 1.5f)]
    [DataRow("1e3", 'd', typeof(double), 1000d)]
    public void ParseRealLiteral_ValidLiteral_ReturnsExpectedTypeAndValue(
        string literal,
        char qualifier,
        Type expectedType,
        object expected)
    {
        var expression = NumberParser.ParseRealLiteral(0, literal, false, qualifier);

        Assert.AreEqual(expectedType, expression.Type);
        Assert.AreEqual(expected, expression.Value);
    }

    [TestMethod]
    public void ParseRealLiteral_DecimalQualifier_ReturnsDecimalValue()
    {
        var expression = NumberParser.ParseRealLiteral(0, "1.5", false, 'm');

        Assert.AreEqual(typeof(decimal), expression.Type);
        Assert.AreEqual(1.5m, expression.Value);
    }

    [TestMethod]
    public void ParseRealLiteral_QualifiedLiteral_StripsSuffix()
    {
        var expression = NumberParser.ParseRealLiteral(0, "12.5F", true);

        Assert.AreEqual(typeof(float), expression.Type);
        Assert.AreEqual(12.5f, expression.Value);
    }

    [TestMethod]
    [DataRow("", 0)]
    [DataRow(" ", 0)]
    public void ParseIntegerLiteral_EmptyText_ThrowsArgumentNullException(string literal, int position)
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => NumberParser.ParseIntegerLiteral(position, literal));
    }

    [TestMethod]
    [DataRow("0b102")]
    [DataRow("not-a-number")]
    public void ParseIntegerLiteral_InvalidLiteral_ThrowsExpressionParseException(string literal)
    {
        Assert.ThrowsExactly<ExpressionParseException>(() => NumberParser.ParseIntegerLiteral(7, literal));
    }

    [TestMethod]
    [DataRow("42", typeof(byte), (byte)42)]
    [DataRow("-7", typeof(short), (short)-7)]
    [DataRow("12.5", typeof(double), 12.5d)]
    public void ParseNumber_ValidValueForType_ReturnsParsedValue(string text, Type type, object expected)
    {
        var actual = NumberParser.ParseNumber(text, type);

        Assert.AreEqual(expected, actual);
    }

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
