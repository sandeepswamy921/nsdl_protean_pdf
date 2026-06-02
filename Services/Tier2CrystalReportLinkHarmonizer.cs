using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using NSDL_Protean_DNF.Infrastructure;

namespace NSDL_Protean_DNF.Services
{
    using SystemDataSet = global::System.Data.DataSet;

    /// <summary>
    /// Unifies Crystal subreport linkage (SId / SId_STR / T_STR) for all State Tier-2 push datasets.
    /// </summary>
    internal static class Tier2CrystalReportLinkHarmonizer
    {
        private const string LogTag = nameof(Tier2CrystalReportLinkHarmonizer);

        private static readonly string[] SatelliteTables =
        {
            "StatementDate", "FirstScheme", "SecondScheme", "ThirdScheme", "ForthScheme",
            "ContributionQuery", "AcctManagement", "TransactionQuery", "NomineeQuery",
            "SummaryQuery", "SchemeLayout"
        };

        private static readonly string[] StampKeyTables =
        {
            "SummaryQuery", "FirstScheme", "SecondScheme", "ThirdScheme", "ForthScheme",
            "TransactionQuery", "NomineeQuery", "ContributionQuery", "AcctManagement", "StatementDate"
        };

        public static void Finalize(SystemDataSet ds)
        {
            if (ds == null)
                return;

            EnsureLinkKeyStrings(ds);
            HarmonizeLinkKeys(ds);
            StateTier1TransactionQueryCrystalHelper.FinishTransactionQueryForCrystalExport(
                ds,
                msg => LogHelper.LogInfo(LogTag, msg));
        }

        /// <summary>
        /// Crystal subreports link on tier-qualified keys; keep <c>SId</c> identical to <c>SId_STR</c> on every satellite row.
        /// </summary>
        private static void AlignSatelliteSidWithSidStr(SystemDataSet ds)
        {
            if (ds == null)
                return;

            var updated = 0;
            foreach (var tableName in StampKeyTables)
            {
                if (!ds.Tables.Contains(tableName))
                    continue;

                var table = ds.Tables[tableName];
                var sidColumn = FindColumn(table, "SId", "SID");
                var sidStrColumn = FindColumn(table, "SId_STR", "SID_STR");
                if (sidColumn == null || sidStrColumn == null)
                    continue;

                foreach (DataRow row in table.Rows)
                {
                    var sidStr = NormalizeStringValue(row[sidStrColumn]);
                    if (string.IsNullOrWhiteSpace(sidStr))
                        continue;

                    var currentSid = NormalizeStringValue(row[sidColumn]);
                    if (string.Equals(currentSid, sidStr, StringComparison.OrdinalIgnoreCase))
                        continue;

                    row[sidColumn] = sidStr;
                    updated++;
                }
            }

            if (updated > 0)
            {
                LogHelper.LogInfo(
                    LogTag,
                    $"Aligned SId with SId_STR on {updated} satellite row(s) for Crystal subreport linking.");
            }
        }

