using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;

namespace RDocs.Dynamic.Helpers
{
    internal static class MethodFinder
    {
        /// <summary>
        /// Defines method candidate used by the containing type.
        /// </summary>
        private sealed class MethodCandidate
        {
            /// <summary>
            /// Gets the method value.
            /// </summary>
            internal MethodBase Method { get; }
            /// <summary>
            /// Gets the parameters value.
            /// </summary>
            internal ParameterInfo[] Parameters { get; }
            /// <summary>
            /// Gets the promoted arguments value.
            /// </summary>
            internal Expression[] PromotedArguments { get; }
            /// <summary>
            /// Gets whether the final parameter accepts a variable argument list.
            /// </summary>
            internal bool IsParamArray { get; }
            /// <summary>
            /// Gets whether the parameter array was supplied in expanded form.
            /// </summary>
            internal bool IsExpandedParams { get; }

            /// <summary>
            /// Initializes a new instance of the <see cref="MethodCandidate"/> class or structure.
            /// </summary>
            internal MethodCandidate(
                MethodBase method,
                ParameterInfo[] parameters,
                Expression[] promotedArguments,
                bool isParamArray,
                bool isExpandedParams)
            {
                Method = method;
                Parameters = parameters;
                PromotedArguments = promotedArguments;
                IsParamArray = isParamArray;
                IsExpandedParams = isExpandedParams;
            }

            /// <summary>
            /// Gets the effective parameter type for an original source argument.
            /// </summary>
            internal Type GetArgumentType(int argumentIndex)
            {
                if (IsParamArray && argumentIndex >= Parameters.Length - 1)
                    return Parameters[^1].ParameterType.GetElementType()!;

                return Parameters[argumentIndex].ParameterType;
            }
        }

        /// <summary>
        /// Performs the call method operation.
        /// </summary>
        public static Expression CallMethod(Expression? expression, MethodInfo methodToCall, Expression[] args)
        {
            if (!args.OfType<ParameterExpression>().Any(p => p.IsByRef))
            {
                return Expression.Call(expression, methodToCall, args);
            }

            // A list which is used to store all method arguments.
            var newList = new List<Expression>();

            // A list which contains the variable expression for the 'out' parameter, and also contains the returnValue variable.
            var blockList = new List<ParameterExpression>();

            foreach (var arg in args)
            {
                if (arg is ParameterExpression { IsByRef: true } parameterExpression)
                {
                    // Create a variable expression to hold the 'out' parameter.
                    var variable = Expression.Variable(parameterExpression.Type, parameterExpression.Name);

                    newList.Add(variable);
                    blockList.Add(variable);
                }
                else
                {
                    newList.Add(arg);
                }
            }

            // Create a method call expression to call the method
            var methodCall = Expression.Call(expression, methodToCall, newList);

            // Create a variable to hold the return value
            var returnValue = Expression.Variable(methodToCall.ReturnType);

            // Add this return variable to the blockList
            blockList.Add(returnValue);

            // Create the block to return the boolean value.
            var block = Expression.Block(
                blockList.ToArray(),
                Expression.Assign(returnValue, methodCall),
                returnValue
            );

            // Create the lambda expression (note that expression must be a ParameterExpression).
            return Expression.Lambda(block, (ParameterExpression)expression!);
        }


        /// <summary>
        /// Performs the contains method operation.
        /// </summary>
        public static bool ContainsMethod(Type type, string methodName, bool staticAccess = true)
        {
            var flags = BindingFlags.Public | BindingFlags.DeclaredOnly | (staticAccess ? BindingFlags.Static : BindingFlags.Instance);
            return type.FindMembers(MemberTypes.Method, flags, Type.FilterNameIgnoreCase, methodName).Any();
        }

        /// <summary>
        /// Performs the contains method operation.
        /// </summary>
        public static bool ContainsMethod(
            Type type,
            string methodName,
            bool staticAccess,
            Expression? instance,
            ref Expression[] args
        )
        {
            return FindMethod(type, methodName, staticAccess, ref instance, ref args, out _) == 1;
        }

