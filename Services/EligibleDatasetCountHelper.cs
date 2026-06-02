using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.Data;

namespace NSDL_Protean_DNF.Services
{
    internal static class EligibleDatasetCountHelper
    {
        private const int DefaultSelectorImportLimit = 200;
        private const int SelectorCountTimeoutSeconds = 4;

        public static IReadOnlyDictionary<long, int> LoadCountsByImportId(
            SqlConnection connection,
            int tierNo,
            string category,
            Action<string> logWarning = null)
        {
            var result = new Dictionary<long, int>();
            if (connection == null || tierNo <= 0 || string.IsNullOrWhiteSpace(category))
                return result;

            var normalizedCategory = category.Trim().ToUpperInvariant();

            try
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandTimeout = SelectorCountTimeoutSeconds;
                cmd.CommandText = @"
EXEC dbo.usp_GetStateSelectorCounts
    @TierNo,
    @Category,
    @MaxImports;";
                cmd.Parameters.Add("@TierNo", SqlDbType.Int).Value = tierNo;
                cmd.Parameters.Add("@Category", SqlDbType.VarChar, 20).Value = normalizedCategory;
                cmd.Parameters.Add("@MaxImports", SqlDbType.Int).Value = DefaultSelectorImportLimit;

                using var rdr = cmd.ExecuteReader();
                while (rdr.Read())
                {
                    if (rdr.IsDBNull(0))
                        continue;

                    var importId = rdr.GetInt64(0);
                    var count = rdr.IsDBNull(1) ? 0 : rdr.GetInt32(1);
                    if (importId > 0)
                        result[importId] = Math.Max(0, count);
                }
            }
            catch (Exception ex)
            {
                logWarning?.Invoke(
                    $"Eligible count pre-load failed for Tier={tierNo}, Category='{normalizedCategory}'. {ex.Message}");
            }

            return result;
        }
    }
}
