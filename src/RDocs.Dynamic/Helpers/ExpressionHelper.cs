using System;
using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;

namespace RDocs.Dynamic.Helpers
{
    /// <summary>
    /// Builds and promotes expression-tree operations shared by the parser.
    /// </summary>
    internal static class ExpressionHelper
    {
        /// <summary>
        /// Stores the null expression state.
        /// </summary>
        private static readonly Expression _nullExpression = Expression.Constant(null);

        /// <summary>
        /// Performs the string concat operation.
        /// </summary>
        public static Expression StringConcat(Expression left, Expression right)
        {
            return StaticMethodCall("Concat", left, right);
        }

        /// <summary>
        /// Performs the add operation.
        /// </summary>
        public static Expression Add(Expression left, Expression right)
        {
            return IsCheckedArithmetic(left.Type)
                ? Expression.AddChecked(left, right)
                : Expression.Add(left, right);
        }

        /// <summary>
        /// Performs the subtract operation.
        /// </summary>
        public static Expression Subtract(Expression left, Expression right)
        {
            return IsCheckedArithmetic(left.Type)
                ? Expression.SubtractChecked(left, right)
                : Expression.Subtract(left, right);
        }

        /// <summary>
        /// Multiplies operands with overflow checks for exact numeric types.
        /// </summary>
        public static Expression Multiply(Expression left, Expression right)
        {
            return IsCheckedArithmetic(left.Type)
                ? Expression.MultiplyChecked(left, right)
                : Expression.Multiply(left, right);
        }

        /// <summary>
        /// Negates an operand with overflow checks for exact numeric types.
        /// </summary>
        public static Expression Negate(Expression expression)
        {
            return IsCheckedArithmetic(expression.Type)
                ? Expression.NegateChecked(expression)
                : Expression.Negate(expression);
        }

        /// <summary>
        /// Performs the equal operation.
        /// </summary>
        public static Expression Equal(Expression left, Expression right)
        {
            TryConvertTypes(ref left, ref right);

            return Expression.Equal(left, right);
        }

        /// <summary>
        /// Performs the not equal operation.
        /// </summary>
        public static Expression NotEqual(Expression left, Expression right)
        {
            TryConvertTypes(ref left, ref right);

            return Expression.NotEqual(left, right);
        }

        /// <summary>
        /// Performs the greater than operation.
        /// </summary>
        public static Expression GreaterThan(Expression left, Expression right)
        {
            TryConvertTypes(ref left, ref right);

            if (left.Type == typeof(string))
            {
                return Expression.GreaterThan(StaticMethodCall(nameof(string.Compare), left, right), Expression.Constant(0));
            }

            if (left.Type.GetTypeInfo().IsEnum || right.Type.GetTypeInfo().IsEnum)
            {
                var leftPart = left.Type.GetTypeInfo().IsEnum ? Expression.Convert(left, Enum.GetUnderlyingType(left.Type)) : left;
                var rightPart = right.Type.GetTypeInfo().IsEnum ? Expression.Convert(right, Enum.GetUnderlyingType(right.Type)) : right;
                return Expression.GreaterThan(leftPart, rightPart);
            }

            return Expression.GreaterThan(left, right);
        }

        /// <summary>
        /// Performs the greater than equal operation.
        /// </summary>
        public static Expression GreaterThanEqual(Expression left, Expression right)
        {
            TryConvertTypes(ref left, ref right);

            if (left.Type == typeof(string))
            {
                return Expression.GreaterThanOrEqual(StaticMethodCall(nameof(string.Compare), left, right), Expression.Constant(0));
            }

            if (left.Type.GetTypeInfo().IsEnum || right.Type.GetTypeInfo().IsEnum)
            {
                return Expression.GreaterThanOrEqual(
                    left.Type.GetTypeInfo().IsEnum ? Expression.Convert(left, Enum.GetUnderlyingType(left.Type)) : left,
                    right.Type.GetTypeInfo().IsEnum ? Expression.Convert(right, Enum.GetUnderlyingType(right.Type)) : right
                );
            }

            return Expression.GreaterThanOrEqual(left, right);
        }

        /// <summary>
        /// Performs the less than operation.
        /// </summary>
        public static Expression LessThan(Expression left, Expression right)
        {
            TryConvertTypes(ref left, ref right);

            if (left.Type == typeof(string))
            {
                return Expression.LessThan(StaticMethodCall(nameof(string.Compare), left, right), Expression.Constant(0));
            }

            if (left.Type.GetTypeInfo().IsEnum || right.Type.GetTypeInfo().IsEnum)
            {
                return Expression.LessThan(
                    left.Type.GetTypeInfo().IsEnum ? Expression.Convert(left, Enum.GetUnderlyingType(left.Type)) : left,
                    right.Type.GetTypeInfo().IsEnum ? Expression.Convert(right, Enum.GetUnderlyingType(right.Type)) : right
                );
            }

            return Expression.LessThan(left, right);
        }

