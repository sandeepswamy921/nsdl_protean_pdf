using System;
using System.IO;

namespace NSDL_Protean_DNF.Infrastructure
{
    /// <summary>
    /// Resolves Crystal report templates from the <c>Reports</c> folder next to the running executable.
    /// </summary>
    internal static class CrystalReportPathHelper
    {
        public static string ReportsFolder =>
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Reports");

        public static string Resolve(string reportFileName)
        {
            var reportPath = Path.Combine(ReportsFolder, reportFileName);
            if (!File.Exists(reportPath))
                throw new FileNotFoundException($"Report not found in Reports folder: {reportFileName}", reportPath);

            return reportPath;
        }

        public static string TryResolve(string reportFileName)
        {
            var reportPath = Path.Combine(ReportsFolder, reportFileName);
            return File.Exists(reportPath) ? reportPath : null;
        }
    }
}
