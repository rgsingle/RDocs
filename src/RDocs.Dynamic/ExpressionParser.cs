using RDocs.Dynamic.Helpers;
using RDocs.Dynamic.SupportedOperands;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;

namespace RDocs.Dynamic
{
    /// <summary>
    /// Parses supported expression syntax into executable expression trees.
    /// </summary>
    public class ExpressionParser
    {
        // Bound retained runtime types and delegates; insertion order controls eviction.
        /// <summary>
        /// Defines the index accessor cache limit value.
        /// </summary>
        private const int IndexAccessorCacheLimit = 256;
        /// <summary>
        /// Stores the index accessors state.
        /// </summary>
        private static readonly ConcurrentDictionary<IndexSignature, Func<object, object?[], object?>> _indexAccessors = new();
        /// <summary>
        /// Stores the index accessor order state.
        /// </summary>
        private static readonly Queue<IndexSignature> _indexAccessorOrder = new();
        /// <summary>
        /// Stores the index accessor lock state.
        /// </summary>
        private static readonly object _indexAccessorLock = new();
        /// <summary>
        /// Stores C# reserved and contextual keywords from the Microsoft Learn reference.
        /// </summary>
        private static readonly HashSet<string> _csharpKeywords = new(StringComparer.Ordinal)
        {
            "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char",
            "checked", "class", "const", "continue", "decimal", "default", "delegate",
            "do", "double", "else", "enum", "event", "explicit", "extern", "false",
            "finally", "fixed", "float", "for", "foreach", "goto", "if", "implicit",
            "in", "int", "interface", "internal", "is", "lock", "long", "namespace",
            "new", "null", "object", "operator", "out", "override", "params", "private",
            "protected", "public", "readonly", "ref", "return", "sbyte", "sealed",
            "short", "sizeof", "stackalloc", "static", "string", "struct", "switch",
            "this", "throw", "true", "try", "typeof", "uint", "ulong", "unchecked",
            "unsafe", "ushort", "using", "virtual", "void", "volatile", "while",
            "add", "allows", "alias", "and", "ascending", "args", "async", "await",
            "by", "closed", "descending", "dynamic", "equals", "extension", "field",
            "file", "from", "get", "global", "group", "init", "into", "join", "let",
            "managed", "nameof", "nint", "not", "notnull", "nuint", "on", "or",
            "orderby", "partial", "record", "remove", "required", "safe", "scoped",
            "select", "set", "unmanaged", "union", "value", "var", "when", "where",
            "with", "yield"
        };
        /// <summary>
        /// Stores the variables state.
        /// </summary>
        private readonly IReadOnlyDictionary<string, object?> _variables;
        /// <summary>
        /// Stores values known from safe built-in collection lookups during parsing.
        /// </summary>
        private readonly Dictionary<Expression, object?> _knownValues = new();
        /// <summary>
        /// Stores the internal keywords state.
        /// </summary>
        private readonly IReadOnlyDictionary<string, object> _internalKeywords;
        /// <summary>
        /// Stores the lexer state.
        /// </summary>
        private readonly ExpressionLexer _lexer;
        /// <summary>
        /// Stores the current token state.
        /// </summary>
        private Token currentToken;

        /// <summary>
        /// Initializes a parser for an expression and an optional variable scope.
        /// </summary>
        public ExpressionParser(string expression, IReadOnlyDictionary<string, object?>? variables)
        {
            ArgumentNullException.ThrowIfNull(expression);

            _variables = variables ?? new Dictionary<string, object?>();
            _lexer = new ExpressionLexer(expression);

            _internalKeywords = new Dictionary<string, object>()
            {
                { "true", Expression.Constant(true) },
                { "false", Expression.Constant(false) },
                { "null", Expression.Constant(null) },
            };

            NextToken();
        }

        /// <summary>
        /// Determines whether a name is reserved for a data variable or loop binding.
        /// </summary>
        public static bool IsReservedVariableName(string name) =>
            TypeFinder.TryFindTypeByName(name, out _) ||
            _csharpKeywords.Contains(name) ||
            ExpressionLexer.GetIdentifierTokenId(name) != TokenId.Identifier;

        /// <summary>
        /// Parses the expression and optionally promotes it to a requested result type.
        /// </summary>
        public Expression Parse(Type? resultType)
        {
            Expression? expr = ParseOrOperator();

            // Cast to result type
            if (resultType != null)
            {
                if ((expr = ExpressionPromoter.Promote(expr, resultType, true, false)) == null)
                {
                    throw ParseError("Expression of type '{0}' expected", TypeHelper.GetTypeName(resultType));
                }
            }

            ValidateToken(TokenId.End);

            return expr;
        }

        // Or operator
        // - ||
        // - Or
        // - OrElse
        /// <summary>
        /// Parses and validates or operator.
        /// </summary>
        private Expression ParseOrOperator()
        {
            Expression left = ParseAndOperator();
            while (currentToken.Id == TokenId.DoubleBar)
            {
                Token op = currentToken;
                NextToken();

                Expression right = ParseAndOperator();
                ExpressionPromoter.CheckAndPromoteOperands(typeof(ILogicalSignatures), op.Id, op.Text, ref left, ref right, op.Pos);
                left = Expression.OrElse(left, right);
            }
            return left;
        }

        // And operator
        // - &&
        // - And
        // - AndAlso
        /// <summary>
        /// Parses and validates and operator.
        /// </summary>
        private Expression ParseAndOperator()
        {
            Expression left = ParseBitwiseOrOperator();
            while (currentToken.Id == TokenId.DoubleAmpersand)
            {
                Token op = currentToken;
                NextToken();

                Expression right = ParseBitwiseOrOperator();
                ExpressionPromoter.CheckAndPromoteOperands(typeof(ILogicalSignatures), op.Id, op.Text, ref left, ref right, op.Pos);
                left = Expression.AndAlso(left, right);
            }
            return left;
        }

