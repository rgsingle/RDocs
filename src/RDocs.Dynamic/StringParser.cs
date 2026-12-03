using System;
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
                return Regex.Unescape(s.Substring(1, s.Length - 2));
            }
            catch (ArgumentException ex)
            {
                throw new ExpressionParseException(ex.Message, pos, ex);
            }
        }
    }
}