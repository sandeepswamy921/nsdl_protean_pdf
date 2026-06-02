using CrystalDecisions.CrystalReports.Engine;
using System;
using System.Runtime.InteropServices;

namespace NSDL_Protean_DNF.Infrastructure
{
    internal static class CrystalRuntimeHelper
    {
        private const int ClassNotRegisteredHResult = unchecked((int)0x80040154);

        public static void EnsureRuntimeAvailable()
        {
            try
            {
                using var report = new ReportDocument();
            }
            catch (Exception ex) when (IsCrystalRuntimeUnavailable(ex))
            {
                var bitness = Environment.Is64BitProcess ? "64-bit" : "32-bit";

                throw new InvalidOperationException(
                    $"Crystal Reports runtime is not installed or not registered for this app. " +
                    $"The application is currently running as {bitness}. " +
                    $"Please install the SAP Crystal Reports {bitness} runtime and try again.",
                    ex);
            }
        }

        private static bool IsCrystalRuntimeUnavailable(Exception ex)
        {
            for (var current = ex; current != null; current = current.InnerException)
            {
                if (current is COMException comEx && comEx.HResult == ClassNotRegisteredHResult)
                {
                    return true;
                }

                if (current.Message?.IndexOf("Class not registered", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
