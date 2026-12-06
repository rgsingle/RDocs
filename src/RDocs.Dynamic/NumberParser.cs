using RDocs.Dynamic.Helpers;
using System;
using System.Globalization;
using System.Linq.Expressions;

namespace RDocs.Dynamic
{
    /// <summary>
    /// Parses invariant-culture numeric literals into expression constants.
    /// </summary>
    public static class NumberParser
    {
        /// <summary>
        /// Stores the qualifiers state.
        /// </summary>
        private static readonly char[] _qualifiers = { 'U', 'u', 'L', 'l', 'F', 'f', 'D', 'd', 'M', 'm' };
        /// <summary>
        /// Stores the qualifiers hex state.
        /// </summary>
        private static readonly char[] _qualifiersHex = { 'U', 'u', 'L', 'l' };
        /// <summary>
        /// Stores the qualifiers real state.
        /// </summary>
        private static readonly string[] _qualifiersReal = { "F", "f", "D", "d", "M", "m" };

        /// <summary>
        /// Parses a numeric value into the requested underlying numeric type, or returns null when it cannot be represented.
        /// </summary>
        public static object? ParseNumber(string text, Type type)
        {
            switch (Type.GetTypeCode(TypeHelper.GetNonNullableType(type)))
            {
                case TypeCode.SByte:
                    return sbyte.TryParse(text, CultureInfo.InvariantCulture, out var sbyteValue) ? sbyteValue : null;
                case TypeCode.Byte:
                    return byte.TryParse(text, CultureInfo.InvariantCulture, out var byteValue) ? byteValue : null;
                case TypeCode.Int16:
                    return short.TryParse(text, CultureInfo.InvariantCulture, out var shortValue) ? shortValue : null;
                case TypeCode.UInt16:
                    return ushort.TryParse(text, CultureInfo.InvariantCulture, out var ushortValue) ? ushortValue : null;
                case TypeCode.Int32:
                    return int.TryParse(text, CultureInfo.InvariantCulture, out var intValue) ? intValue : null;
                case TypeCode.UInt32:
                    return uint.TryParse(text, CultureInfo.InvariantCulture, out var uintValue) ? uintValue : null;
                case TypeCode.Int64:
                    return long.TryParse(text, CultureInfo.InvariantCulture, out var longValue) ? longValue : null;
                case TypeCode.UInt64:
                    return ulong.TryParse(text, CultureInfo.InvariantCulture, out var ulongValue) ? ulongValue : null;
                case TypeCode.Single:
                    return float.TryParse(text, CultureInfo.InvariantCulture, out var floatValue) ? floatValue : null;
                case TypeCode.Double:
                    return double.TryParse(text, CultureInfo.InvariantCulture, out var doubleValue) ? doubleValue : null;
                case TypeCode.Decimal:
                    return decimal.TryParse(text, CultureInfo.InvariantCulture, out var decimalValue) ? decimalValue : null;
                default:
                    return null;
            }
        }


