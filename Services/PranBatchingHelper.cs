using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using NSDL_Protean_DNF.Infrastructure;

namespace NSDL_Protean_DNF.Services
{
    using SystemDataSet = global::System.Data.DataSet;

    internal static class PranBatchingHelper
    {
        /// <summary>
        /// Tier-2 satellites store PRAN in <c>Id</c> (Crystal schema). Never filter these on a synthetic empty <c>PRAN</c> column.
        /// </summary>
        private static readonly HashSet<string> Tier2IdKeyedSatelliteTables =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "SummaryQuery",
                "FirstScheme",
                "SecondScheme",
                "ThirdScheme",
                "ForthScheme",
                "TransactionQuery",
                "NomineeQuery",
                "ContributionQuery",
                "StatementDate",
                "SchemeLayout",
                "AcctManagement"
            };

        /// <summary>
        /// Removes rows not in <paramref name="allowedPrans"/> using <see cref="ResolvePranColumn"/>.
        /// </summary>
        public static void RestrictDatasetToPrans(SystemDataSet ds, IReadOnlyCollection<long> allowedPrans)
        {
            if (ds == null || allowedPrans == null || allowedPrans.Count == 0)
                return;

            var allowed = new HashSet<long>(allowedPrans.Where(p => p > 0));
            foreach (DataTable table in ds.Tables)
            {
                var pranColumn = ResolvePranColumn(table, allowed);
                if (string.IsNullOrWhiteSpace(pranColumn))
                    continue;

                var rowsToRemove = table.Rows
                    .Cast<DataRow>()
                    .Where(row =>
                    {
                        var rowPran = NormalizePran(row[pranColumn]);
                        return !rowPran.HasValue || !allowed.Contains(rowPran.Value);
                    })
                    .ToList();

                foreach (var row in rowsToRemove)
                    table.Rows.Remove(row);

                table.AcceptChanges();
            }
        }

        /// <summary>
        /// Removes duplicates while keeping the first occurrence order (e.g. global sort order from SQL).
        /// </summary>
        public static List<long> DeduplicatePreserveOrder(IEnumerable<long> prans)
        {
            var result = new List<long>();
            if (prans == null)
                return result;

            var seen = new HashSet<long>();
            foreach (var p in prans)
            {
                if (p <= 0)
                    continue;
                if (seen.Add(p))
                    result.Add(p);
            }

            return result;
        }

        /// <summary>
        /// Reorders rows so Crystal print order matches global sort (<c>ReportQuery.ROW</c> / <c>RW</c>).
        /// When <c>ROW</c> is present, <c>ReportQuery</c> is sorted by global row number (then T1 before T2);
        /// satellite tables follow the PRAN sequence read from that sorted <c>ReportQuery</c>.
        /// Otherwise falls back to <paramref name="pranOrder"/>.
        /// </summary>
        public static void ReorderDataSetByPranOrder(SystemDataSet ds, IReadOnlyList<long> pranOrder)
        {
            if (ds == null)
                return;

            IReadOnlyList<long> effectivePranOrder = pranOrder;
            if (ds.Tables.Contains("ReportQuery"))
            {
                var reportTable = ds.Tables["ReportQuery"];
                if (ReorderReportQueryByGlobalRow(reportTable))
                    effectivePranOrder = GetOrderedPransFromReportQuery(ds);
            }

            if (effectivePranOrder == null || effectivePranOrder.Count == 0)
                return;

            var selectedSet = new HashSet<long>(effectivePranOrder.Where(p => p > 0));
            foreach (DataTable table in ds.Tables)
            {
                if (string.Equals(table.TableName, "ReportQuery", StringComparison.OrdinalIgnoreCase))
                    continue;

                ReorderTableByPranOrder(table, effectivePranOrder, selectedSet);
            }
        }

