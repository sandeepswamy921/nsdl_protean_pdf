using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;

namespace NSDL_Protean_DNF.Infrastructure
{
    using SystemDataSet = global::System.Data.DataSet;

    /// <summary>
    /// Removes placeholder scheme satellite rows and clears unused scheme tables so Crystal
    /// does not render empty SecondScheme/ThirdScheme/ForthScheme subreport bands (extra whitespace).
    /// Safe for State/Central Tier-2 subscriber, non-subscriber, and scheme exports.
    /// </summary>
    internal static class Tier2CrystalSchemeSuppressionHelper
    {
        private const string LogTag = nameof(Tier2CrystalSchemeSuppressionHelper);

        private static readonly string[] SchemeTableNames =
        {
            "FirstScheme", "SecondScheme", "ThirdScheme", "ForthScheme"
        };

        public static void Apply(SystemDataSet ds, string contextLogTag = null)
        {
            if (ds == null)
                return;

            PruneEmptySchemeRows(ds, contextLogTag);

            var tableCount = ComputeSubstantiveSchemeTableCount(ds);
            var layoutColumns = CountActiveSchemeLayoutColumns(ds);
            var metadataCt = GetMaxSchemeCountFromMetadata(ds);

            var effectiveCount = tableCount ?? layoutColumns ?? metadataCt;
            if (!effectiveCount.HasValue)
                return;

            if (layoutColumns.HasValue && layoutColumns.Value > 0)
            {
                // Horizontal SchemeLayout: do not keep ghost Second/Third/Forth tables that only carry names/CT.
                if (!tableCount.HasValue || tableCount.Value > layoutColumns.Value)
                    effectiveCount = layoutColumns.Value;
            }

            SuppressExtraSchemeTables(ds, effectiveCount.Value, contextLogTag);
            SyncSchemeLayoutSectionType(ds, effectiveCount.Value, layoutColumns);
            NormalizeSchemeTableCt(ds, effectiveCount.Value, contextLogTag);
        }

        private static void PruneEmptySchemeRows(SystemDataSet ds, string contextLogTag)
        {
            foreach (var tableName in SchemeTableNames)
            {
                if (!ds.Tables.Contains(tableName))
                    continue;

                var table = ds.Tables[tableName];
                var rowsToRemove = table.Rows
                    .Cast<DataRow>()
                    .Where(IsEmptySchemeRow)
                    .ToList();

                if (rowsToRemove.Count == 0)
                    continue;

                foreach (var row in rowsToRemove)
                    table.Rows.Remove(row);

                table.AcceptChanges();
                LogHelper.LogInfo(
                    contextLogTag ?? LogTag,
                    $"Scheme suppression removed {rowsToRemove.Count} empty row(s) from '{tableName}'.");
            }
        }

        /// <summary>
        /// Scheme name without units/NAV/contribution is still a placeholder (common on T2 non-subscriber SQL).
        /// </summary>
        private static bool IsEmptySchemeRow(DataRow row)
        {
            if (row?.Table == null)
                return true;

            return !HasSubstantiveSchemeFinancials(row);
        }

        private static bool HasSubstantiveSchemeFinancials(DataRow row)
        {
            var numericCandidates = new[]
            {
                "TotalContribution",
                "TotalUnits",
                "NAV",
                "HoldingValue",
                "Interest",
                "Allocation",
                "ALLOCATION"
            };

            foreach (var candidate in numericCandidates)
            {
                var column = FindColumn(row.Table, candidate);
                if (column != null && HasNonZeroValue(row[column]))
                    return true;
            }

            return false;
        }

        private static int? ComputeSubstantiveSchemeTableCount(SystemDataSet ds)
        {
            var maxIndex = 0;
            for (var index = 0; index < SchemeTableNames.Length; index++)
            {
                var tableName = SchemeTableNames[index];
                if (!ds.Tables.Contains(tableName))
                    continue;

                var table = ds.Tables[tableName];
                var hasRows = table.Rows.Cast<DataRow>().Any(row => HasSubstantiveSchemeFinancials(row));
                if (hasRows)
                    maxIndex = index + 1;
            }

            return maxIndex > 0 ? maxIndex : (int?)null;
        }

