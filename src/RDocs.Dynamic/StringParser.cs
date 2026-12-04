using System;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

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
                int segmentStart = 0;
                for (int i = 0; i < contents.Length; i++)
                {
                    if (contents[i] != '\\' || i + 1 >= contents.Length)
                        continue;

                    if (contents[i + 1] != 'U')
                    {
                        i++;
                        continue;
                    }

                    result.Append(Regex.Unescape(contents.Substring(segmentStart, i - segmentStart)));
                    if (i + 10 > contents.Length ||
                        !uint.TryParse(contents.Substring(i + 2, 8), NumberStyles.AllowHexSpecifier,
                            CultureInfo.InvariantCulture, out uint value) || value > 0x10FFFF)
                    {
                        throw new ExpressionParseException("Invalid Unicode escape sequence.", pos);
                    }

                    if (value <= 0xFFFF)
                        result.Append((char)value);
                    else
                        result.Append(char.ConvertFromUtf32((int)value));

                    i += 9;
                    segmentStart = i + 1;
                }

                result.Append(Regex.Unescape(contents.Substring(segmentStart)));
                return result.ToString();
            }
            catch (ArgumentException ex)
            {
                throw new ExpressionParseException(ex.Message, pos, ex);
            }
        }
    }
}