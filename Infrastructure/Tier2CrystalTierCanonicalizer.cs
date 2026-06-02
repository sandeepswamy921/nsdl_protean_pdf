using System;
using System.Data;
using System.Globalization;

namespace NSDL_Protean_DNF.Infrastructure
{
    using SystemDataSet = global::System.Data.DataSet;

    /// <summary>
    /// Crystal Tier-2 reports link on <c>T_STR</c> = <c>T1</c>/<c>T2</c>. Source data may use
    /// "Tier 2", "2", "TIER II", etc. — satellites must match <see cref="ReportQuery"/> exactly.
    /// </summary>
    internal static class Tier2CrystalTierCanonicalizer
    {
        private static readonly string[] TierSuffixes = { "T1", "T2", "T3", "T4" };

        public static void CanonicalizeDataSet(SystemDataSet ds)
        {
            if (ds == null)
                return;

            foreach (DataTable table in ds.Tables)
            {
                CanonicalizeTable(table);
            }
        }

        public static void CanonicalizeTable(DataTable table)
        {
            if (table == null)
                return;

            var tStrColumn = FindColumn(table, "T_STR", "DATA_TIER");
            var tColumn = FindColumn(table, "T", "DATA_TIER");
            var sidColumn = FindColumn(table, "SId", "SID");
            var sidStrColumn = FindColumn(table, "SId_STR", "SID_STR");
            var idColumn = FindColumn(table, "Id", "ID", "PRAN");

            if (tStrColumn == null && tColumn == null && sidStrColumn == null)
                return;

            foreach (DataRow row in table.Rows)
            {
                var tier = ResolveCanonicalTier(row, tStrColumn, tColumn, sidStrColumn, sidColumn);
                if (string.IsNullOrWhiteSpace(tier))
                    continue;

                if (tStrColumn != null)
                    row[tStrColumn] = tier;

                if (tColumn != null)
                {
                    var numericTier = string.Equals(tier, "T1", StringComparison.OrdinalIgnoreCase) ? 1 : 2;
                    var col = table.Columns[tColumn];
                    if (col.DataType == typeof(int) || col.DataType == typeof(long))
                        row[tColumn] = numericTier;
                    else
                        row[tColumn] = tier;
                }

                if (sidStrColumn == null && sidColumn == null)
                    continue;

                var baseKey = StripTierSuffix(
                    sidStrColumn == null ? null : NormalizeString(row[sidStrColumn]),
                    sidColumn == null ? null : NormalizeString(row[sidColumn]));

                if (string.IsNullOrWhiteSpace(baseKey) && idColumn != null)
                {
                    var pran = NormalizePran(row[idColumn]);
                    if (pran.HasValue)
                        baseKey = pran.Value.ToString(CultureInfo.InvariantCulture);
                }

                if (string.IsNullOrWhiteSpace(baseKey))
                    continue;

                var qualified = baseKey + tier;
                if (sidStrColumn != null)
                    row[sidStrColumn] = qualified;
                if (sidColumn != null)
                    row[sidColumn] = qualified;
            }
        }

        public static string CanonicalizeTier(object value)
        {
            if (value == null || value == DBNull.Value)
                return null;

            switch (value)
            {
                case int i:
                    return i == 1 ? "T1" : i == 2 ? "T2" : "T" + i;
                case long l:
                    return l == 1 ? "T1" : l == 2 ? "T2" : "T" + l;
                case decimal d:
                    var di = Convert.ToInt64(d, CultureInfo.InvariantCulture);
                    return di == 1 ? "T1" : di == 2 ? "T2" : "T" + di;
                case double db:
                    var dbi = Convert.ToInt64(db, CultureInfo.InvariantCulture);
                    return dbi == 1 ? "T1" : dbi == 2 ? "T2" : "T" + dbi;
            }

            var text = value.ToString()?.Trim();
            if (string.IsNullOrWhiteSpace(text))
                return null;

            var compact = text.ToUpperInvariant().Replace(" ", string.Empty).Replace("-", string.Empty);

            if (compact is "T1" or "1" or "TIER1" or "TIERI" or "ONE")
                return "T1";
            if (compact is "T2" or "2" or "TIER2" or "TIERII" or "TWO")
                return "T2";

            if (compact.EndsWith("T1", StringComparison.Ordinal) || compact.Contains("TIER1"))
                return "T1";
            if (compact.EndsWith("T2", StringComparison.Ordinal) || compact.Contains("TIER2"))
                return "T2";

            if (text.StartsWith("T", StringComparison.OrdinalIgnoreCase) && text.Length <= 3)
                return text.ToUpperInvariant();

            var fromSid = ExtractTierSuffix(text);
            return fromSid;
        }

        public static bool TiersEqual(string left, string right)
        {
            var a = CanonicalizeTier(left);
            var b = CanonicalizeTier(right);
            return !string.IsNullOrWhiteSpace(a) &&
                   !string.IsNullOrWhiteSpace(b) &&
                   string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        public static string ExtractTierSuffix(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;

            var trimmed = value.Trim();
            foreach (var suffix in TierSuffixes)
            {
                if (trimmed.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                    return suffix.ToUpperInvariant();
            }

            return null;
        }

        public static string StripTierSuffix(string sidStr, string sid)
        {
            var candidate = !string.IsNullOrWhiteSpace(sidStr) ? sidStr : sid;
            if (string.IsNullOrWhiteSpace(candidate))
                return null;

            foreach (var suffix in TierSuffixes)
            {
                if (candidate.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                    return candidate.Substring(0, candidate.Length - suffix.Length);
            }

            return candidate;
        }

        private static string ResolveCanonicalTier(
            DataRow row,
            string tStrColumn,
            string tColumn,
            string sidStrColumn,
            string sidColumn)
        {
            var tier = tStrColumn == null ? null : CanonicalizeTier(row[tStrColumn]);
            if (string.IsNullOrWhiteSpace(tier) && tColumn != null)
                tier = CanonicalizeTier(row[tColumn]);
            if (string.IsNullOrWhiteSpace(tier) && sidStrColumn != null)
                tier = ExtractTierSuffix(NormalizeString(row[sidStrColumn]));
            if (string.IsNullOrWhiteSpace(tier) && sidColumn != null)
                tier = ExtractTierSuffix(NormalizeString(row[sidColumn]));

            return tier;
        }

        private static string NormalizeString(object value)
        {
            if (value == null || value == DBNull.Value)
                return null;

            var text = value.ToString()?.Trim();
            return string.IsNullOrWhiteSpace(text) ? null : text;
        }

        private static long? NormalizePran(object value)
        {
            if (value == null || value == DBNull.Value)
                return null;

            if (value is long l)
                return l;
            if (value is int i)
                return i;

            return long.TryParse(value.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
                ? parsed
                : (long?)null;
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
                foreach (var name in candidates)
                {
                    if (string.Equals(column.ColumnName, name, StringComparison.OrdinalIgnoreCase))
                        return column.ColumnName;
                }
            }

            return null;
        }
    }
}
