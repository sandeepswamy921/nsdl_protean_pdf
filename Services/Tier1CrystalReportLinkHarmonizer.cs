using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using NSDL_Protean_DNF.Infrastructure;

namespace NSDL_Protean_DNF.Services
{
    using SystemDataSet = global::System.Data.DataSet;

    /// <summary>
    /// Fills Tier-1 push-model datasets with the same linkage fields Tier-2 already applies
    /// (<see cref="StateTier2SubscriberCrystalService.EnsureLinkKeyStrings"/> / <c>HarmonizeLinkKeys</c>).
    /// Many State Tier-1 Crystal layouts link detail tables on <c>SId_STR</c> + tier, not merely PRAN —
    /// without these columns Tier-1 <c>ReportData.StateTier1SubscribersReportDataSetBuilder</c> tables stay
    /// empty-bound and investment / nominee / contribution sections print blank while <c>ReportQuery</c> fills.
    /// </summary>
    /// <remarks>
    /// Tier-1 <c>ReportQuery.T</c> is UPS status (not Tier-2's numeric tier), so we derive <c>T_STR</c> from
    /// <c>SID</c> (<c>PIN</c><c>PRAN</c><c>T1</c> from <c>SP_T1_NON_SUBSCRIBER_REPORT</c>) and never normalize tier from column <c>T</c>.
    /// </remarks>
    internal static class Tier1CrystalReportLinkHarmonizer
    {
        private const string LogTag = nameof(Tier1CrystalReportLinkHarmonizer);

        public static void EnsureLinkKeysAndHarmonize(SystemDataSet ds)
        {
            if (ds == null)
                return;

            PrimeReportQueryFromSid(ds);
            EnsureLinkKeyStrings(ds);
            HarmonizeLinkKeys(ds);
        }

        private static void PrimeReportQueryFromSid(SystemDataSet ds)
        {
            if (!ds.Tables.Contains("ReportQuery"))
                return;

            var table = ds.Tables["ReportQuery"];
            var sidColumn = FindColumn(table, "SID", "SId");
            var sidStrColumn = FindColumn(table, "SId_STR", "SID_STR");
            var tStrColumn = FindColumn(table, "T_STR");

            if (sidColumn == null && sidStrColumn == null && tStrColumn == null)
                return;

            foreach (DataRow row in table.Rows)
            {
                var sid = sidColumn == null ? null : NormalizeStringValue(row[sidColumn]);
                string tierSuffix = sid == null ? null : TryExtractTierFromSid(sid);
                var tierFallback = tierSuffix ?? "T1";

                if (tStrColumn != null)
                {
                    var existing = NormalizeStringValue(row[tStrColumn]);
                    if (string.IsNullOrWhiteSpace(existing))
                        row[tStrColumn] = tierFallback;
                }

                if (sidStrColumn != null && string.IsNullOrWhiteSpace(NormalizeStringValue(row[sidStrColumn])))
                {
                    if (!string.IsNullOrWhiteSpace(sid))
                        row[sidStrColumn] = sid;
                }
            }
        }

