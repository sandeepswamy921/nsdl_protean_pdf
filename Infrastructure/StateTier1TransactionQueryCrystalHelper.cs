using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;

namespace NSDL_Protean_DNF.Infrastructure
{
    /// <summary>
    /// TransactionQuery Crystal link fields (S, TId, ST) for State Tier-1.
    /// Subscriber, Non-Subscriber, and Scheme use SQL pass-through when the deployed SP returns S/TId/ST;
    /// legacy C# remapping applies only for crSGSS when SQL did not supply those fields.
    /// Table split uses <see cref="TransactionQueryCrystalSchemeSetHelper"/> (scheme-set / PFM), not GovSuffix alone.
    /// </summary>
    internal static class StateTier1TransactionQueryCrystalHelper
    {
        /// <summary>
        /// Ensures <c>TransactionQuery</c> exposes S/TId/ST columns Crystal expects (crSGS and crSGSS).
        /// </summary>
        public static void EnsureCrystalLinkFieldSchema(DataTable table)
        {
            if (table == null)
                return;

            EnsureColumn(table, "S", typeof(decimal));
            EnsureColumn(table, "TId", typeof(string));
            EnsureColumn(table, "ST", typeof(int));
        }

        /// <summary>
        /// After dataset load: guarantee schema, then legacy remap only when SQL did not supply link fields.
        /// </summary>
        public static void FinishTransactionQueryForCrystalExport(
            global::System.Data.DataSet ds,
            Action<string> logInfo = null)
        {
            if (ds == null || !ds.Tables.Contains("TransactionQuery"))
                return;

            var table = ds.Tables["TransactionQuery"];
            EnsureCrystalLinkFieldSchema(table);

            if (!StateCrystalCentralReportDetectionHelper.UsesCentralSchemeReport(ds))
                return;

            EnsureDerivedFieldsIfCentralTemplate(ds, logInfo);
        }

        public static void EnsureDerivedFieldsIfCentralTemplate(
            global::System.Data.DataSet ds,
            Action<string> logInfo = null)
        {
            if (ds == null || !ds.Tables.Contains("TransactionQuery"))
                return;

            if (!StateCrystalCentralReportDetectionHelper.UsesCentralSchemeReport(ds))
                return;

            var table = ds.Tables["TransactionQuery"];
            EnsureCrystalLinkFieldSchema(table);

            if (SqlAlreadySuppliesCrystalTableLinkFields(table))
            {
                logInfo?.Invoke(
                    "TransactionQuery: SQL S/TId/ST present — skipping C# table remap (subscriber-style pass-through).");
                return;
            }

            ApplyCrystalLinkFields(table, logInfo);
        }

        /// <summary>
        /// When SQL sets S and TId (PRAN + table no), do not remap tables in code.
        /// </summary>
        private static bool SqlAlreadySuppliesCrystalTableLinkFields(DataTable table)
        {
            if (table == null || table.Rows.Count == 0)
                return false;

            var tIdColumn = FindColumn(table, "TId");
            var sColumn = FindColumn(table, "S");
            var pranColumn = FindColumn(table, "PRAN", "PRAN_NO", "PRAN_NUMBER", "Id", "ID");
            if (tIdColumn == null || pranColumn == null)
                return false;

            var stColumn = FindColumn(table, "ST");
            var keyed = 0;
            var withTid = 0;
            var withS = 0;
            var withSt = 0;

            foreach (DataRow row in table.Rows)
            {
                if (row.RowState == DataRowState.Deleted)
                    continue;

                var pran = NormalizePran(row[pranColumn]);
                if (!pran.HasValue || pran.Value <= 0)
                    continue;

                keyed++;
                var tid = row[tIdColumn]?.ToString()?.Trim();
                if (!string.IsNullOrWhiteSpace(tid) && TryParseSqlSchemeSetTid(tid, pran.Value, out _))
                    withTid++;

                if (sColumn != null &&
                    TryGetDecimal(row[sColumn], out var sVal) &&
                    sVal >= 1m &&
                    sVal <= 4m)
                {
                    withS++;
                }

                if (stColumn != null &&
                    TryGetInt(row[stColumn], out var stVal) &&
                    stVal >= 1 &&
                    stVal <= 4)
                {
                    withSt++;
                }
            }

            if (keyed == 0)
                return false;

            var sOk = sColumn == null || withS == keyed;
            var stOk = stColumn == null || withSt == keyed;
            return withTid == keyed && sOk && stOk;
        }