        private static int? CountActiveSchemeLayoutColumns(SystemDataSet ds)
        {
            if (ds == null || !ds.Tables.Contains("SchemeLayout"))
                return null;

            var maxColumns = 0;
            foreach (DataRow row in ds.Tables["SchemeLayout"].Rows)
            {
                var columns = CountActiveLayoutColumnsOnRow(row);
                if (columns > maxColumns)
                    maxColumns = columns;
            }

            return maxColumns > 0 ? maxColumns : (int?)null;
        }

        private static int CountActiveLayoutColumnsOnRow(DataRow row)
        {
            if (row?.Table == null)
                return 0;

            var count = 0;
            if (HasActiveLayoutSlot(row, "Scheme1", "Units1", "NAV1", "Contribution1"))
                count++;
            if (HasActiveLayoutSlot(row, "Scheme2", "Units2", "NAV2", "Contribution2"))
                count++;
            if (HasActiveLayoutSlot(row, "Scheme3", "Units3", "NAV3", "Contribution3"))
                count++;

            if (count > 0)
                return count;

            var ctColumn = FindColumn(row.Table, "CT", "SECTION_TYPE");
            if (ctColumn != null && TryGetPositiveInt(row[ctColumn], out var ct))
                return ct;

            return 0;
        }

        private static bool HasActiveLayoutSlot(
            DataRow row,
            string schemeColumn,
            string unitsColumn,
            string navColumn,
            string contributionColumn)
        {
            var table = row.Table;
            var schemeCol = FindColumn(table, schemeColumn);
            if (schemeCol != null && HasValue(row[schemeCol]))
            {
                var unitsCol = FindColumn(table, unitsColumn);
                if (unitsCol != null && HasNonZeroValue(row[unitsCol]))
                    return true;

                var navCol = FindColumn(table, navColumn);
                if (navCol != null && HasNonZeroValue(row[navCol]))
                    return true;

                var contribCol = FindColumn(table, contributionColumn);
                if (contribCol != null && HasNonZeroValue(row[contribCol]))
                    return true;
            }

            return false;
        }

        private static int? GetMaxSchemeCountFromMetadata(SystemDataSet ds)
        {
            var max = 0;
            foreach (var tableName in SchemeTableNames)
            {
                if (!ds.Tables.Contains(tableName))
                    continue;

                var table = ds.Tables[tableName];
                var column = FindColumn(table, "CT", "SCHEME_COUNT", "SCHEMECOUNT", "SCHEME_NO");
                if (column == null)
                    continue;

                foreach (DataRow row in table.Rows)
                {
                    if (TryGetPositiveInt(row[column], out var value) && value > max)
                        max = value;
                }
            }

            return max > 0 ? max : (int?)null;
        }

        private static void SuppressExtraSchemeTables(SystemDataSet ds, int schemeCount, string contextLogTag)
        {
            if (schemeCount <= 0)
                return;

            for (var index = 0; index < SchemeTableNames.Length; index++)
            {
                if (index < schemeCount)
                    continue;

                var tableName = SchemeTableNames[index];
                if (!ds.Tables.Contains(tableName))
                    continue;

                ds.Tables[tableName].Clear();
                ds.Tables[tableName].AcceptChanges();
                LogHelper.LogInfo(
                    contextLogTag ?? LogTag,
                    $"Scheme suppression cleared '{tableName}' because effective schemeCount={schemeCount}.");
            }
        }

        private static void SyncSchemeLayoutSectionType(SystemDataSet ds, int effectiveCount, int? layoutColumns)
        {
            if (!ds.Tables.Contains("SchemeLayout"))
                return;

            var target = layoutColumns ?? effectiveCount;
            if (target <= 0)
                return;

            var table = ds.Tables["SchemeLayout"];
            var ctColumn = FindColumn(table, "CT");
            var sectionColumn = FindColumn(table, "SECTION_TYPE");
            if (ctColumn == null && sectionColumn == null)
                return;

            foreach (DataRow row in table.Rows)
            {
                var activeColumns = CountActiveLayoutColumnsOnRow(row);
                var resolved = activeColumns > 0 ? activeColumns : target;

                if (ctColumn != null)
                    row[ctColumn] = resolved;
                if (sectionColumn != null)
                    row[sectionColumn] = resolved;

                ClearUnusedSchemeLayoutSlots(row, resolved);
            }

            table.AcceptChanges();
        }