        /// <summary>
        /// Sorts <c>ReportQuery</c> by global <c>ROW</c> (State_GlobalSortIndex.RowNo), then tier (T1 before T2).
        /// </summary>
        public static bool ReorderReportQueryByGlobalRow(DataTable reportTable)
        {
            if (reportTable == null || reportTable.Rows.Count <= 1)
                return false;

            if (!string.Equals(reportTable.TableName, "ReportQuery", StringComparison.OrdinalIgnoreCase))
                return false;

            var rowColumn = FindColumn(reportTable, "ROW", "Row", "ROW_NO", "RN");
            if (string.IsNullOrWhiteSpace(rowColumn))
                return false;

            if (!ReportQueryRowColumnHasValues(reportTable, rowColumn))
                return false;

            var tierColumn = FindColumn(reportTable, "T_STR", "T", "DATA_TIER");
            var pranColumn = FindColumn(reportTable, "PRAN", "PRAN_NO", "PRAN_NUMBER", "Id", "ID");

            var sortedRows = reportTable.Rows
                .Cast<DataRow>()
                .OrderBy(row => GetGlobalRowNumber(row[rowColumn]))
                .ThenBy(row => GetTierSortKey(row, tierColumn))
                .ThenBy(row => pranColumn == null ? 0L : (NormalizePran(row[pranColumn]) ?? long.MaxValue))
                .Select(row => (object[])row.ItemArray.Clone())
                .ToList();

            if (sortedRows.Count <= 1)
                return true;

            reportTable.BeginLoadData();
            try
            {
                reportTable.Rows.Clear();
                foreach (var itemArray in sortedRows)
                {
                    var newRow = reportTable.NewRow();
                    newRow.ItemArray = itemArray;
                    reportTable.Rows.Add(newRow);
                }
            }
            finally
            {
                reportTable.EndLoadData();
            }

            return true;
        }

        private static bool ReportQueryRowColumnHasValues(DataTable table, string rowColumn)
        {
            var maxSamples = Math.Min(20, table.Rows.Count);
            for (var i = 0; i < maxSamples; i++)
            {
                if (GetGlobalRowNumber(table.Rows[i][rowColumn]) < long.MaxValue)
                    return true;
            }

            return false;
        }

        private static long GetGlobalRowNumber(object value)
        {
            if (value == null || value == DBNull.Value)
                return long.MaxValue;

            if (value is long l)
                return l > 0 ? l : long.MaxValue;
            if (value is int i)
                return i > 0 ? i : long.MaxValue;
            if (value is short s)
                return s > 0 ? s : long.MaxValue;
            if (value is decimal d)
                return d > 0 ? Convert.ToInt64(d) : long.MaxValue;
            if (value is double db)
                return db > 0 ? Convert.ToInt64(db) : long.MaxValue;
            if (value is float f)
                return f > 0 ? Convert.ToInt64(f) : long.MaxValue;

            var text = Convert.ToString(value, CultureInfo.InvariantCulture)?.Trim();
            if (string.IsNullOrWhiteSpace(text))
                return long.MaxValue;

            if (long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) && parsed > 0)
                return parsed;

