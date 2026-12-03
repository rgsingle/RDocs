using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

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
    }
}