        /// <summary>
        /// Performs the less than equal operation.
        /// </summary>
        public static Expression LessThanEqual(Expression left, Expression right)
        {
            TryConvertTypes(ref left, ref right);

            if (left.Type == typeof(string))
            {
                return Expression.LessThanOrEqual(StaticMethodCall(nameof(string.Compare), left, right), Expression.Constant(0));
            }

            if (left.Type.GetTypeInfo().IsEnum || right.Type.GetTypeInfo().IsEnum)
            {
                return Expression.LessThanOrEqual(
                    left.Type.GetTypeInfo().IsEnum ? Expression.Convert(left, Enum.GetUnderlyingType(left.Type)) : left,
                    right.Type.GetTypeInfo().IsEnum ? Expression.Convert(right, Enum.GetUnderlyingType(right.Type)) : right
                );
            }

            return Expression.LessThanOrEqual(left, right);
        }

        /// <summary>
        /// Promotes integral operands using C# binary numeric promotion for bitwise operators.
        /// </summary>
        public static bool TryPromoteBitwiseOperands(ref Expression left, ref Expression right)
        {
            var leftType = TypeHelper.GetNonNullableType(left.Type);
            var rightType = TypeHelper.GetNonNullableType(right.Type);
            if (leftType == typeof(bool) && rightType == typeof(bool))
            {
                if (TypeHelper.IsNullableType(left.Type) || TypeHelper.IsNullableType(right.Type))
                {
                    var nullableBoolean = typeof(bool?);
                    if (left.Type != nullableBoolean)
                        left = Expression.Convert(left, nullableBoolean);
                    if (right.Type != nullableBoolean)
                        right = Expression.Convert(right, nullableBoolean);
                }

                return true;
            }

            if (!IsBitwiseIntegralType(leftType) || !IsBitwiseIntegralType(rightType))
                return false;

            var promotedType = GetBitwisePromotionType(left, right, leftType, rightType);
            if (promotedType == null)
                return false;

            if (TypeHelper.IsNullableType(left.Type) || TypeHelper.IsNullableType(right.Type))
                promotedType = typeof(Nullable<>).MakeGenericType(promotedType);

            if (left.Type != promotedType)
                left = Expression.Convert(left, promotedType);
            if (right.Type != promotedType)
                right = Expression.Convert(right, promotedType);

            return true;
        }

        /// <summary>
        /// Selects the promoted integral type, including the non-negative int constant conversion to uint.
        /// </summary>
        private static Type? GetBitwisePromotionType(Expression left, Expression right, Type leftType, Type rightType)
        {
            if (leftType == typeof(ulong) || rightType == typeof(ulong))
            {
                var otherType = leftType == typeof(ulong) ? rightType : leftType;
                return otherType == typeof(sbyte) || otherType == typeof(short) ||
                    otherType == typeof(int) || otherType == typeof(long)
                    ? null
                    : typeof(ulong);
            }

            if (leftType == typeof(long) || rightType == typeof(long))
                return typeof(long);

            if (leftType == typeof(uint) || rightType == typeof(uint))
            {
                var otherType = leftType == typeof(uint) ? rightType : leftType;
                if (otherType == typeof(sbyte) || otherType == typeof(short))
                    return typeof(long);

                if (otherType == typeof(int))
                {
                    var signedOperand = leftType == typeof(int) ? left : right;
                    if (signedOperand is ConstantExpression { Value: int value } && value >= 0)
                        return typeof(uint);

                    return typeof(long);
                }

                return typeof(uint);
            }

            return typeof(int);
        }

        /// <summary>
        /// Determines whether a type participates in integral bitwise operations.
        /// </summary>
        private static bool IsBitwiseIntegralType(Type type) =>
            type == typeof(sbyte) || type == typeof(byte) ||
            type == typeof(short) || type == typeof(ushort) ||
            type == typeof(char) || type == typeof(int) ||
            type == typeof(uint) || type == typeof(long) ||
            type == typeof(ulong);

        /// <summary>
        /// Converts any array to object array.
        /// </summary>
        public static Expression ConvertAnyArrayToObjectArray(Expression arrayExpression)
        {
            return Expression.Call(
                null,
                typeof(ExpressionHelper).GetMethod(nameof(ConvertIfIEnumerableHasValues), BindingFlags.Static | BindingFlags.NonPublic)!,
                arrayExpression
            );
        }

