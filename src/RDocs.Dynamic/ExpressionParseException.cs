using System;
using System.Globalization;

namespace RDocs.Dynamic
{
    [Serializable]
    public class ExpressionParseException : Exception
    {
        public int Position { get; }

        public ExpressionParseException(string message, int pos) : base(message)
        {
            Position = pos;
        }

        public ExpressionParseException(string message, int pos, Exception ex) : base(message, ex)
        {
            Position = pos;
        }

        public override string ToString()
        {
            var text = string.Format(CultureInfo.CurrentCulture, "{0} (at index {1})", Message, Position);

            if (InnerException != null)
            {
                text = $"{text} ---> {InnerException}{Environment.NewLine}   --- End of inner exception stack trace ---";
            }

            if (StackTrace != null)
            {
                text = $"{text}{Environment.NewLine}{StackTrace}";
            }

            return text;
        }
    }
}