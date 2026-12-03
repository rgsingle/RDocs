using System;

namespace RDocs.Dynamic.SupportedOperands
{
    internal interface IEqualitySignatures : IRelationalSignatures
    {
        void F(bool x, bool y);
        void F(bool? x, bool? y);

        void F(Guid x, Guid y);
        void F(Guid? x, Guid? y);
    }
}
