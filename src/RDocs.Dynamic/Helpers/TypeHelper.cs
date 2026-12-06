using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;

namespace RDocs.Dynamic.Helpers
{
    internal static class TypeHelper
    {
        /// <summary>
        /// Performs the has implicit conversion operation.
        /// </summary>
        public static bool HasImplicitConversion(Type baseType, Type targetType)
        {
            var baseTypeHasConversion = baseType.GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Where(mi => mi.Name == "op_Implicit" && mi.ReturnType == targetType)
                .Any(mi => mi.GetParameters().FirstOrDefault()?.ParameterType == baseType);

            if (baseTypeHasConversion)
            {
                return true;
            }

            return targetType.GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Where(mi => mi.Name == "op_Implicit" && mi.ReturnType == targetType)
                .Any(mi => mi.GetParameters().FirstOrDefault()?.ParameterType == baseType);
        }

        /// <summary>
        /// Tries to find property or field and reports success.
        /// </summary>
        public static bool TryFindPropertyOrField(
            Type type,
            string id,
            Expression? expression,
            [NotNullWhen(true)] out Expression? propertyOrFieldExpression
        )
        {
            var member = FindPropertyOrField(type, id, expression == null);
            switch (member)
            {
                case PropertyInfo property:
                    var propertyIsStatic = (property.GetGetMethod()?.IsStatic ?? false) || (property.GetSetMethod()?.IsStatic ?? false);
                    propertyOrFieldExpression = propertyIsStatic ? Expression.Property(null, property) : Expression.Property(expression, property);
                    return true;

                case FieldInfo field:
                    propertyOrFieldExpression = field.IsStatic ? Expression.Field(null, field) : Expression.Field(expression, field);
                    return true;

                default:
                    propertyOrFieldExpression = null;
                    return false;
            }
        }

        /// <summary>
        /// Finds property or field for the current operation.
        /// </summary>
        private static MemberInfo? FindPropertyOrField(Type type, string memberName, bool staticAccess)
        {
            var extraBindingFlag = staticAccess ? BindingFlags.Static : BindingFlags.Instance | BindingFlags.Static;
            var bindingFlags = BindingFlags.Public | BindingFlags.DeclaredOnly | extraBindingFlag;
            foreach (Type t in TypeHelper.GetSelfAndBaseTypes(type))
            {
                var members = t.FindMembers(MemberTypes.Property | MemberTypes.Field, bindingFlags, Type.FilterName, memberName);

                if (members.Length != 0)
                {
                    return members[0];
                }
            }
            return null;
        }


        /// <summary>
        /// Tries to get as enumerable and reports success.
        /// </summary>
        internal static bool TryGetAsEnumerable(Type type, [NotNullWhen(true)] out Type? enumerableType)
        {
            if (type.IsArray)
            {
                enumerableType = typeof(IEnumerable<>).MakeGenericType(type.GetElementType()!);
                return true;
            }

            if (type.GetTypeInfo().IsGenericType && type.GetGenericTypeDefinition() == typeof(IEnumerable<>))
            {
                enumerableType = type;
                return true;
            }

            enumerableType = null;
            return false;
        }

        /// <summary>
        /// Tries to get first generic argument and reports success.
        /// </summary>
        public static bool TryGetFirstGenericArgument(Type type, [NotNullWhen(true)] out Type? genericType)
        {
            var genericArguments = type.GetTypeInfo().GenericTypeArguments;

            if (genericArguments.Length == 0)
            {
                genericType = null;
                return false;
            }

            genericType = genericArguments[0];
            return true;
        }

        /// <summary>
        /// Tries to find generic type and reports success.
        /// </summary>
        public static bool TryFindGenericType(Type generic, Type? type, [NotNullWhen(true)] out Type? foundType)
        {
            while (type != null && type != typeof(object))
            {
                if (type.GetTypeInfo().IsGenericType && type.GetGenericTypeDefinition() == generic)
                {
                    foundType = type;
                    return true;
                }

                if (generic.GetTypeInfo().IsInterface)
                {
                    foreach (var interfaceType in type.GetInterfaces())
                    {
                        if (TryFindGenericType(generic, interfaceType, out foundType))
                        {
                            return true;
                        }
                    }
                }

                type = type.GetTypeInfo().BaseType;
            }

            foundType = null;
            return false;
        }