        /// <summary>
        /// Parses bitwise OR after the higher-precedence XOR operators.
        /// </summary>
        private Expression ParseBitwiseOrOperator() => ParseBitwiseOperator(TokenId.Bar, ParseBitwiseXorOperator);

        /// <summary>
        /// Parses bitwise XOR after the higher-precedence AND operators.
        /// </summary>
        private Expression ParseBitwiseXorOperator() => ParseBitwiseOperator(TokenId.Caret, ParseBitwiseAndOperator);

        /// <summary>
        /// Parses bitwise AND after comparison operators.
        /// </summary>
        private Expression ParseBitwiseAndOperator(
        ) => ParseBitwiseOperator(TokenId.Ampersand, ParseComparisonOperator);

        /// <summary>
        /// Parses a left-associative bitwise operator at its precedence level.
        /// </summary>
        private Expression ParseBitwiseOperator(TokenId operatorId, Func<Expression> parseOperand)
        {
            Expression left = parseOperand();

            while (currentToken.Id == operatorId)
            {
                Token op = currentToken;
                NextToken();
                Expression right = parseOperand();

                if (left.Type.GetTypeInfo().IsEnum || right.Type.GetTypeInfo().IsEnum)
                {
                    throw new NotImplementedException($"Operator '{op.Text}' not supported for enumerators.");
                }

                if (left.Type == typeof(string) || right.Type == typeof(string))
                {
                    throw new NotImplementedException($"Operator '{op.Text}' not supported for strings. For string concatenation, use '+' operator.");
                }

                switch (op.Id)
                {
                    case TokenId.Ampersand:
                        if (!ExpressionHelper.TryPromoteBitwiseOperands(ref left, ref right))
                            throw new ExpressionParseException(
                                $"Operator '{op.Text}' is incompatible with operand types '{TypeHelper.GetTypeName(left.Type)}' and '{TypeHelper.GetTypeName(right.Type)}'",
                                op.Pos);
                        left = Expression.And(left, right);
                        break;

                    case TokenId.Caret:
                        if (!ExpressionHelper.TryPromoteBitwiseOperands(ref left, ref right))
                            throw new ExpressionParseException(
                                $"Operator '{op.Text}' is incompatible with operand types '{TypeHelper.GetTypeName(left.Type)}' and '{TypeHelper.GetTypeName(right.Type)}'",
                                op.Pos);
                        left = Expression.ExclusiveOr(left, right);
                        break;

                    case TokenId.Bar:
                        if (!ExpressionHelper.TryPromoteBitwiseOperands(ref left, ref right))
                            throw new ExpressionParseException(
                                $"Operator '{op.Text}' is incompatible with operand types '{TypeHelper.GetTypeName(left.Type)}' and '{TypeHelper.GetTypeName(right.Type)}'",
                                op.Pos);
                        left = Expression.Or(left, right);
                        break;
                }
            }

            return left;
        }

        // =, ==, !=, <>, >, >=, <, <= operators
        /// <summary>
        /// Parses and validates comparison operator.
        /// </summary>
        private Expression ParseComparisonOperator()
        {
            Expression left = ParseShiftOperator();
            while (currentToken.Id.IsComparisonOperator())
            {
                bool typesAreSameAndImplementCorrectInterface = false;

                Token op = currentToken;
                NextToken();

                Expression right = ParseShiftOperator();

                if (left.Type == right.Type)
                {
                    if (op.Id.IsEqualityOperator() && !left.Type.GetTypeInfo().IsValueType)
                    {
                        typesAreSameAndImplementCorrectInterface = true;
                    }

                    var interfaces = left.Type.GetInterfaces().Where(x => x.GetTypeInfo().IsGenericType);
                    if (op.Id.IsEqualityOperator() && !typesAreSameAndImplementCorrectInterface)
                    {
                        typesAreSameAndImplementCorrectInterface = interfaces.Any(x => x.GetGenericTypeDefinition() == typeof(IEquatable<>));
                    }
                    else if (!op.Id.IsEqualityOperator())
                    {
                        typesAreSameAndImplementCorrectInterface = left.Type != typeof(bool) &&
                            interfaces.Any(x => x.GetGenericTypeDefinition() == typeof(IComparable<>));
                    }
                }

                if (!typesAreSameAndImplementCorrectInterface)
                {
                    if (TypeHelper.HasImplicitConversion(right.Type, left.Type))
                    {
                        right = Expression.Convert(right, left.Type);
                    }
                    else if (TypeHelper.HasImplicitConversion(left.Type, right.Type))
                    {
                        left = Expression.Convert(left, right.Type);
                    }
                    else
                    {
                        ExpressionPromoter.CheckAndPromoteOperands(op.Id.IsEqualityOperator() ? typeof(IEqualitySignatures) : typeof(IRelationalSignatures), op.Id, op.Text, ref left, ref right, op.Pos);
                    }
                }

                switch (op.Id)
                {
                    case TokenId.Equal:
                    case TokenId.DoubleEqual:
                        left = ExpressionHelper.Equal(left, right);
                        break;
                    case TokenId.ExclamationEqual:
                    case TokenId.LessGreater:
                        left = ExpressionHelper.NotEqual(left, right);
                        break;
                    case TokenId.GreaterThan:
                        left = ExpressionHelper.GreaterThan(left, right);
                        break;
                    case TokenId.GreaterThanEqual:
                        left = ExpressionHelper.GreaterThanEqual(left, right);
                        break;
                    case TokenId.LessThan:
                        left = ExpressionHelper.LessThan(left, right);
                        break;
                    case TokenId.LessThanEqual:
                        left = ExpressionHelper.LessThanEqual(left, right);
                        break;
                }
            }

            return left;
        }