        /// <summary>
        /// Finds method for the current operation.
        /// </summary>
        public static int FindMethod(
            Type? type,
            string methodName,
            bool staticAccess,
            ref Expression? instance,
            ref Expression[] args,
            out MethodBase? method
        )
        {
            BindingFlags flags = BindingFlags.Public | BindingFlags.DeclaredOnly | (staticAccess ? BindingFlags.Static : BindingFlags.Instance);
            foreach (Type t in SelfAndBaseTypes(type))
            {
                MemberInfo[] members = t.FindMembers(MemberTypes.Method, flags, Type.FilterNameIgnoreCase, methodName);
                int count = FindBestMethodBasedOnArguments(members.Cast<MethodBase>(), ref args, out method);
                if (count != 0)
                {
                    return count;
                }
            }

            method = null;
            return 0;
        }

        /// <summary>
        /// Finds best method based on arguments for the current operation.
        /// </summary>
        public static int FindBestMethodBasedOnArguments(
            IEnumerable<MethodBase> methods,
            ref Expression[] args,
            out MethodBase? method
        )
        {
            // Passing args by reference is now required with the params array support.
            var inlineArgs = args;

            MethodCandidate[] applicable = methods
                .Select(candidate => TryCreateCandidate(candidate, inlineArgs))
                .OfType<MethodCandidate>()
                .ToArray();

            if (applicable.Length > 1)
            {
                applicable = applicable.Where(m => applicable.All(n => m == n || FirstIsBetterThanSecond(inlineArgs, m, n))).ToArray();
            }

            if (args.Length == 2 && applicable.Length > 1 && (args[0].Type == typeof(Guid?) || args[1].Type == typeof(Guid?)))
            {
                applicable = applicable.Take(1).ToArray();
            }

            if (applicable.Length == 1)
            {
                var candidate = applicable[0];
                if (candidate.Method is MethodInfo methodInfo)
                {
                    method = methodInfo.GetBaseDefinition();
                }
                else
                {
                    method = candidate.Method;
                }

                if (args.Length == 0 || args.Length != candidate.PromotedArguments.Length)
                {
                    args = candidate.PromotedArguments;
                }
                else
                {
                    for (var i = 0; i < args.Length; i++)
                    {
                        if (args[i].Type != candidate.PromotedArguments[i].Type &&
                            args[i].Type.IsArray && candidate.PromotedArguments[i].Type.IsArray &&
                            args[i].Type != typeof(string) && candidate.PromotedArguments[i].Type == typeof(object[]))
                        {
                            args[i] = ExpressionHelper.ConvertAnyArrayToObjectArray(args[i]);
                        }
                        else
                        {
                            args[i] = candidate.PromotedArguments[i];
                        }
                    }
                }
            }
            else
            {
                method = null;
            }

            return applicable.Length;
        }

        /// <summary>
        /// Finds indexer for the current operation.
        /// </summary>
        public static int FindIndexer(Type type, Expression[] args, out MethodBase? method)
        {
            foreach (var t in SelfAndBaseTypes(type))
            {
                var members = t.GetDefaultMembers();
                if (members.Length != 0)
                {
                    IEnumerable<MethodBase> methods = members.OfType<PropertyInfo>().
                        Select(p => (MethodBase?)p.GetGetMethod()).
                        OfType<MethodBase>();

                    var count = FindBestMethodBasedOnArguments(methods, ref args, out method);
                    if (count != 0)
                    {
                        return count;
                    }
                }
            }

            method = null;
            return 0;
        }

        /// <summary>
        /// Tries to get overloaded equality operator and reports success.
        /// </summary>
        public static bool TryGetOverloadedEqualityOperator(
            TokenId tokenId,
            ref Expression left,
            ref Expression right,
            ref Expression[] args
        )
        {
            if (tokenId is TokenId.DoubleEqual or TokenId.Equal)
            {
                const string method = "op_Equality";
                return ContainsMethod(left.Type, method, true, null, ref args) ||
                       ContainsMethod(right.Type, method, true, null, ref args);
            }

            if (tokenId is TokenId.ExclamationEqual or TokenId.LessGreater)
            {
                const string method = "op_Inequality";
                return ContainsMethod(left.Type, method, true, null, ref args) ||
                       ContainsMethod(right.Type, method, true, null, ref args);
            }

            return false;
        }

