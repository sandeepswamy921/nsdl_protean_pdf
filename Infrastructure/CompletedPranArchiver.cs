using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;

namespace NSDL_Protean_DNF.Infrastructure
{
    using SystemDataSet = global::System.Data.DataSet;

    public static class CompletedPranArchiver
    {
        public static IReadOnlyCollection<long> ExtractPrans(SystemDataSet dataSet)
        {
            var prans = new HashSet<long>();
            if (dataSet == null)
                return prans.ToList();

            foreach (DataTable table in dataSet.Tables)
            {
                var pranColumn = ResolvePranColumn(table);
                if (string.IsNullOrWhiteSpace(pranColumn))
                    continue;

                foreach (DataRow row in table.Rows)
                {
                    if (TryParsePran(row[pranColumn], out var pran) && pran > 0)
                        prans.Add(pran);
                }
            }

            return prans.ToList();
        }

        public static void ArchiveCompletedPrans(long importId, IEnumerable<long> prans, bool useProtean, string logTag)
        {
            var tag = string.IsNullOrWhiteSpace(logTag) ? nameof(CompletedPranArchiver) : logTag;
            var count = (prans ?? Enumerable.Empty<long>())
                .Where(value => value > 0)
                .Distinct()
                .Count();

            if (count == 0)
                return;

            LogHelper.LogInfo(
                tag,
                $"ArchiveCompletedPrans skipped (archiving disabled). ImportId={importId}, Prans={count}, UseProtean={useProtean}.");
        }

        public static void RestoreCompletedPransForImport(long importId, bool useProtean, string logTag)
        {
            if (importId <= 0)
                return;

            var tag = string.IsNullOrWhiteSpace(logTag) ? nameof(CompletedPranArchiver) : logTag;
            LogHelper.LogInfo(
                tag,
                $"RestoreCompletedPransForImport skipped (archiving disabled). ImportId={importId}, UseProtean={useProtean}.");
        }

        private static string ResolvePranColumn(DataTable table)
        {
            if (table == null)
                return null;

            foreach (var candidate in new[] { "PRAN", "Pran", "Id", "ID" })
            {
                if (table.Columns.Contains(candidate))
                    return candidate;
            }

            return null;
        }

        private static bool TryParsePran(object value, out long pran)
        {
            pran = 0;
            if (value == null || value == DBNull.Value)
                return false;

            var text = Convert.ToString(value, CultureInfo.InvariantCulture);
            if (string.IsNullOrWhiteSpace(text))
                return false;

            if (long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out pran))
                return true;

            if (decimal.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out var decimalValue))
            {
                pran = Convert.ToInt64(decimal.Truncate(decimalValue));
                return true;
            }

            return false;
        }
    }
}