        // <<, >> operators
        /// <summary>
        /// Parses and validates shift operator.
        /// </summary>
        private Expression ParseShiftOperator()
        {
            Expression left = ParseAddition();

            while (currentToken.Id == TokenId.DoubleLessThan || currentToken.Id == TokenId.DoubleGreaterThan)
            {
                Token op = currentToken;
                NextToken();

                Expression right = ParseAddition();
                switch (op.Id)
                {
                    case TokenId.DoubleLessThan:
                        ExpressionPromoter.CheckAndPromoteOperands(typeof(IShiftSignatures), op.Id, op.Text, ref left, ref right, op.Pos);
                        left = Expression.LeftShift(left, right);
                        break;
                    case TokenId.DoubleGreaterThan:
                        ExpressionPromoter.CheckAndPromoteOperands(typeof(IShiftSignatures), op.Id, op.Text, ref left, ref right, op.Pos);
                        left = Expression.RightShift(left, right);
                        break;
                }
            }
            return left;
        }

        // +, - operators
        /// <summary>
        /// Parses and validates addition.
        /// </summary>
        private Expression ParseAddition()
        {
            Expression left = ParseArithmetic();
            while (currentToken.Id is TokenId.Plus or TokenId.Minus)
            {
                Token op = currentToken;
                NextToken();

                Expression right = ParseArithmetic();
                switch (op.Id)
                {
                    case TokenId.Plus:
                        if (left.Type == typeof(string) || right.Type == typeof(string))
                        {
                            left = ExpressionHelper.StringConcat(left, right);
                        }
                        else
                        {
                            ExpressionPromoter.CheckAndPromoteOperands(typeof(IArithmeticSignatures), op.Id, op.Text, ref left, ref right, op.Pos);
                            left = ExpressionHelper.Add(left, right);
                        }
                        break;

                    case TokenId.Minus:
                        ExpressionPromoter.CheckAndPromoteOperands(typeof(IArithmeticSignatures), op.Id, op.Text, ref left, ref right, op.Pos);
                        left = ExpressionHelper.Subtract(left, right);
                        break;
                }
            }
            return left;
        }

        // *, /, %, mod operators
        /// <summary>
        /// Parses and validates arithmetic.
        /// </summary>
        private Expression ParseArithmetic()
        {
            Expression left = ParseUnary();
            while (currentToken.Id is TokenId.Asterisk or TokenId.Slash or TokenId.Percent)
            {
                Token op = currentToken;
                NextToken();

                Expression right = ParseUnary();
                ExpressionPromoter.CheckAndPromoteOperands(typeof(IArithmeticSignatures), op.Id, op.Text, ref left, ref right, op.Pos);

                switch (op.Id)
                {
                    case TokenId.Asterisk:
                        left = ExpressionHelper.Multiply(left, right);
                        break;

                    case TokenId.Slash:
                        left = Expression.Divide(left, right);
                        break;

                    case TokenId.Percent:
                        left = Expression.Modulo(left, right);
                        break;
                }
            }
            return left;
        }

        /// <summary>
        /// Parses and validates unary.
        /// </summary>
        private Expression ParseUnary()
        {
            if (currentToken.Id == TokenId.Minus || currentToken.Id == TokenId.Exclamation)
            {
                Token op = currentToken;

                NextToken();

                if (op.Id == TokenId.Minus && currentToken.Id is TokenId.IntegerLiteral or TokenId.RealLiteral)
                {
                    currentToken.Text = "-" + currentToken.Text;
                    currentToken.Pos = op.Pos;
                    return ParsePrimary();
                }

                Expression expr = ParseUnary();

                if (op.Id == TokenId.Minus)
                {
                    ExpressionPromoter.CheckAndPromoteOperand(typeof(INegationSignatures), op.Text, ref expr, op.Pos);
                    expr = ExpressionHelper.Negate(expr);
                }
                else
                {
                    ExpressionPromoter.CheckAndPromoteOperand(typeof(INotSignatures), op.Text, ref expr, op.Pos);
                    expr = Expression.Not(expr);
                }

                return expr;
            }

            return ParsePrimary();
        }


        /// <summary>
        /// Parses and validates primary.
        /// </summary>
        private Expression ParsePrimary()
        {
            var expr = ParsePrimaryStart();

            while (true)
            {
                if (currentToken.Id == TokenId.Dot)
                {
                    NextToken();
                    expr = ParseMemberAccess(null, expr);
                }
                else if (currentToken.Id == TokenId.NullPropagation)
                {
                    throw new NotSupportedException("null propagating operator not supported");
                }
                else if (currentToken.Id == TokenId.OpenBracket)
                {
                    expr = ParseElementAccess(expr);
                }
                else
                {
                    break;
                }
            }

            return expr;
        }

        /// <summary>
        /// Parses and validates primary start.
        /// </summary>
        private Expression ParsePrimaryStart()
        {
            switch (currentToken.Id)
            {
                case TokenId.Identifier:
                    return ParseIdentifier();

                case TokenId.StringLiteral:
                    return ParseStringLiteral();

                case TokenId.IntegerLiteral:
                    return ParseIntegerLiteral();

                case TokenId.RealLiteral:
                    return ParseRealLiteral();

                case TokenId.OpenParen:
                    return ParseParenExpression();

                default:
                    throw ParseError("Expression expected");
            }
        }

