using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;

namespace RDocs.Dynamic.Helpers
{
    internal static class TypeFinder
    {
        /// <summary>
        /// Performs the internal types operation.
        /// </summary>
        private static Dictionary<string, Type> _internalTypes = new Dictionary<string, Type>()
        {
            { "bool", typeof(bool) },
            { "char", typeof(char) },
            { "string", typeof(string) },
            { "sbyte", typeof(sbyte) },
            { "byte", typeof(byte) },
            { "short", typeof(short) },
            { "ushort", typeof(ushort) },
            { "int", typeof(int) },
            { "uint", typeof(uint) },
            { "long", typeof(long) },
            { "ulong", typeof(ulong) },
            { "float", typeof(float) },
            { "double", typeof(double) },
            { "decimal", typeof(decimal) },
            { "DateTime", typeof(DateTime) },
            { "TimeSpan", typeof(TimeSpan) },
            { "Guid", typeof(Guid) },
            { "Math", typeof(Math) },
            { "Convert", typeof(Convert) },
            { "Uri", typeof(Uri) }
        };

        /// <summary>
        /// Tries to find type by name and reports success.
        /// </summary>
        public static bool TryFindTypeByName(string name, [NotNullWhen(true)] out Type? type)
        {
            if (_internalTypes.TryGetValue(name, out type))
            {
                return true;
            }

            type = null;
            return false;
        }

        /// <summary>
        /// Determines whether a receiver type and member are within the expression safety boundary.
        /// </summary>
        public static bool IsSafeMember(Type type, string memberName)
        {
            var actualType = TypeHelper.GetNonNullableType(type);
            if (actualType == typeof(DateTime) &&
                memberName is nameof(DateTime.Now) or nameof(DateTime.UtcNow) or nameof(DateTime.Today))
            {
                return false;
            }

            if (actualType == typeof(DateTimeOffset) &&
                memberName is nameof(DateTimeOffset.Now) or nameof(DateTimeOffset.UtcNow))
            {
                return false;
            }

            if (actualType == typeof(Guid) &&
                memberName is nameof(Guid.NewGuid) or "CreateVersion7")
            {
                return false;
            }

            if (_internalTypes.ContainsValue(actualType) ||
                actualType == typeof(DateTimeOffset) ||
                actualType.IsEnum ||
                actualType.IsPrimitive)
            {
                return true;
            }

            return memberName == "Count" &&
                actualType.GetInterfaces().Any(candidate =>
                    candidate == typeof(System.Collections.ICollection) ||
                    candidate.IsGenericType &&
                    candidate.GetGenericTypeDefinition() is var definition &&
                    (definition == typeof(ICollection<>) ||
                     definition == typeof(IReadOnlyCollection<>)));
        }

        /// <summary>
        /// Authorizes the actual member selected by reflection rather than the source spelling.
        /// </summary>
        public static bool IsSafeResolvedMember(Type receiverType, MemberInfo member)
        {
            if (!IsSafeMember(receiverType, member.Name))
                return false;

            if (member is PropertyInfo property)
            {
                var getter = property.GetGetMethod();
                return getter == null || IsSafeResolvedMethod(receiverType, getter);
            }

            return true;
        }

        /// <summary>
        /// Authorizes a resolved method and applies its property's restrictions to accessor calls.
        /// </summary>
        public static bool IsSafeResolvedMethod(Type receiverType, MethodInfo method)
        {
            if (!IsSafeMember(receiverType, method.Name))
                return false;

            if (!method.IsSpecialName ||
                !(method.Name.StartsWith("get_", StringComparison.Ordinal) ||
                  method.Name.StartsWith("set_", StringComparison.Ordinal)))
            {
                return true;
            }

            var accessorName = method.Name.Substring(4);
            var declaringType = method.DeclaringType ?? receiverType;
            var property = declaringType.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static)
                .FirstOrDefault(candidate =>
                    candidate.Name == accessorName &&
                    candidate.GetAccessors().Any(accessor => accessor.Name == method.Name));

            return property == null || IsSafeMember(receiverType, property.Name);
        }

        /// <summary>
        /// Determines whether a receiver can be indexed without invoking arbitrary user code.
        /// </summary>
        public static bool IsSafeIndexTarget(Type type)
        {
            if (type.IsArray || type == typeof(string))
                return true;

            return type.GetInterfaces().Any(candidate =>
                candidate.IsGenericType &&
                candidate.GetGenericTypeDefinition() is var definition &&
                (definition == typeof(IList<>) ||
                 definition == typeof(IReadOnlyList<>) ||
                 definition == typeof(IDictionary<,>) ||
                 definition == typeof(IReadOnlyDictionary<,>)));
        }
    }
}