using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;

namespace NSDL_Protean_DNF.Infrastructure
{
    /// <summary>
    /// Chooses crSGSS (State Tier 1) when any rule matches on <c>TransactionQuery</c>.
    /// </summary>
    internal static class StateCrystalCentralReportDetectionHelper
    {
        public const string CentralGovtToken = "CENTRAL GOVT";
        public const string StateGovtToken = "STATE GOVT";

        private static readonly string[] SchemeColumnNames =
        {
            "Scheme", "Scheme1", "Scheme2", "Scheme3",
            "SCHEME", "SCHEME_NAME", "SCHEME_NAME_1", "SCHEME_NAME_2", "SCHEME_NAME_3"
        };

        private static readonly string[] HeadingColumns =
        {
            "OBHeading", "OBHEADING", "TXN_PARTICULARS", "Particulars", "PARTICULARS"
        };

        private static readonly string[] UnitColumns = { "Units", "Units1", "Units2", "Units3" };

        public static bool UsesCentralSchemeReport(global::System.Data.DataSet dataSet) =>
            TryAnalyze(dataSet, out _);

        public static bool TryAnalyze(global::System.Data.DataSet dataSet, out CentralReportDetectionResult result)
        {
            result = CentralReportDetectionResult.StateTemplate;
            if (dataSet == null || !dataSet.Tables.Contains("TransactionQuery"))
                return false;

            var table = dataSet.Tables["TransactionQuery"];
            if (table == null || table.Rows.Count == 0)
                return false;

            var schemeColumns = ResolveSchemeColumns(table);
            var headingColumn = ResolveFirstColumn(table, HeadingColumns);
            var unitColumns = ResolveUnitColumns(table);

            var openingBalanceCountByPran = new Dictionary<string, int>(StringComparer.Ordinal);
            var closingBalanceCountByPran = new Dictionary<string, int>(StringComparer.Ordinal);
            var govtOpeningByPran = new HashSet<string>(StringComparer.Ordinal);
            var tierIOpeningByPran = new HashSet<string>(StringComparer.Ordinal);
            var placeholderOpeningByPran = new HashSet<string>(StringComparer.Ordinal);
            var centralGovtSeen = false;

            foreach (DataRow row in table.Rows)
            {
                if (row.RowState == DataRowState.Deleted)
                    continue;

                var pranKey = NormalizePranKey(row);
                if (pranKey == null)
                    continue;

                var isOpening = IsOpeningBalanceRow(row, headingColumn);
                var isClosing = IsClosingBalanceRow(row, headingColumn);

                if (isOpening)
                {
                    openingBalanceCountByPran.TryGetValue(pranKey, out var openCount);
                    openingBalanceCountByPran[pranKey] = openCount + 1;

                    if (IsZeroUnitsOpeningRow(row, unitColumns))
                        placeholderOpeningByPran.Add(pranKey);
                }

                if (isClosing)
                {
                    closingBalanceCountByPran.TryGetValue(pranKey, out var closeCount);
                    closingBalanceCountByPran[pranKey] = closeCount + 1;
                }

                if (schemeColumns.Count == 0)
                    continue;

                var schemeTexts = CollectSchemeTexts(row, schemeColumns);
                if (schemeTexts.Count == 0)
                    continue;

                if (schemeTexts.Any(ContainsCentralGovt))
                    centralGovtSeen = true;

                if (!isOpening)
                    continue;

                if (schemeTexts.Any(ContainsGovtSector))
                    govtOpeningByPran.Add(pranKey);

                if (schemeTexts.All(IsTierIOnlyScheme))
                    tierIOpeningByPran.Add(pranKey);
            }

            if (centralGovtSeen)
            {
                result = CentralReportDetectionResult.CentralTemplate(CentralReportReason.CentralGovtSchemeText);
                return true;
            }

            /* SQL BalanceFilter keeps one OB per PRAN; PFM scheme-change still sets S/TId 1..N — need crSGSS. */
            if (TryDetectMultipleSqlTransactionTables(table, out var multiTableDetail))
            {
                result = CentralReportDetectionResult.CentralTemplate(
                    CentralReportReason.MultipleTransactionTableIndexPerPran,
                    multiTableDetail);
                return true;
            }

            foreach (var pair in openingBalanceCountByPran)
            {
                if (pair.Value < 2)
                    continue;

                result = CentralReportDetectionResult.CentralTemplate(
                    CentralReportReason.DualOpeningBalancePerPran,
                    $"PRAN={pair.Key}, OpeningBalanceRows={pair.Value}");
                return true;
            }

            foreach (var pair in closingBalanceCountByPran)
            {
                if (pair.Value < 2)
                    continue;

                result = CentralReportDetectionResult.CentralTemplate(
                    CentralReportReason.DualClosingBalancePerPran,
                    $"PRAN={pair.Key}, ClosingBalanceRows={pair.Value}");
                return true;
            }

            foreach (var pranKey in placeholderOpeningByPran)
            {
                if (!openingBalanceCountByPran.TryGetValue(pranKey, out var openCount) || openCount < 2)
                    continue;

                result = CentralReportDetectionResult.CentralTemplate(
                    CentralReportReason.PlaceholderAndDetailOpeningBalances,
                    $"PRAN={pranKey}, OpeningBalanceRows={openCount}");
                return true;
            }

            foreach (var pranKey in govtOpeningByPran)
            {
                if (!tierIOpeningByPran.Contains(pranKey))
                    continue;

                result = CentralReportDetectionResult.CentralTemplate(
                    CentralReportReason.GovtAndTierIOpeningBalances,
                    $"PRAN={pranKey}");
                return true;
            }

            foreach (var pranKey in govtOpeningByPran)
            {
                if (!openingBalanceCountByPran.TryGetValue(pranKey, out var obCount) || obCount < 2)
                    continue;

                result = CentralReportDetectionResult.CentralTemplate(
                    CentralReportReason.GovtSectorWithMultipleOpeningRows,
                    $"PRAN={pranKey}, OpeningBalanceRows={obCount}");
                return true;
            }

            return false;
        }