        /// <summary>
        /// Materializes nonempty enumerable values as an object array.
        /// </summary>
        private static object[] ConvertIfIEnumerableHasValues(IEnumerable? input)
        {
            if (input != null && input.Cast<object>().Any())
            {
                return input.Cast<object>().ToArray();
            }

            return Array.Empty<object>();
        }

        /// <summary>
        /// Resolves and invokes a matching static binary method with compatible operand types.
        /// </summary>
        private static MethodCallExpression StaticMethodCall(string methodName, Expression left, Expression right)
        {
            if (!TryGetStaticMethod(methodName, left, right, out var methodInfo))
            {
                throw new ArgumentException($"Method '{methodName}' not found on type '{left.Type}' or '{right.Type}'");
            }

            var parameters = methodInfo.GetParameters();
            var parameterTypeLeft = parameters[0].ParameterType;
            var parameterTypeRight = parameters[1].ParameterType;

            if (parameterTypeLeft != left.Type && !IsNullConstantExpression(left))
            {
                left = Expression.Convert(left, parameterTypeLeft);
            }

            if (parameterTypeRight != right.Type && !IsNullConstantExpression(right))
            {
                right = Expression.Convert(right, parameterTypeRight);
            }

            return Expression.Call(null, methodInfo, new[] { left, right });
        }

        /// <summary>
        /// Finds a static binary method on either operand type.
        /// </summary>
        private static bool TryGetStaticMethod(
            string methodName,
            Expression left,
            Expression right,
            [NotNullWhen(true)] out MethodInfo? methodInfo
        )
        {
            var parameterTypes = new[] { left.Type, right.Type };
            methodInfo = left.Type.GetMethod(methodName, parameterTypes)
                ?? right.Type.GetMethod(methodName, parameterTypes);
            return methodInfo != null;
        }

        /// <summary>
        /// Tries to convert types and reports success.
        /// </summary>
        public static bool TryConvertTypes(ref Expression left, ref Expression right)
        {
            if (left.Type == right.Type || ExpressionHelper.IsNullConstantExpression(left) || ExpressionHelper.IsNullConstantExpression(right))
            {
                return false;
            }

            if (left.Type == typeof(object))
            {
                if (left is ConditionalExpression ce)
                {
                    var rightTypeAsNullableType = TypeHelper.GetNullableType(right.Type);

                    right = Expression.Convert(right, rightTypeAsNullableType);

                    left = Expression.Condition(
                        ce.Test,
                        Expression.Convert(ce.IfTrue, rightTypeAsNullableType),
                        Expression.Convert(_nullExpression, rightTypeAsNullableType)
                    );

                    return true;
                }

                left = Expression.Condition(
                    Expression.Equal(left, _nullExpression),
                    DefaultExpression(right.Type),
                    Expression.Convert(left, right.Type)
                );
            }
            else if (right.Type == typeof(object))
            {
                if (right is ConditionalExpression ce)
                {
                    var leftTypeAsNullableType = TypeHelper.GetNullableType(left.Type);

                    left = Expression.Convert(left, leftTypeAsNullableType);

                    right = Expression.Condition(
                        ce.Test,
                        Expression.Convert(ce.IfTrue, leftTypeAsNullableType),
                        Expression.Convert(_nullExpression, leftTypeAsNullableType)
                    );

                    return true;
                }

                right = Expression.Condition(
                    Expression.Equal(right, _nullExpression),
                    DefaultExpression(left.Type),
                    Expression.Convert(right, left.Type)
                );
            }

            return true;
        }

        /// <summary>
        /// Performs the default expression operation.
        /// </summary>
        public static Expression DefaultExpression(Type type)
        {
#if NET35
            if (type.IsValueType)
            {
                return Expression.Constant(Activator.CreateInstance(type), type);
            }

            return Expression.Constant(null, type);
#else
            return Expression.Default(type);
#endif
        }

        /// <summary>
        /// Determines whether null constant expression applies.
        /// </summary>
        public static bool IsNullConstantExpression(Expression exp)
        {
            return exp is ConstantExpression { Value: null };
        }

        /// <summary>
        /// Determines whether arithmetic on a type must reject overflow.
        /// </summary>
        private static bool IsCheckedArithmetic(Type type) =>
            TypeHelper.IsSignedIntegralType(type) ||
            TypeHelper.IsUnsignedIntegralType(type) ||
            TypeHelper.GetNonNullableType(type) == typeof(decimal);
    }
}
