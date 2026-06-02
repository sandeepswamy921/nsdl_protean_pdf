using Microsoft.Data.SqlClient;
using NSDL_Protean_DNF.Infrastructure;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data;
using System.Linq;

namespace NSDL_Protean_DNF.Services
{
    public enum StateTier2SortCategory
    {
        Subscriber,
        NonSubscriber,
        Scheme
    }

    /// <summary>
    /// Keeps dbo.State_GlobalSortIndex Tier-2 rows aligned with category universes (pincode, then PRAN).
    /// </summary>
    public static class StateTier2GlobalSortHelper
    {
        private const int SortIndexCommandTimeoutSeconds = 0;

        private static readonly ConcurrentDictionary<string, object> SortIndexEnsureLocks =
            new ConcurrentDictionary<string, object>(StringComparer.Ordinal);
        private static readonly ConcurrentDictionary<string, byte> FreshSortIndexKeys =
            new ConcurrentDictionary<string, byte>(StringComparer.Ordinal);

        public static void EnsureSortIndexFresh(long importId, StateTier2SortCategory category)
        {
            if (importId <= 0)
                return;

            var lockKey = $"{importId}\0{(int)category}";
            if (FreshSortIndexKeys.ContainsKey(lockKey))
                return;

            var gate = SortIndexEnsureLocks.GetOrAdd(lockKey, _ => new object());
            lock (gate)
            {
                if (FreshSortIndexKeys.ContainsKey(lockKey))
                    return;

                var (universeSql, indexCategory, buildProc) = ResolveCategory(category);

                using var cn = Db.OpenProtean();
                long universeCount;
                using (var cmd = new SqlCommand(universeSql, cn) { CommandTimeout = SortIndexCommandTimeoutSeconds })
                {
                    cmd.Parameters.Add("@ImportId", SqlDbType.BigInt).Value = importId;
                    var o = cmd.ExecuteScalar();
                    universeCount = o == null || o == DBNull.Value ? 0 : Convert.ToInt64(o);
                }

                long indexCount;
                using (var cmd = new SqlCommand(@"
SELECT COUNT_BIG(1)
FROM dbo.State_GlobalSortIndex
WHERE ImportId = @ImportId AND TierNo = 2 AND Category = @Category", cn))
                {
                    cmd.CommandTimeout = SortIndexCommandTimeoutSeconds;
                    cmd.Parameters.Add("@ImportId", SqlDbType.BigInt).Value = importId;
                    cmd.Parameters.Add("@Category", SqlDbType.NVarChar, 32).Value = indexCategory;
                    var o = cmd.ExecuteScalar();
                    indexCount = o == null || o == DBNull.Value ? 0 : Convert.ToInt64(o);
                }

                if (universeCount == indexCount)
                {
                    FreshSortIndexKeys[lockKey] = 1;
                    return;
                }

                var resolvedBuild = ResolveProcedureName(cn, buildProc);
                if (string.IsNullOrWhiteSpace(resolvedBuild))
                    throw new InvalidOperationException(
                        $"Sort index is out of date for ImportId={importId}, Category={indexCategory}, but build procedure '{buildProc}' was not found.");

                using (var cmd = new SqlCommand(resolvedBuild, cn)
                {
                    CommandType = CommandType.StoredProcedure,
                    CommandTimeout = SortIndexCommandTimeoutSeconds
                })
                {
                    cmd.Parameters.Add("@ImportId", SqlDbType.BigInt).Value = importId;
                    cmd.ExecuteNonQuery();
                }

                InvalidateTier2EligiblePransCache(importId, category);
                FreshSortIndexKeys[lockKey] = 1;
            }
        }

        private static void InvalidateTier2EligiblePransCache(long importId, StateTier2SortCategory category)
        {
            switch (category)
            {
                case StateTier2SortCategory.Subscriber:
                    StateTier2SubscribersCrystalService.InvalidateEligiblePransCache(importId);
                    break;
                case StateTier2SortCategory.NonSubscriber:
                    StateTier2NonSubscribersCrystalService.InvalidateEligiblePransCache(importId);
                    break;
                case StateTier2SortCategory.Scheme:
                    StateTier2SchemeCrystalService.InvalidateEligiblePransCache(importId);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(category));
            }
        }

        /// <summary>
        /// Tier-2 eligible PRAN count from <see cref="State_GlobalSortIndex"/> after refresh (authoritative for State export).
        /// </summary>
        public static int GetTier2SortIndexPranCount(long importId, StateTier2SortCategory category)
        {
            if (importId <= 0)
                return 0;

            EnsureSortIndexFresh(importId, category);
            var (_, indexCategory, _) = ResolveCategory(category);

            using var cn = Db.OpenProtean();
            using var cmd = new SqlCommand(@"
SELECT CAST(COUNT_BIG(1) AS INT)
FROM dbo.State_GlobalSortIndex
WHERE ImportId = @ImportId
  AND TierNo = 2
  AND Category = @Category
  AND PRAN > 0", cn)
            {
                CommandTimeout = SortIndexCommandTimeoutSeconds
            };
            cmd.Parameters.Add("@ImportId", SqlDbType.BigInt).Value = importId;
            cmd.Parameters.Add("@Category", SqlDbType.NVarChar, 32).Value = indexCategory;

            var o = cmd.ExecuteScalar();
            return o == null || o == DBNull.Value ? 0 : Convert.ToInt32(o);
        }

        /// <summary>
        /// Loads ordered Tier-2 PRANs from the global sort index in chunks (used when helper count SP returns zero).
        /// </summary>
        public static List<long> LoadTier2PransFromSortIndex(
            long importId,
            StateTier2SortCategory category,
            Func<long, int, int, List<long>> loadBatch)
        {
            if (importId <= 0 || loadBatch == null)
                return new List<long>();

            var total = GetTier2SortIndexPranCount(importId, category);
            if (total <= 0)
                return new List<long>();

            const int chunkSize = 5000;
            var result = new List<long>(Math.Min(total, chunkSize));
            for (var startRow = 1; startRow <= total; startRow += chunkSize)
            {
                var batchSize = Math.Min(chunkSize, total - startRow + 1);
                var batch = loadBatch(importId, startRow, batchSize);
                if (batch != null && batch.Count > 0)
                    result.AddRange(batch);
            }

            return result
                .Where(pran => pran > 0)
                .Distinct()
                .ToList();
        }

        private static (string UniverseSql, string IndexCategory, string BuildProc) ResolveCategory(StateTier2SortCategory category)
        {
            return category switch
            {
                StateTier2SortCategory.Subscriber => (
                    "SELECT COUNT_BIG(1) FROM dbo.vw_State_T2SubscriberUniverse WHERE ImportId = @ImportId",
                    "SUBSCRIBER",
                    "usp_BuildStateT2SubscriberSortIndex"),
                StateTier2SortCategory.NonSubscriber => (
                    "SELECT COUNT_BIG(1) FROM dbo.vw_State_T2NonSubscriberUniverse WHERE ImportId = @ImportId",
                    "NON_SUBSCRIBER",
                    "usp_BuildStateT2NonSubscriberSortIndex"),
                StateTier2SortCategory.Scheme => (
                    "SELECT COUNT_BIG(1) FROM dbo.vw_State_T2SchemeUniverse WHERE ImportId = @ImportId",
                    "SCHEME",
                    "usp_BuildStateT2SchemeSortIndex"),
                _ => throw new ArgumentOutOfRangeException(nameof(category))
            };
        }

        private static string ResolveProcedureName(SqlConnection connection, string procedureName)
        {
            foreach (var candidate in new[] { $"dbo.{procedureName}", procedureName })
            {
                using var cmd = new SqlCommand("SELECT OBJECT_ID(@ObjectName, 'P')", connection)
                {
                    CommandTimeout = SortIndexCommandTimeoutSeconds
                };
                cmd.Parameters.Add("@ObjectName", SqlDbType.NVarChar, 256).Value = candidate;
                var objectId = cmd.ExecuteScalar();
                if (objectId != null && objectId != DBNull.Value)
                    return candidate;
            }

            return null;
        }
    }
}