        private static List<DataColumn> ResolveSchemeColumns(DataTable table)
        {
            var columns = new List<DataColumn>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var name in SchemeColumnNames)
            {
                if (!table.Columns.Contains(name) || !seen.Add(name))
                    continue;
                columns.Add(table.Columns[name]);
            }

            foreach (DataColumn column in table.Columns)
            {
                if (!seen.Add(column.ColumnName))
                    continue;

                if (column.ColumnName.StartsWith("Scheme", StringComparison.OrdinalIgnoreCase)
                    || column.ColumnName.IndexOf("SCHEME", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    columns.Add(column);
                }
            }

            return columns;
        }

        private static List<DataColumn> ResolveUnitColumns(DataTable table)
        {
            var columns = new List<DataColumn>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var name in UnitColumns)
            {
                if (!table.Columns.Contains(name) || !seen.Add(name))
                    continue;
                columns.Add(table.Columns[name]);
            }

            return columns;
        }

        private static DataColumn ResolveFirstColumn(DataTable table, IEnumerable<string> names)
        {
            foreach (var name in names)
            {
                if (table.Columns.Contains(name))
                    return table.Columns[name];
            }

            return table.Columns
                .Cast<DataColumn>()
                .FirstOrDefault(c => names.Any(n => string.Equals(c.ColumnName, n, StringComparison.OrdinalIgnoreCase)));
        }

        private static string NormalizePranKey(DataRow row)
        {
            foreach (var name in new[] { "PRAN", "Id", "ID", "SId", "SID" })
            {
                if (!row.Table.Columns.Contains(name))
                    continue;

                var raw = row[name];
                if (raw == null || raw == DBNull.Value)
                    continue;

                if (TryNormalizePranValue(raw, out var normalized))
                    return normalized;
            }

            return null;
        }

        private static bool TryNormalizePranValue(object raw, out string normalized)
        {
            normalized = null;
            switch (raw)
            {
                case long l when l > 0:
                    normalized = l.ToString(CultureInfo.InvariantCulture);
                    return true;
                case int i when i > 0:
                    normalized = i.ToString(CultureInfo.InvariantCulture);
                    return true;
                case decimal d when d > 0m:
                    normalized = decimal.Truncate(d).ToString(CultureInfo.InvariantCulture);
                    return true;
                case double dbl when dbl > 0d:
                    normalized = ((long)dbl).ToString(CultureInfo.InvariantCulture);
                    return true;
            }

            var text = raw.ToString()?.Trim();
            if (string.IsNullOrWhiteSpace(text))
                return false;

            if (long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedLong) && parsedLong > 0)
            {
                normalized = parsedLong.ToString(CultureInfo.InvariantCulture);
                return true;
            }