            if (decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsedDecimal))
            {
                var rounded = Convert.ToInt64(parsedDecimal);
                if (rounded > 0)
                    return rounded;
            }

            return long.MaxValue;
        }

        private static int GetTierSortKey(DataRow row, string tierColumn)
        {
            if (row == null || string.IsNullOrWhiteSpace(tierColumn))
                return 99;

            var raw = row[tierColumn];
            if (raw == null || raw == DBNull.Value)
                return 99;

            if (raw is int ti)
                return ti == 1 ? 1 : ti == 2 ? 2 : 99;
            if (raw is long tl)
                return tl == 1 ? 1 : tl == 2 ? 2 : 99;

            var text = raw.ToString()?.Trim();
            if (string.IsNullOrWhiteSpace(text))
                return 99;

            if (text.StartsWith("T", StringComparison.OrdinalIgnoreCase))
            {
                if (text.Length >= 2 && text[1] == '1')
                    return 1;
                if (text.Length >= 2 && text[1] == '2')
                    return 2;
            }

            if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
                return parsed == 1 ? 1 : parsed == 2 ? 2 : 99;

            return 99;
        }

        private static void ReorderTableByPranOrder(
            DataTable table,
            IReadOnlyList<long> pranOrder,
            HashSet<long> selectedSet)
        {
            if (table == null || table.Rows.Count <= 1)
                return;

                var pranColumn = ResolvePranColumn(table, selectedSet);
                if (string.IsNullOrWhiteSpace(pranColumn))
                    return;

            var byPran = new Dictionary<long, List<object[]>>();
            foreach (DataRow row in table.Rows)
            {
                var pran = NormalizePran(row[pranColumn]);
                if (!pran.HasValue || pran.Value <= 0)
                    continue;
                if (!byPran.TryGetValue(pran.Value, out var list))
                {
                    list = new List<object[]>();
                    byPran[pran.Value] = list;
                }

                list.Add((object[])row.ItemArray.Clone());
            }

            if (byPran.Count == 0)
                return;

            table.BeginLoadData();
            try
            {
                table.Rows.Clear();

                var emitted = new HashSet<long>();
                foreach (var p in pranOrder)
                {
                    if (p <= 0 || !emitted.Add(p))
                        continue;
                    if (byPran.TryGetValue(p, out var arrays))
                    {
                        foreach (var itemArray in arrays)
                        {
                            var newRow = table.NewRow();
                            newRow.ItemArray = itemArray;
                            table.Rows.Add(newRow);
                        }
                    }
                }

                // PRANs in the table that were not in pranOrder (e.g. schema drift) keep a stable tail.
                foreach (var kvp in byPran)
                {
                    if (emitted.Contains(kvp.Key))
                        continue;
                    foreach (var itemArray in kvp.Value)
                    {
                        var newRow = table.NewRow();
                        newRow.ItemArray = itemArray;
                        table.Rows.Add(newRow);
                    }
                }
            }
            finally
            {
                table.EndLoadData();
            }
        }

        public static List<long> GetOrderedPransFromReportQuery(SystemDataSet ds)
        {
            var ordered = new List<long>();
            if (ds == null || !ds.Tables.Contains("ReportQuery"))
                return ordered;

            var reportTable = ds.Tables["ReportQuery"];
            // IMPORTANT:
            // Some datasets have an "Id" column that is *not* PRAN (e.g., row number / identity).
            // Only use Id/ID as a PRAN source when it actually looks like PRAN values.
            var pranColumn = FindPranColumn(reportTable, fallbackCandidates: new[] { "Id", "ID" });
            if (pranColumn == null)
                return ordered;

            var seen = new HashSet<long>();
            foreach (DataRow row in reportTable.Rows)
            {
                var pran = NormalizePran(row[pranColumn]);
                if (!pran.HasValue || pran.Value <= 0)
                    continue;

                if (seen.Add(pran.Value))
                    ordered.Add(pran.Value);
            }

            return ordered;
        }

        public static List<IReadOnlyCollection<long>> BuildBatchPranSets(IReadOnlyList<long> orderedPrans, int batchSize)
        {
            var result = new List<IReadOnlyCollection<long>>();
            if (orderedPrans == null || orderedPrans.Count == 0)
                return result;

            var effectiveBatchSize = Math.Max(1, batchSize);
            for (var index = 0; index < orderedPrans.Count; index += effectiveBatchSize)
            {
                var chunk = orderedPrans.Skip(index).Take(effectiveBatchSize).ToList();
                if (chunk.Count > 0)
                    result.Add(chunk);
            }

            return result;
        }

        /// <summary>
        /// When total eligible PRANs for an import exceed this value, the export pipeline avoids materializing
        /// the full ordered PRAN list in memory; it streams row windows from SQL instead.
        /// </summary>
        public const int LargeImportAvoidFullMaterializationThreshold = 10_000;

        /// <summary>
        /// Row-count size for each SQL read when streaming PRANs (global RowNo order) for large imports.
        /// PDF batch size (e.g. 250) is unchanged; larger windows reduce round-trips at the cost of memory per window.
        /// </summary>
        public const int ImportPranFeedChunkRowSize = 15_000;

        /// <summary>
        /// Builds placeholder <see cref="BatchRange"/> entries (one per PDF batch) from total eligible count only.
        /// Start/End PRAN are unset (0); callers resolve PRANs per batch via row windows.
        /// </summary>
        public static (List<BatchRange> Batches, int TotalRecords) CreatePlaceholderBatchRangesForPdfBatches(
            int totalRecords,
            int pdfBatchSize)
        {
            var batches = new List<BatchRange>();
            if (totalRecords <= 0)
                return (batches, 0);

            var n = Math.Max(1, pdfBatchSize);
            var batchCount = (int)Math.Ceiling(totalRecords / (double)n);
            for (var i = 0; i < batchCount; i++)
                batches.Add(new BatchRange { StartPran = 0, EndPran = 0 });

            return (batches, totalRecords);
        }

        /// <summary>
        /// Builds in-memory batch windows and per-batch PRAN lists from one ordered eligible list.
        /// Avoids N extra SQL round-trips (helper range scans + per-batch PRAN fetches) before dataset loads.
        /// </summary>
        public static (List<BatchRange> Batches, List<IReadOnlyCollection<long>> BatchPranSets, int TotalRecords)
            CreateBatchPlanFromOrderedPrans(IReadOnlyList<long> orderedPrans, int batchSize)
        {
            var batches = new List<BatchRange>();
            var batchPranSets = new List<IReadOnlyCollection<long>>();
            if (orderedPrans == null || orderedPrans.Count == 0)
                return (batches, batchPranSets, 0);

            var sets = BuildBatchPranSets(orderedPrans, batchSize);
            foreach (var chunk in sets)
            {
                batchPranSets.Add(chunk);
                var min = chunk.Min();
                var max = chunk.Max();
                batches.Add(new BatchRange { StartPran = min, EndPran = max });
            }

            return (batches, batchPranSets, orderedPrans.Count);
        }

        public static SystemDataSet SliceDatasetByPrans(SystemDataSet source, IReadOnlyCollection<long> selectedPrans)
        {
            if (source == null)
                throw new ArgumentNullException(nameof(source));

            var sliced = source.Clone();
            if (selectedPrans == null || selectedPrans.Count == 0)
                return sliced;

            var pranSet = new HashSet<long>(selectedPrans.Where(pran => pran > 0));
            foreach (DataTable sourceTable in source.Tables)
            {
                if (!sliced.Tables.Contains(sourceTable.TableName))
                    continue;

                var targetTable = sliced.Tables[sourceTable.TableName];
                var pranColumn = ResolvePranColumn(sourceTable, pranSet);
                if (pranColumn == null)
                {
                    foreach (DataRow row in sourceTable.Rows)
                        targetTable.ImportRow(row);

                    continue;
                }

                foreach (DataRow row in sourceTable.Rows)
                {
                    var pran = NormalizePran(row[pranColumn]);
                    if (pran.HasValue && pranSet.Contains(pran.Value))
                        targetTable.ImportRow(row);
                }
            }

            return sliced;
        }

        private static string FindColumn(DataTable table, params string[] names)
        {
            if (table == null || names == null || names.Length == 0)
                return null;

            foreach (var name in names)
            {
                if (string.IsNullOrWhiteSpace(name))
                    continue;

                foreach (DataColumn column in table.Columns)
                {
                    if (string.Equals(column.ColumnName, name, StringComparison.OrdinalIgnoreCase))
                        return column.ColumnName;
                }
            }

            return null;
        }

        private static string ResolvePranColumn(
            DataTable table,
            IReadOnlyCollection<long> selectedPrans = null)
        {
            if (table != null && Tier2IdKeyedSatelliteTables.Contains(table.TableName))
            {
                var idColumn = FindColumn(table, "Id", "ID");
                if (!string.IsNullOrWhiteSpace(idColumn) &&
                    LooksLikePranColumn(table, idColumn, selectedPrans))
                {
                    return idColumn;
                }
            }

            return FindPranColumn(table, selectedPrans, fallbackCandidates: new[] { "Id", "ID" });
        }

        private static string FindPranColumn(
            DataTable table,
            IReadOnlyCollection<long> selectedPrans = null,
            string[] fallbackCandidates = null)
        {
            // Prefer explicit PRAN-named columns when they actually hold PRAN values (not empty schema placeholders).
            var explicitColumn = FindColumn(table, "PRAN", "PRAN_NO", "PRAN_NUMBER", "PRANNO", "PRANNO1", "PRAN_NUM", "PRANNO2");
            if (!string.IsNullOrWhiteSpace(explicitColumn) &&
                LooksLikePranColumn(table, explicitColumn, selectedPrans))
            {
                return explicitColumn;
            }

            // Optionally consider generic columns like Id/ID only if they appear to contain PRAN values.
            if (fallbackCandidates == null || fallbackCandidates.Length == 0)
                return null;

            foreach (var candidate in fallbackCandidates)
            {
                var col = FindColumn(table, candidate);
                if (string.IsNullOrWhiteSpace(col))
                    continue;

                if (LooksLikePranColumn(table, col, selectedPrans))
                    return col;
            }

            return null;
        }

        private static bool LooksLikePranColumn(DataTable table, string columnName, IReadOnlyCollection<long> selectedPrans)
        {
            if (table == null || string.IsNullOrWhiteSpace(columnName) || !table.Columns.Contains(columnName))
                return false;

            // Sample a small number of rows to avoid scanning huge tables.
            // Heuristic: if values normalize to 12-digit-ish PRANs and (when provided) intersect the selected set, treat it as PRAN.
            var maxSamples = Math.Min(60, table.Rows.Count);
            var parsed = 0;
            var matchesSelected = 0;
            var selectedSet = selectedPrans == null ? null : new HashSet<long>(selectedPrans.Where(p => p > 0));

            for (var i = 0; i < maxSamples; i++)
            {
                var value = table.Rows[i][columnName];
                var pran = NormalizePran(value);
                if (!pran.HasValue || pran.Value <= 0)
                    continue;

                parsed++;

                // PRANs in this system are typically 12 digits. If it doesn't look like that, deprioritize.
                var digits = pran.Value.ToString().Length;
                if (digits < 10 || digits > 16)
                    continue;

                if (selectedSet != null && selectedSet.Contains(pran.Value))
                    matchesSelected++;
            }

            if (parsed == 0)
                return false;

            // If we have a selected set, prefer an explicit intersection but do not hard-fail when the
            // first sampled rows happen to belong to a different PRAN slice (common in broad min/max loads).
            // Fall back to the same PRAN-shape threshold used without selectedSet.
            if (selectedSet != null)
                return matchesSelected > 0 || parsed >= Math.Min(5, maxSamples);

            // Otherwise, accept if we parsed enough plausible PRAN-ish values.
            return parsed >= Math.Min(5, maxSamples);
        }

        private static long? NormalizePran(object value)
        {
            if (value == null || value == DBNull.Value)
                return null;

            if (value is long l)
                return l > 0 ? l : (long?)null;
            if (value is int i)
                return i > 0 ? i : (long?)null;
            if (value is short s)
                return s > 0 ? s : (long?)null;
            if (value is decimal dec)
                return dec > 0 ? Convert.ToInt64(dec) : (long?)null;
            if (value is double d)
                return d > 0 ? Convert.ToInt64(d) : (long?)null;
            if (value is float f)
                return f > 0 ? Convert.ToInt64(f) : (long?)null;

            var text = Convert.ToString(value, CultureInfo.InvariantCulture);
            if (string.IsNullOrWhiteSpace(text))
                return null;

            text = text.Trim();
            if (long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) && parsed > 0)
                return parsed;

            if (decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsedDecimal))
            {
                var rounded = Convert.ToInt64(parsedDecimal);
                if (rounded > 0)
                    return rounded;
            }

            return null;
        }

        /// <summary>
        /// Sorts <c>ReportQuery</c> by global <c>ROW</c> and rebuilds <c>RW</c> as <c>{ROW} / {DDO} / {PAO}</c>.
        /// </summary>
        public static void EnsureReportQueryGlobalSortFields(SystemDataSet ds)
        {
            if (ds == null || !ds.Tables.Contains("ReportQuery"))
                return;

            var table = ds.Tables["ReportQuery"];
            ReorderReportQueryByGlobalRow(table);

            var rowColumn = FindColumn(table, "ROW", "Row", "ROW_NO", "RN");
            var rwColumn = FindColumn(table, "RW", "Rw");
            if (string.IsNullOrWhiteSpace(rowColumn) || string.IsNullOrWhiteSpace(rwColumn))
                return;

            var ddoColumn = FindColumn(table, "DDO_REG_NO", "DDO Reg No");
            var paoColumn = FindColumn(table, "PAO_REG_NO", "PAO Reg. No");

            foreach (DataRow row in table.Rows)
            {
                if (row.RowState == DataRowState.Deleted)
                    continue;

                var rowNo = FormatRwRowToken(row[rowColumn]);
                var ddo = ddoColumn == null ? string.Empty : NormalizeRwPart(row[ddoColumn]);
                var pao = paoColumn == null ? string.Empty : NormalizeRwPart(row[paoColumn]);
                row[rwColumn] = string.IsNullOrWhiteSpace(rowNo)
                    ? (object)DBNull.Value
                    : rowNo + " / " + ddo + " / " + pao;
            }
        }

        private static string FormatRwRowToken(object value)
        {
            var rowNo = GetGlobalRowNumber(value);
            return rowNo < long.MaxValue ? rowNo.ToString(CultureInfo.InvariantCulture) : string.Empty;
        }

        private static string NormalizeRwPart(object value)
        {
            if (value == null || value == DBNull.Value)
                return string.Empty;

            return value.ToString()?.Trim() ?? string.Empty;
        }
    }
}
