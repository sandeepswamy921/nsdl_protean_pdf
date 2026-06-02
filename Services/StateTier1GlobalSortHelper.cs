using Microsoft.Data.SqlClient;
using NSDL_Protean_DNF.Infrastructure;
using System;
using System.Collections.Concurrent;
using System.Data;
using System.Windows;

namespace NSDL_Protean_DNF.Services
{
    public enum StateTier1SortCategory
    {
        Subscriber,
        NonSubscriber,
        Scheme
    }

    /// <summary>
    /// Keeps dbo.State_GlobalSortIndex Tier-1 rows aligned with the category universe (pincode, then PRAN).
    /// </summary>
    public static class StateTier1GlobalSortHelper
    {
        private const int SortIndexCommandTimeoutSeconds = 0;

        /// <summary>
        /// Parallel batch workers each call <see cref="EnsureSortIndexFresh"/> at dataset build start.
        /// Without per-import serialization, two threads can both see a stale index and run the same
        /// <c>usp_BuildStateT1*SortIndex</c> together, or interleave counts with rebuilds—locking
        /// <c>State_GlobalSortIndex</c> for a long time while the other worker finishes a small batch first.
        /// </summary>
        private static readonly ConcurrentDictionary<string, object> SortIndexEnsureLocks =
            new ConcurrentDictionary<string, object>(StringComparer.Ordinal);
        private static readonly ConcurrentDictionary<string, byte> FreshSortIndexKeys =
            new ConcurrentDictionary<string, byte>(StringComparer.Ordinal);

        // Mirrors the FreshSortIndexKeys gate, but for the Tier-1 Non-Subscriber
        // universe snapshot table populated by usp_RefreshStateT1NonSubUniverseSnapshot.
        // The SQL proc is itself idempotent (it skips the DELETE+INSERT when the
        // snapshot row count for the import already matches the universe view),
        // but this in-process cache avoids the two COUNT_BIG round-trips on every
        // batch worker - the parallel pipeline calls this once per worker per import.
        private static readonly ConcurrentDictionary<long, object> SnapshotEnsureLocks =
            new ConcurrentDictionary<long, object>();
        private static readonly ConcurrentDictionary<long, byte> FreshT1NonSubSnapshotImports =
            new ConcurrentDictionary<long, byte>();

        // Phase 2 satellite snapshots populated by Patch 9. Each has its own
        // in-process freshness gate so multiple parallel workers do not all
        // hit the SQL refresh proc on the first call for a given import.
        private static readonly ConcurrentDictionary<string, object> SatelliteSnapshotEnsureLocks =
            new ConcurrentDictionary<string, object>(StringComparer.Ordinal);
        private static readonly ConcurrentDictionary<long, byte> FreshT1NonSubSchemeSnapshotImports =
            new ConcurrentDictionary<long, byte>();
        private static readonly ConcurrentDictionary<long, byte> FreshT1NonSubNomineeSnapshotImports =
            new ConcurrentDictionary<long, byte>();
        private static readonly ConcurrentDictionary<long, byte> FreshT1NonSubStatementFySnapshotImports =
            new ConcurrentDictionary<long, byte>();

        public static void EnsureSortIndexFresh(long importId, StateTier1SortCategory category)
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
WHERE ImportId = @ImportId AND TierNo = 1 AND Category = @Category", cn))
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

                InvalidateTier1EligiblePransCache(importId, category);

                // When the Non-Subscriber sort index is rebuilt, the universe row
                // set has effectively changed for this import, so any previously
                // materialized snapshot is stale. Invalidate so the next worker
                // re-runs the SQL refresh procs (Patch 5 + Patch 9).
                if (category == StateTier1SortCategory.NonSubscriber)
                {
                    InvalidateT1NonSubUniverseSnapshot(importId);
                    InvalidateT1NonSubSatelliteSnapshots(importId);
                }