        /// <summary>
        /// Tries to get overloaded implicit operator and reports success.
        /// </summary>
        public static bool TryGetOverloadedImplicitOperator(TokenId tokenId, ref Expression left, ref Expression right)
        {
            const string methodName = "op_Implicit";
            if (tokenId is not (TokenId.Ampersand or TokenId.DoubleAmpersand or TokenId.Bar or TokenId.DoubleBar))
            {
                return false;
            }

            Expression? expression = null;
            var overloadedImplicitOperatorFound = false;

            // If the left is not a boolean, try to find the "op_Implicit" method on the left which takes the left as parameter and returns a boolean.
            if (left.Type != typeof(bool))
            {
                var args = new[] { left };
                if (MethodFinder.FindMethod(left.Type, methodName, true, ref expression, ref args, out var methodBase) > 0 && methodBase is MethodInfo methodInfo && methodInfo.ReturnType == typeof(bool))
                {
                    left = Expression.Call(methodInfo, left);
                    overloadedImplicitOperatorFound = true;
                }
            }

            // If the right is not a boolean, try to find the "op_Implicit" method on the right which takes the right as parameter and returns a boolean.
            if (right.Type != typeof(bool))
            {
                var args = new[] { right };
                if (MethodFinder.FindMethod(right.Type, methodName, true, ref expression, ref args, out var methodBase) > 0 && methodBase is MethodInfo methodInfo && methodInfo.ReturnType == typeof(bool))
                {
                    right = Expression.Call(methodInfo, right);
                    overloadedImplicitOperatorFound = true;
                }
            }

            return overloadedImplicitOperatorFound;
        }


        /// <summary>
        /// Tries to create candidate and reports success.
        /// </summary>
        private static MethodCandidate? TryCreateCandidate(MethodBase method, Expression[] args)
        {
            var parameters = method.GetParameters();
            var isParamArray = parameters.Length > 0 && parameters.Last().IsDefined(typeof(ParamArrayAttribute), false);
            var isExpandedParams = false;

            if ((!isParamArray && parameters.Length != args.Length) ||
                (isParamArray && parameters.Length - 1 > args.Length))
            {
                return null;
            }

            var promotedArguments = new Expression[parameters.Length];
            for (var i = 0; i < parameters.Length; i++)
            {
                if (isParamArray && i == parameters.Length - 1)
                {
                    if (parameters.Length == args.Length + 1)
                    {
                        promotedArguments[^1] = Expression.NewArrayInit(parameters[^1].ParameterType.GetElementType()!);
                        isExpandedParams = true;
                    }
                    else if (parameters.Length == args.Length && args[i] is ConstantExpression { Value: null })
                    {
                        promotedArguments[^1] = Expression.Constant(null, parameters[^1].ParameterType);
                    }
                    else if (parameters.Length == args.Length && parameters[^1].ParameterType == args[^1].Type)
                    {
                        promotedArguments[^1] = args[^1];
                    }
                    else
                    {
                        isExpandedParams = true;
                        var paramElementType = parameters[^1].ParameterType.GetElementType()!;
                        var arrayInitializerExpressions = new List<Expression>();
                        for (var j = parameters.Length - 1; j < args.Length; j++)
                        {
                            var promotedExpression = ExpressionPromoter.Promote(args[j], paramElementType, false, true);
                            if (promotedExpression == null)
                                return null;

                            arrayInitializerExpressions.Add(promotedExpression);
                        }

                        promotedArguments[^1] = Expression.NewArrayInit(paramElementType, arrayInitializerExpressions);
                    }
                }
                else
                {
                    var methodParameter = parameters[i];
                    if (methodParameter.IsOut && args[i] is ParameterExpression parameterExpression)
                    {
                        if (!parameterExpression.IsByRef)
                            return null;

                        promotedArguments[i] = Expression.Parameter(methodParameter.ParameterType, methodParameter.Name);
                    }
                    else
                    {
                        var promotedExpression = ExpressionPromoter.Promote(args[i], methodParameter.ParameterType, false, true);
                        if (promotedExpression == null)
                            return null;

                        promotedArguments[i] = promotedExpression;
                    }
                }
            }

            return new MethodCandidate(
                method,
                parameters,
                promotedArguments,
                isParamArray,
                isExpandedParams);
        }

