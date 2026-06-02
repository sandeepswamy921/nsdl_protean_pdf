using System;

using System.IO;

using System.Linq;

using CrystalDecisions.CrystalReports.Engine;



namespace NSDL_Protean_DNF.Infrastructure

{

    /// <summary>

    /// State Tier 1 Crystal template: <c>crSGS.rpt</c> vs <c>crSGSS.rpt</c> from <c>TransactionQuery</c> rules.

    /// </summary>

    internal static class StateTier1CrystalReportPathHelper

    {

        public const string StateReportFileName = "crSGS.rpt";

        public const string CentralSchemeReportFileName = "crSGSS.rpt";



        [ThreadStatic]

        private static string _staLoadedReportPath;



        public static bool UsesCentralSchemeReport(global::System.Data.DataSet dataSet) =>

            StateCrystalCentralReportDetectionHelper.UsesCentralSchemeReport(dataSet);



        public static string ResolveReportPath(global::System.Data.DataSet dataSet)

        {

            StateCrystalCentralReportDetectionHelper.TryAnalyze(dataSet, out var detection);

            var fileName = detection.UsesCentralTemplate

                ? CentralSchemeReportFileName

                : StateReportFileName;



            var path = FindReportFile(fileName);

            if (dataSet != null)

            {

                var templateLabel = fileName == CentralSchemeReportFileName ? "Central (crSGSS)" : "State (crSGS)";

                LogHelper.WriteProcessCheckpoint(

                    "Crystal",

                    $"State T1 report template: {templateLabel}, rule={detection.ToLogSummary()} -> '{path}'.");

            }



            return path;

        }



        /// <summary>

        /// Dispose STA-cached report when the physical .rpt path changes between batches/chunks.

        /// </summary>

        public static void EnsureStaReportPathMatches(ref ReportDocument report, string desiredReportPath)

        {

            if (report == null)

                return;



            if (string.Equals(_staLoadedReportPath, desiredReportPath, StringComparison.OrdinalIgnoreCase))

                return;



            LogHelper.WriteProcessCheckpoint(

                "Crystal",

                $"STA cached report path changed; reloading. Was '{_staLoadedReportPath}', now '{desiredReportPath}'.");

            DisposeStaCachedReport(ref report);

        }



        public static void RecordStaLoadedReportPath(string reportPath)

        {

            _staLoadedReportPath = reportPath;

        }



        public static void DisposeStaCachedReport(ref ReportDocument report)

        {

            if (report == null)

                return;



            try { report.Close(); } catch { }

            try { report.Dispose(); } catch { }

            report = null;

            _staLoadedReportPath = null;

        }



        private static string FindReportFile(string reportFileName) =>
            CrystalReportPathHelper.Resolve(reportFileName);

    }

}


