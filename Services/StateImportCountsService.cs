using Microsoft.Data.SqlClient;
using NSDL_Protean_DNF.Infrastructure;
using System;
using System.Collections.Concurrent;
using System.Data;

namespace NSDL_Protean_DNF.Services
{
    internal sealed class StateImportCountsService
    {
        private static readonly ConcurrentDictionary<long, (Counts Counts, DateTime FetchedAtUtc)> Cache =
            new ConcurrentDictionary<long, (Counts, DateTime)>();

        private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(2);
        private const int ImportCountsCommandTimeoutSeconds = 600;

        internal static void InvalidateCache(long importId)
        {
            if (importId <= 0)
                return;

            Cache.TryRemove(importId, out _);
        }

        internal enum Category
        {
            Subscriber = 1,
            NonSubscriber = 2,
            Scheme = 3
        }

        internal readonly struct CategoryCounts
        {
            public CategoryCounts(int t1Raw, int t2Raw)
            {
                T1Raw = Math.Max(0, t1Raw);
                T2Raw = Math.Max(0, t2Raw);
            }

            public int T1Raw { get; }
            public int T2Raw { get; }

            // UI rule requested:
            // - Tier 1 displayed count should exclude Tier 2 data.
            public int Tier1Display => Math.Max(0, T1Raw - T2Raw);
            public int Tier2Display => T2Raw;
            public int TotalDisplay => Tier1Display + Tier2Display;
        }

        public readonly struct Counts
        {
            public Counts(
                int t1Subscriber,
                int t1NonSubscriber,
                int t1Scheme,
                int t2Subscriber,
                int t2NonSubscriber,
                int t2Scheme)
            {
                T1Subscriber = Math.Max(0, t1Subscriber);
                T1NonSubscriber = Math.Max(0, t1NonSubscriber);
                T1Scheme = Math.Max(0, t1Scheme);
                T2Subscriber = Math.Max(0, t2Subscriber);
                T2NonSubscriber = Math.Max(0, t2NonSubscriber);
                T2Scheme = Math.Max(0, t2Scheme);
            }

            public int T1Subscriber { get; }
            public int T1NonSubscriber { get; }
            public int T1Scheme { get; }
            public int T2Subscriber { get; }
            public int T2NonSubscriber { get; }
            public int T2Scheme { get; }

            public int Tier1Total => T1Subscriber + T1NonSubscriber + T1Scheme;
            public int Tier2Total => T2Subscriber + T2NonSubscriber + T2Scheme;

            public CategoryCounts ForCategory(Category category)
            {
                switch (category)
                {
                    case Category.Subscriber:
                        return new CategoryCounts(T1Subscriber, T2Subscriber);
                    case Category.NonSubscriber:
                        return new CategoryCounts(T1NonSubscriber, T2NonSubscriber);
                    case Category.Scheme:
                        return new CategoryCounts(T1Scheme, T2Scheme);
                    default:
                        return new CategoryCounts(0, 0);
                }
            }
        }

        public Counts GetCounts(long importId)
        {
            if (importId <= 0)
                return new Counts(0, 0, 0, 0, 0, 0);

            var now = DateTime.UtcNow;
            if (Cache.TryGetValue(importId, out var cached) &&
                now - cached.FetchedAtUtc <= CacheTtl)
            {
                return cached.Counts;
            }

            using var cn = Db.OpenProtean();

            if (TryGetCountsUnified(cn, importId, out var unified))
                return CacheAndReturn(importId, unified);

            if (TryGetCountsFromUniverseViews(cn, importId, out var fromViews))
                return CacheAndReturn(importId, fromViews);

            return new Counts(0, 0, 0, 0, 0, 0);
        }

        private static Counts CacheAndReturn(long importId, Counts counts)
        {
            Cache[importId] = (counts, DateTime.UtcNow);
            return counts;
        }

