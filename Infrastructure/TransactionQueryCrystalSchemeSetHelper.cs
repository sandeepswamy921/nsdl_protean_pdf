using System;
using System.Data;
using System.Globalization;

namespace NSDL_Protean_DNF.Infrastructure
{
    /// <summary>
    /// Crystal TransactionQuery table split: group by scheme-set fingerprint (PFM / scheme names),
    /// not only STATE/CENTRAL keywords. GovSuffix (1=Central, 2=State, 3=other) still drives ST counts.
    /// </summary>
    internal static class TransactionQueryCrystalSchemeSetHelper
    {
        public static string ResolveSchemeSetKey(DataRow row, string headingColumn)
        {
            if (row?.Table == null)
                return string.Empty;

            return ExtractPfmKeyFromRow(row, headingColumn);
        }

        /// <summary>Matches dbo.fn_TransactionQueryPfmKey (strip NPS TRUST prefix and SCHEME suffix).</summary>
        public static string ExtractPfmKey(string schemeName)
        {
            if (string.IsNullOrWhiteSpace(schemeName))
                return string.Empty;

            var s = schemeName.Trim().ToUpperInvariant();

            const string acMarker = " A/C ";
            var ac = s.IndexOf(acMarker, StringComparison.OrdinalIgnoreCase);
            if (ac >= 0 && s.StartsWith("NPS TRUST", StringComparison.OrdinalIgnoreCase))
                s = s.Substring(ac + acMarker.Length).Trim();

            const string schemeMarker = " SCHEME ";
            var sch = s.IndexOf(schemeMarker, StringComparison.Ordinal);
            if (sch > 0)
                s = s.Substring(0, sch).Trim();

            return s;
        }

        private static string ExtractPfmKeyFromRow(DataRow row, string headingColumn)
        {
            var includeAllNames = IsOpeningBalanceRow(row, headingColumn) || IsClosingBalanceRow(row, headingColumn);

            for (var slot = 1; slot <= 3; slot++)
            {
                if (!includeAllNames && !HasTransactionSlotActivity(row, slot, includeSchemeName: false))
                    continue;

                var name = GetTransactionSchemeName(row, slot);
                var pfm = ExtractPfmKey(name);
                if (!string.IsNullOrWhiteSpace(pfm))
                    return pfm;
            }

            return ExtractPfmKey(ResolveActiveSchemeName(row));
        }

        public static int ResolveGovSuffix(DataRow row, string headingColumn)
        {
            if (row?.Table == null)
                return 3;

            if (IsOpeningBalanceRow(row, headingColumn) || IsClosingBalanceRow(row, headingColumn))
                return ResolveOpeningBalanceGovSuffix(row);

            var activeSlot = DetectActiveTransactionSchemeSlot(row);
            if (activeSlot > 0)
                return ClassifySchemeNameToGovSuffix(GetTransactionSchemeName(row, activeSlot));

            return 3;
        }

        public static int GetCrystalTableSortPriority(int govSuffix) =>
            govSuffix switch
            {
                1 => 0,
                3 => 1,
                2 => 2,
                _ => 3
            };

        private static string ResolveActiveSchemeName(DataRow row)
        {
            if (row?.Table == null)
                return string.Empty;

            for (var slot = 3; slot >= 1; slot--)
            {
                if (HasTransactionSlotActivity(row, slot, includeSchemeName: false))
                    return GetTransactionSchemeName(row, slot);
            }

            for (var slot = 3; slot >= 1; slot--)
            {
                if (HasTransactionSlotActivity(row, slot, includeSchemeName: true))
                    return GetTransactionSchemeName(row, slot);
            }

            return string.Empty;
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

            for (var slot = 1; slot <= 3; slot++)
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

        private static bool HasValue(object value)
        {
            if (value == null || value == DBNull.Value)
                return false;

            if (value is string s)
                return !string.IsNullOrWhiteSpace(s);

            return true;
        }
    }
}