        private static void EnsureLinkKeyStrings(SystemDataSet ds)
        {
            var defaultTStr = ResolveFirstNonEmpty(ds, NormalizeTierValueExcludingUpsColumn, "T_STR", "DATA_TIER", "T");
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
                    string tStr = tStrColumn == null ? null : NormalizeStringValue(row[tStrColumn]);
                    if (string.IsNullOrWhiteSpace(tStr))
                    {
                        tStr = NormalizeTierPreferringDataTier(row, tSourceColumn, sidStrColumn, sidSourceColumn);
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

        /// <summary>
        /// Builds per-(PRAN,tier) link keys from <c>ReportQuery</c>; copies <c>SId</c>/<c>SId_STR</c> onto every
        /// satellite table row that declares both PRAN and a tier marker column.
        /// </summary>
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
                if (string.IsNullOrWhiteSpace(tier) && tColumn != null && !LooksLikeUpsStatus(row[tColumn]))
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

                var tablePranColumn = FindColumn(table, "PRAN", "PRAN_NO", "PRAN_NUMBER", "ID", "Id");
                var tableTierColumn = FindColumn(table, "T_STR", "DATA_TIER", "T");
                var tableSidColumn = FindColumn(table, "SID", "SId");
                var tableSidStrColumn = FindColumn(table, "SId_STR", "SID_STR");

                if (tablePranColumn == null || tableTierColumn == null)
                    continue;

                var updated = 0;
                foreach (DataRow row in table.Rows)
                {
                    var pran = NormalizePran(row[tablePranColumn]);
                    if (!pran.HasValue)
                        continue;

                    var tier = NormalizeTierFromRowPreferringSid(row, tableTierColumn, tableSidStrColumn, tableSidColumn);

                    if (string.IsNullOrWhiteSpace(tier))
                        continue;

                    if (!lookup.TryGetValue((pran.Value, tier), out var key))
                        continue;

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

        private static string NormalizeTierFromRowPreferringSid(
            DataRow row,
            string tableTierColumn,
            string tableSidStrColumn,
            string tableSidColumn)
        {
            var tierFromCol = NormalizeTierValue(row[tableTierColumn]);
            var dataTierRaw = NormalizeStringValue(row[tableTierColumn]);
            var isLikelyUps = LooksLikeUpsStatus(row[tableTierColumn]);
            if (
                table.TableName.StartsWith("First", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(row.Table.TableName, "ContributionQuery", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(row.Table.TableName, "TransactionQuery", StringComparison.OrdinalIgnoreCase))
            {
            }

            string sidGuess = tableSidStrColumn == null ? null : NormalizeStringValue(row[tableSidStrColumn]);
            if (string.IsNullOrWhiteSpace(sidGuess) && tableSidColumn != null)
                sidGuess = NormalizeStringValue(row[tableSidColumn]);

            var fromSid = TryExtractTierFromSid(sidGuess);

            if (!string.IsNullOrWhiteSpace(dataTierRaw) &&
                dataTierRaw.StartsWith("T", StringComparison.OrdinalIgnoreCase) &&
                (dataTierRaw.Length <= 4))
                return dataTierRaw.ToUpperInvariant();

            if (!string.IsNullOrWhiteSpace(fromSid))
                return fromSid;

            if (!isLikelyUps && !string.IsNullOrWhiteSpace(tierFromCol))
                return tierFromCol;

            return null;
        }

        /// <remarks>
        /// When scanning all tables with <see cref="ResolveFirstNonEmpty"/>, exclude <see cref="ReportQuery"/> column <c>T</c>
        /// from acting as tier (UPS status).
        /// </remarks>
        private static string NormalizeTierValueExcludingUpsColumn(object value, DataColumn column, DataRow row)
        {
            if (column != null &&
                row != null &&
                string.Equals(row.Table.TableName, "ReportQuery", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(column.ColumnName, "T", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            return NormalizeTierValue(value);
        }

        private static string NormalizeTierPreferringDataTier(
            DataRow row,
            string tSourceColumn,
            string sidStrColumn,
            string sidSourceColumn)
        {
            if (tSourceColumn != null)
            {
                var raw = NormalizeStringValue(row[tSourceColumn]);
                if (!string.IsNullOrWhiteSpace(raw) && raw.StartsWith("T", StringComparison.OrdinalIgnoreCase))
                    return raw.ToUpperInvariant();

                if (tSourceColumn != null && !LooksLikeUpsStatus(row[tSourceColumn]))
                {
                    var converted = NormalizeTierValue(row[tSourceColumn]);
                    if (!string.IsNullOrWhiteSpace(converted))
                        return converted;
                }
            }

            if (sidStrColumn != null)
            {
                var fromSidStr = TryExtractTierFromSid(NormalizeStringValue(row[sidStrColumn]));
                if (!string.IsNullOrWhiteSpace(fromSidStr))
                    return fromSidStr;
            }

            if (sidSourceColumn != null)
                return TryExtractTierFromSid(NormalizeStringValue(row[sidSourceColumn]));

            return null;
        }

        private static bool LooksLikeUpsStatus(object value)
        {
            var text = NormalizeStringValue(value);
            if (string.IsNullOrWhiteSpace(text))
                return false;

            if (text.StartsWith("T", StringComparison.OrdinalIgnoreCase) && text.Length <= 4)
                return false;

            return true;
        }

        private static void ApplyLinkKeyStringsToReportQuery(SystemDataSet ds, string defaultSidStr, string defaultTStr)
        {
            if (ds == null || !ds.Tables.Contains("ReportQuery"))
                return;

            var table = ds.Tables["ReportQuery"];
            var sidColumn = FindColumn(table, "SId", "SID");
            var sidStrColumn = FindColumn(table, "SId_STR", "SID_STR");
            var tColumnIgnoredForTier = FindColumn(table, "T", "DATA_TIER");
            var tStrColumn = FindColumn(table, "T_STR");

            if (sidStrColumn == null && tStrColumn == null)
                return;

            foreach (DataRow row in table.Rows)
            {
                string tStr = tStrColumn == null ? null : NormalizeStringValue(row[tStrColumn]);
                if (string.IsNullOrWhiteSpace(tStr))
                {
                    if (sidStrColumn != null)
                        tStr = TryExtractTierFromSid(NormalizeStringValue(row[sidStrColumn]));
                    if (string.IsNullOrWhiteSpace(tStr) && sidColumn != null)
                        tStr = TryExtractTierFromSid(NormalizeStringValue(row[sidColumn]));
                    if (string.IsNullOrWhiteSpace(tStr) &&
                        !string.Equals(tColumnIgnoredForTier, null) &&
                        tColumnIgnoredForTier != null)
                    {
                        var maybeTier = NormalizeStringValue(row[tColumnIgnoredForTier]);
                        if (!string.IsNullOrWhiteSpace(maybeTier) &&
                            maybeTier.StartsWith("T", StringComparison.OrdinalIgnoreCase) &&
                            maybeTier.Length <= 4)
                            tStr = maybeTier.ToUpperInvariant();
                    }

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
                "ReportQuery Tier-1 link fields: SID=" + ReadSimple(row, "SID") +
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

        private static string ResolveFirstNonEmpty(
            SystemDataSet ds,
            Func<object, DataColumn, DataRow, string> normalizerTriple,
            params string[] columns)
        {
            if (ds == null || normalizerTriple == null || columns == null || columns.Length == 0)
                return null;

            foreach (DataTable table in ds.Tables)
            {
                foreach (var colName in columns)
                {
                    if (!table.Columns.Contains(colName))
                        continue;

                    var col = table.Columns[colName];

                    foreach (DataRow row in table.Rows)
                    {
                        var value = normalizerTriple(row[col], col, row);
                        if (!string.IsNullOrWhiteSpace(value))
                            return value;
                    }
                }
            }

            return null;
        }

        private static string ResolveFirstNonEmpty(SystemDataSet ds, Func<object, string> normalizer, params string[] columns)
        {
            if (ds == null || normalizer == null || columns == null || columns.Length == 0)
                return null;

            foreach (DataTable table in ds.Tables)
            {
                foreach (var colName in columns)
                {
                    if (!table.Columns.Contains(colName))
                        continue;

                    foreach (DataRow row in table.Rows)
                    {
                        var value = normalizer(row[colName]);
                        if (!string.IsNullOrWhiteSpace(value))
                            return value;
                    }
                }
            }

            return null;
        }

        private static string FindColumn(DataTable table, params string[] candidates)
        {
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

                    if (long.TryParse(text, out var parsed))
                        return "T" + parsed;

                    return text;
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
                    return suffix;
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