        /// <summary>
        /// Parses and validates string literal.
        /// </summary>
        private Expression ParseStringLiteral()
        {
            ValidateToken(TokenId.StringLiteral);

            var parsedStringValue = StringParser.ParseStringAndUnescape(currentToken.Text, currentToken.Pos);

            if (currentToken.Text[0] == '\'')
            {
                if (parsedStringValue.Length != 1)
                    throw ParseError("Character literal must contain exactly one character");

                NextToken();
                return Expression.Constant(parsedStringValue[0]);
            }

            NextToken();
            while (currentToken.Id == TokenId.StringLiteral && currentToken.Text[0] == '"')
            {
                parsedStringValue += StringParser.ParseStringAndUnescape(currentToken.Text, currentToken.Pos);
                NextToken();
            }

            return Expression.Constant(parsedStringValue);
        }

        /// <summary>
        /// Parses and validates integer literal.
        /// </summary>
        private Expression ParseIntegerLiteral()
        {
            ValidateToken(TokenId.IntegerLiteral);

            string text = currentToken.Text;
            var tokenPosition = currentToken.Pos;

            NextToken();

            return NumberParser.ParseIntegerLiteral(tokenPosition, text);
        }

        /// <summary>
        /// Parses and validates real literal.
        /// </summary>
        private Expression ParseRealLiteral()
        {
            ValidateToken(TokenId.RealLiteral);

            var text = currentToken.Text;
            var tokenPosition = currentToken.Pos;

            NextToken();

            return NumberParser.ParseRealLiteral(tokenPosition, text, true);
        }

        /// <summary>
        /// Parses and validates paren expression.
        /// </summary>
        private Expression ParseParenExpression()
        {
            ValidateToken(TokenId.OpenParen, "'(' expected");
            NextToken();

            Expression e = ParseOrOperator();

            ValidateToken(TokenId.CloseParen, "')' or operator expected");
            NextToken();

            return e;
        }

        /// <summary>
        /// Parses and validates identifier.
        /// </summary>
        private Expression ParseIdentifier()
        {
            ValidateToken(TokenId.Identifier);

            if (TypeFinder.TryFindTypeByName(currentToken.Text, out var type))
            {
                NextToken();
                ValidateToken(TokenId.Dot, "'.' or '(' or string literal expected");
                NextToken();

                return ParseMemberAccess(type, null);
            }
            else if (_variables.TryGetValue(currentToken.Text, out var value) ||
                _internalKeywords.TryGetValue(currentToken.Text, out value))
            {
                var expr = value as Expression;

                if (expr == null)
                {
                    expr = Expression.Constant(value);
                    if (value != null)
                        _knownValues[expr] = value;
                }

                NextToken();

                return expr;
            }

            throw ParseError("Unknown identifier '{0}'", currentToken.Text);
        }

        /// <summary>
        /// Parses a member reference or method invocation after an optional receiver.
        /// </summary>
        private Expression ParseMemberAccess(Type? type, Expression? expression, string? id = null)
        {
            var errorPos = currentToken.Pos;

            // In case the expression is not null and the type is null, get the type from the expression.
            if (expression != null)
            {
                type ??= expression.Type;
            }

            // In case the id is not defined, get it and move the TextParser forward.
            if (id == null)
            {
                ValidateToken(TokenId.Identifier, "Identifier expected");

                id = currentToken.Text;
                NextToken();
            }

            if (!TypeFinder.IsSafeMember(type!, id))
                throw new ExpressionParseException(
                    string.Format(CultureInfo.CurrentCulture, "Member '{0}' is not available on type '{1}'", id, TypeHelper.GetTypeName(type)),
                    errorPos);

            // Method Call
            if (currentToken.Id == TokenId.OpenParen)
            {
                NextToken();

                Expression[] args = currentToken.Id != TokenId.CloseParen
                    ? ParseArguments()
                    : Array.Empty<Expression>();

                ValidateToken(TokenId.CloseParen, "')' or ',' expected");
                NextToken();

                switch (MethodFinder.FindMethod(type, id, expression == null, ref expression, ref args, out var methodBase))
                {
                    case 0:
                        throw ParseErrorAt(errorPos, "No applicable method '{0}' exists in type '{1}'", id, TypeHelper.GetTypeName(type));

                    case 1:
                        var method = (MethodInfo)methodBase!;
                        if (!TypeFinder.IsSafeResolvedMethod(type!, method))
                            throw new ExpressionParseException(
                                string.Format(CultureInfo.CurrentCulture, "Member '{0}' is not available on type '{1}'", method.Name, TypeHelper.GetTypeName(type)),
                                errorPos);

                        MethodInfo methodToCall = method;

                        if (method.IsGenericMethod)
                        {
                            var genericParameters = method.GetParameters().Where(p => p.ParameterType.IsGenericParameter);
                            var typeArguments = genericParameters.Select(a => args[a.Position].Type);
                            methodToCall = method.MakeGenericMethod(typeArguments.ToArray());
                        }

                        return MethodFinder.CallMethod(expression, methodToCall, args);

                    default:
                        throw ParseErrorAt(errorPos, "Ambiguous invocation of method '{0}' in type '{1}'", id, TypeHelper.GetTypeName(type));
                }
            }

            // Nested Enum
            if (TypeHelper.TryParseEnum(id, type, out var enumValue))
            {
                return Expression.Constant(enumValue);
            }

            // Property or Field Access
            if (TypeHelper.TryFindPropertyOrField(type!, id, expression, out var propertyOrFieldExpression))
            {
                if (!TypeFinder.IsSafeResolvedMember(type!, ((MemberExpression)propertyOrFieldExpression).Member))
                    throw new ExpressionParseException(
                        string.Format(CultureInfo.CurrentCulture, "Member '{0}' is not available on type '{1}'", id, TypeHelper.GetTypeName(type)),
                        errorPos);

                return propertyOrFieldExpression;
            }

            // This could be enum like "A.B.C.MyEnum.Value1".
            //
            // Or it's a nested (static) class with a
            // - static property like "NestedClass.MyProperty"
            // - static method like "NestedClass.MyMethod"
            if (currentToken.Id is TokenId.Dot)
            {
                return ParseAsEnumOrNestedClass(id);
            }

            throw ParseErrorAt(errorPos, "No property or field '{0}' exists in type '{1}'", id, TypeHelper.GetTypeName(type));
        }

