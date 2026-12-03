using RDocs.Dynamic;
using System.Linq.Expressions;

namespace RDocs.Tests.Dynamic;

[TestClass]
public sealed class ExpressionParserTests
{
    /// <summary>
    /// Parses and validates arithmetic expression returns expected result.
    /// </summary>
    [TestMethod]
    [DataRow("2 + 3 * 4", 14)]
    [DataRow("(2 + 3) * 4", 20)]
    [DataRow("20 / 5 - 1", 3)]
    [DataRow("17 % 5", 2)]
    [DataRow("2 << 3", 16)]
    [DataRow("16 >> 2", 4)]
    [DataRow("5 & 3", 1)]
    [DataRow("5 ^ 3", 6)]
    [DataRow("4 | 1", 5)]
    public void Parse_ArithmeticExpression_ReturnsExpectedResult(string expression, int expected)
    {
        var actual = Evaluate<int>(expression);

        Assert.AreEqual(expected, actual);
    }

    /// <summary>
    /// Parses and validates comparison and logical expression returns expected result.
    /// </summary>
    [TestMethod]
    [DataRow("3 < 5 && 10 >= 10", true)]
    [DataRow("3 > 5 || 2 != 1", true)]
    [DataRow("true and false", false)]
    [DataRow("false or true", true)]
    [DataRow("not false", true)]
    [DataRow("not true and false or true", true)]
    [DataRow("true && false", false)]
    [DataRow("true ^ false", true)]
    [DataRow("true ^ true", false)]
    [DataRow("!false", true)]
    [DataRow("5 == 5", true)]
    [DataRow("5 <> 5", false)]
    public void Parse_ComparisonAndLogicalExpression_ReturnsExpectedResult(string expression, bool expected)
    {
        var actual = Evaluate<bool>(expression);

        Assert.AreEqual(expected, actual);
    }

    /// <summary>
    /// Parses and validates variable property and method access returns expected result.
    /// </summary>
    [TestMethod]
    public void Parse_VariablePropertyAndMethodAccess_ReturnsExpectedResult()
    {
        var variables = new Dictionary<string, object?>
        {
            ["text"] = "rdocs",
        };

        var length = Evaluate<int>("text.Length", variables);
        var uppercase = Evaluate<string>("text.ToUpper()", variables);

        Assert.AreEqual(5, length);
        Assert.AreEqual("RDOCS", uppercase);
    }

    /// <summary>
    /// Parses and validates array element access returns expected element.
    /// </summary>
    [TestMethod]
    public void Parse_ArrayElementAccess_ReturnsExpectedElement()
    {
        var variables = new Dictionary<string, object?>
        {
            ["values"] = new[] { 4, 8, 15, 16, 23, 42 },
        };

        var actual = Evaluate<int>("values[5]", variables);

        Assert.AreEqual(42, actual);
    }

    /// <summary>
    /// Parses and validates indexer access returns expected value.
    /// </summary>
    [TestMethod]
    public void Parse_IndexerAccess_ReturnsExpectedValue()
    {
        var variables = new Dictionary<string, object?>
        {
            ["values"] = new Dictionary<string, int> { ["answer"] = 42 },
        };

        var actual = Evaluate<int>("values[\"answer\"]", variables);

        Assert.AreEqual(42, actual);
    }

    /// <summary>
    /// Parses and validates static method invocation returns expected result.
    /// </summary>
    [TestMethod]
    public void Parse_StaticMethodInvocation_ReturnsExpectedResult()
    {
        var actual = Evaluate<int>("Math.Max(12, 27)");

        Assert.AreEqual(27, actual);
    }

