using System;
using System.IO;

namespace RDocs.Core.Parsing.Templates
{
    /// <summary>Reads the packaged reusable RDoc procedure template.</summary>
    internal static class ProcedureTemplateSource
    {
        /// <summary>Reads the complete embedded procedure template as bytes.</summary>
        internal static byte[] ReadBuiltInBytes()
        {
            using Stream stream = typeof(ProcedureTemplateSource).Assembly.GetManifestResourceStream("RDocs.ProcedureTemplate.rdoc")
                ?? throw new FileNotFoundException("The built-in RDoc procedure template was not found.");
            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            return buffer.ToArray();
        }
    }
}
