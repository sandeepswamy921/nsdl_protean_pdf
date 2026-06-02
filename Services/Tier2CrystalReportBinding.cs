using CrystalDecisions.CrystalReports.Engine;

using CrystalDecisions.Shared;

using NSDL_Protean_DNF.Infrastructure;

using System;

using System.Collections.Generic;

using System.Data;

using System.Linq;



namespace NSDL_Protean_DNF.Services

{

    using SystemDataSet = global::System.Data.DataSet;



    /// <summary>

    /// Matches working NSDL_Protean_Tier2Trial: per-table push with <see cref="Table.Location"/>,

    /// subreport tables, then whole-dataset push — no database logon at export.

    /// </summary>

    internal static class Tier2CrystalReportBinding

    {

        private const string LogTag = "Tier2CrystalBind";



        public static string ExportPdfOnSta(

            string reportPath,

            SystemDataSet dataSet,

            string fileName,

            string contextLabel,

            IReadOnlyDictionary<string, string> tableAliases)

        {

            return CrystalStaPdfExportHelper.ExportRangeReportToPdf(

                reportPath,

                dataSet,

                fileName,

                contextLabel,

                (report, ds) => ApplyPushModelBind(report, ds, tableAliases));

        }



        public static void ApplyPushModelBind(

            ReportDocument report,

            SystemDataSet dataSet,

            IReadOnlyDictionary<string, string> tableAliases)

        {

            if (report == null || dataSet == null)

                return;



            report.ReportOptions.EnableSaveDataWithReport = false;

            report.ReportOptions.EnableUseDummyData = false;

            CrystalPushModelBinder.PushInMemoryDataSetToNestedSubreports(report, dataSet);

            PushDataSetOntoSubreportDocuments(report, dataSet);

            try

            {

                report.SetDataSource(dataSet);

            }

            catch (Exception ex)

            {

                LogHelper.LogWarning(LogTag, $"Initial whole-dataset SetDataSource: {ex.GetBaseException().Message}");

            }

            BindTablesOnDocument(report, dataSet, tableAliases, isSubreport: false);



            foreach (ReportDocument sub in report.Subreports)

                BindTablesOnDocument(sub, dataSet, tableAliases, isSubreport: true, subreportName: sub.Name);



            BindNestedSubreportsFromSections(report, dataSet, tableAliases, depth: 0);

            BindInvestmentSubreportsByName(report, dataSet, tableAliases);

            // Do not call ReportDocument.Refresh here — it can re-open embedded SQL connections and
            // produce "Unable to connect: incorrect log on parameters" on machines without the .rpt DB.

            CrystalPushModelBinder.SuppressEmbeddedDatabaseLogon(report);

            LogPushBindDiagnostics(report, dataSet);
        }

        /// <summary>
        /// Investment summary / scheme subreports (e.g. subIIISummary) are sometimes embedded in sections
        /// and not listed in <see cref="ReportDocument.Subreports"/> until opened by name.
        /// </summary>
        private static void BindInvestmentSubreportsByName(
            ReportDocument report,
            SystemDataSet dataSet,
            IReadOnlyDictionary<string, string> tableAliases)
        {
            if (report == null || dataSet == null)
                return;

            var names = new[]
            {
                "subIIISummary",
                "subIIIInvestment",
                "subIIIInvestmentDetails",
                "subIIIScheme",
                "subIIISchemeDetails"
            };

            foreach (var name in names)
            {
                try
                {
                    var sub = report.OpenSubreport(name);
                    if (sub == null)
                        continue;

                    BindTablesOnDocument(sub, dataSet, tableAliases, isSubreport: true, subreportName: name);
                    BindNestedSubreportsFromSections(sub, dataSet, tableAliases, depth: 0);
                }
                catch
                {
                    // Subreport not present in this report variant.
                }
            }
        }

        private static void LogPushBindDiagnostics(ReportDocument report, SystemDataSet dataSet)
        {
            if (report == null || dataSet == null)
                return;

            var summaryRows = dataSet.Tables.Contains("SummaryQuery")
                ? dataSet.Tables["SummaryQuery"].Rows.Count
                : 0;

            LogHelper.LogInfo(LogTag, $"Push bind complete. SummaryQuery rows={summaryRows}.");

            try
            {
                LogHelper.LogInfo(LogTag, $"Main RecordSelectionFormula: {report.RecordSelectionFormula}");
            }
            catch
            {
            }

            foreach (ReportDocument sub in report.Subreports)
            {
                try
                {
                    LogHelper.LogInfo(
                        LogTag,
                        $"Subreport '{sub.Name}' RecordSelectionFormula: {sub.RecordSelectionFormula}");
                }
                catch
                {
                }
            }
        }