        /// <summary>
        /// Performs the first is better than second operation.
        /// </summary>
        private static bool FirstIsBetterThanSecond(Expression[] args, MethodCandidate first, MethodCandidate second)
        {
            // If args count is 0 -> parameterless method is better than a method with parameters
            if (args.Length == 0)
            {
                return first.Parameters.Length == 0 && second.Parameters.Length != 0;
            }

            var better = false;
            var worse = false;
            for (var i = 0; i < args.Length; i++)
            {
                var result = CompareConversions(
                    args[i],
                    first.GetArgumentType(i),
                    second.GetArgumentType(i));

                switch (result)
                {
                    case 1:
                        worse = true;
                        break;

                    case -1:
                        better = true;
                        break;

                }
            }

            if (better != worse)
                return better;

            if (first.IsExpandedParams != second.IsExpandedParams)
                return !first.IsExpandedParams;

            return true;
        }

        /// <summary>
        /// Ranks two candidate parameter types for a source argument.
        /// </summary>
        /// <returns>-1 when <paramref name="first"/> is preferred, 1 when <paramref name="second"/> is preferred, otherwise 0.</returns>
        private static int CompareConversions(Expression sourceExpression, Type first, Type second)
        {
            if (first == second)
            {
                return 0;
            }

            if (sourceExpression is ConstantExpression { Value: null } &&
                TypeHelper.TypeCanBeNull(first) &&
                TypeHelper.TypeCanBeNull(second))
            {
                return 0;
            }

            var source = sourceExpression.Type;
            if (source == first)
            {
                return -1;
            }
            if (source == second)
            {
                return 1;
            }

            var firstIsCompatibleWithSecond = TypeHelper.IsCompatibleWith(first, second);
            var secondIsCompatibleWithFirst = TypeHelper.IsCompatibleWith(second, first);

            if (firstIsCompatibleWithSecond && !secondIsCompatibleWithFirst)
            {
                return -1;
            }
            if (secondIsCompatibleWithFirst && !firstIsCompatibleWithSecond)
            {
                return 1;
            }

            if (TypeHelper.IsSignedIntegralType(first) && TypeHelper.IsUnsignedIntegralType(second))
            {
                return -1;
            }
            if (TypeHelper.IsSignedIntegralType(second) && TypeHelper.IsUnsignedIntegralType(first))
            {
                return 1;
            }

            return 0;
        }

        /// <summary>
        /// Performs the self and base types operation.
        /// </summary>
        private static IEnumerable<Type> SelfAndBaseTypes(Type? type)
        {
            if (type?.GetTypeInfo().IsInterface == true)
            {
                var types = new List<Type>();
                AddInterfaces(types, type);
                return types;
            }

            return SelfAndBaseClasses(type);
        }

        /// <summary>
        /// Performs the self and base classes operation.
        /// </summary>
        private static IEnumerable<Type> SelfAndBaseClasses(Type? type)
        {
            while (type != null)
            {
                yield return type;
                type = type.GetTypeInfo().BaseType;
            }
        }

        /// <summary>
        /// Performs the add interfaces operation.
        /// </summary>
        private static void AddInterfaces(ICollection<Type> types, Type type)
        {
            if (!types.Contains(type))
            {
                types.Add(type);
                foreach (var interfaceType in type.GetInterfaces())
                {
                    AddInterfaces(types, interfaceType);
                }
            }
        }
    }
}