        /// <summary>
        /// Parses and validates as enum or nested class.
        /// </summary>
        private Expression ParseAsEnumOrNestedClass(string id)
        {
            var parts = new List<string> { id };

            while (currentToken.Id is TokenId.Dot)
            {
                if (currentToken.Id is TokenId.Dot)
                {
                    parts.Add(currentToken.Text);
                    NextToken();
                }

                if (currentToken.Id == TokenId.Identifier)
                {
                    parts.Add(currentToken.Text);
                    NextToken();
                }
            }

            var typeAsString = string.Concat(parts.Take(parts.Count - 2).ToArray());
            if (!TypeFinder.TryFindTypeByName(typeAsString, out var type))
            {
                throw ParseError("Type '{0}' not found", typeAsString);
            }

            var isEnum = TypeHelper.IsEnumType(type);

            var identifier = parts.LastOrDefault();
            if (identifier == null)
            {
                if (isEnum)
                {
                    throw ParseError("Enum type '{0}' not found", typeAsString);
                }

                throw ParseError("Unknown identifier '{0}'", typeAsString);
            }

            if (isEnum)
            {
                if (TypeHelper.TryParseEnum(identifier, type, out var enumValue))
                {
                    return Expression.Constant(enumValue);
                }

                throw ParseError("Enum value '{0}' is not defined in enum type '{1}'", identifier, typeAsString);
            }

            return ParseMemberAccess(type, null, identifier);
        }

        /// <summary>
        /// Parses and validates element access.
        /// </summary>
        private Expression ParseElementAccess(Expression expr)
        {
            ValidateToken(TokenId.OpenBracket, "'[' expected");
            var errorPos = currentToken.Pos;
            NextToken();

            Expression[] args = ParseArguments();
            ValidateToken(TokenId.CloseBracket, "']' or ',' expected");
            NextToken();

            Expression access;
            if (expr.Type == typeof(object))
            {
                access = Expression.Call(
                    typeof(ExpressionParser),
                    nameof(AccessObjectIndex),
                    null,
                    expr,
                    Expression.NewArrayInit(typeof(object), args.Select(arg => Expression.Convert(arg, typeof(object)))),
                    Expression.Constant(errorPos));
            }
            else
            {
                access = CreateElementAccess(expr, args, errorPos);
            }

            if (access.Type == typeof(object) && TryGetKnownIndexedValue(expr, args, out var value) && value != null)
            {
                var typedAccess = Expression.Convert(access, value.GetType());
                _knownValues[typedAccess] = value;
                return typedAccess;
            }

            return access;
        }

        /// <summary>
        /// Finds a value in an exact built-in collection without invoking user-defined indexers.
        /// </summary>
        private bool TryGetKnownIndexedValue(Expression collectionExpression, Expression[] args, out object? value)
        {
            value = null;
            if (args.Length != 1 ||
                args[0] is not ConstantExpression { Value: not null } index ||
                !TryGetKnownValue(collectionExpression, out var collection) ||
                collection == null)
            {
                return false;
            }

            if (collection is Array array && index.Value is int arrayIndex &&
                array.Rank == 1 && arrayIndex >= 0 && arrayIndex < array.Length)
            {
                value = array.GetValue(arrayIndex);
                return true;
            }

            var collectionType = collection.GetType();
            if (!collectionType.IsGenericType)
                return false;

            var definition = collectionType.GetGenericTypeDefinition();
            if (definition == typeof(Dictionary<,>) && collection is System.Collections.IDictionary dictionary &&
                dictionary.Contains(index.Value))
            {
                value = dictionary[index.Value];
                return true;
            }

            if (definition == typeof(List<>) && collection is System.Collections.IList list &&
                index.Value is int listIndex && listIndex >= 0 && listIndex < list.Count)
            {
                value = list[listIndex];
                return true;
            }

            return false;
        }

        /// <summary>
        /// Retrieves a known constant or a value from a previously resolved safe lookup.
        /// </summary>
        private bool TryGetKnownValue(Expression expression, out object? value)
        {
            if (_knownValues.TryGetValue(expression, out value))
                return true;

            if (expression is ConstantExpression constant)
            {
                value = constant.Value;
                return true;
            }

            value = null;
            return false;
        }

        /// <summary>
        /// Resolves an object-valued receiver's indexer at execution time.
        /// </summary>
        private static object? AccessObjectIndex(object? receiver, object?[] values, int position)
        {
            if (receiver == null)
                throw new InvalidOperationException("Cannot index a null value.");

            var signature = new IndexSignature(receiver.GetType(), values);
            if (!_indexAccessors.TryGetValue(signature, out var accessor))
            {
                lock (_indexAccessorLock)
                {
                    if (!_indexAccessors.TryGetValue(signature, out accessor))
                    {
                        accessor = CreateObjectIndexAccessor(signature, position);
                        if (_indexAccessorOrder.Count == IndexAccessorCacheLimit)
                            _indexAccessors.TryRemove(_indexAccessorOrder.Dequeue(), out _);
                        _indexAccessors.TryAdd(signature, accessor);
                        _indexAccessorOrder.Enqueue(signature);
                    }
                }
            }