    /// <summary>
    /// Performs the constructor null expression throws argument null exception operation.
    /// </summary>
    [TestMethod]
    public void Constructor_NullExpression_ThrowsArgumentNullException()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => new ExpressionParser(null!, null));
    }

    /// <summary>
    /// Parses and validates adjacent string literals returns unquoted concatenated value.
    /// </summary>
    [TestMethod]
    public void Parse_AdjacentStringLiterals_ReturnsUnquotedConcatenatedValue()
    {
        var actual = Evaluate<string>("\"R\" \"Docs\"");

        Assert.AreEqual("RDocs", actual);
    }

    /// <summary>
    /// Parses and validates escaped quote in string returns unescaped value.
    /// </summary>
    [TestMethod]
    public void Parse_EscapedQuoteInString_ReturnsUnescapedValue()
    {
        var actual = Evaluate<string>("\"value: \\\"RDocs\\\"\"");

        Assert.AreEqual("value: \"RDocs\"", actual);
    }

    /// <summary>
    /// Parses and validates escaped single quote character returns character.
    /// </summary>
    [TestMethod]
    public void Parse_EscapedSingleQuoteCharacter_ReturnsCharacter()
    {
        var actual = Evaluate<char>("'\\''");

        Assert.AreEqual('\'', actual);
    }

    /// <summary>
    /// Parses and validates string concatenation coerces non string operand.
    /// </summary>
    [TestMethod]
    public void Parse_StringConcatenation_CoercesNonStringOperand()
    {
        var actual = Evaluate<string>("\"RDocs \" + 10");

        Assert.AreEqual("RDocs 10", actual);
    }

    /// <summary>
    /// Parses and validates with requested result type promotes value.
    /// </summary>
    [TestMethod]
    public void Parse_WithRequestedResultType_PromotesValue()
    {
        var actual = Evaluate<long>("42");

        Assert.AreEqual(42L, actual);
    }

    /// <summary>
    /// Parses and validates null constant promotes to reference type.
    /// </summary>
    [TestMethod]
    public void Parse_NullConstant_PromotesToReferenceType()
    {
        var actual = Evaluate<string?>("null");

        Assert.IsNull(actual);
    }

    /// <summary>
    /// Parses and validates unknown identifier throws expression parse exception.
    /// </summary>
    [TestMethod]
    public void Parse_UnknownIdentifier_ThrowsExpressionParseException()
    {
        var exception = Assert.ThrowsExactly<ExpressionParseException>(() => Evaluate<int>("missing"));

        StringAssert.Contains(exception.Message, "Unknown identifier 'missing'");
    }

    /// <summary>
    /// Parses and validates invalid operator operands throws expression parse exception.
    /// </summary>
    [TestMethod]
    [DataRow("1 - \"x\"", "Operator '-' incompatible")]
    [DataRow("true < false", "Operator '<' incompatible")]
    public void Parse_InvalidOperatorOperands_ThrowsExpressionParseException(string expression, string message)
    {
        var exception = Assert.ThrowsExactly<ExpressionParseException>(() => Evaluate<object>(expression));

        StringAssert.Contains(exception.Message, message);
    }

    /// <summary>
    /// Parses and validates null propagation operator throws not supported exception.
    /// </summary>
    [TestMethod]
    public void Parse_NullPropagationOperator_ThrowsNotSupportedException()
    {
        var variables = new Dictionary<string, object?>
        {
            ["value"] = new object(),
        };

        Assert.ThrowsExactly<NotSupportedException>(() => Evaluate<object>("value?.ToString()", variables));
    }

    /// <summary>
    /// Parses and validates trailing input throws expression parse exception.
    /// </summary>
    [TestMethod]
    public void Parse_TrailingInput_ThrowsExpressionParseException()
    {
        Assert.ThrowsExactly<ExpressionParseException>(() => Evaluate<int>("1 2"));
    }

    private static T Evaluate<T>(string expression, IReadOnlyDictionary<string, object?>? variables = null)
    {
        var parsed = new ExpressionParser(expression, variables).Parse(typeof(T));
        return Expression.Lambda<Func<T>>(parsed).Compile()();
    }
}
