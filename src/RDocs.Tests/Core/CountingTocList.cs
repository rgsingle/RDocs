using System.Collections;

namespace RDocs.Tests.Core
{
    /// <summary>Counts enumerations of a TOC list supplied as an override.</summary>
    internal sealed class CountingTocList : ArrayList
    {
        /// <summary>Gets the number of enumerations.</summary>
        public int EnumerationCount { get; private set; }

        /// <summary>Counts each enumeration of the list.</summary>
        public override IEnumerator GetEnumerator()
        {
            EnumerationCount++;
            return base.GetEnumerator();
        }
    }
}