            return accessor(receiver, values);
        }

        /// <summary>
        /// Compiles an accessor without capturing any receiver or index values.
        /// </summary>
        private static Func<object, object?[], object?> CreateObjectIndexAccessor(
            IndexSignature signature,
            int position
        )
        {
            var receiver = Expression.Parameter(typeof(object), "receiver");
            var values = Expression.Parameter(typeof(object[]), "values");
            var args = signature.ArgumentTypes.Select((type, index) => type == null
                ? (Expression)Expression.Constant(null)
                : Expression.Convert(Expression.ArrayIndex(values, Expression.Constant(index)), type)).ToArray();
            var access = CreateElementAccess(Expression.Convert(receiver, signature.ReceiverType), args, position);
            return Expression.Lambda<Func<object, object?[], object?>>(
                Expression.Convert(access, typeof(object)), receiver, values).Compile();
        }

        /// <summary>
        /// Identifies a runtime indexer by receiver and argument types, including null arguments.
        /// </summary>
        private sealed class IndexSignature : IEquatable<IndexSignature>
        {
            /// <summary>
            /// Gets the receiver type value.
            /// </summary>
            internal Type ReceiverType { get; }

            /// <summary>
            /// Gets the argument types value.
            /// </summary>
            internal Type?[] ArgumentTypes { get; }

            /// <summary>
            /// Initializes a new instance of the <see cref="IndexSignature"/> class or structure.
            /// </summary>
            internal IndexSignature(Type receiverType, object?[] values)
            {
                ReceiverType = receiverType;
                ArgumentTypes = values.Select(value => value?.GetType()).ToArray();
            }

            /// <summary>
            /// Compares the runtime types used for indexer resolution.
            /// </summary>
            public bool Equals(IndexSignature? other) =>
                other != null && ReceiverType == other.ReceiverType && ArgumentTypes.SequenceEqual(other.ArgumentTypes);

            /// <summary>
            /// Compares another object as an index signature.
            /// </summary>
            public override bool Equals(object? other) => Equals(other as IndexSignature);

            /// <summary>
            /// Hashes the receiver and argument types.
            /// </summary>
            public override int GetHashCode()
            {
                var hash = new HashCode();
                hash.Add(ReceiverType);
                foreach (var type in ArgumentTypes)
                    hash.Add(type);
                return hash.ToHashCode();
            }
        }

        /// <summary>
        /// Builds array and indexer access using the same rules for static and runtime types.
        /// </summary>
        private static Expression CreateElementAccess(Expression expr, Expression[] args, int position)
        {
            if (!TypeFinder.IsSafeIndexTarget(expr.Type))
                throw new ExpressionParseException(
                    string.Format(CultureInfo.CurrentCulture, "Indexing type '{0}' is not supported", TypeHelper.GetTypeName(expr.Type)),
                    position);

            if (expr.Type.IsArray)
            {
                if (expr.Type.GetArrayRank() != 1 || args.Length != 1)
                {
                    throw new ExpressionParseException("Indexing of multi-dimensional arrays is not supported", position);
                }

                var indexExpression = ExpressionPromoter.Promote(args[0], typeof(int), true, false);

                if (indexExpression == null)
                {
                    throw new ExpressionParseException("Array index must be an integer expression", position);
                }

                return Expression.ArrayIndex(expr, indexExpression);
            }

            switch (MethodFinder.FindIndexer(expr.Type, args, out var mb))
            {
                case 0:
                    throw new ExpressionParseException(
                        string.Format(CultureInfo.CurrentCulture, "No applicable indexer exists in type '{0}' with {1} parameters", TypeHelper.GetTypeName(expr.Type), args.Length), position);

                case 1:
                    var indexMethod = (MethodInfo)mb!;
                    var indexMethodArguments = indexMethod.GetParameters();

                    var indexArgumentExpressions = new Expression[args.Length];
                    for (var i = 0; i < indexMethodArguments.Length; ++i)
                    {
                        var indexParameterType = indexMethodArguments[i].ParameterType;
                        indexArgumentExpressions[i] = indexParameterType != args[i].Type
                            ? Expression.Convert(args[i], indexParameterType)
                            : args[i];
                    }

                    return Expression.Call(expr, indexMethod, indexArgumentExpressions);

                default:
                    throw new ExpressionParseException(
                        string.Format(CultureInfo.CurrentCulture, "Ambiguous invocation of indexer in type '{0}'", TypeHelper.GetTypeName(expr.Type)), position);
            }
        }

        /// <summary>
        /// Parses and validates arguments.
        /// </summary>
        private Expression[] ParseArguments()
        {
            var argList = new List<Expression>();

            while (true)
            {
                var argumentExpression = ParseOrOperator();

                argList.Add(argumentExpression);

                if (currentToken.Id != TokenId.Comma)
                {
                    break;
                }

                NextToken();
            }

            return argList.ToArray();
        }

        /// <summary>
        /// Parses and validates error.
        /// </summary>
        private ExpressionParseException ParseError(string format, params object[] args)
        {
            return ParseErrorAt(currentToken.Pos, format, args);
        }

        /// <summary>
        /// Creates a parser exception at an explicitly captured token position.
        /// </summary>
        private static ExpressionParseException ParseErrorAt(int position, string format, params object[] args)
        {
            return new ExpressionParseException(string.Format(CultureInfo.CurrentCulture, format, args), position);
        }

        #region Text Parser

        /// <summary>
        /// Performs the next token operation.
        /// </summary>
        private void NextToken()
        {
            currentToken = _lexer.NextToken();
        }

