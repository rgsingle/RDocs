using System;
using System.Text;

namespace RDocs.Dynamic
{
    /// <summary>
    /// Parses quoted string and character literal text.
    /// </summary>
    public static class StringParser
    {
        /// <summary>
        /// Removes matching quotes and unescapes the literal contents.
        /// </summary>
        /// <param name="s">The complete quoted literal.</param>
        /// <param name="pos">The source position used when reporting errors.</param>
        public static string ParseStringAndUnescape(string s, int pos)
        {
            if (s == null || s.Length < 2)
            {
                throw new ExpressionParseException($"String '{s}' should have at least {2} characters.", pos);
            }

            if (s[0] != '"' && s[0] != '\'')
            {
                throw new ExpressionParseException("An escaped string should start with a double (\") or a single (') quote.", pos);
            }

            char quote = s[0];
            if (s[s.Length - 1] != quote)
            {
                throw new ExpressionParseException($"Unexpected end of string with unclosed string at position {s.Length} near '{s}'.", pos);
            }

            try
            {
                string contents = s.Substring(1, s.Length - 2);
                var result = new StringBuilder();
                for (int i = 0; i < contents.Length; i++)
                {
                    if (contents[i] != '\\')
                    {
                        result.Append(contents[i]);
                        continue;
                    }

                    if (++i >= contents.Length)
                        throw new ArgumentException("Unrecognized escape sequence.");

                    switch (contents[i])
                    {
                        case '0':
                            result.Append('\0');
                            break;
                        case 'a':
                            result.Append('\a');
                            break;
                        case 'b':
                            result.Append('\b');
                            break;
                        case 'f':
                            result.Append('\f');
                            break;
                        case 'n':
                            result.Append('\n');
                            break;
                        case 'r':
                            result.Append('\r');
                            break;
                        case 't':
                            result.Append('\t');
                            break;
                        case 'v':
                            result.Append('\v');
                            break;
                        case '\\':
                            result.Append('\\');
                            break;
                        case '\'':
                            result.Append('\'');
                            break;
                        case '"':
                            result.Append('"');
                            break;
                        case 'x':
                        {
                            var value = ParseHexEscape(contents, ref i, 1, 4, pos);
                            result.Append((char)value);
                            break;
                        }
                        case 'u':
                        {
                            var value = ParseHexEscape(contents, ref i, 4, 4, pos);
                            result.Append((char)value);
                            break;
                        }
                        case 'U':
                        {
                            var value = ParseHexEscape(contents, ref i, 8, 8, pos);
                            if (value > 0x10FFFF)
                                throw new ExpressionParseException("Invalid Unicode escape sequence.", pos);

                            if (value <= 0xFFFF)
                                result.Append((char)value);
                            else
                                result.Append(char.ConvertFromUtf32((int)value));
                            break;
                        }
                        default:
                            throw new ArgumentException($"Unrecognized escape sequence '\\{contents[i]}'.");
                    }
                }

                return result.ToString();
            }
            catch (ExpressionParseException)
            {
                throw;
            }
            catch (ArgumentException ex)
            {
                throw new ExpressionParseException(ex.Message, pos, ex);
            }
        }

        /// <summary>
        /// Parses a fixed-width or variable-width hexadecimal escape beginning at the current digit.
        /// </summary>
        private static uint ParseHexEscape(
            string contents,
            ref int index,
            int minimumDigits,
            int maximumDigits,
            int position
        )
        {
            uint value = 0;
            var digitCount = 0;
            while (index + 1 < contents.Length && digitCount < maximumDigits)
            {
                var digit = GetHexValue(contents[index + 1]);
                if (digit < 0)
                    break;

                value = (value << 4) | (uint)digit;
                index++;
                digitCount++;
            }

            if (digitCount < minimumDigits)
                throw new ExpressionParseException("Invalid hexadecimal escape sequence.", position);

            return value;
        }

        /// <summary>
        /// Converts one hexadecimal character to its numeric value.
        /// </summary>
        private static int GetHexValue(char character)
        {
            if (character is >= '0' and <= '9')
                return character - '0';
            if (character is >= 'a' and <= 'f')
                return character - 'a' + 10;
            if (character is >= 'A' and <= 'F')
                return character - 'A' + 10;
            return -1;
        }
    }
}