        /// <summary>
        /// Determines whether compatible with applies.
        /// </summary>
        public static bool IsCompatibleWith(Type source, Type target)
        {
            if (source == target)
            {
                return true;
            }

            if (!target.IsValueType)
            {
                return target.IsAssignableFrom(source);
            }

            var sourceType = GetNonNullableType(source);
            var targetType = GetNonNullableType(target);

            if (sourceType != source && targetType == target)
            {
                return false;
            }

            var sourceTypeCode = sourceType.GetTypeInfo().IsEnum ? TypeCode.Int32 : Type.GetTypeCode(sourceType);
            var targetTypeCode = targetType.GetTypeInfo().IsEnum ? TypeCode.Int32 : Type.GetTypeCode(targetType);
            switch (sourceTypeCode)
            {
                case TypeCode.SByte:
                    switch (targetTypeCode)
                    {
                        case TypeCode.SByte:
                        case TypeCode.Int16:
                        case TypeCode.Int32:
                        case TypeCode.Int64:
                        case TypeCode.Single:
                        case TypeCode.Double:
                        case TypeCode.Decimal:
                            return true;
                    }
                    break;

                case TypeCode.Byte:
                    switch (targetTypeCode)
                    {
                        case TypeCode.Byte:
                        case TypeCode.Int16:
                        case TypeCode.UInt16:
                        case TypeCode.Int32:
                        case TypeCode.UInt32:
                        case TypeCode.Int64:
                        case TypeCode.UInt64:
                        case TypeCode.Single:
                        case TypeCode.Double:
                        case TypeCode.Decimal:
                            return true;
                    }
                    break;

                case TypeCode.Int16:
                    switch (targetTypeCode)
                    {
                        case TypeCode.Int16:
                        case TypeCode.Int32:
                        case TypeCode.Int64:
                        case TypeCode.Single:
                        case TypeCode.Double:
                        case TypeCode.Decimal:
                            return true;
                    }
                    break;

                case TypeCode.UInt16:
                    switch (targetTypeCode)
                    {
                        case TypeCode.UInt16:
                        case TypeCode.Int32:
                        case TypeCode.UInt32:
                        case TypeCode.Int64:
                        case TypeCode.UInt64:
                        case TypeCode.Single:
                        case TypeCode.Double:
                        case TypeCode.Decimal:
                            return true;
                    }
                    break;

                case TypeCode.Int32:
                    switch (targetTypeCode)
                    {
                        case TypeCode.Int32:
                        case TypeCode.Int64:
                        case TypeCode.Single:
                        case TypeCode.Double:
                        case TypeCode.Decimal:
                            return true;
                    }
                    break;

                case TypeCode.UInt32:
                    switch (targetTypeCode)
                    {
                        case TypeCode.UInt32:
                        case TypeCode.Int64:
                        case TypeCode.UInt64:
                        case TypeCode.Single:
                        case TypeCode.Double:
                        case TypeCode.Decimal:
                            return true;
                    }
                    break;

                case TypeCode.Int64:
                    switch (targetTypeCode)
                    {
                        case TypeCode.Int64:
                        case TypeCode.Single:
                        case TypeCode.Double:
                        case TypeCode.Decimal:
                            return true;
                    }
                    break;

                case TypeCode.UInt64:
                    switch (targetTypeCode)
                    {
                        case TypeCode.UInt64:
                        case TypeCode.Single:
                        case TypeCode.Double:
                        case TypeCode.Decimal:
                            return true;
                    }
                    break;

                case TypeCode.Single:
                    switch (targetTypeCode)
                    {
                        case TypeCode.Single:
                        case TypeCode.Double:
                            return true;
                    }
                    break;

                default:
                    if (sourceType == targetType)
                    {
                        return true;
                    }
                    break;
            }
            return false;
        }

        /// <summary>
        /// Determines whether class applies.
        /// </summary>
        public static bool IsClass(Type type)
        {
            bool result = false;
            if (type.GetTypeInfo().IsClass)
            {
                // Is Class or Delegate
                if (type != typeof(Delegate))
                {
                    result = true;
                }
            }
            return result;
        }