        /// <summary>
        /// Parses an integer literal, including supported base and suffix forms.
        /// </summary>
        /// <param name="tokenPosition">The current token position (needed for error reporting).</param>
        /// <param name="text">The text.</param>
        public static ConstantExpression ParseIntegerLiteral(int tokenPosition, string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                throw new ArgumentNullException(nameof(text));

            var last = text[text.Length - 1];
            var isNegative = text[0] == '-';
            var isHexadecimal = text.StartsWith(isNegative ? "-0x" : "0x", StringComparison.OrdinalIgnoreCase);
            var isBinary = text.StartsWith(isNegative ? "-0b" : "0b", StringComparison.OrdinalIgnoreCase);
            var qualifiers = isHexadecimal ? _qualifiersHex : _qualifiers;

            string? qualifier = null;
            if (Array.IndexOf(qualifiers, last) >= 0)
            {
                var pos = text.Length - 1;
                while (pos >= 0 && Array.IndexOf(qualifiers, text[pos]) >= 0)
                    pos--;

                qualifier = text.Substring(pos + 1);
                text = text.Substring(0, pos + 1);
            }

            if (qualifier != null)
            {
                if (Array.IndexOf(_qualifiersReal, qualifier) >= 0)
                {
                    var realText = isNegative ? "-" + text.Substring(1) : text;
                    return ParseRealLiteral(tokenPosition, realText, false, qualifier[0]);
                }

                var normalizedQualifier = qualifier.ToUpperInvariant();
                if (normalizedQualifier is not ("U" or "L" or "UL" or "LU"))
                    throw new ExpressionParseException($"Invalid integer literal qualifier '{qualifier}'", tokenPosition);
            }

            if (isNegative && qualifier != null && qualifier.IndexOf('U', StringComparison.OrdinalIgnoreCase) >= 0)
                throw new ExpressionParseException("'-' cannot be applied to unsigned integers.", tokenPosition);

            var prefixLength = (isHexadecimal || isBinary ? 2 : 0) + (isNegative ? 1 : 0);
            var digits = prefixLength > 0 ? text.Substring(prefixLength) : text;
            if (!TryParseUnsignedInteger(digits, isHexadecimal, isBinary, out var unsignedValue))
                throw new ExpressionParseException($"Invalid integer literal '{digits}'", tokenPosition);

            if (isNegative)
            {
                if (qualifier != null && qualifier.IndexOf('L', StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (unsignedValue <= (ulong)long.MaxValue + 1)
                    {
                        return Expression.Constant(unsignedValue == (ulong)long.MaxValue + 1
                            ? long.MinValue
                            : -(long)unsignedValue);
                    }

                    throw new ExpressionParseException($"Integer literal magnitude is too large: '{digits}'", tokenPosition);
                }

                if (unsignedValue <= (ulong)int.MaxValue + 1)
                {
                    return Expression.Constant(unsignedValue == (ulong)int.MaxValue + 1
                        ? int.MinValue
                        : -(int)unsignedValue);
                }

                if (unsignedValue <= (ulong)long.MaxValue + 1)
                    return Expression.Constant(unsignedValue == (ulong)long.MaxValue + 1
                        ? long.MinValue
                        : -(long)unsignedValue);

                throw new ExpressionParseException($"Integer literal magnitude is too large: '{digits}'", tokenPosition);
            }

            if (qualifier != null && qualifier.IndexOf('U', StringComparison.OrdinalIgnoreCase) >= 0)
            {
                if (qualifier.IndexOf('L', StringComparison.OrdinalIgnoreCase) >= 0)
                    return Expression.Constant(unsignedValue);

                if (unsignedValue <= uint.MaxValue)
                    return Expression.Constant((uint)unsignedValue);

                throw new ExpressionParseException($"Integer literal does not fit UInt32: '{digits}'", tokenPosition);
            }

            if (qualifier != null && qualifier.IndexOf('L', StringComparison.OrdinalIgnoreCase) >= 0)
            {
                if (unsignedValue <= long.MaxValue)
                    return Expression.Constant((long)unsignedValue);

                throw new ExpressionParseException($"Integer literal does not fit Int64: '{digits}'", tokenPosition);
            }

            if (unsignedValue <= int.MaxValue)
                return Expression.Constant((int)unsignedValue);
            if (unsignedValue <= uint.MaxValue)
                return Expression.Constant((uint)unsignedValue);
            if (unsignedValue <= long.MaxValue)
                return Expression.Constant((long)unsignedValue);

            return Expression.Constant(unsignedValue);
        }

        /// <summary>
        /// Parses a real-number literal and applies its optional type suffix.
        /// </summary>
        /// <param name="text">Text to parse</param>
        /// <param name="stripQualifier">Whether to remove the qualifier suffix from the text.</param>
        /// <param name="qualifier">Qualifier to use when the suffix is not stripped.</param>
        /// <returns>The parsed real-number expression.</returns>
        public static ConstantExpression ParseRealLiteral(
            int tokenPosition,
            string text,
            bool stripQualifier,
            char qualifier = 'd'
        )
        {
            if (stripQualifier && text.Length > 0 && Array.IndexOf(_qualifiersReal, text[text.Length - 1].ToString()) >= 0)
            {
                qualifier = text[text.Length - 1];
                text = text.Substring(0, text.Length - 1);
                if (text.Length > 0 && Array.IndexOf(_qualifiers, text[text.Length - 1]) >= 0)
                    throw new ExpressionParseException($"Invalid real literal qualifier '{qualifier}'", tokenPosition);
            }

            if (qualifier is not ('f' or 'F' or 'd' or 'D' or 'm' or 'M'))
                throw new ExpressionParseException($"Invalid real literal qualifier '{qualifier}'", tokenPosition);

            if (qualifier is 'f' or 'F' && float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float @float))
            {
                return Expression.Constant(@float);
            }
            else if (qualifier is 'm' or 'M')
            {
                if (decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal @decimal))
                {
                    return Expression.Constant(@decimal);
                }

                throw new ExpressionParseException($"Invalid real literal {text}", tokenPosition);
            }
            else if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double @double))
            {
                return Expression.Constant(@double);
            }

            throw new ExpressionParseException($"Invalid real literal {text}", tokenPosition);
        }

        /// <summary>
        /// Tries to parse unsigned integer and reports success.
        /// </summary>
        private static bool TryParseUnsignedInteger(string text, bool hexadecimal, bool binary, out ulong value)
        {
            value = 0;
            if (text.Length == 0)
                return false;

            if (!binary)
                return ulong.TryParse(text, hexadecimal ? NumberStyles.HexNumber : NumberStyles.Integer, CultureInfo.InvariantCulture, out value);

            if (text.Length > 64)
                return false;

            foreach (var character in text)
            {
                if (character is not ('0' or '1'))
                    return false;

                value = (value << 1) | (uint)(character - '0');
            }

            return true;
        }
    }
}