        private static void EnsureColumn(DataTable table, string columnName, Type dataType)
        {
            if (table.Columns.Contains(columnName))
                return;

            table.Columns.Add(columnName, dataType);
        }

        private static bool TryGetInt(object value, out int result)
        {
            result = 0;
            if (value == null || value == DBNull.Value)
                return false;

            if (value is int i)
            {
                result = i;
                return true;
            }

            if (value is short s)
            {
                result = s;
                return true;
            }

            if (value is long l && l >= int.MinValue && l <= int.MaxValue)
            {
                result = (int)l;
                return true;
            }

            if (value is decimal d && d >= int.MinValue && d <= int.MaxValue)
            {
                result = (int)d;
                return true;
            }

            return int.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out result);
        }

        private static void ApplyCrystalLinkFields(DataTable table, Action<string> logInfo)
        {
            if (table == null || table.Rows.Count == 0)
                return;

            var tIdColumn = FindColumn(table, "TId");
            var stColumn = FindColumn(table, "ST");
            var sColumn = FindColumn(table, "S");
            var pranColumn = FindColumn(table, "PRAN", "PRAN_NO", "PRAN_NUMBER", "Id", "ID");
            var headingColumn = FindColumn(table, "OBHeading", "TXN_PARTICULARS", "PARTICULARS");
            if (pranColumn == null)
                return;

            var rows = table.Rows.Cast<DataRow>().Where(r => r.RowState != DataRowState.Deleted).ToList();
            if (rows.Count == 0)
                return;

            if (TryPreserveSqlSchemeSetLinkFields(rows, pranColumn, tIdColumn, sColumn, logInfo))
                return;

            var rowContexts = new List<(DataRow Row, long Pran, int GovSuffix, string SchemeSetKey, int RowIndex)>(rows.Count);
            for (var i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                var pran = NormalizePran(row[pranColumn]);
                if (!pran.HasValue || pran.Value <= 0)
                    continue;

                rowContexts.Add((
                    row,
                    pran.Value,
                    TransactionQueryCrystalSchemeSetHelper.ResolveGovSuffix(row, headingColumn),
                    TransactionQueryCrystalSchemeSetHelper.ResolveSchemeSetKey(row, headingColumn),
                    i));
            }

            var tableIndexBySchemeSet = BuildCrystalTableIndexByPranAndSchemeSet(rowContexts);
            var rowsToRemove = new List<DataRow>();
            var updatedSt = 0;
            var updatedTid = 0;
            var updatedS = 0;

            foreach (var (row, pran, _, schemeSetKey, _) in rowContexts)
            {
                var key = (pran, schemeSetKey ?? string.Empty);
                if (!tableIndexBySchemeSet.TryGetValue(key, out var tableIndex))
                    tableIndex = 1;

                var totalTables = tableIndexBySchemeSet
                    .Where(x => x.Key.Pran == pran)
                    .Select(x => x.Value)
                    .DefaultIfEmpty(1)
                    .Max();

                var isOpening = IsOpeningBalanceRow(row, headingColumn);
                var isClosing = IsClosingBalanceRow(row, headingColumn);
                if (!ShouldIncludeRowInCrystalTable(tableIndex, totalTables, isOpening, isClosing))
                {
                    rowsToRemove.Add(row);
                    continue;
                }

                var schemeCount = CountActiveSchemeColumnsOnRow(row);
                if (schemeCount <= 0)
                    schemeCount = 1;

                if (stColumn != null &&
                    (!TryGetInt(row[stColumn], out var currentSt) || currentSt != schemeCount) &&
                    TryAssignConvertedValue(row, stColumn, schemeCount))
                {
                    updatedSt++;
                }

                if (sColumn != null &&
                    (!TryGetDecimal(row[sColumn], out var currentS) || (int)currentS != tableIndex) &&
                    TryAssignConvertedValue(row, sColumn, tableIndex))
                {
                    updatedS++;
                }

                if (tIdColumn == null)
                    continue;

                var tierToken = ResolveTransactionTierToken(row);
                var expectedTid = $"{pran}{tierToken}{tableIndex}";
                var currentTid = row[tIdColumn]?.ToString()?.Trim();
                if (!string.Equals(currentTid, expectedTid, StringComparison.Ordinal) &&
                    TryAssignConvertedValue(row, tIdColumn, expectedTid))
                {
                    updatedTid++;
                }
            }

            if (rowsToRemove.Count > 0)
            {
                foreach (var row in rowsToRemove)
                    row.Delete();

                table.AcceptChanges();
            }

            SortTransactionQueryTable(table, pranColumn, sColumn);

            if (updatedSt > 0 || updatedTid > 0 || updatedS > 0 || rowsToRemove.Count > 0)
            {
                logInfo?.Invoke(
                    $"TransactionQuery crSGSS tables: S={updatedS}, TId={updatedTid}, ST={updatedSt}, Removed={rowsToRemove.Count}.");
            }
        }

