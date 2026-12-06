using System;
using System.Linq.Expressions;
using System.Reflection;

namespace RDocs.Dynamic.Helpers
{
    /// <summary>
    /// ExpressionPromoter
    /// </summary>
    internal static class ExpressionPromoter
    {
        /// <summary>
        /// Performs the promote operation.
        /// </summary>
        public static Expression? Promote(Expression sourceExpression, Type type, bool exact, bool convertExpression)
        {
            Type returnType = sourceExpression.Type;

            if (returnType == type || type.IsGenericParameter)
            {
                return sourceExpression;
            }

            if (sourceExpression is ConstantExpression ce)
            {
                if (ExpressionHelper.IsNullConstantExpression(ce))
                {
                    if (!type.GetTypeInfo().IsValueType || TypeHelper.IsNullableType(type))
                    {
                        return Expression.Constant(null, type);
                    }
                }
            }

            if (TypeHelper.IsCompatibleWith(returnType, type))
            {
                if (TypeHelper.TypesAreEqual(type, typeof(decimal)) && TypeHelper.IsEnumType(sourceExpression.Type))
                {
                    return Expression.Convert(Expression.Convert(sourceExpression, Enum.GetUnderlyingType(sourceExpression.Type)), type);
                }

                if (type.GetTypeInfo().IsValueType || exact || sourceExpression.Type.GetTypeInfo().IsValueType && convertExpression)
                {
                    return Expression.Convert(sourceExpression, type);
                }

                return sourceExpression;
            }

            return null;
        }

        /// <summary>
        /// Checks and promotes and promote operand.
        /// </summary>
        public static void CheckAndPromoteOperand(Type signatures, string opName, ref Expression expr, int errorPos)
        {
            Expression[] args = { expr };

            if (!MethodFinder.ContainsMethod(signatures, "F", false, null, ref args))
            {
                throw new ExpressionParseException(string.Format("Operator '{0}' incompatible with operand type '{1}'", opName, TypeHelper.GetTypeName(expr.Type)), errorPos);
            }

            expr = args[0];
        }

        /// <summary>
        /// Checks and promotes both operands.
        /// </summary>
        public static void CheckAndPromoteOperands(
            Type signatures,
            TokenId opId,
            string opName,
            ref Expression left,
            ref Expression right,
            int errorPos
        )
        {
            Expression[] args = { left, right };

            // 1. Try to find the Equality/Inequality operator
            // 2. Try to find the method with the given signature
            if (MethodFinder.TryGetOverloadedEqualityOperator(opId, ref left, ref right, ref args) || MethodFinder.ContainsMethod(signatures, "F", false, null, ref args))
            {
                left = args[0];
                right = args[1];

                return;
            }

            // 3. Try to find the Implicit operator
            if (MethodFinder.TryGetOverloadedImplicitOperator(opId, ref left, ref right))
            {
                return;
            }

            throw new ExpressionParseException(string.Format("Operator '{0}' incompatible with operand types '{1}' and '{2}'", opName, TypeHelper.GetTypeName(left.Type), TypeHelper.GetTypeName(right.Type)), errorPos);
        }

    }
}