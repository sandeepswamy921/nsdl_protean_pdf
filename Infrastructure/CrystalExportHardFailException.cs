using System;

namespace NSDL_Protean_DNF.Infrastructure
{
    internal sealed class CrystalExportHardFailException : Exception
    {
        public CrystalExportHardFailException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