        private static string FindDataColumn(DataTable table, params string[] names)
        {
            if (table == null || names == null)
                return null;

            foreach (var name in names)
            {
                if (table.Columns.Contains(name))
                    return name;
            }

            foreach (DataColumn column in table.Columns)
            {
                foreach (var name in names)
                {
                    if (string.Equals(column.ColumnName, name, StringComparison.OrdinalIgnoreCase))
                        return column.ColumnName;
                }
            }

            return null;
        }



        private static void PushDataSetOntoSubreportDocuments(ReportDocument report, SystemDataSet dataSet)
        {
            if (report == null || dataSet == null)
                return;

            try
            {
                foreach (ReportDocument sub in report.Subreports)
                {
                    try
                    {
                        sub.SetDataSource(dataSet);
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }
        }

        /// <summary>
        /// Binds a zero-row clone so Crystal does not execute the .rpt's saved SQL for unmapped command tables.
        /// </summary>
        private static DataTable ResolveEmptyPushTable(
            SystemDataSet dataSet,
            string crystalTableName,
            IReadOnlyDictionary<string, string> tableAliases)
        {
            if (dataSet == null || string.IsNullOrWhiteSpace(crystalTableName))
                return null;

            var clean = NormalizeTableIdentifier(crystalTableName);
            string targetName = null;

            if (tableAliases != null)
            {
                if (tableAliases.TryGetValue(clean, out var directAlias))
                    targetName = directAlias;
                else if (tableAliases.TryGetValue(CompactIdentifier(clean), out var compactAlias))
                    targetName = compactAlias;
                else if (tableAliases.TryGetValue(CanonicalIdentifier(clean), out var canonicalAlias))
                    targetName = canonicalAlias;
            }

            if (string.IsNullOrWhiteSpace(targetName))
                return null;

            var source = dataSet.Tables
                .Cast<DataTable>()
                .FirstOrDefault(t => string.Equals(t.TableName, targetName, StringComparison.OrdinalIgnoreCase));

            return source?.Clone();
        }

        private static void BindNestedSubreportsFromSections(

            ReportDocument report,

            SystemDataSet dataSet,

            IReadOnlyDictionary<string, string> tableAliases,

            int depth)

        {

            if (report == null || depth > 16)

                return;



            try

            {

                foreach (Section section in report.ReportDefinition.Sections)

                {

                    foreach (ReportObject reportObject in section.ReportObjects)

                    {

                        if (reportObject.Kind != ReportObjectKind.SubreportObject)

                            continue;



                        var subreportObject = (SubreportObject)reportObject;

                        if (string.IsNullOrWhiteSpace(subreportObject.SubreportName))

                            continue;



                        ReportDocument subDocument = null;

                        try

                        {

                            subDocument = report.OpenSubreport(subreportObject.SubreportName);

                        }

                        catch

                        {

                            continue;

                        }



                        if (subDocument == null)

                            continue;



                        BindTablesOnDocument(

                            subDocument,

                            dataSet,

                            tableAliases,

                            isSubreport: true,

                            subreportName: subreportObject.SubreportName);

                        BindNestedSubreportsFromSections(subDocument, dataSet, tableAliases, depth + 1);

                    }

                }

            }

            catch

            {

            }

        }



        private static void BindTablesOnDocument(

            ReportDocument report,

            SystemDataSet dataSet,

            IReadOnlyDictionary<string, string> tableAliases,

            bool isSubreport,

            string subreportName = null)

        {

            foreach (Table crystalTable in report.Database.Tables)

            {

                var match = FindMatchingTable(dataSet, crystalTable.Name, tableAliases);

                if (match == null)

                {

                    match = ResolveEmptyPushTable(dataSet, crystalTable.Name, tableAliases);

                    if (match == null)

                    {

                        var warn = isSubreport

                            ? $"Subreport '{subreportName}' table '{crystalTable.Name}' has no dataset match."

                            : $"Main report table '{crystalTable.Name}' has no dataset match.";

                        LogHelper.LogWarning(LogTag, warn);

                        if (ContainsSummaryQueryToken(crystalTable.Name))

                        {

                            LogHelper.LogWarning(

                                LogTag,

                                $"SummaryQuery was NOT bound for crystal table '{crystalTable.Name}' — investment summary will be blank.");

                        }

                        continue;

                    }

                    LogHelper.LogWarning(

                        LogTag,

                        (isSubreport

                            ? $"Subreport '{subreportName}' crystal table '{crystalTable.Name}' bound with empty push table '{match.TableName}'."

                            : $"Main report crystal table '{crystalTable.Name}' bound with empty push table '{match.TableName}'."));

                }



                crystalTable.Location = match.TableName;

                crystalTable.SetDataSource(match);

                if (string.Equals(match.TableName, "SummaryQuery", StringComparison.OrdinalIgnoreCase))
                {
                    LogHelper.LogInfo(
                        LogTag,
                        (isSubreport
                            ? $"Bound SummaryQuery to subreport '{subreportName}' crystal table '{crystalTable.Name}' ({match.Rows.Count} rows)."
                            : $"Bound SummaryQuery to main crystal table '{crystalTable.Name}' ({match.Rows.Count} rows)."));
                }

            }

        }



        private static DataTable FindMatchingTable(

            SystemDataSet dataSet,

            string tableName,

            IReadOnlyDictionary<string, string> tableAliases)

        {

            var clean = NormalizeTableIdentifier(tableName);



            if (tableAliases != null && tableAliases.TryGetValue(clean, out var alias))

            {

                var aliasMatch = dataSet.Tables

                    .Cast<DataTable>()

                    .FirstOrDefault(t => string.Equals(t.TableName, alias, StringComparison.OrdinalIgnoreCase));

                if (aliasMatch != null)

                    return aliasMatch;

            }



            var directMatch = dataSet.Tables

                .Cast<DataTable>()

                .FirstOrDefault(t => string.Equals(

                    NormalizeTableIdentifier(t.TableName),

                    clean,

                    StringComparison.OrdinalIgnoreCase));

            if (directMatch != null)

                return directMatch;



            var compactRequested = CompactIdentifier(clean);

            if (tableAliases != null && tableAliases.TryGetValue(compactRequested, out var compactAlias))

            {

                var compactAliasMatch = dataSet.Tables

                    .Cast<DataTable>()

                    .FirstOrDefault(t => string.Equals(t.TableName, compactAlias, StringComparison.OrdinalIgnoreCase));

                if (compactAliasMatch != null)

                    return compactAliasMatch;

            }



            var compactMatch = dataSet.Tables

                .Cast<DataTable>()

                .FirstOrDefault(t => string.Equals(

                    CompactIdentifier(t.TableName),

                    compactRequested,

                    StringComparison.OrdinalIgnoreCase));

            if (compactMatch != null)

                return compactMatch;



            var canonicalRequested = CanonicalIdentifier(clean);

            if (tableAliases != null && tableAliases.TryGetValue(canonicalRequested, out var canonicalAlias))

            {

                var canonicalAliasMatch = dataSet.Tables

                    .Cast<DataTable>()

                    .FirstOrDefault(t => string.Equals(t.TableName, canonicalAlias, StringComparison.OrdinalIgnoreCase));

                if (canonicalAliasMatch != null)

                    return canonicalAliasMatch;

            }



            return dataSet.Tables

                .Cast<DataTable>()

                .FirstOrDefault(t => string.Equals(

                    CanonicalIdentifier(t.TableName),

                    canonicalRequested,

                    StringComparison.OrdinalIgnoreCase));

        }



        private static string NormalizeTableIdentifier(string tableName)

        {

            if (string.IsNullOrWhiteSpace(tableName))

                return string.Empty;



            var clean = tableName.Trim();

            if (clean.Contains(";"))

                clean = clean.Split(';')[0];

            if (clean.Contains("."))

                clean = clean.Split('.').Last();



            return clean.Trim('[', ']', ' ');

        }



        private static string CompactIdentifier(string tableName)

        {

            if (string.IsNullOrWhiteSpace(tableName))

                return string.Empty;



            var chars = NormalizeTableIdentifier(tableName)

                .Where(char.IsLetterOrDigit)

                .ToArray();



            return new string(chars);

        }



        private static string CanonicalIdentifier(string tableName)

        {

            if (string.IsNullOrWhiteSpace(tableName))

                return string.Empty;



            var compact = CompactIdentifier(tableName).ToUpperInvariant();



            if (compact.StartsWith("USP", StringComparison.Ordinal))

                compact = compact.Substring(3);

            else if (compact.StartsWith("SP", StringComparison.Ordinal))

                compact = compact.Substring(2);



            var suffixes = new[] { "TIER1", "TIER2", "TIER3", "TIER4", "T1", "T2", "T3", "T4" };

            foreach (var suffix in suffixes)

            {

                if (compact.EndsWith(suffix, StringComparison.Ordinal))

                {

                    compact = compact.Substring(0, compact.Length - suffix.Length);

                    break;

                }

            }



            return compact;

        }

        private static bool ContainsSummaryQueryToken(string crystalTableName)
        {
            if (string.IsNullOrWhiteSpace(crystalTableName))
                return false;

            var compact = CompactIdentifier(crystalTableName);
            return compact.IndexOf("SUMMARYQUERY", StringComparison.OrdinalIgnoreCase) >= 0
                || string.Equals(NormalizeTableIdentifier(crystalTableName), "SummaryQuery", StringComparison.OrdinalIgnoreCase);
        }

    }

}