        /// <summary>
        /// Determines whether struct applies.
        /// </summary>
        public static bool IsStruct(Type type)
        {
            var nonNullableType = GetNonNullableType(type);
            if (nonNullableType.GetTypeInfo().IsValueType)
            {
                if (!nonNullableType.GetTypeInfo().IsPrimitive)
                {
                    if
                    (
#if NET6_0_OR_GREATER
                        nonNullableType != typeof(DateOnly) && nonNullableType != typeof(TimeOnly) &&
#endif
                        nonNullableType != typeof(decimal) && nonNullableType != typeof(DateTime) && nonNullableType != typeof(Guid)
                    )
                    {
                        if (!nonNullableType.GetTypeInfo().IsEnum)
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Determines whether enum type applies.
        /// </summary>
        public static bool IsEnumType(Type type)
        {
            return GetNonNullableType(type).GetTypeInfo().IsEnum;
        }

        /// <summary>
        /// Determines whether numeric type applies.
        /// </summary>
        public static bool IsNumericType(Type type)
        {
            return GetNumericTypeKind(type) != 0;
        }

        /// <summary>
        /// Determines whether nullable type applies.
        /// </summary>
        public static bool IsNullableType(Type type)
        {
            return type.GetTypeInfo().IsGenericType && type.GetGenericTypeDefinition() == typeof(Nullable<>);
        }

        /// <summary>
        /// Performs the type can be null operation.
        /// </summary>
        public static bool TypeCanBeNull(Type type)
        {
            return !type.GetTypeInfo().IsValueType || IsNullableType(type);
        }

        /// <summary>
        /// Performs the to nullable type operation.
        /// </summary>
        public static Type ToNullableType(Type type)
        {
            if (IsNullableType(type))
            {
                // Already nullable, just return the type.
                return type;
            }

            if (!type.GetTypeInfo().IsValueType)
            {
                // Type is a not a value type, just return the type.
                return type;
            }

            // Convert type to a nullable type
            return typeof(Nullable<>).MakeGenericType(type);
        }

        /// <summary>
        /// Determines whether signed integral type applies.
        /// </summary>
        public static bool IsSignedIntegralType(Type type)
        {
            return GetNumericTypeKind(type) == 2;
        }

        /// <summary>
        /// Determines whether unsigned integral type applies.
        /// </summary>
        public static bool IsUnsignedIntegralType(Type type)
        {
            return GetNumericTypeKind(type) == 3;
        }

        /// <summary>
        /// Gets numeric type kind for the current operation.
        /// </summary>
        private static int GetNumericTypeKind(Type type)
        {
            type = GetNonNullableType(type);

            if (type.GetTypeInfo().IsEnum)
            {
                return 0;
            }

            switch (Type.GetTypeCode(type))
            {
                case TypeCode.Char:
                case TypeCode.Single:
                case TypeCode.Double:
                case TypeCode.Decimal:
                    return 1;
                case TypeCode.SByte:
                case TypeCode.Int16:
                case TypeCode.Int32:
                case TypeCode.Int64:
                    return 2;
                case TypeCode.Byte:
                case TypeCode.UInt16:
                case TypeCode.UInt32:
                case TypeCode.UInt64:
                    return 3;
                default:
                    return 0;
            }
        }

        /// <summary>
        /// Gets type name for the current operation.
        /// </summary>
        public static string GetTypeName(Type? type)
        {
            if (type == null)
            {
                return "null";
            }

            var baseType = GetNonNullableType(type);

            var name = baseType.Name;
            if (type != baseType)
            {
                name += '?';
            }

            return name;
        }

        /// <summary>
        /// Gets nullable type for the current operation.
        /// </summary>
        public static Type GetNullableType(Type type)
        {
            type = Nullable.GetUnderlyingType(type) ?? type;
            return type.GetTypeInfo().IsValueType ? typeof(Nullable<>).MakeGenericType(type) : type;
        }

        /// <summary>
        /// Gets non nullable type for the current operation.
        /// </summary>
        public static Type GetNonNullableType(Type type)
        {
            return IsNullableType(type) ? type.GetTypeInfo().GenericTypeArguments[0] : type;
        }

        /// <summary>
        /// Gets underlying type for the current operation.
        /// </summary>
        public static Type GetUnderlyingType(Type type)
        {
            Type[] genericTypeArguments = type.GetGenericArguments();
            if (genericTypeArguments.Any())
            {
                var outerType = GetUnderlyingType(genericTypeArguments.LastOrDefault()!);
                return Nullable.GetUnderlyingType(type) == outerType ? type : outerType;
            }

            return type;
        }

        /// <summary>
        /// Performs the types are equal operation.
        /// </summary>
        public static bool TypesAreEqual(Type type, Type typeToCheck)
        {
            return GetNullableType(type) == GetNullableType(typeToCheck);
        }

        /// <summary>
        /// Gets self and base types for the current operation.
        /// </summary>
        public static IList<Type> GetSelfAndBaseTypes(Type type, bool excludeObject = false)
        {
            if (type.GetTypeInfo().IsInterface)
            {
                var types = new List<Type>();
                AddInterface(types, type);
                return types;
            }

            return GetSelfAndBaseClasses(type).Where(t => !excludeObject || t != typeof(object)).ToList();
        }

        /// <summary>
        /// Gets self and base classes for the current operation.
        /// </summary>
        private static IEnumerable<Type> GetSelfAndBaseClasses(Type? type)
        {
            while (type != null)
            {
                yield return type;
                type = type.GetTypeInfo().BaseType;
            }
        }

        /// <summary>
        /// Performs the add interface operation.
        /// </summary>
        private static void AddInterface(ICollection<Type> types, Type type)
        {
            if (!types.Contains(type))
            {
                types.Add(type);

                foreach (Type t in type.GetInterfaces())
                {
                    AddInterface(types, t);
                }
            }
        }

        /// <summary>
        /// Tries to parse enum and reports success.
        /// </summary>
        public static bool TryParseEnum(string value, Type? type, [NotNullWhen(true)] out object? enumValue)
        {
            if (type != null && type.GetTypeInfo().IsEnum && Enum.IsDefined(type, value))
            {
                enumValue = Enum.Parse(type, value, true);
                return true;
            }

            enumValue = null;
            return false;
        }

        /// <summary>
        /// Determines whether dictionary applies.
        /// </summary>
        public static bool IsDictionary(Type? type)
        {
            return
                TryFindGenericType(typeof(IDictionary<,>), type, out _) ||
                TryFindGenericType(typeof(IReadOnlyDictionary<,>), type, out _);
        }
    }
}