        private static bool TryGetCountsFromUniverseViews(SqlConnection cn, long importId, out Counts counts)
        {
            counts = default;
            try
            {
                counts = new Counts(
                    GetUniverseCount(cn, "dbo", "vw_State_T1SubscriberUniverse", importId),
                    GetUniverseCount(cn, "dbo", "vw_State_T1NonSubscriberUniverse", importId),
                    GetUniverseCount(cn, "dbo", "vw_State_T1SchemeUniverse", importId),
                    GetUniverseCount(cn, "dbo", "vw_State_T2SubscriberUniverse", importId),
                    GetUniverseCount(cn, "dbo", "vw_State_T2NonSubscriberUniverse", importId),
                    GetUniverseCount(cn, "dbo", "vw_State_T2SchemeUniverse", importId));
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static int GetUniverseCount(SqlConnection cn, string schema, string viewName, long importId)
        {
            var filterColumn = ResolveUniverseImportColumn(cn, schema, viewName);
            if (string.IsNullOrWhiteSpace(filterColumn))
                return 0;

            var sql =
                $"SELECT COUNT_BIG(1) FROM {QuoteTwoPart(schema, viewName)} WHERE {QuoteIdent(filterColumn)} = @ImportId";

            using var cmd = new SqlCommand(sql, cn);
            cmd.CommandType = CommandType.Text;
            cmd.CommandTimeout = ImportCountsCommandTimeoutSeconds;
            cmd.Parameters.Add("@ImportId", SqlDbType.BigInt).Value = importId;
            var result = cmd.ExecuteScalar();
            if (result == null || result == DBNull.Value)
                return 0;
            return Convert.ToInt32(result);
        }

        private static string ResolveUniverseImportColumn(SqlConnection cn, string schema, string viewName)
        {
            // Common column names used across deployments.
            // Prefer ImportId if present; otherwise fall back.
            const string sql = @"
SELECT TOP 1 c.name
FROM sys.columns c
JOIN sys.objects o ON o.object_id = c.object_id
JOIN sys.schemas s ON s.schema_id = o.schema_id
WHERE o.type = 'V'
  AND s.name = @schema
  AND o.name = @view
  AND c.name IN ('ImportId','IMPORTID','IMPORT_ID','fkIHId','FKIHID','FkIHId')
ORDER BY CASE
    WHEN c.name = 'ImportId' THEN 0
    WHEN c.name = 'IMPORTID' THEN 1
    WHEN c.name = 'IMPORT_ID' THEN 2
    WHEN c.name = 'fkIHId' THEN 3
    WHEN c.name = 'FKIHID' THEN 4
    WHEN c.name = 'FkIHId' THEN 5
    ELSE 100
END;";

            using var cmd = new SqlCommand(sql, cn);
            cmd.CommandType = CommandType.Text;
            cmd.CommandTimeout = ImportCountsCommandTimeoutSeconds;
            cmd.Parameters.Add("@schema", SqlDbType.NVarChar, 128).Value = schema;
            cmd.Parameters.Add("@view", SqlDbType.NVarChar, 128).Value = viewName;
            var result = cmd.ExecuteScalar();
            return result == null || result == DBNull.Value ? null : Convert.ToString(result);
        }

        private static string QuoteIdent(string name)
        {
            if (string.IsNullOrEmpty(name))
                return "[]";
            return "[" + name.Replace("]", "]]") + "]";
        }

        private static string QuoteTwoPart(string schema, string name)
        {
            return QuoteIdent(schema) + "." + QuoteIdent(name);
        }

        private static bool TryGetCountsUnified(SqlConnection cn, long importId, out Counts counts)
        {
            counts = default;
            try
            {
                using var cmd = new SqlCommand("dbo.usp_GetStateImportCounts", cn);
                cmd.CommandType = CommandType.StoredProcedure;
                cmd.CommandTimeout = ImportCountsCommandTimeoutSeconds;
                cmd.Parameters.Add("@ImportId", SqlDbType.BigInt).Value = importId;

                using var reader = cmd.ExecuteReader(CommandBehavior.SingleRow);
                if (!reader.Read())
                {
                    counts = new Counts(0, 0, 0, 0, 0, 0);
                    return true;
                }

                static int ReadInt32Safe(IDataRecord r, string name)
                {
                    try
                    {
                        var idx = r.GetOrdinal(name);
                        if (r.IsDBNull(idx))
                            return 0;

                        var value = r.GetValue(idx);
                        return Convert.ToInt32(value);
                    }
                    catch
                    {
                        return 0;
                    }
                }

                counts = new Counts(
                    ReadInt32Safe(reader, "T1Subscriber"),
                    ReadInt32Safe(reader, "T1NonSubscriber"),
                    ReadInt32Safe(reader, "T1Scheme"),
                    ReadInt32Safe(reader, "T2Subscriber"),
                    ReadInt32Safe(reader, "T2NonSubscriber"),
                    ReadInt32Safe(reader, "T2Scheme"));

                return true;
            }
            catch
            {
                return false;
            }
        }

    }
}

