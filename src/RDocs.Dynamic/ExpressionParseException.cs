using System;
using System.Globalization;

namespace RDocs.Dynamic
{
    [Serializable]
    public class ExpressionParseException : Exception
    {
        /// <summary>
        /// Gets the position value.
        /// </summary>
        public int Position { get; }

        /// <summary>
        /// Initializes a new instance of the <see cref="ExpressionParseException"/> class or structure.
        /// </summary>
        public ExpressionParseException(string message, int pos) : base(message)
        {
            Position = pos;
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="ExpressionParseException"/> class or structure.
        /// </summary>
        public ExpressionParseException(string message, int pos, Exception ex) : base(message, ex)
        {
            Position = pos;
        }

        /// <summary>
        /// Provides the standard to string behavior for this type.
        /// </summary>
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