        private static bool TryPreserveSqlSchemeSetLinkFields(
            IReadOnlyList<DataRow> rows,
            string pranColumn,
            string tIdColumn,
            string sColumn,
            Action<string> logInfo)
        {
            if (rows == null || rows.Count == 0 ||
                string.IsNullOrWhiteSpace(pranColumn) ||
                string.IsNullOrWhiteSpace(tIdColumn))
            {
                return false;
            }

            var matchedRows = 0;
            var keyedRows = 0;
            var updatedS = 0;

            foreach (var row in rows)
            {
                var pran = NormalizePran(row[pranColumn]);
                if (!pran.HasValue || pran.Value <= 0)
                    continue;

                keyedRows++;
                var currentTid = row[tIdColumn]?.ToString()?.Trim();
                if (!TryParseSqlSchemeSetTid(currentTid, pran.Value, out var tableIndex))
                    continue;

                matchedRows++;
                if (sColumn != null &&
                    (!TryGetDecimal(row[sColumn], out var currentS) || (int)currentS != tableIndex) &&
                    TryAssignConvertedValue(row, sColumn, tableIndex))
                {
                    updatedS++;
                }
            }

            if (matchedRows == 0)
                return false;

            if (keyedRows > matchedRows)
                return false;

            if (sColumn != null)
                SortTransactionQueryTable(rows[0].Table, pranColumn, sColumn);

            logInfo?.Invoke(
                $"TransactionQuery SQL table-index TId preserved. Rows={matchedRows}, SUpdated={updatedS}; sorted by S.");
            return true;
        }

        /// <summary>
        /// Parses SQL TId suffix as Crystal table index (1..4), not ST scheme-column count.
        /// </summary>
        private static bool TryParseSqlSchemeSetTid(string tid, long pran, out int tableIndex)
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

        private static string ResolveTransactionTierToken(DataRow row)
        {
            if (row?.Table == null)
                return "T1";

            var tierColumn = FindColumn(row.Table, "T", "DATA_TIER", "T_STR");
            if (tierColumn == null || !HasValue(row[tierColumn]))
                return "T1";

            var raw = row[tierColumn].ToString().Trim().ToUpperInvariant();
            if (raw.StartsWith("T", StringComparison.Ordinal))
                return raw.Length >= 2 ? raw.Substring(0, 2) : "T1";

            return "T" + raw;
        }