        /// <summary>
        /// Crystal subIIISummary filters on exact ReportQuery.SId_STR + T_STR. Copy authoritative keys from each
        /// ReportQuery detail row onto every matching satellite row (by Id + tier).
        /// </summary>
        private static void StampReportKeysOntoSatellites(SystemDataSet ds)
        {
            if (ds == null || !ds.Tables.Contains("ReportQuery"))
                return;

            var report = ds.Tables["ReportQuery"];
            if (report.Rows.Count == 0)
                return;

            var reportPranColumn = FindColumn(report, "PRAN", "Id", "ID");
            var reportTStrColumn = FindColumn(report, "T_STR");
            var reportTColumn = FindColumn(report, "T", "DATA_TIER");
            var reportSidColumn = FindColumn(report, "SId", "SID");
            var reportSidStrColumn = FindColumn(report, "SId_STR", "SID_STR");

            if (reportPranColumn == null)
                return;

            var createdSummary = 0;
            var stamped = 0;

            foreach (DataRow reportRow in report.Rows)
            {
                var pran = NormalizePran(reportRow[reportPranColumn]);
                if (!pran.HasValue)
                    continue;

                var tStr = reportTStrColumn == null
                    ? null
                    : NormalizeStringValue(reportRow[reportTStrColumn]);
                if (string.IsNullOrWhiteSpace(tStr) && reportTColumn != null)
                    tStr = NormalizeTierValue(reportRow[reportTColumn]);
                if (string.IsNullOrWhiteSpace(tStr) && reportSidStrColumn != null)
                    tStr = TryExtractTierFromSid(NormalizeStringValue(reportRow[reportSidStrColumn]));
                if (string.IsNullOrWhiteSpace(tStr))
                    continue;

                tStr = Tier2CrystalTierCanonicalizer.CanonicalizeTier(tStr) ?? tStr;

                var sidStr = reportSidStrColumn == null
                    ? null
                    : NormalizeStringValue(reportRow[reportSidStrColumn]);
                var sid = reportSidColumn == null
                    ? null
                    : NormalizeStringValue(reportRow[reportSidColumn]);
                if (string.IsNullOrWhiteSpace(sidStr) && !string.IsNullOrWhiteSpace(sid))
                    sidStr = TryExtractTierFromSid(sid) == null ? sid + tStr : sid;
                if (string.IsNullOrWhiteSpace(sid) && !string.IsNullOrWhiteSpace(sidStr))
                    sid = sidStr;

                if (string.IsNullOrWhiteSpace(sidStr))
                    continue;

                var numericTier = string.Equals(tStr, "T1", StringComparison.OrdinalIgnoreCase) ? 1 : 2;

                foreach (var tableName in StampKeyTables)
                {
                    if (!ds.Tables.Contains(tableName))
                        continue;

                    var table = ds.Tables[tableName];
                    var idColumn = FindColumn(table, "Id", "ID");
                    if (idColumn == null)
                        continue;

                    var tStrColumn = FindColumn(table, "T_STR");
                    var tColumn = FindColumn(table, "T", "DATA_TIER");
                    var sidColumn = FindColumn(table, "SId", "SID");
                    var sidStrColumn = FindColumn(table, "SId_STR", "SID_STR");

                    var matchedAny = false;
                    foreach (DataRow row in table.Rows)
                    {
                        var rowPran = NormalizePran(row[idColumn]);
                        if (!rowPran.HasValue || rowPran.Value != pran.Value)
                            continue;

                        var rowTier = tStrColumn == null
                            ? null
                            : Tier2CrystalTierCanonicalizer.CanonicalizeTier(row[tStrColumn]);
                        if (string.IsNullOrWhiteSpace(rowTier) && tColumn != null)
                            rowTier = Tier2CrystalTierCanonicalizer.CanonicalizeTier(row[tColumn]);
                        if (string.IsNullOrWhiteSpace(rowTier) && sidStrColumn != null)
                            rowTier = Tier2CrystalTierCanonicalizer.ExtractTierSuffix(
                                NormalizeStringValue(row[sidStrColumn]));

                        if (!Tier2CrystalTierCanonicalizer.TiersEqual(rowTier, tStr))
                            continue;

                        matchedAny = true;
                        if (tStrColumn != null)
                            row[tStrColumn] = tStr;
                        if (tColumn != null)
                        {
                            var tCol = table.Columns[tColumn];
                            if (tCol.DataType == typeof(int) || tCol.DataType == typeof(long))
                                row[tColumn] = numericTier;
                            else
                                row[tColumn] = tStr;
                        }

                        if (sidColumn != null)
                            row[sidColumn] = sid;
                        if (sidStrColumn != null)
                            row[sidStrColumn] = sidStr;

                        stamped++;
                    }

                    if (matchedAny ||
                        !string.Equals(tableName, "SummaryQuery", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var newRow = table.NewRow();
                    if (idColumn != null)
                        newRow[idColumn] = pran.Value;
                    if (tStrColumn != null)
                        newRow[tStrColumn] = tStr;
                    if (tColumn != null)
                    {
                        var tColNew = table.Columns[tColumn];
                        if (tColNew.DataType == typeof(int) || tColNew.DataType == typeof(long))
                            newRow[tColumn] = numericTier;
                        else
                            newRow[tColumn] = tStr;
                    }

                    if (sidColumn != null)
                        newRow[sidColumn] = sid;
                    if (sidStrColumn != null)
                        newRow[sidStrColumn] = sidStr;

                    table.Rows.Add(newRow);
                    createdSummary++;
                    stamped++;
                }
            }

            if (stamped > 0)
            {
                LogHelper.LogInfo(
                    LogTag,
                    $"Stamped ReportQuery link keys onto {stamped} satellite row(s) (created {createdSummary} SummaryQuery row(s) with keys only).");
            }
        }

        /// <summary>
        /// subIIISummary links <c>ReportQuery.SId_STR</c> = <c>SummaryQuery.SId_STR</c> and
        /// <c>ReportQuery.T_STR</c> = <c>SummaryQuery.T_STR</c>. ReportQuery keys are tier-qualified (PIN+PRAN+T1);
        /// older SP_SUMMARY_QUERYT2* / SP_FIRST_SCHEMET2* returned SId as PIN+PRAN only — harmonizer and SQL patch align SId.
        /// </summary>
        private static void ForceTierQualifiedSidForCrystalSubreports(SystemDataSet ds)
        {
            if (ds == null)
                return;

            var tables = new[]
            {
                "SummaryQuery", "FirstScheme", "SecondScheme", "ThirdScheme", "ForthScheme"
            };

            var updated = 0;
            foreach (var tableName in tables)
            {
                if (!ds.Tables.Contains(tableName))
                    continue;

                updated += ForceTierQualifiedSidOnTable(ds.Tables[tableName]);
            }

            if (updated > 0)
            {
                LogHelper.LogInfo(
                    LogTag,
                    $"Qualified SId with tier suffix on {updated} row(s) for Crystal subIIISummary SId link.");
            }
        }

        private static int ForceTierQualifiedSidOnTable(DataTable table)
        {
            if (table == null)
                return 0;

            var sidColumn = FindColumn(table, "SId", "SID");
            if (sidColumn == null)
                return 0;

            var sidStrColumn = FindColumn(table, "SId_STR", "SID_STR");
            var tStrColumn = FindColumn(table, "T_STR", "DATA_TIER");

            var updated = 0;
            foreach (DataRow row in table.Rows)
            {
                var sidStr = sidStrColumn == null ? null : NormalizeStringValue(row[sidStrColumn]);
                var currentSid = NormalizeStringValue(row[sidColumn]);
                var tierFromSid = TryExtractTierFromSid(currentSid) ?? TryExtractTierFromSid(sidStr);

                string resolvedSid;
                if (!string.IsNullOrWhiteSpace(sidStr))
                    resolvedSid = sidStr;
                else if (!string.IsNullOrWhiteSpace(currentSid) && !string.IsNullOrWhiteSpace(tierFromSid))
                    resolvedSid = currentSid;
                else
                {
                    var tier = tierFromSid;
                    if (string.IsNullOrWhiteSpace(tier) && tStrColumn != null)
                        tier = NormalizeTierValue(row[tStrColumn]);
                    if (string.IsNullOrWhiteSpace(tier) || string.IsNullOrWhiteSpace(currentSid))
                        continue;

                    resolvedSid = TryExtractTierFromSid(currentSid) == null
                        ? currentSid + tier
                        : currentSid;
                }

                if (string.IsNullOrWhiteSpace(resolvedSid) ||
                    string.Equals(currentSid, resolvedSid, StringComparison.OrdinalIgnoreCase))
                    continue;

                row[sidColumn] = resolvedSid;
                updated++;
            }

            return updated;
        }

        /// <summary>
        /// Crystal investment summary / scheme subreports link on <c>ReportQuery.T_STR</c> =
        /// <c>SummaryQuery.T_STR</c> (and scheme tables). Copy exact link fields from ReportQuery.
        /// </summary>
        private static void SyncSatelliteTierKeysFromReportQuery(SystemDataSet ds)
        {
            if (ds == null || !ds.Tables.Contains("ReportQuery"))
                return;

            var lookup = BuildReportLinkLookup(ds.Tables["ReportQuery"]);
            if (lookup.ByPranTier.Count == 0 && lookup.BySidStr.Count == 0)
                return;

            var tierLinkedTables = new[]
            {
                "SummaryQuery", "FirstScheme", "SecondScheme", "ThirdScheme", "ForthScheme",
                "TransactionQuery", "NomineeQuery", "ContributionQuery", "AcctManagement",
                "StatementDate", "SchemeLayout"
            };

            var summaryUnmatched = 0;
            foreach (var tableName in tierLinkedTables)
            {
                if (!ds.Tables.Contains(tableName))
                    continue;

                var table = ds.Tables[tableName];
                var updated = 0;
                foreach (DataRow row in table.Rows)
                {
                    if (!TryApplyReportLinkToRow(row, lookup, out var matched))
                    {
                        if (string.Equals(tableName, "SummaryQuery", StringComparison.OrdinalIgnoreCase))
                            summaryUnmatched++;
                        continue;
                    }

                    if (matched)
                        updated++;
                }

                if (updated > 0)
                {
                    LogHelper.LogInfo(
                        LogTag,
                        $"Synced ReportQuery T_STR link keys on {updated} row(s) in '{tableName}'.");
                }
            }

            if (summaryUnmatched > 0)
            {
                LogHelper.LogInfo(
                    LogTag,
                    $"SummaryQuery: {summaryUnmatched} row(s) had no matching ReportQuery (PRAN,T_STR) link.");
            }
        }

        private sealed class ReportLinkLookup
        {
            public Dictionary<(long Pran, string Tier), ReportLinkSnapshot> ByPranTier { get; } =
                new Dictionary<(long Pran, string Tier), ReportLinkSnapshot>();

            public Dictionary<string, ReportLinkSnapshot> BySidStr { get; } =
                new Dictionary<string, ReportLinkSnapshot>(StringComparer.OrdinalIgnoreCase);

            public Dictionary<string, ReportLinkSnapshot> BySid { get; } =
                new Dictionary<string, ReportLinkSnapshot>(StringComparer.OrdinalIgnoreCase);
        }

        private sealed class ReportLinkSnapshot
        {
            public string TierKey;
            public string TStr;
            public string Sid;
            public string SidStr;
            public object TValue;
        }

        private static ReportLinkLookup BuildReportLinkLookup(DataTable reportTable)
        {
            var lookup = new ReportLinkLookup();
            if (reportTable == null || reportTable.Rows.Count == 0)
                return lookup;

            var pranColumn = FindColumn(reportTable, "PRAN", "Id", "ID");
            var tStrColumn = FindColumn(reportTable, "T_STR");
            var tColumn = FindColumn(reportTable, "T", "DATA_TIER");
            var sidColumn = FindColumn(reportTable, "SId", "SID");
            var sidStrColumn = FindColumn(reportTable, "SId_STR", "SID_STR");

            if (pranColumn == null)
                return lookup;

            foreach (DataRow row in reportTable.Rows)
            {
                var pran = NormalizePran(row[pranColumn]);
                if (!pran.HasValue)
                    continue;

                var snapshot = CreateReportLinkSnapshot(row, tStrColumn, tColumn, sidColumn, sidStrColumn);
                if (snapshot == null || string.IsNullOrWhiteSpace(snapshot.TierKey))
                    continue;

                lookup.ByPranTier[(pran.Value, snapshot.TierKey)] = snapshot;
                if (!string.IsNullOrWhiteSpace(snapshot.SidStr))
                    lookup.BySidStr[snapshot.SidStr] = snapshot;
                if (!string.IsNullOrWhiteSpace(snapshot.Sid))
                    lookup.BySid[snapshot.Sid] = snapshot;
            }

            return lookup;
        }

        private static ReportLinkSnapshot CreateReportLinkSnapshot(
            DataRow row,
            string tStrColumn,
            string tColumn,
            string sidColumn,
            string sidStrColumn)
        {
            var tStrExact = tStrColumn == null ? null : NormalizeStringValue(row[tStrColumn]);
            var tierKey = !string.IsNullOrWhiteSpace(tStrExact)
                ? NormalizeTierValue(tStrExact)
                : null;

            if (string.IsNullOrWhiteSpace(tierKey) && tColumn != null)
                tierKey = NormalizeTierValue(row[tColumn]);

            var sidStr = sidStrColumn == null ? null : NormalizeStringValue(row[sidStrColumn]);
            if (string.IsNullOrWhiteSpace(tierKey) && !string.IsNullOrWhiteSpace(sidStr))
                tierKey = TryExtractTierFromSid(sidStr);

            var sid = sidColumn == null ? null : NormalizeStringValue(row[sidColumn]);
            if (string.IsNullOrWhiteSpace(sidStr) && !string.IsNullOrWhiteSpace(sid) && !string.IsNullOrWhiteSpace(tierKey))
                sidStr = sid + tierKey;

            if (string.IsNullOrWhiteSpace(tierKey))
                return null;

            if (string.IsNullOrWhiteSpace(tStrExact))
                tStrExact = tierKey;

            return new ReportLinkSnapshot
            {
                TierKey = tierKey,
                TStr = tStrExact,
                Sid = sid,
                SidStr = sidStr,
                TValue = tColumn == null ? null : row[tColumn]
            };
        }

        private static bool TryApplyReportLinkToRow(DataRow row, ReportLinkLookup lookup, out bool matched)
        {
            matched = false;
            if (row?.Table == null || lookup == null)
                return false;

            var pranColumn = FindColumn(row.Table, "PRAN", "PRAN_NO", "PRAN_NUMBER", "Id", "ID");
            var tStrColumn = FindColumn(row.Table, "T_STR");
            var tColumn = FindColumn(row.Table, "T", "DATA_TIER");
            var sidColumn = FindColumn(row.Table, "SId", "SID");
            var sidStrColumn = FindColumn(row.Table, "SId_STR", "SID_STR");

            ReportLinkSnapshot link = null;
            if (pranColumn != null)
            {
                var pran = NormalizePran(row[pranColumn]);
                var tierKey = ResolveRowTierKey(row, tStrColumn, tColumn, sidStrColumn, sidColumn);
                if (pran.HasValue && !string.IsNullOrWhiteSpace(tierKey))
                    lookup.ByPranTier.TryGetValue((pran.Value, tierKey), out link);
            }

            if (link == null && sidStrColumn != null)
            {
                var sidStr = NormalizeStringValue(row[sidStrColumn]);
                if (!string.IsNullOrWhiteSpace(sidStr))
                    lookup.BySidStr.TryGetValue(sidStr, out link);
            }

            if (link == null && sidColumn != null)
            {
                var sid = NormalizeStringValue(row[sidColumn]);
                if (!string.IsNullOrWhiteSpace(sid))
                    lookup.BySid.TryGetValue(sid, out link);
            }

            if (link == null)
                return false;

            matched = true;
            if (tStrColumn != null && !string.IsNullOrWhiteSpace(link.TStr))
                row[tStrColumn] = link.TStr;

            if (sidColumn != null && !string.IsNullOrWhiteSpace(link.Sid))
                row[sidColumn] = link.Sid;

            if (sidStrColumn != null && !string.IsNullOrWhiteSpace(link.SidStr))
                row[sidStrColumn] = link.SidStr;

            if (tColumn != null && !string.IsNullOrWhiteSpace(link.TierKey))
            {
                var targetType = row.Table.Columns[tColumn].DataType;
                if (targetType == typeof(int) || targetType == typeof(long))
                {
                    var numericTier = string.Equals(link.TierKey, "T1", StringComparison.OrdinalIgnoreCase) ? 1 : 2;
                    row[tColumn] = Convert.ChangeType(numericTier, targetType, CultureInfo.InvariantCulture);
                }
                else if (link.TValue != null && link.TValue != DBNull.Value)
                    TryAssignConvertedValue(row, tColumn, link.TValue);
                else
                    row[tColumn] = link.TierKey;
            }

            return true;
        }

        private static string ResolveRowTierKey(
            DataRow row,
            string tStrColumn,
            string tColumn,
            string sidStrColumn,
            string sidColumn)
        {
            if (tStrColumn != null)
            {
                var fromTStr = NormalizeTierValue(row[tStrColumn]);
                if (!string.IsNullOrWhiteSpace(fromTStr))
                    return fromTStr;
            }

            if (tColumn != null)
            {
                var fromT = NormalizeTierValue(row[tColumn]);
                if (!string.IsNullOrWhiteSpace(fromT))
                    return fromT;
            }

            if (sidStrColumn != null)
            {
                var fromSidStr = TryExtractTierFromSid(NormalizeStringValue(row[sidStrColumn]));
                if (!string.IsNullOrWhiteSpace(fromSidStr))
                    return fromSidStr;
            }

            if (sidColumn != null)
            {
                var fromSid = TryExtractTierFromSid(NormalizeStringValue(row[sidColumn]));
                if (!string.IsNullOrWhiteSpace(fromSid))
                    return fromSid;
            }

            return null;
        }

        private static bool IsIdKeyedSatelliteTable(string tableName)
        {
            if (string.IsNullOrWhiteSpace(tableName))
                return false;

            return string.Equals(tableName, "SummaryQuery", StringComparison.OrdinalIgnoreCase)
                || string.Equals(tableName, "FirstScheme", StringComparison.OrdinalIgnoreCase)
                || string.Equals(tableName, "SecondScheme", StringComparison.OrdinalIgnoreCase)
                || string.Equals(tableName, "ThirdScheme", StringComparison.OrdinalIgnoreCase)
                || string.Equals(tableName, "ForthScheme", StringComparison.OrdinalIgnoreCase)
                || string.Equals(tableName, "TransactionQuery", StringComparison.OrdinalIgnoreCase)
                || string.Equals(tableName, "NomineeQuery", StringComparison.OrdinalIgnoreCase)
                || string.Equals(tableName, "ContributionQuery", StringComparison.OrdinalIgnoreCase)
                || string.Equals(tableName, "AcctManagement", StringComparison.OrdinalIgnoreCase)
                || string.Equals(tableName, "StatementDate", StringComparison.OrdinalIgnoreCase)
                || string.Equals(tableName, "SchemeLayout", StringComparison.OrdinalIgnoreCase);
        }

        private static void EnsureSatellitePranAndTierColumns(SystemDataSet ds)
        {
            foreach (var tableName in SatelliteTables)
            {
                if (!ds.Tables.Contains(tableName))
                    continue;

                var table = ds.Tables[tableName];
                // Reference Tier2Trial: SummaryQuery / scheme tables use Id as PRAN — do not add an empty PRAN column
                // (SliceDatasetByPrans / RestrictDatasetToPrans would drop every row).
                EnsureColumn(table, "T_STR", typeof(string));
                EnsureColumn(table, "SId", typeof(string));
                EnsureColumn(table, "SId_STR", typeof(string));

                var tStrColumn = FindColumn(table, "T_STR");
                var tColumn = FindColumn(table, "T", "DATA_TIER");
                if (tStrColumn == null)
                    continue;

                foreach (DataRow row in table.Rows)
                {
                    if (HasValue(row[tStrColumn]))
                        continue;

                    if (tColumn != null)
                    {
                        var tier = NormalizeTierValue(row[tColumn]);
                        if (!string.IsNullOrWhiteSpace(tier))
                        {
                            row[tStrColumn] = tier;
                            continue;
                        }
                    }

                    var sidStrColumn = FindColumn(table, "SId_STR", "SID_STR");
                    var sidColumn = FindColumn(table, "SId", "SID");
                    var fromSid = sidStrColumn == null
                        ? null
                        : TryExtractTierFromSid(NormalizeStringValue(row[sidStrColumn]));
                    if (string.IsNullOrWhiteSpace(fromSid) && sidColumn != null)
                        fromSid = TryExtractTierFromSid(NormalizeStringValue(row[sidColumn]));

                    if (!string.IsNullOrWhiteSpace(fromSid))
                        row[tStrColumn] = fromSid;
                }
            }
        }

        private static void EnsureLinkKeyStrings(SystemDataSet ds)
        {
            var defaultTStr = ResolveFirstNonEmpty(ds, NormalizeTierValue, "T_STR", "DATA_TIER", "T");
            var defaultSidStr = ResolveFirstNonEmpty(ds, NormalizeStringValue, "SId_STR", "SID_STR");
            var defaultSid = ResolveFirstNonEmpty(ds, NormalizeStringValue, "SId", "SID");

            if (string.IsNullOrWhiteSpace(defaultSidStr) && !string.IsNullOrWhiteSpace(defaultSid))
                defaultSidStr = string.IsNullOrWhiteSpace(defaultTStr) ? defaultSid : defaultSid + defaultTStr;

            ApplyLinkKeyStringsToReportQuery(ds, defaultSidStr, defaultTStr);

            foreach (DataTable table in ds.Tables)
            {
                var tStrColumn = FindColumn(table, "T_STR");
                var tSourceColumn = FindColumn(table, "DATA_TIER", "T");
                var sidStrColumn = FindColumn(table, "SId_STR", "SID_STR");
                var sidSourceColumn = FindColumn(table, "SId", "SID");

                if (tStrColumn == null && sidStrColumn == null)
                    continue;

                foreach (DataRow row in table.Rows)
                {
                    var tStr = tStrColumn == null ? null : NormalizeStringValue(row[tStrColumn]);
                    if (string.IsNullOrWhiteSpace(tStr))
                    {
                        tStr = tSourceColumn == null ? null : NormalizeTierValue(row[tSourceColumn]);
                        if (string.IsNullOrWhiteSpace(tStr) && sidStrColumn != null)
                            tStr = TryExtractTierFromSid(NormalizeStringValue(row[sidStrColumn]));
                        if (string.IsNullOrWhiteSpace(tStr) && sidSourceColumn != null)
                            tStr = TryExtractTierFromSid(NormalizeStringValue(row[sidSourceColumn]));
                        if (string.IsNullOrWhiteSpace(tStr))
                            tStr = defaultTStr;

                        if (tStrColumn != null && !string.IsNullOrWhiteSpace(tStr))
                            row[tStrColumn] = tStr;
                    }

                    if (sidStrColumn != null && !HasValue(row[sidStrColumn]))
                    {
                        var sid = sidSourceColumn == null ? null : NormalizeStringValue(row[sidSourceColumn]);
                        var resolved = sid;
                        if (!string.IsNullOrWhiteSpace(sid) && !string.IsNullOrWhiteSpace(tStr))
                        {
                            var inferredTier = TryExtractTierFromSid(sid);
                            resolved = inferredTier == null ? sid + tStr : sid;
                        }

                        if (string.IsNullOrWhiteSpace(resolved))
                            resolved = defaultSidStr;

                        if (!string.IsNullOrWhiteSpace(resolved))
                            row[sidStrColumn] = resolved;
                    }
                }
            }

            LogReportQueryLinkSample(ds);
        }

        private static void ApplyLinkKeyStringsToReportQuery(SystemDataSet ds, string defaultSidStr, string defaultTStr)
        {
            if (ds == null || !ds.Tables.Contains("ReportQuery"))
                return;

            var table = ds.Tables["ReportQuery"];
            var sidColumn = FindColumn(table, "SId", "SID");
            var sidStrColumn = FindColumn(table, "SId_STR", "SID_STR");
            var tColumn = FindColumn(table, "T", "DATA_TIER");
            var tStrColumn = FindColumn(table, "T_STR");

            if (sidStrColumn == null && tStrColumn == null)
                return;

            foreach (DataRow row in table.Rows)
            {
                var tStr = tStrColumn == null ? null : NormalizeStringValue(row[tStrColumn]);
                if (string.IsNullOrWhiteSpace(tStr))
                {
                    tStr = tColumn == null ? null : NormalizeTierValue(row[tColumn]);
                    if (string.IsNullOrWhiteSpace(tStr) && sidStrColumn != null)
                        tStr = TryExtractTierFromSid(NormalizeStringValue(row[sidStrColumn]));
                    if (string.IsNullOrWhiteSpace(tStr) && sidColumn != null)
                        tStr = TryExtractTierFromSid(NormalizeStringValue(row[sidColumn]));
                    if (string.IsNullOrWhiteSpace(tStr))
                        tStr = defaultTStr;

                    if (tStrColumn != null && !string.IsNullOrWhiteSpace(tStr))
                        row[tStrColumn] = tStr;
                }

                if (sidStrColumn != null && !HasValue(row[sidStrColumn]))
                {
                    var sid = sidColumn == null ? null : NormalizeStringValue(row[sidColumn]);
                    var resolved = sid;
                    if (!string.IsNullOrWhiteSpace(sid) && !string.IsNullOrWhiteSpace(tStr))
                    {
                        var inferredTier = TryExtractTierFromSid(sid);
                        resolved = inferredTier == null ? sid + tStr : sid;
                    }

                    if (string.IsNullOrWhiteSpace(resolved))
                        resolved = defaultSidStr;

                    if (!string.IsNullOrWhiteSpace(resolved))
                        row[sidStrColumn] = resolved;
                }
            }
        }

        private static void HarmonizeLinkKeys(SystemDataSet ds)
        {
            if (ds == null || !ds.Tables.Contains("ReportQuery"))
                return;

            var reportTable = ds.Tables["ReportQuery"];
            if (reportTable.Rows.Count == 0)
                return;

            var pranColumn = FindColumn(reportTable, "PRAN", "ID", "Id");
            var tStrColumn = FindColumn(reportTable, "T_STR");
            var tColumn = FindColumn(reportTable, "DATA_TIER", "T");
            var sidColumn = FindColumn(reportTable, "SID", "SId");
            var sidStrColumn = FindColumn(reportTable, "SId_STR", "SID_STR");

            var lookup = new Dictionary<(long Pran, string Tier), (string Sid, string SidStr)>();
            foreach (DataRow row in reportTable.Rows)
            {
                var pran = pranColumn == null ? (long?)null : NormalizePran(row[pranColumn]);
                if (!pran.HasValue)
                    continue;

                var tier = tStrColumn == null ? null : NormalizeTierValue(row[tStrColumn]);
                if (string.IsNullOrWhiteSpace(tier) && tColumn != null)
                    tier = NormalizeTierValue(row[tColumn]);

                var sid = sidColumn == null ? null : NormalizeStringValue(row[sidColumn]);
                var sidStr = sidStrColumn == null ? null : NormalizeStringValue(row[sidStrColumn]);
                if (string.IsNullOrWhiteSpace(tier))
                    tier = TryExtractTierFromSid(sidStr) ?? TryExtractTierFromSid(sid);

                if (string.IsNullOrWhiteSpace(sidStr) && !string.IsNullOrWhiteSpace(sid) && !string.IsNullOrWhiteSpace(tier))
                    sidStr = sid + tier;

                if (string.IsNullOrWhiteSpace(tier) || string.IsNullOrWhiteSpace(sidStr))
                    continue;

                lookup[(pran.Value, tier)] = (sid, sidStr);
            }

            if (lookup.Count == 0)
                return;

            foreach (DataTable table in ds.Tables)
            {
                if (string.Equals(table.TableName, "ReportQuery", StringComparison.OrdinalIgnoreCase))
                    continue;

                var tablePranColumn = IsIdKeyedSatelliteTable(table.TableName)
                    ? FindColumn(table, "Id", "ID", "PRAN", "PRAN_NO", "PRAN_NUMBER")
                    : FindColumn(table, "PRAN", "PRAN_NO", "PRAN_NUMBER", "ID", "Id");
                var tableTierColumn = FindColumn(table, "T_STR", "DATA_TIER", "T");
                var tableSidColumn = FindColumn(table, "SID", "SId");
                var tableSidStrColumn = FindColumn(table, "SId_STR", "SID_STR");
                var tableTStrColumn = FindColumn(table, "T_STR");

                if (tablePranColumn == null)
                    continue;

                var updated = 0;
                foreach (DataRow row in table.Rows)
                {
                    var pran = NormalizePran(row[tablePranColumn]);
                    if (!pran.HasValue)
                        continue;

                    var tier = tableTierColumn == null
                        ? null
                        : NormalizeTierValue(row[tableTierColumn]);
                    if (string.IsNullOrWhiteSpace(tier) && tableSidStrColumn != null)
                        tier = TryExtractTierFromSid(NormalizeStringValue(row[tableSidStrColumn]));
                    if (string.IsNullOrWhiteSpace(tier) && tableSidColumn != null)
                        tier = TryExtractTierFromSid(NormalizeStringValue(row[tableSidColumn]));

                    if (string.IsNullOrWhiteSpace(tier))
                        continue;

                    if (!lookup.TryGetValue((pran.Value, tier), out var key))
                        continue;

                    if (tableTStrColumn != null && !string.IsNullOrWhiteSpace(tier))
                    {
                        row[tableTStrColumn] = tier;
                        updated++;
                    }

                    if (tableSidColumn != null && !string.IsNullOrWhiteSpace(key.Sid))
                    {
                        var currentSid = NormalizeStringValue(row[tableSidColumn]);
                        if (!string.Equals(currentSid, key.Sid, StringComparison.OrdinalIgnoreCase))
                        {
                            row[tableSidColumn] = key.Sid;
                            updated++;
                        }
                    }

                    if (tableSidStrColumn != null && !string.IsNullOrWhiteSpace(key.SidStr))
                    {
                        var currentSidStr = NormalizeStringValue(row[tableSidStrColumn]);
                        if (!string.Equals(currentSidStr, key.SidStr, StringComparison.OrdinalIgnoreCase))
                        {
                            row[tableSidStrColumn] = key.SidStr;
                            updated++;
                        }
                    }
                }

                if (updated > 0)
                {
                    LogHelper.LogInfo(
                        LogTag,
                        $"Link-key harmonization updated {updated} values in '{table.TableName}'.");
                }
            }
        }

        private static void PropagateCrystalLinkKeysFromReportQuery(SystemDataSet ds)
        {
            if (ds == null || !ds.Tables.Contains("ReportQuery"))
                return;

            var reportTable = ds.Tables["ReportQuery"];
            if (reportTable.Rows.Count == 0)
                return;

            var reportPranColumn = FindColumn(reportTable, "PRAN", "Id", "ID");
            var reportTStrColumn = FindColumn(reportTable, "T_STR");
            var reportTierColumn = FindColumn(reportTable, "T_STR", "DATA_TIER", "T");
            var reportSidColumn = FindColumn(reportTable, "SID", "SId");
            var reportSidStrColumn = FindColumn(reportTable, "SId_STR", "SID_STR");

            if (reportPranColumn == null)
                return;

            var keysByPranTier = new Dictionary<(long Pran, string Tier), (string Sid, string SidStr, string TStr)>();
            var keysBySidStr = new Dictionary<string, (string Sid, string SidStr, string TStr)>(StringComparer.OrdinalIgnoreCase);

            foreach (DataRow reportRow in reportTable.Rows)
            {
                var pran = NormalizePran(reportRow[reportPranColumn]);
                if (!pran.HasValue)
                    continue;

                var tier = reportTierColumn == null
                    ? null
                    : NormalizeTierValue(reportRow[reportTierColumn]);
                if (string.IsNullOrWhiteSpace(tier) && reportSidStrColumn != null)
                    tier = TryExtractTierFromSid(NormalizeStringValue(reportRow[reportSidStrColumn]));

                var sid = reportSidColumn == null ? null : NormalizeStringValue(reportRow[reportSidColumn]);
                var sidStr = reportSidStrColumn == null ? null : NormalizeStringValue(reportRow[reportSidStrColumn]);
                if (string.IsNullOrWhiteSpace(sidStr) && !string.IsNullOrWhiteSpace(sid) && !string.IsNullOrWhiteSpace(tier))
                    sidStr = sid + tier;

                if (string.IsNullOrWhiteSpace(sidStr))
                    continue;

                var tStr = reportTStrColumn == null
                    ? null
                    : NormalizeStringValue(reportRow[reportTStrColumn]);
                if (string.IsNullOrWhiteSpace(tStr))
                    tStr = tier;

                keysBySidStr[sidStr] = (sid, sidStr, tStr);
                if (!string.IsNullOrWhiteSpace(tier))
                    keysByPranTier[(pran.Value, tier)] = (sid, sidStr, tStr);
            }

            if (keysByPranTier.Count == 0 && keysBySidStr.Count == 0)
                return;

            foreach (var tableName in SatelliteTables)
            {
                if (!ds.Tables.Contains(tableName))
                    continue;

                var table = ds.Tables[tableName];
                var tablePranColumn = FindColumn(table, "PRAN", "PRAN_NO", "PRAN_NUMBER", "ID", "Id");
                var tableTierColumn = FindColumn(table, "T_STR", "DATA_TIER", "T");
                var tableSidColumn = FindColumn(table, "SID", "SId");
                var tableSidStrColumn = FindColumn(table, "SId_STR", "SID_STR");

                var updated = 0;
                foreach (DataRow row in table.Rows)
                {
                    var matched = false;
                    var sid = (string)null;
                    var sidStr = (string)null;
                    var tStr = (string)null;

                    if (tablePranColumn != null && tableTierColumn != null)
                    {
                        var pran = NormalizePran(row[tablePranColumn]);
                        if (pran.HasValue)
                        {
                            var tier = NormalizeTierValue(row[tableTierColumn]);
                            if (string.IsNullOrWhiteSpace(tier) && tableSidStrColumn != null)
                                tier = TryExtractTierFromSid(NormalizeStringValue(row[tableSidStrColumn]));
                            if (string.IsNullOrWhiteSpace(tier) && tableSidColumn != null)
                                tier = TryExtractTierFromSid(NormalizeStringValue(row[tableSidColumn]));

                            if (!string.IsNullOrWhiteSpace(tier) &&
                                keysByPranTier.TryGetValue((pran.Value, tier), out var pranTierKey))
                            {
                                sid = pranTierKey.Sid;
                                sidStr = pranTierKey.SidStr;
                                tStr = pranTierKey.TStr;
                                matched = true;
                            }
                        }
                    }

                    if (!matched && tableSidStrColumn != null)
                    {
                        var existingSidStr = NormalizeStringValue(row[tableSidStrColumn]);
                        if (!string.IsNullOrWhiteSpace(existingSidStr) &&
                            keysBySidStr.TryGetValue(existingSidStr, out var sidStrKey))
                        {
                            sid = sidStrKey.Sid;
                            sidStr = sidStrKey.SidStr;
                            tStr = sidStrKey.TStr;
                            matched = true;
                        }
                    }

                    if (!matched)
                        continue;

                    if (tableSidColumn != null && !string.IsNullOrWhiteSpace(sid))
                    {
                        row[tableSidColumn] = sid;
                        updated++;
                    }

                    if (tableSidStrColumn != null && !string.IsNullOrWhiteSpace(sidStr))
                    {
                        row[tableSidStrColumn] = sidStr;
                        updated++;
                    }

                    if (!string.IsNullOrWhiteSpace(tStr))
                    {
                        var tableTStrColumn = FindColumn(table, "T_STR");
                        if (tableTStrColumn != null &&
                            !string.Equals(NormalizeStringValue(row[tableTStrColumn]), tStr, StringComparison.OrdinalIgnoreCase))
                        {
                            row[tableTStrColumn] = tStr;
                            updated++;
                        }
                    }
                }

                if (updated > 0)
                {
                    LogHelper.LogInfo(
                        LogTag,
                        $"Crystal link propagation updated {updated} row(s) in '{tableName}' (rows={table.Rows.Count}).");
                }
            }
        }

        private static void LogSatelliteRowCounts(SystemDataSet ds)
        {
            if (ds == null)
                return;

            var summary = ds.Tables.Contains("SummaryQuery") ? ds.Tables["SummaryQuery"].Rows.Count : 0;
            var txn = ds.Tables.Contains("TransactionQuery") ? ds.Tables["TransactionQuery"].Rows.Count : 0;
            var firstScheme = ds.Tables.Contains("FirstScheme") ? ds.Tables["FirstScheme"].Rows.Count : 0;
            if (summary == 0 || txn == 0 || firstScheme == 0)
            {
            var t1Summary = 0;
            var t2Summary = 0;
            if (ds.Tables.Contains("SummaryQuery"))
            {
                var tStrCol = FindColumn(ds.Tables["SummaryQuery"], "T_STR");
                if (tStrCol != null)
                {
                    foreach (DataRow row in ds.Tables["SummaryQuery"].Rows)
                    {
                        var tier = Tier2CrystalTierCanonicalizer.CanonicalizeTier(row[tStrCol]);
                        if (string.Equals(tier, "T1", StringComparison.OrdinalIgnoreCase))
                            t1Summary++;
                        else if (string.Equals(tier, "T2", StringComparison.OrdinalIgnoreCase))
                            t2Summary++;
                    }
                }
            }

            LogHelper.LogInfo(
                LogTag,
                $"Post-finalize row counts: SummaryQuery={summary} (T1={t1Summary}, T2={t2Summary}), " +
                $"FirstScheme={firstScheme}, TransactionQuery={txn}.");
            }
        }

        /// <summary>
        /// Validates rows that Crystal subIIISummary will keep after linking ReportQuery.T_STR/SId_STR.
        /// </summary>
        private static void LogCrystalSubreportLinkDiagnostics(SystemDataSet ds)
        {
            if (ds == null || !ds.Tables.Contains("ReportQuery") || !ds.Tables.Contains("SummaryQuery"))
                return;

            var report = ds.Tables["ReportQuery"];
            var summary = ds.Tables["SummaryQuery"];
            if (report.Rows.Count == 0)
                return;

            var reportTStr = FindColumn(report, "T_STR");
            var reportSidStr = FindColumn(report, "SId_STR", "SID_STR");
            var summaryTStr = FindColumn(summary, "T_STR");
            var summarySidStr = FindColumn(summary, "SId_STR", "SID_STR");

            if (reportTStr == null || reportSidStr == null || summaryTStr == null || summarySidStr == null)
            {
                LogHelper.LogWarning(
                    LogTag,
                    "Crystal link diagnostics skipped: missing T_STR or SId_STR on ReportQuery/SummaryQuery.");
                return;
            }

            var summaryKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (DataRow row in summary.Rows)
            {
                var key = NormalizeStringValue(row[summarySidStr]) + "|" + NormalizeStringValue(row[summaryTStr]);
                if (!string.IsNullOrWhiteSpace(key))
                    summaryKeys.Add(key);
            }

            var matched = 0;
            var unmatched = 0;
            string firstMiss = null;

            foreach (DataRow row in report.Rows)
            {
                var key = NormalizeStringValue(row[reportSidStr]) + "|" + NormalizeStringValue(row[reportTStr]);
                if (string.IsNullOrWhiteSpace(key) || key == "|")
                    continue;

                if (summaryKeys.Contains(key))
                    matched++;
                else
                {
                    unmatched++;
                    firstMiss ??= key;
                }
            }

            LogHelper.LogInfo(
                LogTag,
                $"Crystal subIIISummary link check: ReportQuery detail rows={report.Rows.Count}, " +
                $"SummaryQuery rows={summary.Rows.Count}, link-key matches={matched}, misses={unmatched}" +
                (firstMiss == null ? "." : $", first miss='{firstMiss}'."));

            if (summary.Rows.Count > 0 && unmatched > 0 && matched == 0)
            {
                var s0 = summary.Rows[0];
                var r0 = report.Rows[0];
                LogHelper.LogWarning(
                    LogTag,
                    "No SummaryQuery row matches any ReportQuery (SId_STR|T_STR). " +
                    $"Report sample: SId_STR='{NormalizeStringValue(r0[reportSidStr])}', T_STR='{NormalizeStringValue(r0[reportTStr])}'. " +
                    $"Summary sample: SId_STR='{NormalizeStringValue(s0[summarySidStr])}', T_STR='{NormalizeStringValue(s0[summaryTStr])}'.");
            }
        }

        private static void LogReportQueryLinkSample(SystemDataSet ds)
        {
            if (ds == null || !ds.Tables.Contains("ReportQuery"))
                return;

            var table = ds.Tables["ReportQuery"];
            if (table.Rows.Count == 0)
                return;

            var row = table.Rows[0];
            LogHelper.LogInfo(
                LogTag,
                "ReportQuery link fields: SID=" + ReadSimple(row, "SID") +
                ", SId_STR=" + ReadSimple(row, "SId_STR") +
                ", T_STR=" + ReadSimple(row, "T_STR") + ".");
        }

        private static string ReadSimple(DataRow row, string columnName)
        {
            try
            {
                if (!row.Table.Columns.Contains(columnName))
                    return "(n/a)";
                var v = row[columnName];
                return v == null || v == DBNull.Value ? string.Empty : v.ToString();
            }
            catch
            {
                return "(err)";
            }
        }

        private static void EnsureColumn(DataTable table, string columnName, Type dataType)
        {
            if (table == null || table.Columns.Contains(columnName))
                return;

            table.Columns.Add(columnName, dataType);
        }

        private static string ResolveFirstNonEmpty(SystemDataSet ds, Func<object, string> normalizer, params string[] columns)
        {
            if (ds == null || normalizer == null || columns == null || columns.Length == 0)
                return null;

            foreach (DataTable table in ds.Tables)
            {
                var column = FindColumn(table, columns);
                if (column == null)
                    continue;

                foreach (DataRow row in table.Rows)
                {
                    var value = normalizer(row[column]);
                    if (!string.IsNullOrWhiteSpace(value))
                        return value;
                }
            }

            return null;
        }

        private static string FindColumn(DataTable table, params string[] candidates)
        {
            if (table == null || candidates == null)
                return null;

            foreach (var name in candidates)
            {
                if (table.Columns.Contains(name))
                    return name;
            }

            foreach (DataColumn column in table.Columns)
            {
                foreach (var candidate in candidates)
                {
                    if (string.Equals(column.ColumnName, candidate, StringComparison.OrdinalIgnoreCase))
                        return column.ColumnName;
                }
            }

            return null;
        }

        private static bool HasValue(object value)
        {
            if (value == null || value == DBNull.Value)
                return false;

            return value switch
            {
                string s => !string.IsNullOrWhiteSpace(s),
                _ => true
            };
        }

        private static bool TryAssignConvertedValue(DataRow row, string targetColumn, object value)
        {
            if (row?.Table == null || !row.Table.Columns.Contains(targetColumn))
                return false;

            try
            {
                if (value == null || value == DBNull.Value)
                    return false;

                var targetType = row.Table.Columns[targetColumn].DataType;
                if (targetType == typeof(long))
                {
                    var pran = NormalizePran(value);
                    if (!pran.HasValue)
                        return false;
                    row[targetColumn] = pran.Value;
                    return true;
                }

                if (targetType == typeof(string))
                {
                    row[targetColumn] = value.ToString();
                    return true;
                }

                row[targetColumn] = Convert.ChangeType(value, targetType, CultureInfo.InvariantCulture);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static string NormalizeStringValue(object value)
        {
            if (value == null || value == DBNull.Value)
                return null;

            var text = value.ToString()?.Trim();
            return string.IsNullOrWhiteSpace(text) ? null : text;
        }

        private static string NormalizeTierValue(object value)
        {
            if (value == null || value == DBNull.Value)
                return null;

            switch (value)
            {
                case int i:
                    return "T" + i;
                case long l:
                    return "T" + l;
                case decimal d:
                    return "T" + Convert.ToInt64(d);
                case double db:
                    return "T" + Convert.ToInt64(db);
                case float f:
                    return "T" + Convert.ToInt64(f);
                default:
                    var text = value.ToString()?.Trim();
                    if (string.IsNullOrWhiteSpace(text))
                        return null;

                    if (text.StartsWith("T", StringComparison.OrdinalIgnoreCase))
                        return text.ToUpperInvariant();

                    if (long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
                        return "T" + parsed;

                    return text.ToUpperInvariant();
            }
        }

        private static string TryExtractTierFromSid(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;

            var trimmed = value.Trim();
            var suffixes = new[] { "T1", "T2", "T3", "T4" };
            foreach (var suffix in suffixes)
            {
                if (trimmed.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                    return suffix.ToUpperInvariant();
            }

            return null;
        }

        private static long? NormalizePran(object value)
        {
            if (value == null || value == DBNull.Value)
                return null;

            return value switch
            {
                byte b => b,
                short s => s,
                int i => i,
                long l => l,
                decimal d => Convert.ToInt64(d),
                double db => Convert.ToInt64(db),
                float f => Convert.ToInt64(f),
                _ => long.TryParse(value.ToString()?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
                    ? parsed
                    : null
            };
        }
    }
}
