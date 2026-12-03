using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace RDocs.Dynamic
{
    public static class StringParser
    {
        private const string TwoDoubleQuotes = "\"\"";
        private const string SingleDoubleQuote = "\"";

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

            char quote = s[0]; // This can be single or a double quote
            if (s.Last() != quote)
            {
                throw new ExpressionParseException($"Unexpected end of string with unclosed string at position {s.Length} near '{s}'.", pos);
            }

            try
            {
                return Regex.Unescape(s.Substring(1, s.Length - 2));
            }
            catch (Exception ex)
            {
                throw new ExpressionParseException(ex.Message, pos, ex);
            }
        }
    }
}