        private static void ClearUnusedSchemeLayoutSlots(DataRow row, int activeColumns)
        {
            if (activeColumns >= 3)
                return;

            ClearLayoutSlot(row, 3);
            if (activeColumns >= 2)
                return;

            ClearLayoutSlot(row, 2);
            if (activeColumns >= 1)
                return;

            ClearLayoutSlot(row, 1);
        }

        private static void ClearLayoutSlot(DataRow row, int slot)
        {
            var table = row.Table;
            var scheme = FindColumn(table, "Scheme" + slot);
            var units = FindColumn(table, "Units" + slot);
            var nav = FindColumn(table, "NAV" + slot);
            var contribution = FindColumn(table, "Contribution" + slot);

            if (scheme != null)
                row[scheme] = DBNull.Value;
            if (units != null)
                row[units] = DBNull.Value;
            if (nav != null)
                row[nav] = DBNull.Value;
            if (contribution != null)
                row[contribution] = DBNull.Value;
        }

        private static void NormalizeSchemeTableCt(SystemDataSet ds, int effectiveCount, string contextLogTag)
        {
            var countsByGroup = BuildSchemeCountsByGroup(ds);
            var updated = 0;
            foreach (var tableName in SchemeTableNames)
            {
                if (!ds.Tables.Contains(tableName))
                    continue;

                var table = ds.Tables[tableName];
                var ctColumn = FindColumn(table, "CT", "SCHEME_COUNT", "SCHEMECOUNT", "SCHEME_NO");
                if (ctColumn == null)
                    continue;

                foreach (DataRow row in table.Rows)
                {
                    var targetCount = effectiveCount;
                    if (TryGetSchemeGroupKey(row, out var key) &&
                        countsByGroup.TryGetValue(key, out var groupCount) &&
                        groupCount > 0)
                    {
                        targetCount = groupCount;
                    }

                    if (TryGetPositiveInt(row[ctColumn], out var current) && current == targetCount)
                        continue;

                    row[ctColumn] = targetCount;
                    updated++;
                }
            }

            if (updated > 0)
            {
                LogHelper.LogInfo(
                    contextLogTag ?? LogTag,
                    $"Normalized CT on {updated} scheme row(s) after suppression.");
            }
        }

        private static Dictionary<SchemeGroupKey, int> BuildSchemeCountsByGroup(SystemDataSet ds)
        {
            var result = new Dictionary<SchemeGroupKey, int>();
            if (ds == null)
                return result;

            if (ds.Tables.Contains("SchemeLayout"))
            {
                foreach (DataRow row in ds.Tables["SchemeLayout"].Rows)
                {
                    if (!TryGetSchemeGroupKey(row, out var key))
                        continue;

                    var count = CountActiveLayoutColumnsOnRow(row);
                    if (count > 0 && (!result.TryGetValue(key, out var existing) || count > existing))
                        result[key] = count;
                }
            }

            for (var index = 0; index < SchemeTableNames.Length; index++)
            {
                var tableName = SchemeTableNames[index];
                if (!ds.Tables.Contains(tableName))
                    continue;

                var table = ds.Tables[tableName];
                foreach (DataRow row in table.Rows)
                {
                    if (!TryGetSchemeGroupKey(row, out var key) ||
                        !HasSubstantiveSchemeFinancials(row))
                    {
                        continue;
                    }

                    var count = index + 1;
                    if (!result.TryGetValue(key, out var existing) || count > existing)
                        result[key] = count;
                }
            }

            return result;
        }

        private static bool TryGetSchemeGroupKey(DataRow row, out SchemeGroupKey key)
        {
            key = default(SchemeGroupKey);
            if (row?.Table == null)
                return false;

            var pranColumn = FindColumn(row.Table, "Id", "ID", "PRAN", "PRAN_NO", "PRAN_NUMBER");
            if (pranColumn == null || !TryGetPositiveLong(row[pranColumn], out var pran))
                return false;

            var discriminator = GetNormalizedString(row, "SID", "ReportQuery.SID", "REPORTQUERY_SID", "ReportSID", "T_STR", "DATA_TIER", "T");
            key = new SchemeGroupKey(pran, discriminator);
            return true;
        }

