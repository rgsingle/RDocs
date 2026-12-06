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
    /// Verifies bitwise operators use C# precedence and honor parentheses.
    /// </summary>
    [TestMethod]
    [DataRow("1 | 2 & 4", 1)]
    [DataRow("1 | 3 ^ 1", 3)]
    [DataRow("7 ^ 3 & 1", 6)]
    [DataRow("(1 | 2) & 4", 0)]
    [DataRow("1 ^ 3 ^ 7", 5)]
    public void Parse_MixedBitwiseOperators_UsesPrecedence(string expression, int expected)
    {
        Assert.AreEqual(expected, Evaluate<int>(expression));
    }

    /// <summary>
    /// Verifies mixed signed and unsigned bitwise operands follow C# promotion rules.
    /// </summary>
    [TestMethod]
    public void Parse_MixedSignedUnsignedBitwiseOperands_UsesCSharpPromotion()
    {
        var result = Evaluate<object>("-1 | 0U");
        var nonNegativeConstant = Evaluate<object>("1 | 0U");
        var variables = new Dictionary<string, object?> { ["signed"] = -1 };
        var signedVariable = Evaluate<object>("signed | 0U", variables);

        Assert.AreEqual(typeof(long), result.GetType());
        Assert.AreEqual(-1L, result);
        Assert.AreEqual(typeof(uint), nonNegativeConstant.GetType());
        Assert.AreEqual(1U, nonNegativeConstant);
        Assert.AreEqual(typeof(long), signedVariable.GetType());
        Assert.AreEqual(-1L, signedVariable);
        Assert.ThrowsExactly<ExpressionParseException>(() => Evaluate<object>("-1 | 0UL"));
    }

    /// <summary>
    /// Verifies boolean bitwise precedence relative to comparisons and short-circuit operators.
    /// </summary>
    [TestMethod]
    [DataRow("true | true ^ true", true)]
    [DataRow("true ^ true & false", true)]
    [DataRow("(true | true) ^ true", false)]
    [DataRow("1 == 1 | false && false", false)]
    [DataRow("false && true | true", false)]
    public void Parse_MixedBooleanOperators_UsesPrecedence(string expression, bool expected)
    {
        Assert.AreEqual(expected, Evaluate<bool>(expression));
    }

    /// <summary>
    /// Verifies both unsigned-long suffix orders and letter cases across integer bases.
    /// </summary>
    [TestMethod]
    [DataRow("42")]
    [DataRow("0x2A")]
    [DataRow("0b101010")]
    public void Parse_UnsignedLongSuffix_ReturnsUInt64(string digits)
    {
        foreach (var suffix in new[] { "UL", "Ul", "uL", "ul", "LU", "Lu", "lU", "lu" })
        {
            object value = Evaluate<object>(digits + suffix);
            Assert.AreEqual(typeof(ulong), value.GetType(), digits + suffix);
            Assert.AreEqual(42UL, value, digits + suffix);
        }
    }

    /// <summary>
    /// Verifies duplicate and trailing integer suffix characters remain invalid.
    /// </summary>
    [TestMethod]
    [DataRow("42UU")]
    [DataRow("42LL")]
    [DataRow("42LUL")]
    [DataRow("0x2ALUU")]
    [DataRow("0b101ULx")]
    public void Parse_InvalidIntegerSuffix_ThrowsExpressionParseException(string expression)
    {
        Assert.ThrowsExactly<ExpressionParseException>(() => Evaluate<object>(expression));
    }

    [TestMethod]
    [DataRow("1.5", typeof(double), 1.5d)]
    [DataRow("1e2", typeof(double), 100d)]
    [DataRow("1.5f", typeof(float), 1.5f)]
    [DataRow("1.5m", typeof(decimal), 1.5d)]
    public void Parse_RealLiteral_ReturnsExpectedTypeAndValue(string expression, Type expectedType, double expected)
    {
        var actual = Evaluate<object>(expression);

        Assert.AreEqual(expectedType, actual.GetType());
        Assert.AreEqual(expected, Convert.ToDouble(actual));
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
    /// Verifies nested built-in collection lookups retain their runtime types for operations.
    /// </summary>
    [TestMethod]
    public void Parse_NestedCollectionLookups_ResolveRuntimeMemberAndNumericOperations()
    {
        var variables = new Dictionary<string, object?>
        {
            ["chapter"] = new Dictionary<string, object?>
            {
                ["title"] = "RDocs",
                ["count"] = 4,
                ["parts"] = new List<object?> { "first" },
            },
        };

        Assert.AreEqual("RDOCS", Evaluate<string>("chapter[\"title\"].ToUpper()", variables));
        Assert.AreEqual(5, Evaluate<int>("chapter[\"count\"] + 1", variables));
        Assert.AreEqual("FIRST", Evaluate<string>("chapter[\"parts\"][0].ToUpper()", variables));
    }

    /// <summary>
    /// Verifies collection Count remains available without exposing restricted members.
    /// </summary>
    [TestMethod]
    public void Parse_CollectionCount_AllowedWhileRestrictedMembersRemainBlocked()
    {
        var variables = new Dictionary<string, object?>
        {
            ["items"] = new List<int> { 2, 4 },
            ["chapter"] = new Dictionary<string, object?>
            {
                ["parts"] = new List<object?> { "first", "second" },
            },
        };

        Assert.AreEqual(2, Evaluate<int>("items.Count", variables));
        Assert.AreEqual(2, Evaluate<int>("chapter[\"parts\"].Count", variables));
        Assert.ThrowsExactly<ExpressionParseException>(() => Evaluate<object>("DateTime.Now"));
        Assert.ThrowsExactly<ExpressionParseException>(() => Evaluate<object>("Guid.NewGuid()"));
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
    /// Verifies types take precedence over variables while literal names can be shadowed.
    /// </summary>
    [TestMethod]
    public void Parse_TypeAndLiteralNames_PreserveResolutionOrder()
    {
        var variables = new Dictionary<string, object?>
        {
            ["Math"] = "not a type",
            ["true"] = 7,
            ["false"] = 8,
            ["null"] = 9,
            ["math"] = 10,
        };

        Assert.AreEqual(27, Evaluate<int>("Math.Max(12, 27)", variables));
        Assert.AreEqual(7, Evaluate<int>("true", variables));
        Assert.AreEqual(8, Evaluate<int>("false", variables));
        Assert.AreEqual(9, Evaluate<int>("null", variables));
        Assert.AreEqual(10, Evaluate<int>("math", variables));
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
    /// Verifies eight-digit Unicode escapes work through expression tokenization.
    /// </summary>
    [TestMethod]
    public void Parse_UnicodeEscapes_ReturnsDecodedLiterals()
    {
        Assert.AreEqual("A\U0001F600", Evaluate<string>("\"\\U00000041\\U0001F600\""));
        Assert.AreEqual('A', Evaluate<char>("'\\U00000041'"));
        Assert.AreEqual("\\U00000041", Evaluate<string>("\"\\\\U00000041\""));
        Assert.ThrowsExactly<ExpressionParseException>(() => Evaluate<char>("'\\U0001F600'"));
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

    /// <summary>
    /// Verifies null variables compare as null and promote to requested reference types.
    /// </summary>
    [TestMethod]
    public void Parse_NullVariable_PreservesNullSemantics()
    {
        var variables = new Dictionary<string, object?>
        {
            ["value"] = null,
        };

        Assert.IsNull(Evaluate<string?>("value", variables));
        Assert.IsTrue(Evaluate<bool>("value == null", variables));
        Assert.IsTrue(Evaluate<bool>("null == value", variables));
    }

    /// <summary>
    /// Verifies logical operators do not evaluate a failing right operand when short-circuited.
    /// </summary>
    [TestMethod]
    [DataRow("false && values[5] == 0", false)]
    [DataRow("true || values[5] == 0", true)]
    public void Parse_LogicalOperator_ShortCircuitsRightOperand(string expression, bool expected)
    {
        var variables = new Dictionary<string, object?>
        {
            ["values"] = Array.Empty<int>(),
        };

        Assert.AreEqual(expected, Evaluate<bool>(expression, variables));
    }

    /// <summary>
    /// Verifies integer division by zero preserves the runtime exception shape.
    /// </summary>
    [TestMethod]
    public void Parse_IntegerDivisionByZero_ThrowsDivideByZeroException()
    {
        Assert.ThrowsExactly<DivideByZeroException>(() => Evaluate<int>("10 / 0"));
    }

    /// <summary>
    /// Verifies documented checked integer arithmetic rejects overflow at evaluation time.
    /// </summary>
    [TestMethod]
    [DataRow("2147483647 + 1")]
    [DataRow("-2147483648 - 1")]
    [DataRow("46341 * 46341")]
    [DataRow("-(-2147483648)")]
    public void Parse_IntegerOverflow_ThrowsOverflowException(string expression)
    {
        Assert.ThrowsExactly<OverflowException>(() => Evaluate<int>(expression));
    }

    /// <summary>
    /// Verifies unsupported types and side-effecting members remain outside the expression surface.
    /// </summary>
    [TestMethod]
    [DataRow("File.ReadAllText(\"secret\")", "File")]
    [DataRow("DateTime.Now", "Now")]
    [DataRow("Guid.NewGuid()", "NewGuid")]
    [DataRow("Guid.newguid()", "NewGuid")]
    [DataRow("DateTime.get_now()", "get_Now")]
    [DataRow("probe.Run()", "Run")]
    public void Parse_UnsafeMemberAccess_ThrowsExpressionParseException(string expression, string member)
    {
        var variables = new Dictionary<string, object?>
        {
            ["probe"] = new UnsafeProbe(),
        };

        var exception = Assert.ThrowsExactly<ExpressionParseException>(() => Evaluate<object>(expression, variables));

        StringAssert.Contains(exception.Message, member);
    }

    /// <summary>
    /// Verifies missing members and unsupported indexes fail while parsing.
    /// </summary>
    [TestMethod]
    public void Parse_InvalidMemberAndIndexAccess_ThrowsExpressionParseException()
    {
        var variables = new Dictionary<string, object?>
        {
            ["text"] = "RDocs",
            ["matrix"] = new int[1, 1],
        };

        var member = Assert.ThrowsExactly<ExpressionParseException>(
            () => Evaluate<object>("text.Missing", variables));
        var index = Assert.ThrowsExactly<ExpressionParseException>(
            () => Evaluate<object>("matrix[0]", variables));

        StringAssert.Contains(member.Message, "Missing");
        StringAssert.Contains(index.Message, "multi-dimensional");
    }

    /// <summary>
    /// Verifies arbitrary indexers are outside the safe expression boundary.
    /// </summary>
    [TestMethod]
    public void Parse_UnsupportedIndexer_ThrowsExpressionParseException()
    {
        var variables = new Dictionary<string, object?>
        {
            ["probe"] = new UnsafeProbe(),
        };

        var exception = Assert.ThrowsExactly<ExpressionParseException>(
            () => Evaluate<object>("probe[\"value\"]", variables));

        StringAssert.Contains(exception.Message, "Indexing type");
    }

    /// <summary>
    /// Verifies parameter-array overloads are ranked and invoked without indexing past declarations.
    /// </summary>
    [TestMethod]
    [DataRow("string.Concat(\"R\", \"Docs\")", "RDocs")]
    [DataRow("string.Concat(\"R\", \"Docs\", \"!\")", "RDocs!")]
    public void Parse_ParamsMethodInvocation_ReturnsExpectedResult(string expression, string expected)
    {
        Assert.AreEqual(expected, Evaluate<string>(expression));
    }

    /// <summary>
    /// Verifies element access preserves array, dictionary, and null runtime failures.
    /// </summary>
    [TestMethod]
    public void Parse_ElementAccess_RuntimeFailures_PreserveExceptionShape()
    {
        var variables = new Dictionary<string, object?>
        {
            ["values"] = Array.Empty<int>(),
            ["lookup"] = new Dictionary<string, int>(),
            ["empty"] = (object?)null,
        };

        Assert.ThrowsExactly<IndexOutOfRangeException>(
            () => Evaluate<object>("values[0]", variables));
        Assert.ThrowsExactly<KeyNotFoundException>(
            () => Evaluate<object>("lookup[\"missing\"]", variables));
        var exception = Assert.ThrowsExactly<InvalidOperationException>(
            () => Evaluate<object>("empty[0]", variables));
        StringAssert.Contains(exception.Message, "null value");
    }

    /// <summary>
    /// Verifies equally applicable static and instance overloads are diagnosed as ambiguous.
    /// </summary>
    [TestMethod]
    [DataRow("Convert.ToString(null)", "Convert")]
    [DataRow("text.CompareTo(null)", "String")]
    public void Parse_AmbiguousMethodInvocation_ThrowsExpressionParseException(string expression, string typeName)
    {
        var variables = new Dictionary<string, object?>
        {
            ["text"] = "RDocs",
        };

        var exception = Assert.ThrowsExactly<ExpressionParseException>(
            () => Evaluate<object>(expression, variables));

        StringAssert.Contains(exception.Message, "Ambiguous invocation");
        StringAssert.Contains(exception.Message, typeName);
    }

    /// <summary>
    /// Verifies syntax diagnostics identify the zero-based offending token position.
    /// </summary>
    [TestMethod]
    [DataRow("missing", 0)]
    [DataRow("1 + true", 2)]
    [DataRow("text.Missing", 5)]
    [DataRow("text[\"x\"]", 4)]
    [DataRow("1 2", 2)]
    [DataRow("(1", 2)]
    public void Parse_InvalidSyntax_ReportsOffendingPosition(string expression, int expectedPosition)
    {
        var variables = new Dictionary<string, object?>
        {
            ["text"] = "RDocs",
        };

        var exception = Assert.ThrowsExactly<ExpressionParseException>(
            () => Evaluate<object>(expression, variables));

        Assert.AreEqual(expectedPosition, exception.Position);
    }

    /// <summary>
    /// Provides an intentionally unsafe object for access-boundary tests.
    /// </summary>
    private sealed class UnsafeProbe
    {
        /// <summary>
        /// Provides an unsafe custom indexer for access-boundary tests.
        /// </summary>
        public int this[string key] => key.Length;

        /// <summary>
        /// Performs a simulated unsafe side effect.
        /// </summary>
        public int Run() => 1;
    }

    /// <summary>
    /// Parses, compiles, and executes an expression with the requested result type.
    /// </summary>
    private static T Evaluate<T>(string expression, IReadOnlyDictionary<string, object?>? variables = null)
    {
        var parsed = new ExpressionParser(expression, variables).Parse(typeof(T));
        return Expression.Lambda<Func<T>>(parsed).Compile()();
    }
}
