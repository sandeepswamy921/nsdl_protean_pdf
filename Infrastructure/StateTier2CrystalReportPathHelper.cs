using System;

using System.IO;

using System.Linq;



namespace NSDL_Protean_DNF.Infrastructure

{

    /// <summary>

    /// State Tier 2 Crystal template: <c>crT2SGS.rpt</c> vs <c>crT2SSGS.rpt</c> from <c>TransactionQuery</c> rules.

    /// </summary>

    internal static class StateTier2CrystalReportPathHelper

    {

        public const string StateReportFileName = "crT2SGS.rpt";

        public const string CentralSchemeReportFileName = "crT2SSGS.rpt";

        public static bool UsesCentralSchemeReport(global::System.Data.DataSet dataSet) =>
            StateCrystalCentralReportDetectionHelper.UsesCentralSchemeReport(dataSet);



        public static string ResolveReportPath(global::System.Data.DataSet dataSet = null)

        {

            StateCrystalCentralReportDetectionHelper.TryAnalyze(dataSet, out var detection);
            var fileName = detection.UsesCentralTemplate
                ? CentralSchemeReportFileName
                : StateReportFileName;

            var path = FindReportFile(fileName);

            if (dataSet != null)

            {

                LogHelper.WriteProcessCheckpoint(

                    "Crystal",

                    $"State T2 report template: {(fileName == CentralSchemeReportFileName ? "Central (crT2SSGS)" : "State (crT2SGS)")}, rule={detection.ToLogSummary()} -> '{path}'.");

            }



            return path;

        }



        private static string FindReportFile(string reportFileName) =>
            CrystalReportPathHelper.Resolve(reportFileName);

    }

}