            if (decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsedDecimal) && parsedDecimal > 0m)
            {
                normalized = decimal.Truncate(parsedDecimal).ToString(CultureInfo.InvariantCulture);
                return true;
            }

            return false;
        }

        private static bool IsOpeningBalanceRow(DataRow row, DataColumn headingColumn)
        {
            var heading = ResolveHeadingText(row, headingColumn);
            if (string.IsNullOrWhiteSpace(heading))
                return false;

            return heading.IndexOf("opening balance", StringComparison.OrdinalIgnoreCase) >= 0
                || (heading.IndexOf("opening", StringComparison.OrdinalIgnoreCase) >= 0
                    && heading.IndexOf("units till date", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static bool IsClosingBalanceRow(DataRow row, DataColumn headingColumn)
        {
            var heading = ResolveHeadingText(row, headingColumn);
            return !string.IsNullOrWhiteSpace(heading)
                && heading.IndexOf("closing balance", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string ResolveHeadingText(DataRow row, DataColumn headingColumn)
        {
            if (headingColumn != null)
            {
                var text = row[headingColumn]?.ToString()?.Trim();
                if (!string.IsNullOrWhiteSpace(text))
                    return text;
            }

            foreach (var name in HeadingColumns)
            {
                if (!row.Table.Columns.Contains(name))
                    continue;

                var text = row[name]?.ToString()?.Trim();
                if (!string.IsNullOrWhiteSpace(text))
                    return text;
            }

            return null;
        }

        private static bool IsZeroUnitsOpeningRow(DataRow row, IReadOnlyList<DataColumn> unitColumns)
        {
            if (unitColumns == null || unitColumns.Count == 0)
                return false;

            var sawUnitColumn = false;
            foreach (var column in unitColumns)
            {
                var value = row[column];
                if (value == null || value == DBNull.Value)
                    continue;

                sawUnitColumn = true;
                if (TryGetNonZeroDecimal(value, out _))
                    return false;
            }

            return sawUnitColumn;
        }

        private static bool TryGetNonZeroDecimal(object value, out decimal parsed)
        {
            parsed = 0m;
            if (value is decimal d)
            {
                parsed = d;
                return Math.Abs(d) > 0.0001m;
            }

            if (value is double dbl)
            {
                parsed = (decimal)dbl;
                return Math.Abs(parsed) > 0.0001m;
            }

            if (value is float fl)
            {
                parsed = (decimal)fl;
                return Math.Abs(parsed) > 0.0001m;
            }

            var text = value.ToString()?.Trim();
            if (string.IsNullOrWhiteSpace(text))
                return false;

            if (!decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out parsed))
                return false;

            return Math.Abs(parsed) > 0.0001m;
        }

        private static List<string> CollectSchemeTexts(DataRow row, IReadOnlyList<DataColumn> schemeColumns)
        {
            var texts = new List<string>(schemeColumns.Count);
            foreach (var column in schemeColumns)
            {
                var text = row[column]?.ToString()?.Trim();
                if (!string.IsNullOrWhiteSpace(text))
                    texts.Add(text);
            }

            return texts;
        }

        private static bool ContainsCentralGovt(string value) =>
            !string.IsNullOrWhiteSpace(value)
            && value.IndexOf(CentralGovtToken, StringComparison.OrdinalIgnoreCase) >= 0;

        private static bool ContainsGovtSector(string value) =>
            ContainsCentralGovt(value)
            || (!string.IsNullOrWhiteSpace(value)
                && value.IndexOf(StateGovtToken, StringComparison.OrdinalIgnoreCase) >= 0);

        private static bool IsTierIOnlyScheme(string value) =>
            !string.IsNullOrWhiteSpace(value)
            && value.IndexOf("- TIER I", StringComparison.OrdinalIgnoreCase) >= 0
            && !ContainsGovtSector(value);

        /// <summary>
        /// True when SQL already assigned multiple Crystal tables (S or TId suffix) for one PRAN.
        /// Needed after BalanceFilter removes the second zero OB row from the dataset.
        /// </summary>
        private static bool TryDetectMultipleSqlTransactionTables(DataTable table, out string detail)
        {
            detail = null;
            if (table == null || table.Rows.Count == 0)
                return false;

            var sColumn = ResolveFirstColumn(table, new[] { "S" });
            var tIdColumn = ResolveFirstColumn(table, new[] { "TId", "TID" });
            if (sColumn == null && tIdColumn == null)
                return false;

            var tableIndexesByPran = new Dictionary<string, HashSet<int>>(StringComparer.Ordinal);

            foreach (DataRow row in table.Rows)
            {
                if (row.RowState == DataRowState.Deleted)
                    continue;

                var pranKey = NormalizePranKey(row);
                if (pranKey == null)
                    continue;

                if (!tableIndexesByPran.TryGetValue(pranKey, out var indexes))
                {
                    indexes = new HashSet<int>();
                    tableIndexesByPran[pranKey] = indexes;
                }

                if (sColumn != null && TryParseCrystalTableIndex(row[sColumn], out var sIndex))
                    indexes.Add(sIndex);

                if (tIdColumn != null &&
                    long.TryParse(pranKey, NumberStyles.Integer, CultureInfo.InvariantCulture, out var pran) &&
                    TryParseTableIndexFromTid(row[tIdColumn]?.ToString(), pran, out var tidIndex))
                {
                    indexes.Add(tidIndex);
                }
            }

            foreach (var pair in tableIndexesByPran)
            {
                if (pair.Value.Count < 2)
                    continue;

                var ordered = pair.Value.OrderBy(x => x).ToList();
                detail = $"PRAN={pair.Key}, TableIndexes={string.Join(",", ordered)}";
                return true;
            }

            return false;
        }

        private static bool TryParseCrystalTableIndex(object value, out int tableIndex)
        {
            tableIndex = 0;
            if (value == null || value == DBNull.Value)
                return false;

            decimal parsed;
            if (value is decimal d)
                parsed = d;
            else if (value is int i)
                parsed = i;
            else if (value is long l)
                parsed = l;
            else if (!decimal.TryParse(
                         Convert.ToString(value, CultureInfo.InvariantCulture),
                         NumberStyles.Number,
                         CultureInfo.InvariantCulture,
                         out parsed))
            {
                return false;
            }

            var truncated = (int)decimal.Truncate(parsed);
            if (truncated < 1 || truncated > 4)
                return false;

            tableIndex = truncated;
            return true;
        }

        private static bool TryParseTableIndexFromTid(string tid, long pran, out int tableIndex)
        {
            tableIndex = 0;
            if (string.IsNullOrWhiteSpace(tid) || pran <= 0)
                return false;

            var pranText = pran.ToString(CultureInfo.InvariantCulture);
            if (!tid.StartsWith(pranText, StringComparison.Ordinal))
                return false;

            var suffix = tid.Substring(pranText.Length).Trim();
            if (suffix.Length == 0)
                return false;

            if (suffix.StartsWith("_", StringComparison.Ordinal))
                suffix = suffix.Substring(1);

            if (suffix.Length >= 3 &&
                suffix[0] == 'T' &&
                char.IsDigit(suffix[1]) &&
                int.TryParse(suffix.Substring(2), NumberStyles.Integer, CultureInfo.InvariantCulture, out tableIndex) &&
                tableIndex >= 1 &&
                tableIndex <= 4)
            {
                return true;
            }

            if (suffix.StartsWith("T", StringComparison.OrdinalIgnoreCase))
                suffix = suffix.Substring(1);

            return int.TryParse(suffix, NumberStyles.Integer, CultureInfo.InvariantCulture, out tableIndex) &&
                tableIndex >= 1 &&
                tableIndex <= 4;
        }

        internal enum CentralReportReason
        {
            CentralGovtSchemeText,
            DualOpeningBalancePerPran,
            DualClosingBalancePerPran,
            PlaceholderAndDetailOpeningBalances,
            GovtAndTierIOpeningBalances,
            GovtSectorWithMultipleOpeningRows,
            MultipleTransactionTableIndexPerPran
        }

        internal readonly struct CentralReportDetectionResult
        {
            public bool UsesCentralTemplate { get; }
            public CentralReportReason? Reason { get; }
            public string Detail { get; }

            private CentralReportDetectionResult(bool usesCentralTemplate, CentralReportReason? reason, string detail)
            {
                UsesCentralTemplate = usesCentralTemplate;
                Reason = reason;
                Detail = detail;
            }

            public static CentralReportDetectionResult StateTemplate =>
                new CentralReportDetectionResult(false, null, null);

            public static CentralReportDetectionResult CentralTemplate(CentralReportReason reason, string detail = null) =>
                new CentralReportDetectionResult(true, reason, detail);

            public string ToLogSummary()
            {
                if (!UsesCentralTemplate || Reason == null)
                    return "State template";

                return string.IsNullOrWhiteSpace(Detail)
                    ? Reason.Value.ToString()
                    : $"{Reason.Value} ({Detail})";
            }
        }
    }
}