                FreshSortIndexKeys[lockKey] = 1;
            }
        }

        private static void InvalidateTier1EligiblePransCache(long importId, StateTier1SortCategory category)
        {
            switch (category)
            {
                case StateTier1SortCategory.Subscriber:
                    StateTier1SubscribersCrystalService.InvalidateEligiblePransCache(importId);
                    break;
                case StateTier1SortCategory.NonSubscriber:
                    StateTier1NonSubscribersCrystalService.InvalidateEligiblePransCache(importId);
                    break;
                case StateTier1SortCategory.Scheme:
                    StateTier1SchemeCrystalService.InvalidateEligiblePransCache(importId);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(category));
            }
        }

        private static (string UniverseSql, string IndexCategory, string BuildProc) ResolveCategory(StateTier1SortCategory category)
        {
            return category switch
            {
                StateTier1SortCategory.Subscriber => (
                    "SELECT COUNT_BIG(1) FROM dbo.vw_State_T1SubscriberUniverse WHERE ImportId = @ImportId",
                    "SUBSCRIBER",
                    "usp_BuildStateT1SubscriberSortIndex"),
                StateTier1SortCategory.NonSubscriber => (
                    "SELECT COUNT_BIG(1) FROM dbo.vw_State_T1NonSubscriberUniverse WHERE ImportId = @ImportId AND SID IS NOT NULL",
                    "NON_SUBSCRIBER",
                    "usp_BuildStateT1NonSubscriberSortIndex"),
                StateTier1SortCategory.Scheme => (
                    "SELECT COUNT_BIG(1) FROM dbo.vw_State_T1SchemeUniverse WHERE ImportId = @ImportId",
                    "SCHEME",
                    "usp_BuildStateT1SchemeSortIndex"),
                _ => throw new ArgumentOutOfRangeException(nameof(category))
            };
        }

        /// <summary>
        /// Idempotently refreshes <c>dbo.State_T1NonSub_UniverseSnapshot</c> for the
        /// given <paramref name="importId"/> via <c>usp_RefreshStateT1NonSubUniverseSnapshot</c>.
        /// Safe to call from every parallel batch worker - serialized per import and
        /// gated by an in-process cache so reruns are no-ops.
        ///
        /// If the refresh procedure or snapshot table is missing (e.g. the SQL
        /// patch set has not been applied yet), this method logs nothing and
        /// returns silently; <see cref="SP_T1_NON_SUBSCRIBER_REPORT"/> falls back
        /// to the universe view in that case.
        /// </summary>
        public static void EnsureT1NonSubUniverseSnapshotFresh(long importId)
        {
            if (importId <= 0)
                return;

            if (FreshT1NonSubSnapshotImports.ContainsKey(importId))
                return;

            var gate = SnapshotEnsureLocks.GetOrAdd(importId, _ => new object());
            lock (gate)
            {
                if (FreshT1NonSubSnapshotImports.ContainsKey(importId))
                    return;

                using var cn = Db.OpenProtean();

                var resolvedProc = ResolveProcedureName(cn, "usp_RefreshStateT1NonSubUniverseSnapshot");
                if (string.IsNullOrWhiteSpace(resolvedProc))
                {
                    // Snapshot patch not deployed - just remember this so we don't
                    // probe again, and let the SP row-window branch use the view.
                    FreshT1NonSubSnapshotImports[importId] = 1;
                    return;
                }

                var excluded = StateT1NonSubSidExclusionReporter.TryLoadExcludedRows(
                    cn, importId, SortIndexCommandTimeoutSeconds);
                if (excluded != null)
                {
                    var exported = StateT1NonSubSidExclusionReporter.TryExportToDisk(excluded, importId);
                    var bodyCore =
                        $"{excluded.Rows.Count} Tier-1 Non-Subscriber row(s) have NULL SID (typically missing correspondence PIN on PRAN_MASTER). They are excluded from PDF generation until data is corrected.{Environment.NewLine}{Environment.NewLine}" +
                        $"PRAN(s):{Environment.NewLine}{StateT1NonSubSidExclusionReporter.BuildPranSummaryForPopup(excluded, maxList: 40)}{Environment.NewLine}{Environment.NewLine}";

                    if (exported != null)
                    {
                        LogHelper.LogWarning(nameof(StateTier1GlobalSortHelper),
                            $"ImportId={importId}: excluded {exported.RowCount} Tier-1 Non-Subscriber universe row(s) with NULL SID before snapshot refresh. Pipe={exported.PipeDelimitedPath}");

                        var paths = FormatSidExportPaths(exported);

                        var body = bodyCore + paths +
                            $"Apply SQL_Patch_T1NonSub_Universe_NAME_Align.sql (column mismatch) and SQL_Patch_T1NonSub_NullSid_Tolerance.sql (NULL SID) on the database if snapshot refresh still fails.";

                        ShowSidExclusionDialog(body);
                    }
                    else
                    {
                        LogHelper.LogWarning(nameof(StateTier1GlobalSortHelper),
                            $"ImportId={importId}: NULL SID rows detected ({excluded.Rows.Count}) but export to disk failed — check write access to {OutputFolderHelper.LogPath}.");

                        ShowSidExclusionDialog(bodyCore +
                            $"Could not write exports under:{Environment.NewLine}{OutputFolderHelper.LogPath}{Environment.NewLine}{Environment.NewLine}" +
                            $"Apply SQL patch SQL_Patch_T1NonSub_NullSid_Tolerance.sql on the database so the snapshot refresh succeeds.");
                    }
                }

                try
                {
                    using (var cmd = new SqlCommand(resolvedProc, cn)
                    {
                        CommandType = CommandType.StoredProcedure,
                        CommandTimeout = SortIndexCommandTimeoutSeconds
                    })
                    {
                        cmd.Parameters.Add("@ImportId", SqlDbType.BigInt).Value = importId;
                        cmd.ExecuteNonQuery();
                    }

                    FreshT1NonSubSnapshotImports[importId] = 1;
                }
                catch (SqlException ex)
                {
                    EmitSnapshotRefreshFailureArtifacts(cn, importId, ex);
                    throw;
                }
            }
        }

        /// <summary>
        /// Drops the in-process cache flag for the import's snapshot, so the next
        /// call to <see cref="EnsureT1NonSubUniverseSnapshotFresh"/> will re-run
        /// the SQL refresh proc. Use when the underlying PRAN_MASTER /
        /// CHANGE_SUBSCRIBER_DTLS rows for the import are known to have changed.
        /// </summary>
        public static void InvalidateT1NonSubUniverseSnapshot(long importId)
        {
            FreshT1NonSubSnapshotImports.TryRemove(importId, out _);
        }

        /// <summary>
        /// Idempotently refreshes <c>dbo.State_T1NonSub_SchemeSnapshot</c> for the
        /// given import via <c>usp_RefreshStateT1NonSubSchemeSnapshot</c>.
        /// Snapshot powers <c>SP_FIRST/SECOND/THIRD/FORTH_SCHEME_NON</c> when in sync.
        /// If the proc is not deployed (Patch 9 not applied yet) the SP row-window
        /// branches transparently fall back to the normalized view.
        /// </summary>
        public static void EnsureT1NonSubSchemeSnapshotFresh(long importId)
        {
            EnsureSatelliteSnapshotFresh(
                importId,
                kind: "scheme",
                freshCache: FreshT1NonSubSchemeSnapshotImports,
                procedureName: "usp_RefreshStateT1NonSubSchemeSnapshot");
        }

        /// <summary>
        /// Idempotently refreshes <c>dbo.State_T1NonSub_NomineeSnapshot</c> for the
        /// given import via <c>usp_RefreshStateT1NonSubNomineeSnapshot</c>. Powers
        /// <c>SP_NOMINEE_QUERY_NON</c>'s row-window branch.
        /// </summary>
        public static void EnsureT1NonSubNomineeSnapshotFresh(long importId)
        {
            EnsureSatelliteSnapshotFresh(
                importId,
                kind: "nominee",
                freshCache: FreshT1NonSubNomineeSnapshotImports,
                procedureName: "usp_RefreshStateT1NonSubNomineeSnapshot");
        }

        /// <summary>
        /// Idempotently refreshes <c>dbo.State_T1NonSub_StatementFySnapshot</c> for
        /// the given import via <c>usp_RefreshStateT1NonSubStatementFySnapshot</c>.
        /// Powers <c>SP_STATEMENT_DATE_NON</c>'s row-window branch.
        /// </summary>
        public static void EnsureT1NonSubStatementFySnapshotFresh(long importId)
        {
            EnsureSatelliteSnapshotFresh(
                importId,
                kind: "statementfy",
                freshCache: FreshT1NonSubStatementFySnapshotImports,
                procedureName: "usp_RefreshStateT1NonSubStatementFySnapshot");
        }

        public static void InvalidateT1NonSubSatelliteSnapshots(long importId)
        {
            FreshT1NonSubSchemeSnapshotImports.TryRemove(importId, out _);
            FreshT1NonSubNomineeSnapshotImports.TryRemove(importId, out _);
            FreshT1NonSubStatementFySnapshotImports.TryRemove(importId, out _);
        }

        private static void EnsureSatelliteSnapshotFresh(
            long importId,
            string kind,
            ConcurrentDictionary<long, byte> freshCache,
            string procedureName)
        {
            if (importId <= 0)
                return;

            if (freshCache.ContainsKey(importId))
                return;

            // Per-(import, kind) lock so the three satellite snapshots can be
            // refreshed concurrently for the same import, but two threads cannot
            // race on the same snapshot.
            var lockKey = $"{importId}\0{kind}";
            var gate = SatelliteSnapshotEnsureLocks.GetOrAdd(lockKey, _ => new object());
            lock (gate)
            {
                if (freshCache.ContainsKey(importId))
                    return;

                using var cn = Db.OpenProtean();

                var resolvedProc = ResolveProcedureName(cn, procedureName);
                if (string.IsNullOrWhiteSpace(resolvedProc))
                {
                    // Patch 9 not deployed - mark fresh so we don't probe again.
                    // The Patch 9 SP row-window branches handle this case
                    // transparently via the IF EXISTS snapshot guard.
                    freshCache[importId] = 1;
                    return;
                }

                using (var cmd = new SqlCommand(resolvedProc, cn)
                {
                    CommandType = CommandType.StoredProcedure,
                    CommandTimeout = SortIndexCommandTimeoutSeconds
                })
                {
                    cmd.Parameters.Add("@ImportId", SqlDbType.BigInt).Value = importId;
                    cmd.ExecuteNonQuery();
                }

                freshCache[importId] = 1;
            }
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

        private static string FormatSidExportPaths(StateT1NonSubSidExclusionReporter.ExportResult exported)
        {
            if (exported == null)
                return string.Empty;

            var sb = new System.Text.StringBuilder();
            if (!string.IsNullOrEmpty(exported.ExcelPath))
            {
                sb.Append("Excel:").Append(Environment.NewLine)
                    .Append(exported.ExcelPath).Append(Environment.NewLine).Append(Environment.NewLine);
            }
            else
            {
                sb.Append("(Excel was not created — OpenXml failed or was skipped; use the pipe-delimited file.)")
                    .Append(Environment.NewLine).Append(Environment.NewLine);
            }

            sb.Append("Pipe-delimited text:").Append(Environment.NewLine).Append(exported.PipeDelimitedPath)
                .Append(Environment.NewLine).Append(Environment.NewLine);
            return sb.ToString();
        }

        private static void EmitSnapshotRefreshFailureArtifacts(SqlConnection cn, long importId, SqlException ex)
        {
            LogHelper.LogWarning(nameof(StateTier1GlobalSortHelper),
                $"ImportId={importId}: usp_RefreshStateT1NonSubUniverseSnapshot failed: {ex.Message}");

            try
            {
                var diag = StateT1NonSubSidExclusionReporter.TryLoadExcludedRows(
                    cn, importId, SortIndexCommandTimeoutSeconds);
                if (diag == null || diag.Rows.Count == 0)
                {
                    ShowSidExclusionDialog(
                        $"Snapshot refresh failed (ImportId={importId}).{Environment.NewLine}{Environment.NewLine}" +
                        $"{ex.Message}{Environment.NewLine}{Environment.NewLine}" +
                        "No diagnostic rows were returned (check vw_State_T1NonSubscriberUniverse / PRAN_MASTER). " +
                        "If the error mentions 'Subscriber First Name', run SQL_Patch_T1NonSub_Universe_NAME_Align.sql in SSMS. " +
                        "Otherwise run SQL_Diag_T1NonSub_Snapshot_NullSid_Candidates.sql.");
                    return;
                }

                var exported = StateT1NonSubSidExclusionReporter.TryExportToDisk(diag, importId);
                var prans = StateT1NonSubSidExclusionReporter.BuildPranSummaryForPopup(diag, maxList: 40);
                var paths = exported != null
                    ? FormatSidExportPaths(exported)
                    : $"Could not write files under:{Environment.NewLine}{OutputFolderHelper.LogPath}{Environment.NewLine}{Environment.NewLine}";

                ShowSidExclusionDialog(
                    $"Snapshot refresh failed — SQL Server reported:{Environment.NewLine}{ex.Message}{Environment.NewLine}{Environment.NewLine}" +
                    $"Candidate PRAN(s) ({diag.Rows.Count} row(s)):{Environment.NewLine}{prans}{Environment.NewLine}{Environment.NewLine}" +
                    paths +
                    "Apply SQL_Patch_T1NonSub_Universe_NAME_Align.sql if the error mentions name columns; " +
                    "otherwise SQL_Patch_T1NonSub_NullSid_Tolerance.sql after correcting PIN/SID data.");
            }
            catch (Exception diagEx)
            {
                LogHelper.LogWarning(nameof(StateTier1GlobalSortHelper),
                    $"Post-failure SID diagnostics failed: {diagEx.Message}");
            }
        }

        private static void ShowSidExclusionDialog(string body)
        {
            try
            {
                var app = Application.Current;
                if (app?.Dispatcher != null && !app.Dispatcher.CheckAccess())
                {
                    app.Dispatcher.Invoke(() =>
                        MessageBox.Show(body, "Tier-1 Non-Subscriber — excluded NULL SID rows",
                            MessageBoxButton.OK, MessageBoxImage.Warning));
                }
                else
                {
                    MessageBox.Show(body, "Tier-1 Non-Subscriber — excluded NULL SID rows",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                LogHelper.LogWarning(nameof(StateTier1GlobalSortHelper),
                    $"Could not show NULL-SID exclusion dialog: {ex.Message}");
            }
        }
    }
}