        /// <summary>
        /// Validates token.
        /// </summary>
        private void ValidateToken(TokenId tokenId, string? errorMessage = null)
        {
            if (currentToken.Id != tokenId)
            {
                throw ParseError(errorMessage ?? "Syntax error");
            }
        }

        #endregion
    }

    /// <summary>
    /// Tokenizes expression text for the parser.
    /// </summary>
    internal sealed class ExpressionLexer
    {
        /// <summary>
        /// Defines the number decimal separator value.
        /// </summary>
        private const char NumberDecimalSeparator = '.';
        /// <summary>
        /// Stores the text state.
        /// </summary>
        private readonly string _text;
        /// <summary>
        /// Stores the text len state.
        /// </summary>
        private readonly int _textLen;
        /// <summary>
        /// Stores the text pos state.
        /// </summary>
        private int _textPos;
        /// <summary>
        /// Stores the ch state.
        /// </summary>
        private char _ch;

        /// <summary>
        /// Gets the text pos value.
        /// </summary>
        internal int TextPos => _textPos;

        /// <summary>
        /// Initializes a new instance of the <see cref="ExpressionLexer"/> class or structure.
        /// </summary>
        internal ExpressionLexer(string text)
        {
            _text = text;
            _textLen = _text.Length;
            SetTextPos(0);
        }

        /// <summary>
        /// Classifies an identifier or a reserved operator word.
        /// </summary>
        internal static TokenId GetIdentifierTokenId(string text) => text switch
        {
            "and" => TokenId.DoubleAmpersand,
            "or" => TokenId.DoubleBar,
            "not" => TokenId.Exclamation,
            _ => TokenId.Identifier,
        };

        /// <summary>
        /// Performs the next token operation.
        /// </summary>
        internal Token NextToken()
        {
            while (char.IsWhiteSpace(_ch))
            {
                NextChar();
            }

            TokenId tokenId;
            var tokenPos = _textPos;

            switch (_ch)
            {
                case '!':
                    NextChar();
                    if (_ch == '=')
                    {
                        NextChar();
                        tokenId = TokenId.ExclamationEqual;
                    }
                    else
                    {
                        tokenId = TokenId.Exclamation;
                    }
                    break;

                case '%':
                    NextChar();
                    tokenId = TokenId.Percent;
                    break;

                case '^':
                    NextChar();
                    tokenId = TokenId.Caret;
                    break;

                case '&':
                    NextChar();
                    if (_ch == '&')
                    {
                        NextChar();
                        tokenId = TokenId.DoubleAmpersand;
                    }
                    else
                    {
                        tokenId = TokenId.Ampersand;
                    }
                    break;

                case '(':
                    NextChar();
                    tokenId = TokenId.OpenParen;
                    break;

                case ')':
                    NextChar();
                    tokenId = TokenId.CloseParen;
                    break;

                case '{':
                    NextChar();
                    tokenId = TokenId.OpenCurlyParen;
                    break;

                case '}':
                    NextChar();
                    tokenId = TokenId.CloseCurlyParen;
                    break;

                case '*':
                    NextChar();
                    tokenId = TokenId.Asterisk;
                    break;

                case '+':
                    NextChar();
                    tokenId = TokenId.Plus;
                    break;

                case ',':
                    NextChar();
                    tokenId = TokenId.Comma;
                    break;

                case '-':
                    NextChar();
                    tokenId = TokenId.Minus;
                    break;

                case '.':
                    NextChar();
                    tokenId = TokenId.Dot;
                    break;

                case '/':
                    NextChar();
                    tokenId = TokenId.Slash;
                    break;

                case ':':
                    NextChar();
                    tokenId = TokenId.Colon;
                    break;

                case '<':
                    NextChar();
                    if (_ch == '=')
                    {
                        NextChar();
                        tokenId = TokenId.LessThanEqual;
                    }
                    else if (_ch == '>')
                    {
                        NextChar();
                        tokenId = TokenId.LessGreater;
                    }
                    else if (_ch == '<')
                    {
                        NextChar();
                        tokenId = TokenId.DoubleLessThan;
                    }
                    else
                    {
                        tokenId = TokenId.LessThan;
                    }
                    break;

                case '=':
                    NextChar();
                    if (_ch == '=')
                    {
                        NextChar();
                        tokenId = TokenId.DoubleEqual;
                    }
                    else if (_ch == '>')
                    {
                        NextChar();
                        tokenId = TokenId.Lambda;
                    }
                    else
                    {
                        tokenId = TokenId.Equal;
                    }
                    break;

                case '>':
                    NextChar();
                    if (_ch == '=')
                    {
                        NextChar();
                        tokenId = TokenId.GreaterThanEqual;
                    }
                    else if (_ch == '>')
                    {
                        NextChar();
                        tokenId = TokenId.DoubleGreaterThan;
                    }
                    else
                    {
                        tokenId = TokenId.GreaterThan;
                    }
                    break;

                case '?':
                    NextChar();
                    if (_ch == '?')
                    {
                        NextChar();
                        tokenId = TokenId.NullCoalescing;
                    }
                    else if (_ch == '.')
                    {
                        NextChar();
                        tokenId = TokenId.NullPropagation;
                    }
                    else
                    {
                        tokenId = TokenId.Question;
                    }
                    break;

                case '[':
                    NextChar();
                    tokenId = TokenId.OpenBracket;
                    break;

                case ']':
                    NextChar();
                    tokenId = TokenId.CloseBracket;
                    break;

                case '|':
                    NextChar();
                    if (_ch == '|')
                    {
                        NextChar();
                        tokenId = TokenId.DoubleBar;
                    }
                    else
                    {
                        tokenId = TokenId.Bar;
                    }
                    break;

                case '"':
                case '\'':
                    var quote = _ch;
                    NextChar();

                    // Skip an escaped character without treating its quote as the terminator.
                    while (_textPos < _textLen && _ch != quote)
                    {
                        if (_ch == '\\')
                        {
                            NextChar();
                            if (_textPos >= _textLen)
                                break;
                        }

                        NextChar();
                    }

                    if (_textPos >= _textLen || _ch != quote)
                    {
                        throw ParseError("Unterminated string literal");
                    }

                    NextChar();
                    tokenId = TokenId.StringLiteral;
                    break;

                default:
                    if (char.IsLetter(_ch) || _ch is '@' or '_' or '$' or '~')
                    {
                        do
                        {
                            NextChar();
                        } while (char.IsLetterOrDigit(_ch) || _ch == '_');

                        tokenId = GetIdentifierTokenId(
                            _text.Substring(tokenPos, _textPos - tokenPos));
                        break;
                    }

                    if (char.IsDigit(_ch))
                    {
                        tokenId = TokenId.IntegerLiteral;
                        do
                        {
                            NextChar();
                        } while (char.IsDigit(_ch));

                        if (_ch is 'B' or 'b')
                        {
                            NextChar();
                            ValidateBinaryChar();
                            do
                            {
                                NextChar();
                            } while (IsZeroOrOne(_ch));
                        }

                        var isHexInteger = false;
                        if (_ch is 'X' or 'x')
                        {
                            NextChar();
                            ValidateHexChar();
                            do
                            {
                                NextChar();
                            } while (IsHexChar(_ch));

                            isHexInteger = true;
                        }

                        if (_ch is 'U' or 'L' or 'u' or 'l')
                        {
                            var firstQualifier = _ch;
                            NextChar();
                            if (_ch is 'U' or 'L' or 'u' or 'l')
                            {
                                if ((firstQualifier is 'U' or 'u') != (_ch is 'U' or 'u'))
                                {
                                    NextChar();
                                }
                                else
                                {
                                    throw ParseError("Invalid integer literal qualifier '{0}'", _text.Substring(_textPos - 1, 2));
                                }
                            }
                            ValidateExpression();
                            break;
                        }

                        if (isHexInteger)
                        {
                            break;
                        }

                        if (_ch == NumberDecimalSeparator)
                        {
                            tokenId = TokenId.RealLiteral;
                            NextChar();
                            ValidateDigit();
                            do
                            {
                                NextChar();
                            } while (char.IsDigit(_ch));
                        }

                        if (_ch is 'E' or 'e')
                        {
                            tokenId = TokenId.RealLiteral;
                            NextChar();
                            if (_ch is '+' or '-')
                            {
                                NextChar();
                            }

                            ValidateDigit();
                            do
                            {
                                NextChar();
                            } while (char.IsDigit(_ch));
                        }

                        if (_ch is 'F' or 'f')
                        {
                            NextChar();
                        }

                        if (_ch is 'D' or 'd')
                        {
                            NextChar();
                        }

                        if (_ch is 'M' or 'm')
                        {
                            NextChar();
                        }

                        break;
                    }

                    if (_textPos == _textLen)
                    {
                        tokenId = TokenId.End;
                        break;
                    }

                    throw ParseError("Syntax error '{0}'", _ch);
            }

            return new Token
            {
                Pos = tokenPos,
                Text = _text.Substring(tokenPos, _textPos - tokenPos),
                Id = tokenId
            };
        }

