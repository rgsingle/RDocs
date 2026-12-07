using System;

namespace RDocs.CLI
{
    /// <summary>Converts line endings in a fully rendered document.</summary>
    internal static class LineEndingConverter
    {
        /// <summary>Preserves the input by default or normalizes all newline forms.</summary>
        internal static string Convert(string content, LineEndingMode? mode)
        {
            ArgumentNullException.ThrowIfNull(content);
            if (mode is null)
                return content;
            if (mode is not LineEndingMode.Lf and not LineEndingMode.CrLf)
                throw new ArgumentOutOfRangeException(nameof(mode));
            string normalized = content.Replace("\r\n", "\n").Replace('\r', '\n');
            return mode == LineEndingMode.CrLf ? normalized.Replace("\n", "\r\n") : normalized;
        }
    }
}