        private static string GetNormalizedString(DataRow row, params string[] candidates)
        {
            var column = FindColumn(row.Table, candidates);
            if (column == null || row[column] == null || row[column] == DBNull.Value)
                return string.Empty;

            var text = Convert.ToString(row[column], CultureInfo.InvariantCulture)?.Trim();
            return string.IsNullOrWhiteSpace(text) ? string.Empty : text.ToUpperInvariant();
        }

        private struct SchemeGroupKey : IEquatable<SchemeGroupKey>
        {
            private readonly long _pran;
            private readonly string _discriminator;

            public SchemeGroupKey(long pran, string discriminator)
            {
                _pran = pran;
                _discriminator = discriminator ?? string.Empty;
            }

            public bool Equals(SchemeGroupKey other)
            {
                return _pran == other._pran &&
                       string.Equals(_discriminator, other._discriminator, StringComparison.Ordinal);
            }

            public override bool Equals(object obj)
            {
                return obj is SchemeGroupKey other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    return (_pran.GetHashCode() * 397) ^ _discriminator.GetHashCode();
                }
            }
        }

        private static string FindColumn(DataTable table, params string[] candidates)
        {
            if (table == null)
                return null;

            foreach (var candidate in candidates)
            {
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

        private static bool HasValue(object value)
        {
            if (value == null || value == DBNull.Value)
                return false;

            var text = value.ToString()?.Trim();
            return !string.IsNullOrWhiteSpace(text);
        }

        private static bool HasNonZeroValue(object value)
        {
            if (value == null || value == DBNull.Value)
                return false;

            switch (value)
            {
                case int i:
                    return i != 0;
                case long l:
                    return l != 0;
                case decimal d:
                    return d != 0;
                case double db:
                    return Math.Abs(db) > 0.0000001d;
                case float f:
                    return Math.Abs(f) > 0.0000001f;
                case string s:
                    if (string.IsNullOrWhiteSpace(s))
                        return false;

                    if (decimal.TryParse(
                        s.Replace(",", string.Empty),
                        NumberStyles.Any,
                        CultureInfo.InvariantCulture,
                        out var parsed))
                        return parsed != 0;

                    return true;
                default:
                    return true;
            }
        }

        private static bool TryGetPositiveInt(object value, out int result)
        {
            result = 0;
            if (value == null || value == DBNull.Value)
                return false;

            switch (value)
            {
                case int i:
                    result = i;
                    return result > 0;
                case long l when l > 0 && l <= int.MaxValue:
                    result = (int)l;
                    return true;
                case decimal d:
                    result = (int)Math.Truncate(d);
                    return result > 0;
                case double db:
                    result = (int)Math.Truncate(db);
                    return result > 0;
                case float f:
                    result = (int)Math.Truncate(f);
                    return result > 0;
                case string s:
                    if (decimal.TryParse(
                        s.Replace(",", string.Empty),
                        NumberStyles.Any,
                        CultureInfo.InvariantCulture,
                        out var parsed))
                    {
                        result = (int)Math.Truncate(parsed);
                        return result > 0;
                    }

                    return false;
                default:
                    return false;
            }
        }

        private static bool TryGetPositiveLong(object value, out long result)
        {
            result = 0;
            if (value == null || value == DBNull.Value)
                return false;

            switch (value)
            {
                case long l:
                    result = l;
                    return result > 0;
                case int i:
                    result = i;
                    return result > 0;
                case decimal d:
                    result = (long)Math.Truncate(d);
                    return result > 0;
                case double db:
                    result = (long)Math.Truncate(db);
                    return result > 0;
                case float f:
                    result = (long)Math.Truncate(f);
                    return result > 0;
                case string s:
                    if (decimal.TryParse(
                        s.Replace(",", string.Empty),
                        NumberStyles.Any,
                        CultureInfo.InvariantCulture,
                        out var parsed))
                    {
                        result = (long)Math.Truncate(parsed);
                        return result > 0;
                    }

                    return false;
                default:
                    return false;
            }
        }
    }
}