        /// <summary>
        /// Performs the set text pos operation.
        /// </summary>
        private void SetTextPos(int pos)
        {
            _textPos = pos;
            _ch = _textPos < _textLen ? _text[_textPos] : '\0';
        }

        /// <summary>
        /// Performs the next char operation.
        /// </summary>
        private void NextChar()
        {
            if (_textPos < _textLen)
            {
                _textPos++;
            }
            _ch = _textPos < _textLen ? _text[_textPos] : '\0';
        }

        /// <summary>
        /// Validates expression.
        /// </summary>
        private void ValidateExpression()
        {
            if (char.IsLetterOrDigit(_ch))
            {
                throw ParseError("Expression expected");
            }
        }

        /// <summary>
        /// Validates digit.
        /// </summary>
        private void ValidateDigit()
        {
            if (!char.IsDigit(_ch))
            {
                throw ParseError("Digit expected");
            }
        }

        /// <summary>
        /// Validates hex char.
        /// </summary>
        private void ValidateHexChar()
        {
            if (!IsHexChar(_ch))
            {
                throw ParseError("Hexadecimal character expected");
            }
        }

        /// <summary>
        /// Validates binary char.
        /// </summary>
        private void ValidateBinaryChar()
        {
            if (!IsZeroOrOne(_ch))
            {
                throw ParseError("Binary character expected");
            }
        }

        /// <summary>
        /// Determines whether hex char applies.
        /// </summary>
        private static bool IsHexChar(char c)
        {
            if (char.IsDigit(c))
            {
                return true;
            }

            if (c <= '\x007f')
            {
                c |= (char)0x20;
                return c is >= 'a' and <= 'f';
            }

            return false;
        }

        /// <summary>
        /// Determines whether zero or one applies.
        /// </summary>
        private static bool IsZeroOrOne(char c)
        {
            return c is '0' or '1';
        }

        /// <summary>
        /// Parses and validates error.
        /// </summary>
        private ExpressionParseException ParseError(string format, params object[] args)
        {
            return new ExpressionParseException(string.Format(CultureInfo.CurrentCulture, format, args), _textPos);
        }
    }
}