        private static Dictionary<(long Pran, string SchemeSetKey), int> BuildCrystalTableIndexByPranAndSchemeSet(
            IReadOnlyList<(DataRow Row, long Pran, int GovSuffix, string SchemeSetKey, int RowIndex)> rowContexts)
        {
            var result = new Dictionary<(long, string), int>();

            foreach (var pranGroup in rowContexts.GroupBy(x => x.Pran))
            {
                var blocks = pranGroup
                    .GroupBy(x => x.SchemeSetKey ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                    .Select(g => (
                        SchemeSetKey: g.Key,
                        FirstRowIndex: g.Min(x => x.RowIndex),
                        GovSuffix: g.Min(x => x.GovSuffix)))
                    .OrderBy(x => x.FirstRowIndex)
                    .ThenBy(x => x.SchemeSetKey, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(x => TransactionQueryCrystalSchemeSetHelper.GetCrystalTableSortPriority(x.GovSuffix))
                    .ToList();

                for (var i = 0; i < blocks.Count; i++)
                    result[(pranGroup.Key, blocks[i].SchemeSetKey)] = i + 1;
            }

            return result;
        }

        private static bool ShouldIncludeRowInCrystalTable(
            int tableIndex,
            int totalTables,
            bool isOpening,
            bool isClosing) =>
            TransactionQueryBalanceFilterRules.IncludeRow(tableIndex, totalTables, isOpening, isClosing);

        private static void SortTransactionQueryTable(DataTable table, string pranColumn, string sColumn)
        {
            if (table == null || table.Rows.Count <= 1)
                return;

            var sourceOrderColumn = FindColumn(table, "SourceOrder");
            var dateColumn = FindColumn(table, "OBDate");

            var ordered = table.Rows
                .Cast<DataRow>()
                .Where(r => r.RowState != DataRowState.Deleted)
                .OrderBy(r => NormalizePran(r[pranColumn]) ?? long.MaxValue)
                .ThenBy(r => TryGetDecimal(r[sColumn], out var s) ? s : 999m)
                .ThenBy(r => sourceOrderColumn != null && TryGetInt(r[sourceOrderColumn], out var so) ? so : 99)
                .ThenBy(r =>
                {
                    if (dateColumn == null || !HasValue(r[dateColumn]))
                        return DateTime.MaxValue;

                    return r[dateColumn] is DateTime dt
                        ? dt
                        : DateTime.TryParse(r[dateColumn].ToString(), out var parsed)
                            ? parsed
                            : DateTime.MaxValue;
                })
                .Select(r => r.ItemArray)
                .ToList();

            table.Rows.Clear();
            foreach (var values in ordered)
            {
                var row = table.NewRow();
                row.ItemArray = values;
                table.Rows.Add(row);
            }

            table.AcceptChanges();
        }

        private static int ResolveOpeningBalanceGovSuffix(DataRow row)
        {
            var hasCentral = RowHasSchemeKeyword(row, "CENTRAL");
            var hasState = RowHasSchemeKeyword(row, "STATE");

            if (hasState && !hasCentral)
                return 2;

            if (hasCentral)
                return 1;

            if (hasState)
                return 2;

            return 3;
        }

        private static bool RowHasSchemeKeyword(DataRow row, string keyword)
        {
            if (row?.Table == null || string.IsNullOrWhiteSpace(keyword))
                return false;

            foreach (var slot in new[] { 1, 2, 3 })
            {
                var name = GetTransactionSchemeName(row, slot);
                if (!string.IsNullOrWhiteSpace(name) &&
                    name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        private static int ClassifySchemeNameToGovSuffix(string schemeName)
        {
            if (string.IsNullOrWhiteSpace(schemeName))
                return 3;

            if (schemeName.IndexOf("CENTRAL", StringComparison.OrdinalIgnoreCase) >= 0)
                return 1;

            if (schemeName.IndexOf("STATE", StringComparison.OrdinalIgnoreCase) >= 0)
                return 2;

            return 3;
        }

        private static int DetectActiveTransactionSchemeSlot(DataRow row)
        {
            if (row?.Table == null)
                return 0;

            for (var slot = 3; slot >= 1; slot--)
            {
                if (HasTransactionSlotActivity(row, slot, includeSchemeName: false))
                    return slot;
            }

            for (var slot = 3; slot >= 1; slot--)
            {
                if (HasTransactionSlotActivity(row, slot, includeSchemeName: true))
                    return slot;
            }

            return 0;
        }

        private static bool HasTransactionSlotActivity(DataRow row, int slot, bool includeSchemeName)
        {
            var schemeColumn = GetTransactionSlotColumn(row.Table, slot, "Scheme");
            var amountColumn = GetTransactionSlotColumn(row.Table, slot, "Amount");
            var navColumn = GetTransactionSlotColumn(row.Table, slot, "NAV");
            var unitsColumn = GetTransactionSlotColumn(row.Table, slot, "Units");

            if (includeSchemeName && schemeColumn != null && HasValue(row[schemeColumn]))
                return true;

            if (amountColumn != null && HasValue(row[amountColumn]))
                return true;

            if (navColumn != null && HasValue(row[navColumn]))
                return true;

            if (unitsColumn != null && HasValue(row[unitsColumn]))
                return true;

            return false;
        }

        private static string GetTransactionSchemeName(DataRow row, int slot)
        {
            if (row?.Table == null)
                return string.Empty;

            var schemeColumn = GetTransactionSlotColumn(row.Table, slot, "Scheme");
            return schemeColumn == null || !HasValue(row[schemeColumn])
                ? string.Empty
                : row[schemeColumn].ToString().Trim();
        }

        private static string GetTransactionSlotColumn(DataTable table, int slot, string fieldPrefix)
        {
            if (table == null)
                return null;

            return slot switch
            {
                1 => FindColumn(table, $"{fieldPrefix}", "SCHEME_NAME_1"),
                2 => FindColumn(table, $"{fieldPrefix}1", "SCHEME_NAME_2"),
                3 => FindColumn(table, $"{fieldPrefix}2", "SCHEME_NAME_3"),
                _ => null
            };
        }

        private static bool IsClosingBalanceRow(DataRow row, string headingColumn)
        {
            if (row == null || string.IsNullOrWhiteSpace(headingColumn) || !HasValue(row[headingColumn]))
                return false;

            return row[headingColumn].ToString()
                .IndexOf("Closing Balance", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static int CountActiveSchemeColumnsOnRow(DataRow row)
        {
            if (row?.Table == null)
                return 0;

            var count = 0;
            for (var slot = 1; slot <= 3; slot++)
            {
                if (HasTransactionSlotActivity(row, slot, includeSchemeName: false))
                    count++;
            }

            return count;
        }

        private static bool IsOpeningBalanceRow(DataRow row, string headingColumn)
        {
            if (row == null || string.IsNullOrWhiteSpace(headingColumn) || !HasValue(row[headingColumn]))
                return false;

            return row[headingColumn].ToString()
                .IndexOf("Opening Balance", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string FindColumn(DataTable table, params string[] candidates)
        {
            if (table == null || candidates == null)
                return null;

            foreach (var candidate in candidates)
            {
                if (string.IsNullOrWhiteSpace(candidate))
                    continue;

                if (table.Columns.Contains(candidate))
                    return candidate;

                foreach (DataColumn column in table.Columns)
                {
                    if (string.Equals(column.ColumnName, candidate, StringComparison.OrdinalIgnoreCase))
                        return column.ColumnName;
                }
            }

            return null;
        }

        private static long? NormalizePran(object value)
        {
            if (value == null || value == DBNull.Value)
                return null;

            if (value is long l)
                return l > 0 ? l : (long?)null;

            if (value is int i)
                return i > 0 ? i : (long?)null;

            if (value is decimal d)
            {
                var truncated = (long)decimal.Truncate(d);
                return truncated > 0 ? truncated : (long?)null;
            }

            var text = value.ToString()?.Trim();
            if (string.IsNullOrWhiteSpace(text))
                return null;

            if (long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) && parsed > 0)
                return parsed;

            if (decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var dec))
            {
                var truncated = (long)decimal.Truncate(dec);
                return truncated > 0 ? truncated : (long?)null;
            }

            return null;
        }

        private static bool HasValue(object value) =>
            value != null && value != DBNull.Value &&
            !string.IsNullOrWhiteSpace(value.ToString());

        private static bool TryGetDecimal(object value, out decimal parsed)
        {
            parsed = 0m;
            if (value == null || value == DBNull.Value)
                return false;

            if (value is decimal d)
            {
                parsed = d;
                return true;
            }

            if (value is int i)
            {
                parsed = i;
                return true;
            }

            if (value is long l)
            {
                parsed = l;
                return true;
            }

            return decimal.TryParse(value.ToString(), NumberStyles.Number, CultureInfo.InvariantCulture, out parsed);
        }

        private static bool TryAssignConvertedValue(DataRow row, string columnName, object value)
        {
            if (row?.Table == null || string.IsNullOrWhiteSpace(columnName) || !row.Table.Columns.Contains(columnName))
                return false;

            try
            {
                var column = row.Table.Columns[columnName];
                if (value == null)
                {
                    row[columnName] = DBNull.Value;
                    return true;
                }

                row[columnName] = Convert.ChangeType(value, column.DataType, CultureInfo.InvariantCulture);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
