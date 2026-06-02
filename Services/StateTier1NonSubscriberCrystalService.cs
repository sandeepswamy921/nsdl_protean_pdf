using CrystalDecisions.CrystalReports.Engine;
using CrystalDecisions.Shared;
using Microsoft.Data.SqlClient;
using NSDL_Protean_DNF.Infrastructure;
using NSDL_Protean_DNF.Models;
using NSDL_Protean_DNF.Properties;
using NSDL_Protean_DNF.ReportData;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;
using QRCoder;
using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Data;
using System.Diagnostics;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace NSDL_Protean_DNF.Services
{
    using SystemDataSet = global::System.Data.DataSet;

    public class StateTier1NonSubscribersCrystalService
    {
        private const string LogFileName = "StateTier1NonSubscribersPage.txt";
        private const string LogTag = nameof(StateTier1NonSubscribersCrystalService);
        private const int ParallelBatchWorkerCount = 16;
        private const int ReadyDatasetQueueCapacity = 16;
        private const int DefaultMaxCrystalPdfExporters = 24;
        private const int AbsoluteMaxCrystalPdfExporters = 48;
        private const int DefaultMultipleCrystalPdfExporters = 8;
        /// <summary>When UI passes 0, row-range export uses this many STA PDF threads (was 1 — major throughput bottleneck).</summary>
        private const int DefaultRangeCrystalPdfExporters = 4;
        private const int RangeReadyDatasetQueueCapacity = 16;
        private const int BatchSqlRetryAttempts = 3;
        private const int BatchSqlRetryBaseDelayMs = 1200;
        /// <summary>Max prepared batches (full DataSets) allowed in the handoff queue — higher = exporters rarely wait on SQL, more RAM.</summary>
        private const int NonSubscriberLargeVolumeQueueCap = 512;
        /// <summary>Minimum extra concurrent SQL dataset builds beyond active Crystal exporters (keeps queue stocked during PDF export).</summary>
        private const int PipelineSqlWorkersBeyondCrystalExporters = 6;
        /// <summary>Target queued batches ≈ live exporters × this factor + SQL workers (soft cap via <see cref="NonSubscriberLargeVolumeQueueCap"/>).</summary>
        private const int PipelinePrefetchQueueSlotsPerCrystalExporter = 6;
        /// <summary>When eligible universe exceeds this, SQL row-window loads are split into <see cref="NonSubscriberSqlRowWindowChunkSize"/> row segments (global sort preserved).</summary>
        private const int NonSubscriberLargeVolumeRowThreshold = 25000;
        private const int NonSubscriberSqlRowWindowChunkSize = 10000;
        /// <summary>Concurrent 10k row-window SQL loads per batch (next chunks run while earlier ones still merge / DB returns).</summary>
        private const int NonSubscriberParallelSqlRowWindowChunks = 24;
        /// <summary>
        /// During multi-STA batch PDF, many row-window segments can otherwise all hit SQL at once (segments × workers × 11 SPs).
        /// Caps only the parallel <b>chunk</b> count per batch load (not the 11-way SP fill inside each chunk).
        /// </summary>
        private const int Tier1BatchPipelineMaxParallelRowWindowSqlChunks = 18;
        /// <summary>Metadata-only prewarm uses a shorter timeout than heavy data fills so a stuck probe fails fast.</summary>
        private const int NonSubscriberSqlPrewarmCommandTimeoutSeconds = 120;
        /// <summary>When PRAN-range load uses multiple min/max shards, run this many shard SQL loads at once (was 1 — fully serial).</summary>
        private const int NonSubscriberParallelPranShardLoads = 16;
        /// <summary>
        /// At this PDF batch row count and above, each queued <see cref="System.Data.DataSet"/> is very large (11 SP tables);
        /// uncapped parallel Crystal + SQL prefetch is a common source of OOM and abrupt native exits — cap concurrency.
        /// </summary>
        private const int LargePdfBatchMemoryRiskRowThreshold = 500;
        private const int LargePdfBatchMaxParallelCrystalExporters = 12;
        /// <summary>When batch size is large, limit concurrent dataset builds to roughly this multiple of active Crystal exporters.</summary>
        private const int LargePdfBatchSqlParallelismPerCrystalExporter = 3;
        /// <summary>One pooled connection per non-subscriber report SP (11 total) when CPU allows — wall time ~ slowest SP.</summary>
        private const int NonSubscriberParallelTableFillConnections = 11;
        /// <summary>When false, skips per-batch LogInfo when an exporter thread takes work (reduces log I/O during heavy parallel export).</summary>
        /// <remarks>Use <c>static readonly</c> (not <c>const</c>) so the branches are not eliminated as unreachable when false.</remarks>
        private static readonly bool VerboseCrystalExporterTakeLogging = false;

        /// <summary>
        /// UI "worker count" drives SQL parallelism and progress rows; Crystal <see cref="ReportDocument.Export"/> is
        /// usually the wall-time bottleneck and scales with extra dedicated STA threads on many-core machines.
        /// Callers that passed <c>maxCrystalPdfExporters == uiWorkerCount</c> capped PDF throughput unnecessarily.
        /// </summary>
        /// <param name="requestedUiWorkerCount">Minimum STA exporters (typically the combo-box SQL worker count).</param>
        /// <param name="effectiveBatchSize">
        /// When ≤ 250, more PDFs are produced for the same universe — raise concurrency slightly.
        /// When ≥ <see cref="LargePdfBatchMemoryRiskRowThreshold"/>, parallel PDF exporters are capped to reduce OOM/native crashes.
        /// </param>
        /// <param name="softCap">Upper bound before <see cref="AbsoluteMaxCrystalPdfExporters"/>.</param>
        public static int ResolveParallelPdfExporterCap(int requestedUiWorkerCount, int effectiveBatchSize = 0, int softCap = 36)
        {
            var requested = Math.Max(1, requestedUiWorkerCount);
            var logical = Math.Max(1, Environment.ProcessorCount);

            if (effectiveBatchSize >= LargePdfBatchMemoryRiskRowThreshold)
            {
                var fromCpuForLargeBatches = Math.Max(4, (logical * 2 + 2) / 3);
                var boostedLargeBatch = Math.Max(requested, Math.Min(LargePdfBatchMaxParallelCrystalExporters, fromCpuForLargeBatches));
                return Math.Min(LargePdfBatchMaxParallelCrystalExporters, boostedLargeBatch);
            }

            var smallBatch = effectiveBatchSize > 0 && effectiveBatchSize <= 250;
            var cpuNumerator = smallBatch ? 6 : 3;
            var fromCpu = Math.Max(4, (logical * cpuNumerator + 3) / 4);
            var cap = smallBatch ? Math.Min(AbsoluteMaxCrystalPdfExporters, softCap + 14) : softCap;
            var boosted = Math.Max(requested, Math.Min(cap, fromCpu));
            return Math.Min(AbsoluteMaxCrystalPdfExporters, boosted);
        }
        /// <summary>Log every Nth batch completion at Info; always logs first two and slow exports.</summary>
        private const int CrystalExportCompletionLogEveryNBatches = 25;
        private const int CrystalExportCompletionSlowMs = 120_000;
        private int _batchPipelineTotalEligibleRecords;
        /// <summary>When set with <see cref="_batchPipelineAssumeGlobalSortImportId"/>, skips redundant global sort refresh during one batch PDF run.</summary>
        private bool _batchPipelineAssumeGlobalSortFresh;
        private long _batchPipelineAssumeGlobalSortImportId;
        /// <summary>
        /// <see cref="TryPrewarmNonSubscriberFillSqlCaches"/> walks all 11 SPs sequentially on one connection (metadata only).
        /// During multi-STA batch PDF, every worker used to run it on every load — duplicate work and heavy SQL contention before the first PDF.
        /// </summary>
        private readonly object _nonSubscriberSqlPrewarmSessionLock = new object();
        private long _nonSubscriberSqlPrewarmSessionImportId;
        private bool _nonSubscriberSqlPrewarmSessionDone;

        [ThreadStatic]
        private static bool _forceLegacySqlDatasetFill;

        private static int _pipelineSettingsLogged;

        /// <summary>Millisecond clock for UI throttling (Environment.TickCount64 is not available on .NET Framework).</summary>
        private static long PipelineUiThrottleClockMs() =>
            DateTime.UtcNow.Ticks / TimeSpan.TicksPerMillisecond;

        private static void LogPipelineSettingsOnce()
        {
            if (Interlocked.Exchange(ref _pipelineSettingsLogged, 1) != 0)
                return;

            LogInfo(
                "Tier-1 non-subscriber Crystal/SQL pipeline settings: " +
                $"UseLegacyDataSetMode={Settings.Default.UseLegacyDataSetMode}, " +
                $"CrystalShadowValidateDataset={Settings.Default.CrystalShadowValidateDataset}, " +
                $"CrystalSqlTransientRetryCount={Settings.Default.CrystalSqlTransientRetryCount}, " +
                $"CrystalTier1NonSubPushBindPerTableDataTables={Settings.Default.CrystalTier1NonSubPushBindPerTableDataTables}, " +
                $"CrystalTier1NonSubBatchPipelineParallelSqlUseDataReader={Settings.Default.CrystalTier1NonSubBatchPipelineParallelSqlUseDataReader}, " +
                $"CrystalPushBind={CrystalPushBindModeLabel}.");
            if (Settings.Default.UseLegacyDataSetMode)
            {
                LogWarning(
                    "UseLegacyDataSetMode=true: Crystal binds the full typed DataSet plus Refresh(); batch PDFs are usually slower than the default path.");
            }
        }

        private static string CrystalPushBindModeLabel
        {
            get
            {
                // Same binding model as Tier-1 Subscriber / Central Tier-1 non-subscriber — full DataSet + Refresh.
                if (Settings.Default.UseLegacyDataSetMode)
                    return "DataSet+Refresh (LegacyDataSetMode)";
                return "DataSet+Refresh (same as Tier-1 Subscriber)";
            }
        }

        /// <summary>
        /// User-facing progress text for the SQL phase (Crystal still receives prepared tables; this avoids implying a typed DataSet UI step).
        /// </summary>
        private static string ProgressReportSqlClause =>
            Settings.Default.UseLegacyDataSetMode
                ? "Running report SQL (standard pipeline)"
                : "Running report SQL (parallel procedures)";

        [ThreadStatic]
        private static bool _crystalCachedReportReuseLogged;
        private const long MinimumBatchPdfByteLength = 512;
        private const bool EnableSchemeSuppressionFix = true;
        private static readonly string[] SchemeTableNames = { "FirstScheme", "SecondScheme", "ThirdScheme", "ForthScheme" };

        public static void InvalidateEligiblePransCache(long importId)
        {
            EligiblePransCache.TryRemove(importId, out _);
        }

        private static readonly ConcurrentDictionary<string, SqlParameter[]> ParameterCache =
            new ConcurrentDictionary<string, SqlParameter[]>(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<string, string> ProcedureNameCache =
            new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<string, bool> RowWindowSupportCache =
            new ConcurrentDictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<long, IReadOnlyList<long>> EligiblePransCache =
            new ConcurrentDictionary<long, IReadOnlyList<long>>();

        private static readonly (string Procedure, string Table, bool Required)[] NonSubscriberFillPipeline =
        {
            ("SP_T1_NON_SUBSCRIBER_REPORT", "ReportQuery", true),
            ("SP_STATEMENT_DATE_NON", "StatementDate", false),
            ("SP_FIRST_SCHEME_NON", "FirstScheme", false),
            ("SP_SECOND_SCHEME_NON", "SecondScheme", false),
            ("SP_THIRD_SCHEME_NON", "ThirdScheme", false),
            ("SP_FORTH_SCHEME_NON", "ForthScheme", false),
            ("SP_CONTRIBUTION_QUERY_NON", "ContributionQuery", false),
            ("SP_ACCT_MANAGEMENT_NON", "AcctManagement", false),
            ("SP_TRANSACTION_QUERY_NON", "TransactionQuery", false),
            ("SP_NOMINEE_QUERY_NON", "NomineeQuery", false),
            ("SP_SUMMARY_QUERY_NON", "SummaryQuery", false),
        };

        /// <summary>
        /// When <see cref="FillSqlNormalizeOnly"/> runs with <c>quiet: true</c> (parallel 11-SP batch load), default to
        /// <see cref="SqlDataAdapter"/> unless application setting <c>CrystalTier1NonSubBatchPipelineParallelSqlUseDataReader</c> is true,
        /// in which case <see cref="CrystalSqlFill.FillDataSetTableFromReader"/> is used (can reduce memory / contention; very wide SP result sets may be slower).
        /// </summary>
        private const bool PreferSqlDataAdapterForParallelNonSubscriberFill = true;

        /// <summary>
        /// Runs the 11 non-subscriber report stored procedures in parallel (separate connections), then applies the
        /// same post-steps as sequential <see cref="Fill"/> (statement/transaction fixups, client-side filters).
        /// </summary>
        private SystemDataSet FillNonSubscriberTablesParallel(
            long importId,
            long? pran,
            long? startPran,
            long? endPran,
            int? reportRowStart,
            int? reportRowEnd)
        {
            if (!_batchPipelineAssumeGlobalSortFresh || importId != _batchPipelineAssumeGlobalSortImportId)
                StateTier1GlobalSortHelper.EnsureSortIndexFresh(importId, StateTier1SortCategory.NonSubscriber);
            // Make sure the per-import universe snapshot exists before SP_T1_NON_SUBSCRIBER_REPORT
            // (row-window branch) reads from it. The helper is in-process cached, so this is
            // effectively free after the first worker for the import runs it.
            StateTier1GlobalSortHelper.EnsureT1NonSubUniverseSnapshotFresh(importId);
            StateTier1GlobalSortHelper.EnsureT1NonSubSchemeSnapshotFresh(importId);
            StateTier1GlobalSortHelper.EnsureT1NonSubNomineeSnapshotFresh(importId);
            StateTier1GlobalSortHelper.EnsureT1NonSubStatementFySnapshotFresh(importId);
            var template = StateTier1SubscribersReportDataSetBuilder.CreateStructure();
            MaybePrewarmNonSubscriberFillSqlCachesOncePerImportSession(importId, pran, startPran, endPran, reportRowStart, reportRowEnd);
            var ipcByTable = new ConcurrentDictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var filledTables = new ConcurrentDictionary<string, DataTable>(StringComparer.OrdinalIgnoreCase);
            var parallelQuietPreferDataReader =
                Settings.Default.CrystalTier1NonSubBatchPipelineParallelSqlUseDataReader;

            if (CrystalCentralTemplateMemoryHelper.IsStrictMemoryModeActive)
            {
                foreach (var spec in NonSubscriberFillPipeline)
                {
                    using var cn = Db.OpenProtean();
                    var wds = new SystemDataSet();
                    var dt = template.Tables[spec.Table].Clone();
                    wds.Tables.Add(dt);
                    var ipc = FillSqlNormalizeOnly(
                        wds,
                        cn,
                        spec.Procedure,
                        spec.Table,
                        importId,
                        pran,
                        startPran,
                        endPran,
                        spec.Required,
                        reportRowStart,
                        reportRowEnd,
                        quiet: true,
                        parallelQuietPreferDataReader: parallelQuietPreferDataReader);
                    filledTables[spec.Table] = wds.Tables[spec.Table];
                    ipcByTable[spec.Table] = ipc;
                }
            }
            else
            {
                var parallelDegree = Math.Max(
                    2,
                    Math.Min(
                        NonSubscriberParallelTableFillConnections,
                        Math.Min(NonSubscriberFillPipeline.Length, Math.Max(6, Environment.ProcessorCount * 2))));

                var opts = new ParallelOptions { MaxDegreeOfParallelism = parallelDegree };
                Parallel.ForEach(
                    NonSubscriberFillPipeline,
                    opts,
                    spec =>
                    {
                        using var cn = Db.OpenProtean();
                        var wds = new SystemDataSet();
                        var dt = template.Tables[spec.Table].Clone();
                        wds.Tables.Add(dt);
                        var ipc = FillSqlNormalizeOnly(
                            wds,
                            cn,
                            spec.Procedure,
                            spec.Table,
                            importId,
                            pran,
                            startPran,
                            endPran,
                            spec.Required,
                            reportRowStart,
                            reportRowEnd,
                            quiet: true,
                            parallelQuietPreferDataReader: parallelQuietPreferDataReader);
                        filledTables[spec.Table] = wds.Tables[spec.Table];
                        ipcByTable[spec.Table] = ipc;
                    });
            }

            var ds = StateTier1SubscribersReportDataSetBuilder.CreateStructure();
            foreach (var spec in NonSubscriberFillPipeline)
            {
                if (!filledTables.TryGetValue(spec.Table, out var src) || src == null)
                    continue;

                var target = ds.Tables[spec.Table];
                AppendDataTableRowsBulk(target, src);

                ipcByTable.TryGetValue(spec.Table, out var ipc);
                if (string.Equals(spec.Table, "StatementDate", StringComparison.OrdinalIgnoreCase))
                    EnsureStatementDateLinkKeys(ds, pran);
                if (string.Equals(spec.Table, "TransactionQuery", StringComparison.OrdinalIgnoreCase))
                {
                    var tq = ds.Tables[spec.Table];
                    EnsureTransactionQueryLinkKeys(tq, pran);
                    StateTier1TransactionQueryCrystalHelper.EnsureCrystalLinkFieldSchema(tq);
                }

                var shouldApply = ShouldApplyClientSideFilters(ds, spec.Table, ipc, importId, pran, startPran, endPran);
                if (shouldApply)
                    ApplyRequestedFilters(ds, spec.Table, importId, pran, startPran, endPran);
            }

            EnsureStatementDateLinkKeys(ds, pran);
            EnsureQrImagePaths(ds);
            ApplySchemeSuppressionFix(ds);
            StateTier1TransactionQueryCrystalHelper.FinishTransactionQueryForCrystalExport(ds, LogInfo);
            return ds;
        }

        /// <summary>
        /// Resolves each report SP and loads parameter metadata once on one connection so the parallel 11-table fill
        /// does not stampede SQL Server with concurrent <c>DeriveParameters</c> / OBJECT_ID probes on a cold cache.
        /// </summary>
        private static void TryPrewarmNonSubscriberFillSqlCaches(
            long importId,
            long? pran,
            long? startPran,
            long? endPran,
            int? reportRowStart,
            int? reportRowEnd)
        {
            try
            {
                using var cn = Db.OpenProtean();
                foreach (var spec in NonSubscriberFillPipeline)
                {
                    var resolved = ResolveProcedureName(cn, spec.Procedure, spec.Required);
                    if (string.IsNullOrWhiteSpace(resolved))
                        continue;

                    using var cmd = new SqlCommand(resolved, cn)
                    {
                        CommandType = CommandType.StoredProcedure,
                        CommandTimeout = NonSubscriberSqlPrewarmCommandTimeoutSeconds
                    };

                    _ = PrepareStoredProcedureParameters(cmd, importId, pran, startPran, endPran, reportRowStart, reportRowEnd);
                }
            }
            catch
            {
                // Best-effort: parallel workers still populate caches on first use.
            }
        }

        /// <summary>
        /// Runs <see cref="TryPrewarmNonSubscriberFillSqlCaches"/> at most once per (import, in-flight session) so parallel
        /// STA workers do not each repeat the full 11-proc metadata pass before every batch.
        /// </summary>
        private void MaybePrewarmNonSubscriberFillSqlCachesOncePerImportSession(
            long importId,
            long? pran,
            long? startPran,
            long? endPran,
            int? reportRowStart,
            int? reportRowEnd)
        {
            lock (_nonSubscriberSqlPrewarmSessionLock)
            {
                if (_nonSubscriberSqlPrewarmSessionDone && _nonSubscriberSqlPrewarmSessionImportId == importId)
                    return;

                TryPrewarmNonSubscriberFillSqlCaches(importId, pran, startPran, endPran, reportRowStart, reportRowEnd);
                _nonSubscriberSqlPrewarmSessionImportId = importId;
                _nonSubscriberSqlPrewarmSessionDone = true;
            }
        }

        private bool IsActiveTier1BatchPdfPipeline(long importId) =>
            _batchPipelineAssumeGlobalSortFresh
            && importId == _batchPipelineAssumeGlobalSortImportId
            && _batchPipelineTotalEligibleRecords > 0;

        private static void TransferNonSubscriberTableRows(SystemDataSet source, SystemDataSet target)
        {
            foreach (DataTable srcTable in source.Tables)
            {
                if (!target.Tables.Contains(srcTable.TableName))
                    continue;
                var dest = target.Tables[srcTable.TableName];
                AppendDataTableRowsBulk(dest, srcTable);
            }
        }

        private void MaybeShadowValidateDatasetTwin(
            string context,
            long importId,
            Func<SystemDataSet> buildLegacyTwin,
            SystemDataSet candidate)
        {
            if (importId <= 0 || candidate == null)
                return;

            if (Settings.Default.UseLegacyDataSetMode || !Settings.Default.CrystalShadowValidateDataset)
                return;

            if (_forceLegacySqlDatasetFill)
                return;

            _forceLegacySqlDatasetFill = true;
            try
            {
                using var legacy = buildLegacyTwin();
                CrystalDatasetComparer.LogComparisonIfNeeded(LogFileName, LogTag, context, legacy, candidate);
            }
            finally
            {
                _forceLegacySqlDatasetFill = false;
            }
        }

        private SystemDataSet BuildDataset(long importId, long? pran, bool skipShadowValidation = false)
        {
            LogPipelineSettingsOnce();
            LogInfo($"BuildDataset started. ImportId={importId}, Pran={pran?.ToString() ?? "(null)"}.");
            try
            {
                var ds = FillNonSubscriberTablesParallel(importId, pran, null, null, null, null);
                LogInfo($"BuildDataset completed. ReportQueryRows={GetRowCount(ds, "ReportQuery")}.");

                if (!skipShadowValidation)
                {
                    MaybeShadowValidateDatasetTwin(
                        $"Tier1NonSub ImportId={importId} Pran={pran?.ToString() ?? "null"}",
                        importId,
                        () => BuildDataset(importId, pran, skipShadowValidation: true),
                        ds);
                }

                return ds;
            }
            catch (Exception ex)
            {
                LogWarning(
                    $"Parallel table SQL load failed for single PRAN; using sequential. {ex.GetBaseException().Message}");
                return BuildDatasetSequential(importId, pran);
            }
        }

        private SystemDataSet BuildDatasetSequential(long importId, long? pran)
        {
            StateTier1GlobalSortHelper.EnsureSortIndexFresh(importId, StateTier1SortCategory.NonSubscriber);
            StateTier1GlobalSortHelper.EnsureT1NonSubUniverseSnapshotFresh(importId);
            StateTier1GlobalSortHelper.EnsureT1NonSubSchemeSnapshotFresh(importId);
            StateTier1GlobalSortHelper.EnsureT1NonSubNomineeSnapshotFresh(importId);
            StateTier1GlobalSortHelper.EnsureT1NonSubStatementFySnapshotFresh(importId);
            var ds = StateTier1SubscribersReportDataSetBuilder.CreateStructure();
            using var cn = Db.OpenProtean();
            Fill(ds, cn, "SP_T1_NON_SUBSCRIBER_REPORT", "ReportQuery", importId, pran, null, null, required: true);
            Fill(ds, cn, "SP_STATEMENT_DATE_NON", "StatementDate", importId, pran, null, null);
            Fill(ds, cn, "SP_FIRST_SCHEME_NON", "FirstScheme", importId, pran, null, null);
            Fill(ds, cn, "SP_SECOND_SCHEME_NON", "SecondScheme", importId, pran, null, null);
            Fill(ds, cn, "SP_THIRD_SCHEME_NON", "ThirdScheme", importId, pran, null, null);
            Fill(ds, cn, "SP_FORTH_SCHEME_NON", "ForthScheme", importId, pran, null, null);
            Fill(ds, cn, "SP_CONTRIBUTION_QUERY_NON", "ContributionQuery", importId, pran, null, null);
            Fill(ds, cn, "SP_ACCT_MANAGEMENT_NON", "AcctManagement", importId, pran, null, null);
            Fill(ds, cn, "SP_TRANSACTION_QUERY_NON", "TransactionQuery", importId, pran, null, null);
            Fill(ds, cn, "SP_NOMINEE_QUERY_NON", "NomineeQuery", importId, pran, null, null);
            Fill(ds, cn, "SP_SUMMARY_QUERY_NON", "SummaryQuery", importId, pran, null, null);
            EnsureStatementDateLinkKeys(ds, pran);
            EnsureQrImagePaths(ds);
            ApplySchemeSuppressionFix(ds);
            StateTier1TransactionQueryCrystalHelper.FinishTransactionQueryForCrystalExport(ds, LogInfo);
            return ds;
        }

        private SystemDataSet BuildDatasetRange(long importId, long startPran, long endPran)
        {
            LogPipelineSettingsOnce();
            LogInfo(
                $"BuildDatasetRange started. ImportId={importId}, StartPran={startPran}, EndPran={endPran}, " +
                $"Thread={System.Threading.Thread.CurrentThread.ManagedThreadId}.");
            try
            {
                var ds = FillNonSubscriberTablesParallel(importId, null, startPran, endPran, null, null);
                LogInfo($"BuildDatasetRange completed. ReportQueryRows={GetRowCount(ds, "ReportQuery")}.");
                return ds;
            }
            catch (Exception ex)
            {
                LogWarning(
                    $"Parallel table SQL load failed for PRAN range; using sequential. {ex.GetBaseException().Message}");
                return BuildDatasetRangeSequential(importId, startPran, endPran);
            }
        }

        private SystemDataSet BuildDatasetRangeSequential(long importId, long startPran, long endPran)
        {
            var ds = StateTier1SubscribersReportDataSetBuilder.CreateStructure();
            StateTier1GlobalSortHelper.EnsureSortIndexFresh(importId, StateTier1SortCategory.NonSubscriber);
            StateTier1GlobalSortHelper.EnsureT1NonSubUniverseSnapshotFresh(importId);
            StateTier1GlobalSortHelper.EnsureT1NonSubSchemeSnapshotFresh(importId);
            StateTier1GlobalSortHelper.EnsureT1NonSubNomineeSnapshotFresh(importId);
            StateTier1GlobalSortHelper.EnsureT1NonSubStatementFySnapshotFresh(importId);
            using var cn = Db.OpenProtean();
            Fill(ds, cn, "SP_T1_NON_SUBSCRIBER_REPORT", "ReportQuery", importId, null, startPran, endPran, required: true);
            Fill(ds, cn, "SP_STATEMENT_DATE_NON", "StatementDate", importId, null, startPran, endPran);
            Fill(ds, cn, "SP_FIRST_SCHEME_NON", "FirstScheme", importId, null, startPran, endPran);
            Fill(ds, cn, "SP_SECOND_SCHEME_NON", "SecondScheme", importId, null, startPran, endPran);
            Fill(ds, cn, "SP_THIRD_SCHEME_NON", "ThirdScheme", importId, null, startPran, endPran);
            Fill(ds, cn, "SP_FORTH_SCHEME_NON", "ForthScheme", importId, null, startPran, endPran);
            Fill(ds, cn, "SP_CONTRIBUTION_QUERY_NON", "ContributionQuery", importId, null, startPran, endPran);
            Fill(ds, cn, "SP_ACCT_MANAGEMENT_NON", "AcctManagement", importId, null, startPran, endPran);
            Fill(ds, cn, "SP_TRANSACTION_QUERY_NON", "TransactionQuery", importId, null, startPran, endPran);
            Fill(ds, cn, "SP_NOMINEE_QUERY_NON", "NomineeQuery", importId, null, startPran, endPran);
            Fill(ds, cn, "SP_SUMMARY_QUERY_NON", "SummaryQuery", importId, null, startPran, endPran);
            EnsureStatementDateLinkKeys(ds, null);
            EnsureQrImagePaths(ds);
            ApplySchemeSuppressionFix(ds);
            StateTier1TransactionQueryCrystalHelper.FinishTransactionQueryForCrystalExport(ds, LogInfo);
            return ds;
        }

        private SystemDataSet BuildDatasetForPrans(
            long importId,
            IReadOnlyCollection<long> selectedPrans,
            int? globalStartRow = null,
            int? globalEndRow = null)
        {
            LogInfo(
                $"BuildDatasetForPrans start. ImportId={importId}, " +
                $"InputPrans={selectedPrans?.Count ?? 0}, Thread={System.Threading.Thread.CurrentThread.ManagedThreadId}.");

            var globalPranOrder = PranBatchingHelper.DeduplicatePreserveOrder(selectedPrans ?? Array.Empty<long>());

            var directRowWindowNoPranList =
                globalStartRow.HasValue &&
                globalEndRow.HasValue &&
                Tier1MainReportSupportsRowParameters("SP_T1_NON_SUBSCRIBER_REPORT") &&
                globalPranOrder.Count == 0;
            if (!directRowWindowNoPranList &&
                (!_batchPipelineAssumeGlobalSortFresh || importId != _batchPipelineAssumeGlobalSortImportId))
                StateTier1GlobalSortHelper.EnsureSortIndexFresh(importId, StateTier1SortCategory.NonSubscriber);

            // SP_T1_NON_SUBSCRIBER_REPORT (row-window branch) reads
            // dbo.State_T1NonSub_UniverseSnapshot. Make sure it is current; the
            // call is in-process cached and serialized per-import, so concurrent
            // batch workers hit a no-op after the first.
            StateTier1GlobalSortHelper.EnsureT1NonSubUniverseSnapshotFresh(importId);
            StateTier1GlobalSortHelper.EnsureT1NonSubSchemeSnapshotFresh(importId);
            StateTier1GlobalSortHelper.EnsureT1NonSubNomineeSnapshotFresh(importId);
            StateTier1GlobalSortHelper.EnsureT1NonSubStatementFySnapshotFresh(importId);

            if (globalStartRow.HasValue != globalEndRow.HasValue)
                throw new ArgumentException("globalStartRow and globalEndRow must both be provided or both omitted.");

            if (globalStartRow.HasValue && globalEndRow.HasValue &&
                Tier1MainReportSupportsRowParameters("SP_T1_NON_SUBSCRIBER_REPORT"))
            {
                var windowed = BuildDatasetRowWindow(importId, globalPranOrder, globalStartRow.Value, globalEndRow.Value);
                LogInfo($"BuildDatasetForPrans completed (row window). ReportQueryRows={GetRowCount(windowed, "ReportQuery")}.");
                return windowed;
            }

            if (globalPranOrder.Count == 0)
                throw new InvalidOperationException("No PRANs were provided for dataset loading.");

            if (globalStartRow.HasValue && globalEndRow.HasValue)
            {
                LogWarning(
                    "SP_T1_NON_SUBSCRIBER_REPORT does not expose @StartRow and @EndRow on the database (or probe failed). " +
                    "Using PRAN-range batch load instead. Deploy SQL_State_Report_Objects.sql so the main report honors RowNo windows " +
                    "and satellite procs stay aligned; until then exports use wider SQL scans but correct PRAN slicing.");
                return BuildDatasetForPrans(importId, selectedPrans, null, null);
            }

            var pransSorted = globalPranOrder.OrderBy(p => p).ToList();
            var minPran = pransSorted[0];
            var maxPran = pransSorted[pransSorted.Count - 1];

            var shardRanges = BuildPranRangeShards(pransSorted);
            if (shardRanges.Count <= 1)
            {
                var raw = BuildDatasetRange(importId, minPran, maxPran);
                var sliced = PranBatchingHelper.SliceDatasetByPrans(raw, globalPranOrder);
                raw.Dispose();
                PranBatchingHelper.ReorderDataSetByPranOrder(sliced, globalPranOrder);
                return sliced;
            }

            LogInfo(
                $"BuildDatasetForPrans using sharded range load. ImportId={importId}, Prans={globalPranOrder.Count}, " +
                $"Shards={shardRanges.Count}, MinPran={minPran}, MaxPran={maxPran}.");

            var shardWorkerCount = CrystalCentralTemplateMemoryHelper.IsStrictMemoryModeActive
                ? 1
                : Math.Max(
                    1,
                    Math.Min(
                        shardRanges.Count,
                        Math.Min(NonSubscriberParallelPranShardLoads, Environment.ProcessorCount)));
            var shardDatasets = new SystemDataSet[shardRanges.Count];
            if (shardWorkerCount <= 1)
            {
                LogInfo($"Sharded PRAN-range SQL: serial shard loads ({shardRanges.Count} shards, central memory-safe mode={CrystalCentralTemplateMemoryHelper.IsStrictMemoryModeActive}).");
                for (var index = 0; index < shardRanges.Count; index++)
                {
                    var shard = shardRanges[index];
                    shardDatasets[index] = BuildDatasetRange(importId, shard.StartPran, shard.EndPran);
                }
            }
            else
            {
                var shardOptions = new ParallelOptions { MaxDegreeOfParallelism = shardWorkerCount };
                LogInfo(
                    $"Sharded PRAN-range SQL: parallel shard loads={shardWorkerCount} (of {shardRanges.Count} shards).");
                Parallel.For(0, shardRanges.Count, shardOptions, index =>
                {
                    var shard = shardRanges[index];
                    shardDatasets[index] = BuildDatasetRange(importId, shard.StartPran, shard.EndPran);
                });
            }

            SystemDataSet merged = null;
            try
            {
                for (var si = 0; si < shardDatasets.Length; si++)
                {
                    var shardDs = shardDatasets[si];
                    if (shardDs == null)
                        continue;
                    if (merged == null)
                    {
                        merged = shardDs;
                        shardDatasets[si] = null;
                    }
                    else
                    {
                        MergeDatasetTables(merged, shardDs);
                        shardDs.Dispose();
                        shardDatasets[si] = null;
                    }
                }
            }
            finally
            {
                foreach (var shardDs in shardDatasets)
                    shardDs?.Dispose();
            }

            if (merged == null)
                return BuildDatasetRange(importId, minPran, maxPran);

            var exact = PranBatchingHelper.SliceDatasetByPrans(merged, globalPranOrder);
            merged.Dispose();
            PranBatchingHelper.ReorderDataSetByPranOrder(exact, globalPranOrder);
            return exact;
        }

        private SystemDataSet BuildDatasetRowWindow(
            long importId,
            IReadOnlyList<long> globalPranOrder,
            int startRow,
            int endRow)
        {
            var rowSpan = endRow - startRow + 1;
            if (rowSpan <= 0)
                throw new ArgumentOutOfRangeException(nameof(endRow), "Row window must include at least one row.");

            var totalHint = _batchPipelineTotalEligibleRecords;
            var chunkSize = NonSubscriberSqlRowWindowChunkSize;
            // Large batch spans: sequential 10k global row windows (same order as State_GlobalSortIndex) merged into one DataSet per PDF.
            var useMultiChunk = rowSpan > chunkSize;

            SystemDataSet ds;
            if (!useMultiChunk)
            {
                ds = TryCreateFilledNonSubscriberRowWindowSegment(importId, globalPranOrder, startRow, endRow);
                if (ds == null || GetRowCount(ds, "ReportQuery") == 0)
                {
                    ds?.Dispose();
                    LogWarning(
                        $"Row-window non-subscriber load returned no ReportQuery rows (ImportId={importId}, StartRow={startRow}, EndRow={endRow}). " +
                        "Falling back to PRAN-range batch without @StartRow/@EndRow (check State_GlobalSortIndex and SQL_State_Report_Objects.sql).");
                    return BuildDatasetForPrans(importId, globalPranOrder, null, null);
                }

                return FinalizeNonSubscriberRowWindowDataset(ds, globalPranOrder);
            }

            var segmentRanges = new List<(int SubStart, int SubEnd)>();
            for (var subStart = startRow; subStart <= endRow; subStart += chunkSize)
            {
                var subEnd = Math.Min(endRow, subStart + chunkSize - 1);
                segmentRanges.Add((subStart, subEnd));
            }

            var segmentCount = segmentRanges.Count;
            var parts = new SystemDataSet[segmentCount];
            var loadSw = Stopwatch.StartNew();
            try
            {
                var maxParallel = CrystalCentralTemplateMemoryHelper.IsStrictMemoryModeActive
                    ? 1
                    : Math.Max(1, Math.Min(NonSubscriberParallelSqlRowWindowChunks, segmentCount));
                if (!CrystalCentralTemplateMemoryHelper.IsStrictMemoryModeActive
                    && segmentCount > 1
                    && IsActiveTier1BatchPdfPipeline(importId))
                {
                    maxParallel = Math.Max(2, Math.Min(maxParallel, Tier1BatchPipelineMaxParallelRowWindowSqlChunks));
                }

                if (maxParallel <= 1)
                {
                    for (var i = 0; i < segmentCount; i++)
                    {
                        var (subStart, subEnd) = segmentRanges[i];
                        var part = TryCreateFilledNonSubscriberRowWindowSegment(importId, globalPranOrder, subStart, subEnd);
                        if (part == null || GetRowCount(part, "ReportQuery") == 0)
                        {
                            part?.Dispose();
                            throw new InvalidOperationException(
                                $"Non-subscriber chunked row-window returned no data. ImportId={importId}, SubStart={subStart}, SubEnd={subEnd}, " +
                                $"ChunkIndex={i + 1}/{segmentCount}, GlobalWindow=[{startRow},{endRow}].");
                        }

                        parts[i] = part;
                    }
                }
                else
                {
                    var parallelOptions = new ParallelOptions { MaxDegreeOfParallelism = maxParallel };
                    Parallel.For(0, segmentCount, parallelOptions, i =>
                    {
                        var (subStart, subEnd) = segmentRanges[i];
                        var part = TryCreateFilledNonSubscriberRowWindowSegment(importId, globalPranOrder, subStart, subEnd);
                        if (part == null || GetRowCount(part, "ReportQuery") == 0)
                        {
                            part?.Dispose();
                            throw new InvalidOperationException(
                                $"Non-subscriber chunked row-window returned no data. ImportId={importId}, SubStart={subStart}, SubEnd={subEnd}, " +
                                $"ChunkIndex={i + 1}/{segmentCount}, GlobalWindow=[{startRow},{endRow}].");
                        }

                        parts[i] = part;
                    });
                }
            }
            catch
            {
                foreach (var p in parts)
                    p?.Dispose();
                throw;
            }
            finally
            {
                loadSw.Stop();
            }

            SystemDataSet merged = null;
            var mergeSw = Stopwatch.StartNew();
            try
            {
                for (var i = 0; i < segmentCount; i++)
                {
                    var part = parts[i];
                    if (merged == null)
                        merged = part;
                    else
                    {
                        MergeDatasetTables(merged, part);
                        part.Dispose();
                    }

                    parts[i] = null;
                }
            }
            catch
            {
                merged?.Dispose();
                for (var j = 0; j < segmentCount; j++)
                    parts[j]?.Dispose();
                throw;
            }
            finally
            {
                mergeSw.Stop();
            }

            LogInfo(
                $"Tier-1 non-subscriber row-window loaded {segmentCount} SQL chunk(s) in parallel (max {Math.Min(NonSubscriberParallelSqlRowWindowChunks, segmentCount)}), " +
                $"up to {chunkSize} rows each, global rows {startRow}-{endRow}, eligible hint={totalHint}. " +
                $"SqlParallelMs={loadSw.ElapsedMilliseconds}, MergeMs={mergeSw.ElapsedMilliseconds}.");

            return FinalizeNonSubscriberRowWindowDataset(merged, globalPranOrder);
        }

        /// <summary>
        /// Loads one global row slice. Tries index-only bounds (APY-style) first, then PRAN min/max for compatibility.
        /// </summary>
        private SystemDataSet TryCreateFilledNonSubscriberRowWindowSegment(
            long importId,
            IReadOnlyList<long> globalPranOrder,
            int subStart,
            int subEnd)
        {
            var ds = StateTier1SubscribersReportDataSetBuilder.CreateStructure();
            using (var cn = Db.OpenProtean())
            {
                FillNonSubscriberRowWindowTables(ds, cn, importId, null, null, subStart, subEnd);
            }

            if (GetRowCount(ds, "ReportQuery") > 0)
                return ds;

            ds.Dispose();
            var pransSorted = globalPranOrder.OrderBy(p => p).ToList();
            if (pransSorted.Count == 0)
                return null;

            var minPran = pransSorted[0];
            var maxPran = pransSorted[pransSorted.Count - 1];
            ds = StateTier1SubscribersReportDataSetBuilder.CreateStructure();
            using (var cn = Db.OpenProtean())
            {
                FillNonSubscriberRowWindowTables(ds, cn, importId, minPran, maxPran, subStart, subEnd);
            }

            if (GetRowCount(ds, "ReportQuery") == 0)
            {
                ds.Dispose();
                return null;
            }

            return ds;
        }

        private void FillNonSubscriberRowWindowTables(
            SystemDataSet ds,
            SqlConnection cn,
            long importId,
            long? minPran,
            long? maxPran,
            int subStart,
            int subEnd)
        {
            try
            {
                using var filled = FillNonSubscriberTablesParallel(importId, null, minPran, maxPran, subStart, subEnd);
                TransferNonSubscriberTableRows(filled, ds);
            }
            catch (Exception ex)
            {
                LogWarning(
                    $"Parallel row-window table SQL failed; sequential fallback. {ex.GetBaseException().Message}");
                FillNonSubscriberRowWindowTablesSequential(ds, cn, importId, minPran, maxPran, subStart, subEnd);
            }
        }

        private void FillNonSubscriberRowWindowTablesSequential(
            SystemDataSet ds,
            SqlConnection cn,
            long importId,
            long? minPran,
            long? maxPran,
            int subStart,
            int subEnd)
        {
            Fill(ds, cn, "SP_T1_NON_SUBSCRIBER_REPORT", "ReportQuery", importId, null, minPran, maxPran, required: true, subStart, subEnd);
            Fill(ds, cn, "SP_STATEMENT_DATE_NON", "StatementDate", importId, null, minPran, maxPran, required: false, subStart, subEnd);
            Fill(ds, cn, "SP_FIRST_SCHEME_NON", "FirstScheme", importId, null, minPran, maxPran, required: false, subStart, subEnd);
            Fill(ds, cn, "SP_SECOND_SCHEME_NON", "SecondScheme", importId, null, minPran, maxPran, required: false, subStart, subEnd);
            Fill(ds, cn, "SP_THIRD_SCHEME_NON", "ThirdScheme", importId, null, minPran, maxPran, required: false, subStart, subEnd);
            Fill(ds, cn, "SP_FORTH_SCHEME_NON", "ForthScheme", importId, null, minPran, maxPran, required: false, subStart, subEnd);
            Fill(ds, cn, "SP_CONTRIBUTION_QUERY_NON", "ContributionQuery", importId, null, minPran, maxPran, required: false, subStart, subEnd);
            Fill(ds, cn, "SP_ACCT_MANAGEMENT_NON", "AcctManagement", importId, null, minPran, maxPran, required: false, subStart, subEnd);
            Fill(ds, cn, "SP_TRANSACTION_QUERY_NON", "TransactionQuery", importId, null, minPran, maxPran, required: false, subStart, subEnd);
            Fill(ds, cn, "SP_NOMINEE_QUERY_NON", "NomineeQuery", importId, null, minPran, maxPran, required: false, subStart, subEnd);
            Fill(ds, cn, "SP_SUMMARY_QUERY_NON", "SummaryQuery", importId, null, minPran, maxPran, required: false, subStart, subEnd);
        }

        private SystemDataSet FinalizeNonSubscriberRowWindowDataset(SystemDataSet ds, IReadOnlyList<long> globalPranOrder)
        {
            var hasCallerPranOrder = globalPranOrder != null && globalPranOrder.Count > 0;
            var pransSorted = hasCallerPranOrder
                ? globalPranOrder.OrderBy(p => p).ToList()
                : new List<long>();

            EnsureStatementDateLinkKeys(ds, null);
            EnsureQrImagePaths(ds);
            ApplySchemeSuppressionFix(ds);
            StateTier1TransactionQueryCrystalHelper.FinishTransactionQueryForCrystalExport(ds, LogInfo);

            if (!hasCallerPranOrder)
            {
                LogInfo(
                    "Tier-1 non-subscriber range dataset loaded directly by SQL row window; " +
                    "skipping client-side PRAN restrict/reorder. " +
                    $"ReportQuery={GetRowCount(ds, "ReportQuery")}, StatementDate={GetRowCount(ds, "StatementDate")}, " +
                    $"TransactionQuery={GetRowCount(ds, "TransactionQuery")}, ContributionQuery={GetRowCount(ds, "ContributionQuery")}.");
                return ds;
            }

            var reportTable = ds.Tables.Contains("ReportQuery") ? ds.Tables["ReportQuery"] : null;
            var allowedPransOrdered = new List<long>();

            if (reportTable != null)
            {
                var pranColumn = FindColumn(reportTable, "PRAN", "PRAN_NO", "PRAN_NUMBER");
                if (pranColumn != null)
                {
                    var seen = new HashSet<long>();
                    foreach (DataRow row in reportTable.Rows)
                    {
                        var pranValue = NormalizePran(row[pranColumn]);
                        if (!pranValue.HasValue || pranValue.Value <= 0)
                            continue;

                        if (seen.Add(pranValue.Value))
                            allowedPransOrdered.Add(pranValue.Value);
                    }
                }
            }

            if (allowedPransOrdered.Count == 0)
                allowedPransOrdered = pransSorted;

            RestrictDatasetToPrans(ds, allowedPransOrdered);
            PranBatchingHelper.ReorderDataSetByPranOrder(ds, allowedPransOrdered);

            LogInfo(
                $"Tier-1 non-subscriber range dataset aligned to {allowedPransOrdered.Count} PRANs (post restrict+reorder). " +
                $"ReportQuery={GetRowCount(ds, "ReportQuery")}, StatementDate={GetRowCount(ds, "StatementDate")}, " +
                $"TransactionQuery={GetRowCount(ds, "TransactionQuery")}, ContributionQuery={GetRowCount(ds, "ContributionQuery")}.");
            return ds;
        }

        private static List<(long StartPran, long EndPran)> BuildPranRangeShards(IReadOnlyList<long> pransSortedByNumber)
        {
            var ranges = new List<(long StartPran, long EndPran)>();
            if (pransSortedByNumber == null || pransSortedByNumber.Count == 0)
                return ranges;

            const int maxPransPerShard = 500;
            const long maxGapBetweenPrans = 10000;

            var shardStartIndex = 0;
            var previousPran = pransSortedByNumber[0];

            for (var index = 1; index < pransSortedByNumber.Count; index++)
            {
                var currentPran = pransSortedByNumber[index];

                // Keep sparse PRAN populations from turning into very wide range pulls.
                if (currentPran - previousPran > maxGapBetweenPrans)
                {
                    ranges.Add((pransSortedByNumber[shardStartIndex], pransSortedByNumber[index - 1]));
                    shardStartIndex = index;
                }

                var shardLength = (index - shardStartIndex) + 1;
                if (shardLength > maxPransPerShard)
                {
                    ranges.Add((pransSortedByNumber[shardStartIndex], pransSortedByNumber[index - 1]));
                    shardStartIndex = index;
                }

                previousPran = currentPran;
            }

            ranges.Add((pransSortedByNumber[shardStartIndex], pransSortedByNumber[pransSortedByNumber.Count - 1]));
            return ranges;
        }

        /// <summary>
        /// Appends all rows from <paramref name="source"/> into <paramref name="target"/> (matching schema).
        /// Uses <see cref="DataTable.Merge"/> instead of per-row <see cref="DataTable.ImportRow"/> — after parallel SQL,
        /// ImportRow was a major CPU bottleneck versus APY, which fills report tables directly without this merge step.
        /// </summary>
        private static void AppendDataTableRowsBulk(DataTable target, DataTable source)
        {
            if (target == null || source == null || source.Rows.Count == 0)
                return;

            var owner = target.DataSet;
            var priorConstraints = owner != null && owner.EnforceConstraints;
            if (owner != null)
                owner.EnforceConstraints = false;
            target.BeginLoadData();
            try
            {
                target.Merge(source, false, MissingSchemaAction.Ignore);
            }
            finally
            {
                try { target.EndLoadData(); } catch { }
                if (owner != null)
                {
                    try { owner.EnforceConstraints = priorConstraints; } catch { }
                }
            }
        }

        private static void MergeDatasetTables(SystemDataSet target, SystemDataSet source)
        {
            if (target == null || source == null)
                return;

            foreach (DataTable sourceTable in source.Tables)
            {
                if (!target.Tables.Contains(sourceTable.TableName))
                    continue;

                AppendDataTableRowsBulk(target.Tables[sourceTable.TableName], sourceTable);
            }
        }

        private static bool TryGetPranMinMax(IReadOnlyCollection<long> prans, out long minPran, out long maxPran)
        {
            minPran = 0;
            maxPran = 0;
            if (prans == null || prans.Count == 0)
                return false;

            var first = true;
            foreach (var p in prans)
            {
                if (first)
                {
                    minPran = maxPran = p;
                    first = false;
                }
                else
                {
                    if (p < minPran)
                        minPran = p;
                    if (p > maxPran)
                        maxPran = p;
                }
            }

            return true;
        }

        /// <summary>SQL + normalize only (no statement/transaction fixups or client filters). Returns input param count for filter logic.</summary>
        /// <param name="parallelQuietPreferDataReader">When <paramref name="quiet"/> is true (parallel 11-SP fill), if true use reader fill instead of adapter when <see cref="PreferSqlDataAdapterForParallelNonSubscriberFill"/> is on.</param>
        private static int FillSqlNormalizeOnly(
            SystemDataSet ds,
            SqlConnection cn,
            string procedure,
            string table,
            long importId,
            long? pran,
            long? startPran,
            long? endPran,
            bool required,
            int? reportRowStart,
            int? reportRowEnd,
            bool quiet,
            bool parallelQuietPreferDataReader = false)
        {
            if (!quiet)
            {
                LogInfo(
                    $"Fill: begin. LogicalProcedure='{procedure}', Table='{table}', ImportId={importId}, " +
                    $"Pran={pran?.ToString() ?? "(null)"}, StartPran={startPran?.ToString() ?? "(null)"}, " +
                    $"EndPran={endPran?.ToString() ?? "(null)"}, ReportRows={reportRowStart?.ToString() ?? "(null)"}-" +
                    $"{reportRowEnd?.ToString() ?? "(null)"}, Thread={System.Threading.Thread.CurrentThread.ManagedThreadId}.");
            }

            var resolveSw = Stopwatch.StartNew();
            var resolvedProcedure = ResolveProcedureName(cn, procedure, required);
            resolveSw.Stop();
            if (resolvedProcedure == null)
            {
                if (!quiet)
                    LogWarning($"Stored procedure '{procedure}' could not be resolved. Required={required}.");
                return 0;
            }

            if (!quiet && resolveSw.ElapsedMilliseconds > 200)
            {
                LogInfo(
                    $"Fill: resolve slow (connection/OBJECT_ID). Logical='{procedure}', ElapsedMs={resolveSw.ElapsedMilliseconds}.");
            }

            using var cmd = new SqlCommand(resolvedProcedure, cn)
            {
                CommandType = CommandType.StoredProcedure,
                CommandTimeout = 1800
            };

            var prepareSw = Stopwatch.StartNew();
            var inputParameterCount = PrepareStoredProcedureParameters(cmd, importId, pran, startPran, endPran, reportRowStart, reportRowEnd);
            prepareSw.Stop();
            if (!quiet && prepareSw.ElapsedMilliseconds > 200)
            {
                LogInfo(
                    $"Fill: parameter preparation slow (first use = SqlCommandBuilder.DeriveParameters). " +
                    $"Procedure='{resolvedProcedure}', ElapsedMs={prepareSw.ElapsedMilliseconds}.");
            }

            if (!quiet)
            {
                LogInfo(
                    $"Fill started. Procedure='{resolvedProcedure}', Table='{table}', ImportId={importId}, " +
                    $"Pran={pran?.ToString() ?? "(null)"}, StartPran={startPran?.ToString() ?? "(null)"}, EndPran={endPran?.ToString() ?? "(null)"}.");
            }

            if (inputParameterCount == 0)
            {
                if (!quiet)
                {
                    LogWarning(
                        $"Procedure '{resolvedProcedure}' exposes no input parameters. " +
                        "Executing without SQL-side filters and applying client-side filtering.");
                }
            }

            if (!quiet)
                LogInfo($"Resolved parameter snapshot for '{resolvedProcedure}': {DescribeParameters(cmd)}.");

            var sqlSw = Stopwatch.StartNew();
            var useParallelAdapter =
                quiet
                && PreferSqlDataAdapterForParallelNonSubscriberFill
                && !parallelQuietPreferDataReader;
            var useLegacyAdapter =
                _forceLegacySqlDatasetFill ||
                Settings.Default.UseLegacyDataSetMode ||
                useParallelAdapter;
            if (useLegacyAdapter)
            {
                using var da = new SqlDataAdapter(cmd);
                da.AcceptChangesDuringFill = false;
                var priorEnforceConstraints = ds.EnforceConstraints;
                ds.EnforceConstraints = false;
                var targetTable = ds.Tables.Contains(table) ? ds.Tables[table] : null;
                targetTable?.BeginLoadData();
                if (!quiet)
                    LogInfo($"Fill: executing DataAdapter.Fill into '{table}' for procedure '{resolvedProcedure}'...");
                try
                {
                    CrystalSqlFill.FillDataSetTable(da, ds, table, procedure, resolvedProcedure, importId);
                }
                finally
                {
                    try { targetTable?.EndLoadData(); } catch { }
                    try { ds.EnforceConstraints = priorEnforceConstraints; } catch { }
                }
            }
            else
            {
                var retries = Math.Max(0, Settings.Default.CrystalSqlTransientRetryCount);
                var priorEnforceConstraints = ds.EnforceConstraints;
                ds.EnforceConstraints = false;
                var targetTable = ds.Tables.Contains(table) ? ds.Tables[table] : null;
                targetTable?.BeginLoadData();
                try
                {
                    CrystalSqlFill.FillDataSetTableFromReader(
                        cmd,
                        ds,
                        table,
                        procedure,
                        resolvedProcedure,
                        importId,
                        retries);
                }
                finally
                {
                    try { targetTable?.EndLoadData(); } catch { }
                    try { ds.EnforceConstraints = priorEnforceConstraints; } catch { }
                }
            }

            sqlSw.Stop();
            if (!quiet)
            {
                LogInfo(
                    $"Fill SQL execution completed. Procedure='{resolvedProcedure}', Table='{table}', " +
                    $"SqlPath={(useLegacyAdapter ? "SqlDataAdapter" : "SqlDataReader")}, " +
                    $"SqlMs={sqlSw.ElapsedMilliseconds}.");
            }

            NormalizeLegacyCrystalColumns(ds, table);
            if (!quiet)
                LogInfo($"Fill normalization completed. Procedure='{resolvedProcedure}', Table='{table}'.");

            return inputParameterCount;
        }

        private static void Fill(
            SystemDataSet ds,
            SqlConnection cn,
            string procedure,
            string table,
            long importId,
            long? pran,
            long? startPran,
            long? endPran,
            bool required = false,
            int? reportRowStart = null,
            int? reportRowEnd = null)
        {
            var inputParameterCount = FillSqlNormalizeOnly(
                ds,
                cn,
                procedure,
                table,
                importId,
                pran,
                startPran,
                endPran,
                required,
                reportRowStart,
                reportRowEnd,
                quiet: false);

            if (string.Equals(table, "StatementDate", StringComparison.OrdinalIgnoreCase))
                EnsureStatementDateLinkKeys(ds, pran);

            if (string.Equals(table, "TransactionQuery", StringComparison.OrdinalIgnoreCase))
            {
                var dataTable = ds.Tables[table];
                EnsureTransactionQueryLinkKeys(dataTable, pran);
                StateTier1TransactionQueryCrystalHelper.EnsureCrystalLinkFieldSchema(dataTable);
                /* TId/ST/S come from SP_TRANSACTION_QUERY_NON; no post-processing on TransactionQuery. */
            }

            var filterStopwatch = Stopwatch.StartNew();
            var shouldApplyFilters = ShouldApplyClientSideFilters(ds, table, inputParameterCount, importId, pran, startPran, endPran);
            var removedRows = shouldApplyFilters
                ? ApplyRequestedFilters(ds, table, importId, pran, startPran, endPran)
                : 0;
            filterStopwatch.Stop();
            LogInfo(
                $"Fill client-side filtering completed. Procedure='{procedure}', Table='{table}', Applied={shouldApplyFilters}, " +
                $"RowsRemoved={removedRows}, ElapsedMs={filterStopwatch.ElapsedMilliseconds}.");
            if (inputParameterCount > 0 && removedRows > 0)
            {
                LogWarning(
                    $"Procedure '{procedure}' returned rows outside requested filters for table '{table}'. " +
                    $"Client-side filtering removed {removedRows} rows.");
            }
            LogInfo($"Fill completed. Table='{table}', Rows={GetRowCount(ds, table)}, DistinctPrans={GetDistinctPranCount(ds, table)}, PranSample={GetPranSample(ds, table)}.");
            if (string.Equals(table, "ReportQuery", StringComparison.OrdinalIgnoreCase))
                LogInfo($"ReportQuery sample after normalization: {DescribeReportQuerySample(ds.Tables[table])}.");
            if (removedRows > 0)
            {
                LogInfo(
                    $"Client-side filtering applied. Table='{table}', ImportId={importId}, RequestedPran={pran?.ToString() ?? "(null)"}, " +
                    $"StartPran={startPran?.ToString() ?? "(null)"}, EndPran={endPran?.ToString() ?? "(null)"}, " +
                    $"RowsRemoved={removedRows}, RowsRemaining={GetRowCount(ds, table)}, DistinctPransAfter={GetDistinctPranCount(ds, table)}.");
            }
        }

        private static bool ShouldApplyClientSideFilters(
            SystemDataSet ds,
            string tableName,
            int inputParameterCount,
            long importId,
            long? pran,
            long? startPran,
            long? endPran)
        {
            if (ds == null || string.IsNullOrWhiteSpace(tableName) || !ds.Tables.Contains(tableName))
                return false;

            if (inputParameterCount == 0)
                return true;

            var table = ds.Tables[tableName];
            if (table.Rows.Count == 0)
                return false;

            if (HasFilterLeakInSample(table, tableName, importId, pran, startPran, endPran))
            {
                LogWarning(
                    $"Potential filter leakage detected in sample rows for table '{tableName}'. " +
                    "Running full client-side filtering for safety.");
                return true;
            }

            return false;
        }

        private static bool HasFilterLeakInSample(
            DataTable table,
            string tableName,
            long importId,
            long? pran,
            long? startPran,
            long? endPran)
        {
            if (table == null || table.Rows.Count == 0)
                return false;

            var importColumn = FindColumn(table, "ImportId", "IMPORTID");
            var pranColumn = FindColumn(table, "PRAN", "PRAN_NO", "PRAN_NUMBER");
            if (pranColumn == null && string.Equals(tableName, "TransactionQuery", StringComparison.OrdinalIgnoreCase))
                pranColumn = FindColumn(table, "Id", "ID");

            bool RowLeaks(DataRow row)
            {
                if (importColumn != null)
                {
                    var rowImportId = NormalizePran(row[importColumn]);
                    if (rowImportId.HasValue && rowImportId.Value != importId)
                        return true;
                }

                if (pranColumn == null)
                    return false;

                var rowPran = NormalizePran(row[pranColumn]);
                if (pran.HasValue && rowPran != pran.Value)
                    return true;

                if (startPran.HasValue && (!rowPran.HasValue || rowPran.Value < startPran.Value))
                    return true;

                if (endPran.HasValue && (!rowPran.HasValue || rowPran.Value > endPran.Value))
                    return true;

                return false;
            }

            var sampleSize = Math.Min(32, table.Rows.Count);
            for (var i = 0; i < sampleSize; i++)
            {
                if (RowLeaks(table.Rows[i]))
                    return true;
            }

            for (var i = Math.Max(sampleSize, table.Rows.Count - sampleSize); i < table.Rows.Count; i++)
            {
                if (RowLeaks(table.Rows[i]))
                    return true;
            }

            return false;
        }

        private static void EnsureQrImagePaths(SystemDataSet ds)
        {
            if (!ds.Tables.Contains("ReportQuery"))
            {
                LogWarning("EnsureQrImagePaths skipped because ReportQuery table is missing.");
                return;
            }

            var reportTable = ds.Tables["ReportQuery"];

            if (!reportTable.Columns.Contains("ImagePath"))
                reportTable.Columns.Add("ImagePath", typeof(string));
            if (!reportTable.Columns.Contains("PRANPATH"))
                reportTable.Columns.Add("PRANPATH", typeof(string));

            var imageColumn = FindColumn(reportTable, "ImagePath");
            var pinColumn = FindColumn(reportTable,
                "Subscriber Correspondence PIN Code",
                "SUBSCRIBER_CORR_PIN_CODE",
                "PINCODE",
                "Pincode");

            if (imageColumn == null && pinColumn == null)
            {
                LogWarning("EnsureQrImagePaths could not find ImagePath or pincode columns in ReportQuery.");
                foreach (DataRow row in reportTable.Rows)
                {
                    if (imageColumn != null)
                        row[imageColumn] = string.Empty;
                    else
                        row["ImagePath"] = string.Empty;
                    row["PRANPATH"] = string.Empty;
                }
                return;
            }

            var qrFolder = GetQrFolder();
            var pincodesToGenerate = new List<string>();
            foreach (DataRow row in reportTable.Rows)
            {
                var resolvedPath = NormalizeImagePath(imageColumn == null ? null : row[imageColumn]);

                if (string.IsNullOrWhiteSpace(resolvedPath) && pinColumn != null)
                {
                    var pincode = NormalizePincode(row[pinColumn]);
                    if (!string.IsNullOrWhiteSpace(pincode))
                    {
                        resolvedPath = Path.Combine(qrFolder, $"{pincode}.png");
                        pincodesToGenerate.Add(pincode);
                    }
                }

                row["ImagePath"] = resolvedPath ?? string.Empty;
                row["PRANPATH"] = string.Empty;
            }

            if (pincodesToGenerate.Count > 0)
            {
                var distinctPincodes = pincodesToGenerate
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                LogInfo($"EnsureQrImagePaths resolved {distinctPincodes.Count} distinct pincodes.");
                EnsureQrCodes(distinctPincodes);
            }
        }

        private static void ApplySchemeSuppressionFix(SystemDataSet ds)
        {
            if (!EnableSchemeSuppressionFix || ds == null)
                return;

            var schemeCount = TryGetSchemeCount(ds);
            PruneEmptySchemeRows(ds);
            schemeCount ??= ComputeSchemeCountFromData(ds);
            if (schemeCount.HasValue)
                SuppressExtraSchemeTables(ds, schemeCount.Value);
        }

        private static int? TryGetSchemeCount(SystemDataSet ds)
        {
            var countFromTables = TryGetSchemeCountFromTables(ds);
            if (countFromTables.HasValue)
                return countFromTables;

            return null;
        }

        private static int? TryGetSchemeCountFromTables(SystemDataSet ds)
        {
            if (ds == null)
                return null;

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
                    if (TryGetInt(row[column], out var value) && value > max)
                        max = value;
                }
            }

            return max > 0 ? max : (int?)null;
        }

        private static int? ComputeSchemeCountFromData(SystemDataSet ds)
        {
            if (ds == null)
                return null;

            var maxIndex = 0;
            for (var index = 0; index < SchemeTableNames.Length; index++)
            {
                var tableName = SchemeTableNames[index];
                if (!ds.Tables.Contains(tableName))
                    continue;

                var table = ds.Tables[tableName];
                var hasRows = table.Rows.Cast<DataRow>().Any(row => !IsEmptySchemeRow(row));
                if (hasRows)
                    maxIndex = index + 1;
            }

            return maxIndex > 0 ? maxIndex : (int?)null;
        }

        private static void PruneEmptySchemeRows(SystemDataSet ds)
        {
            if (ds == null)
                return;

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
                LogInfo($"Scheme suppression removed {rowsToRemove.Count} empty rows from '{tableName}'.");
            }
        }

        private static bool IsEmptySchemeRow(DataRow row)
        {
            if (row?.Table == null)
                return true;

            var schemeColumn = FindColumn(row.Table, "Scheme", "SCHEME_NAME");
            if (schemeColumn != null && HasValue(row[schemeColumn]))
                return false;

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
                    return false;
            }

            return true;
        }

        private static void SuppressExtraSchemeTables(SystemDataSet ds, int schemeCount)
        {
            if (ds == null || schemeCount <= 0)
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
                LogInfo($"Scheme suppression cleared '{tableName}' because schemeCount={schemeCount}.");
            }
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

        private static bool TryGetInt(object value, out int result)
        {
            result = 0;
            if (value == null || value == DBNull.Value)
                return false;

            switch (value)
            {
                case int i:
                    result = i;
                    return true;
                case long l:
                    if (l > int.MaxValue || l < int.MinValue)
                        return false;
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

        public void GenerateSinglePranPdf(long pran, long importId, string outputFolder)
        {
            var runOutputFolder = RunOutputFolderHelper.ResolvePerImportSubfolder(outputFolder, importId, useProtean: true);
            LogInfo($"GenerateSinglePranPdf started. ImportId={importId}, Pran={pran}, OutputFolder='{runOutputFolder}'.");
            CrystalRuntimeHelper.EnsureRuntimeAvailable();
            LogInfo("Crystal runtime pre-check passed for single PRAN export.");
            Environment.SetEnvironmentVariable("TEMP", @"D:/CrystalTemp", EnvironmentVariableTarget.Process);
            Environment.SetEnvironmentVariable("TMP", @"D:/CrystalTemp", EnvironmentVariableTarget.Process);
            Directory.CreateDirectory(@"D:/CrystalTemp");
            LogInfo("Crystal temp environment configured for single PRAN export.");

            var ds = BuildDataset(importId, pran);

            if (ds.Tables["ReportQuery"].Rows.Count == 0)
            {
                LogWarning($"GenerateSinglePranPdf found no data. ImportId={importId}, Pran={pran}.");
                throw new InvalidOperationException("No state tier-1 subscriber data found for this PRAN.");
            }

            using var rpt = new ReportDocument();
            rpt.Load(StateTier1CrystalReportPathHelper.ResolveReportPath(ds));
            LogInfo("Crystal report loaded for single PRAN export.");

            Directory.CreateDirectory(runOutputFolder);

            var stem = BatchOutputFileNameHelper.BuildFileStem(importId, useProtean: true, categoryToken: "T1_NONSUBSCRIBER");
            var fileName = Path.Combine(runOutputFolder, $"{stem}_{pran}.pdf");

            rpt.PrintOptions.NoPrinter = true;
            rpt.PrintOptions.PaperOrientation = PaperOrientation.Portrait;
            rpt.ReportOptions.EnableSaveDataWithReport = false;
            rpt.ReportOptions.EnableUseDummyData = false;

            using (BindReportTablesForExport(rpt, ds, SkipCrystalRefreshAfterPushBindUnlessLegacy))
            {
                ExportPdfToDisk(rpt, fileName);
            }

            rpt.Close();
            fileName = OutputFolderHelper.RoutePdfByPageCount(fileName);
            CompletedPranArchiver.ArchiveCompletedPrans(importId, new[] { pran }, useProtean: true, logTag: LogTag);
            LogInfo($"Single PRAN PDF exported. File='{fileName}'.");
            ds.Dispose();
            LogInfo($"GenerateSinglePranPdf completed. ImportId={importId}, Pran={pran}.");
        }

        public void GenerateSinglePranPdf(long pran, long importId, string outputFolder, GenerationControl control)
        {
            var runOutputFolder = RunOutputFolderHelper.ResolvePerImportSubfolder(outputFolder, importId, useProtean: true);
            LogInfo($"GenerateSinglePranPdf started. ImportId={importId}, Pran={pran}, OutputFolder='{runOutputFolder}'.");
            CrystalRuntimeHelper.EnsureRuntimeAvailable();
            LogInfo("Crystal runtime pre-check passed for single PRAN export.");
            OutputFolderHelper.PrepareCrystalTemp();
            LogInfo("Crystal temp environment configured for single PRAN export.");

            control?.WaitIfPaused();
            control?.ThrowIfCanceled();

            using var ds = BuildDataset(importId, pran);

            if (ds.Tables["ReportQuery"].Rows.Count == 0)
            {
                LogWarning($"GenerateSinglePranPdf found no data. ImportId={importId}, Pran={pran}.");
                throw new InvalidOperationException("No state tier-1 subscriber data found for this PRAN.");
            }

            using var rpt = new ReportDocument();
            rpt.Load(StateTier1CrystalReportPathHelper.ResolveReportPath(ds));
            LogInfo("Crystal report loaded for single PRAN export.");

            Directory.CreateDirectory(runOutputFolder);

            var stem = BatchOutputFileNameHelper.BuildFileStem(importId, useProtean: true, categoryToken: "T1_NONSUBSCRIBER");
            var fileName = Path.Combine(runOutputFolder, $"{stem}_{pran}.pdf");

            rpt.PrintOptions.NoPrinter = true;
            rpt.PrintOptions.PaperOrientation = PaperOrientation.Portrait;
            rpt.ReportOptions.EnableSaveDataWithReport = false;
            rpt.ReportOptions.EnableUseDummyData = false;
            control?.WaitIfPaused();
            control?.ThrowIfCanceled();

            using (BindReportTablesForExport(rpt, ds, SkipCrystalRefreshAfterPushBindUnlessLegacy))
            {
                control?.WaitIfPaused();
                control?.ThrowIfCanceled();
                ExportPdfToDisk(rpt, fileName);
            }

            control?.ThrowIfCanceled();

            rpt.Close();
            fileName = OutputFolderHelper.RoutePdfByPageCount(fileName);
            CompletedPranArchiver.ArchiveCompletedPrans(importId, new[] { pran }, useProtean: true, logTag: LogTag);
            LogInfo($"Single PRAN PDF exported. File='{fileName}'.");
            LogInfo($"GenerateSinglePranPdf completed. ImportId={importId}, Pran={pran}.");
        }

        public bool HasReportData(long importId, long pran)
        {
            LogInfo($"HasReportData started. ImportId={importId}, Pran={pran}.");
            using var ds = StateTier1SubscribersReportDataSetBuilder.CreateStructure();
            using var cn = Db.OpenProtean();

            Fill(ds, cn, "SP_T1_NON_SUBSCRIBER_REPORT", "ReportQuery", importId, pran, null, null, required: true);

            var hasRow = ds.Tables.Contains("ReportQuery") && ds.Tables["ReportQuery"].Rows.Count > 0;
            LogInfo($"HasReportData completed. ImportId={importId}, Pran={pran}, HasRow={hasRow}.");
            return hasRow;
        }

        public void GenerateBatchPdf(long importId, string outputFolder, int batchSize, Action<int, string> progress, int workerCount = 0, int maxCrystalPdfExporters = 0)
        {
            GenerateBatchPdf(importId, outputFolder, batchSize, progress, null, null, 0, null, workerCount, maxCrystalPdfExporters, 0, null, false, null);
        }

        public void GenerateBatchPdf(
            long importId,
            string outputFolder,
            int batchSize,
            Action<int, string> progress,
            GenerationControl control,
            int workerCount = 0,
            int maxCrystalPdfExporters = 0)
        {
            GenerateBatchPdf(importId, outputFolder, batchSize, progress, control, null, 0, null, workerCount, maxCrystalPdfExporters, 0, null, false, null);
        }

        public void GenerateBatchPdf(
            long importId,
            string outputFolder,
            int batchSize,
            Action<int, string> progress,
            GenerationControl control,
            IReadOnlyList<BatchRange> overrideBatches,
            int startIndex,
            Action<int> onBatchCompleted,
            int workerCount = 0,
            int maxCrystalPdfExporters = 0,
            int precomputedEligibleTotalRecords = 0,
            IReadOnlyList<IReadOnlyCollection<long>> precomputedBatchPranSets = null,
            bool streamRowWindowsOnly = false,
            Action<int, bool, IReadOnlyList<BatchRange>> onMaterializedBatchPlan = null)
        {
            var runOutputFolder = RunOutputFolderHelper.ResolvePerImportSubfolder(outputFolder, importId, useProtean: true);
            LogInfo($"GenerateBatchPdf started. ImportId={importId}, OutputFolder='{runOutputFolder}', BatchSize={batchSize}.");
            LogInfo(
                $"GenerateBatchPdf execution context. Thread={Thread.CurrentThread.ManagedThreadId}, " +
                $"ApartmentState={Thread.CurrentThread.GetApartmentState()}.");
            if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
            {
                LogWarning(
                    "GenerateBatchPdf is not running on an STA thread. Crystal export stability can degrade " +
                    "on MTA threads.");
            }

            GenerateBatchPdfPipelined(
                importId,
                runOutputFolder,
                batchSize,
                progress,
                control,
                overrideBatches,
                startIndex,
                onBatchCompleted,
                workerCount,
                maxCrystalPdfExporters,
                precomputedEligibleTotalRecords,
                precomputedBatchPranSets,
                streamRowWindowsOnly,
                onMaterializedBatchPlan);
        }

        private void GenerateBatchPdfPipelined(
            long importId,
            string outputFolder,
            int batchSize,
            Action<int, string> progress,
            GenerationControl control,
            IReadOnlyList<BatchRange> overrideBatches,
            int startIndex,
            Action<int> onBatchCompleted,
            int workerCount,
            int maxCrystalPdfExporters,
            int precomputedEligibleTotalRecords,
            IReadOnlyList<IReadOnlyCollection<long>> precomputedBatchPranSets,
            bool streamRowWindowsOnly,
            Action<int, bool, IReadOnlyList<BatchRange>> onMaterializedBatchPlan)
        {
            try
            {
            Directory.CreateDirectory(outputFolder);
            progress?.Invoke(2, "Preparing batch plan (Crystal runtime loads after plan is ready)...");
            LogInfo("Tier-1 non-subscriber: parallel SQL + multi-STA Crystal pipeline.");

            var effectiveBatchSize = Math.Max(1, batchSize);
            if (effectiveBatchSize >= LargePdfBatchMemoryRiskRowThreshold)
            {
                LogWarning(
                    "Batch size 500 or larger: each PDF loads a very large multi-table DataSet; parallel Crystal export and SQL prefetch " +
                    "multiply native and managed memory (common cause of OOM and abrupt process exit). " +
                    $"Parallel PDF exporters are capped at {LargePdfBatchMaxParallelCrystalExporters} and concurrent SQL dataset builds are bounded. " +
                    "If the app is still unstable, use batch size 250 and/or a lower Worker Count.");
                if (effectiveBatchSize > 500)
                {
                    LogWarning(
                        "Batch size > 500: Crystal PDF export may fail with an abrupt process exit (native crash) or OutOfMemoryException. " +
                        "If the app closes with no error dialog, open D:\\NSDL_Protean_2026\\Logs\\last_operation_checkpoint.txt for the last step.");
                }
            }

            var requestedWorkerCount = Math.Max(1, workerCount > 0 ? workerCount : ParallelBatchWorkerCount);

            List<IReadOnlyCollection<long>> batchPranSets = null;
            var batches = new List<BatchRange>();
            int totalRecords;

            var hasPreparedPlan = overrideBatches != null &&
                overrideBatches.Count > 0 &&
                precomputedEligibleTotalRecords > 0;

            if (hasPreparedPlan)
            {
                progress?.Invoke(
                    5,
                    streamRowWindowsOnly
                        ? "Using prepared batch plan (streaming global row windows)..."
                        : "Using prepared batch plan (skipping duplicate planning SQL)...");
                totalRecords = precomputedEligibleTotalRecords;
                batches = overrideBatches
                    .Select(b => new BatchRange { StartPran = b.StartPran, EndPran = b.EndPran })
                    .ToList();

                if (streamRowWindowsOnly)
                {
                    batchPranSets = null;
                    LogInfo(
                        $"Reusing streamed batch plan. ImportId={importId}, EligibleCount={totalRecords}, BatchCount={batches.Count}.");
                }
                else if (precomputedBatchPranSets != null && precomputedBatchPranSets.Count == batches.Count)
                {
                    batchPranSets = precomputedBatchPranSets.ToList();
                    LogInfo(
                        $"Reusing in-memory batch PRAN sets. ImportId={importId}, BatchCount={batches.Count}.");
                }
                else if (totalRecords <= PranBatchingHelper.LargeImportAvoidFullMaterializationThreshold)
                {
                    var replan = PranBatchingHelper.CreateBatchPlanFromOrderedPrans(GetEligiblePrans(importId), effectiveBatchSize);
                    if (replan.BatchPranSets.Count == batches.Count)
                        batchPranSets = replan.BatchPranSets;
                    else
                    {
                        LogWarning(
                            $"Prepared plan batch count ({batches.Count}) does not match eligible PRAN chunks ({replan.BatchPranSets.Count}); " +
                            "will fetch PRAN windows per batch from SQL.");
                        batchPranSets = null;
                    }
                }
                else
                {
                    batchPranSets = null;
                }
            }
            else
            {
                var resolvedEligibleTotal = precomputedEligibleTotalRecords;
                if (resolvedEligibleTotal <= 0 &&
                    overrideBatches != null &&
                    overrideBatches.Count > 0 &&
                    effectiveBatchSize > 0)
                {
                    progress?.Invoke(4, "Resolving eligible PRAN count (one query; avoids full batch replan)...");
                    StateTier1GlobalSortHelper.EnsureSortIndexFresh(importId, StateTier1SortCategory.NonSubscriber);
                    resolvedEligibleTotal = GetEligiblePranCount(importId);
                }

                if (resolvedEligibleTotal > 0 &&
                    overrideBatches != null &&
                    overrideBatches.Count > 0)
                {
                    progress?.Invoke(5, "Using prepared PRAN batch plan (skipping duplicate plan SQL)...");
                    totalRecords = resolvedEligibleTotal;
                    batches = overrideBatches
                        .Select(b => new BatchRange { StartPran = b.StartPran, EndPran = b.EndPran })
                        .ToList();
                    if (totalRecords > PranBatchingHelper.LargeImportAvoidFullMaterializationThreshold ||
                        streamRowWindowsOnly)
                    {
                        batchPranSets = null;
                        LogInfo(
                            $"Large import (eligible={totalRecords}): skipping in-memory PRAN list; " +
                            $"streaming row windows (feed chunk {PranBatchingHelper.ImportPranFeedChunkRowSize}).");
                    }
                    else
                    {
                        var replan = PranBatchingHelper.CreateBatchPlanFromOrderedPrans(GetEligiblePrans(importId), effectiveBatchSize);
                        if (replan.BatchPranSets.Count == batches.Count)
                            batchPranSets = replan.BatchPranSets;
                        else
                        {
                            LogWarning(
                                $"Resume plan batch count ({batches.Count}) does not match eligible PRAN chunks ({replan.BatchPranSets.Count}); " +
                                "will fetch PRAN windows per batch from SQL.");
                            batchPranSets = null;
                        }
                    }
                }
                else
                {
                    StateTier1GlobalSortHelper.EnsureSortIndexFresh(importId, StateTier1SortCategory.NonSubscriber);
                    var countForPlan = GetEligiblePranCount(importId);
                    if (countForPlan == 0)
                        throw new InvalidOperationException("No eligible records found for the selected batch.");

                    if (countForPlan > PranBatchingHelper.LargeImportAvoidFullMaterializationThreshold ||
                        Tier1MainReportSupportsRowParameters("SP_T1_NON_SUBSCRIBER_REPORT"))
                    {
                        progress?.Invoke(
                            5,
                            countForPlan > PranBatchingHelper.LargeImportAvoidFullMaterializationThreshold
                                ? $"Preparing batch plan (large import: {countForPlan} PRANs — " +
                                  $"{PranBatchingHelper.ImportPranFeedChunkRowSize}-row SQL windows, PDF batch size {effectiveBatchSize})..."
                                : "Preparing batch plan (global row windows; skipping full eligible PRAN list)...");
                        (batches, totalRecords) = PranBatchingHelper.CreatePlaceholderBatchRangesForPdfBatches(countForPlan, effectiveBatchSize);
                        batchPranSets = null;
                        streamRowWindowsOnly = true;
                        LogInfo(
                            $"Batch plan ready (streamed). ImportId={importId}, EligibleCount={totalRecords}, BatchCount={batches.Count}.");
                    }
                    else
                    {
                        progress?.Invoke(5, "Preparing PRAN batches (single eligible-PRAN list)...");
                        var eligiblePrans = GetEligiblePrans(importId);
                        if (eligiblePrans.Count == 0)
                            throw new InvalidOperationException("No eligible records found for the selected batch.");

                        var plan = PranBatchingHelper.CreateBatchPlanFromOrderedPrans(eligiblePrans, effectiveBatchSize);
                        batches = plan.Batches;
                        batchPranSets = plan.BatchPranSets;
                        totalRecords = plan.TotalRecords;
                        if (batchPranSets.Count == 0)
                            throw new InvalidOperationException("Unable to resolve post-query batches for the selected import.");
                        LogInfo(
                            $"Batch plan ready from eligible list. ImportId={importId}, EligibleCount={totalRecords}, BatchCount={batches.Count}.");
                    }

                    if (overrideBatches != null && overrideBatches.Count == batches.Count)
                        batches = overrideBatches.ToList();
                }
            }

            onMaterializedBatchPlan?.Invoke(totalRecords, streamRowWindowsOnly, batches);

            LogInfo(
                $"GenerateBatchPdf prepared post-SQL batches. TotalRecords={totalRecords}, " +
                $"BatchCount={batches.Count}, BatchSize={effectiveBatchSize}.");

            Tier1PranFeedChunkLoader pranFeedLoader = null;
            if (totalRecords > PranBatchingHelper.LargeImportAvoidFullMaterializationThreshold)
            {
                pranFeedLoader = new Tier1PranFeedChunkLoader(
                    totalRecords,
                    (startRow, rowCount) => GetEligiblePranBatch(importId, startRow, rowCount),
                    PranBatchingHelper.ImportPranFeedChunkRowSize);
            }

            _batchPipelineTotalEligibleRecords = totalRecords;
            _batchPipelineAssumeGlobalSortImportId = importId;
            _batchPipelineAssumeGlobalSortFresh = true;
            lock (_nonSubscriberSqlPrewarmSessionLock)
            {
                _nonSubscriberSqlPrewarmSessionDone = false;
                _nonSubscriberSqlPrewarmSessionImportId = 0;
            }

            var prevGcLatency = GCSettings.LatencyMode;
            try
            {
                try
                {
                    GCSettings.LatencyMode = GCLatencyMode.SustainedLowLatency;
                }
                catch
                {
                    // ignore: host may disallow sustained low latency
                }

                var totalBatches = batches.Count;
                if (startIndex < 0)
                    startIndex = 0;
                if (startIndex >= totalBatches)
                    return;

                var candidateItems = batches
                    .Select((batch, index) => (Index: index, Batch: batch, Prans: batchPranSets == null ? null : batchPranSets[index]))
                    .Where(item => item.Index >= startIndex)
                    .ToList();
                var completedIndexes = new HashSet<int>();
                var workItems = new List<(int Index, BatchRange Batch, IReadOnlyCollection<long> Prans)>();
                foreach (var item in candidateItems)
                {
                    if (TryFindExistingBatchOutput(outputFolder, importId, item.Index + 1, effectiveBatchSize, out var existingFile))
                    {
                        completedIndexes.Add(item.Index);
                        LogInfo(
                            $"Batch export skipped because output already exists. " +
                            $"BatchNumber={item.Index + 1}, File='{existingFile}'.");
                        continue;
                    }

                    workItems.Add(item);
                }

                workItems.Sort((a, b) => a.Index.CompareTo(b.Index));

                var totalToProcess = workItems.Count;
                if (completedIndexes.Count > 0)
                {
                    progress?.Invoke(
                        8,
                        $"Found {completedIndexes.Count} already exported batch(es). " +
                        $"Processing remaining {totalToProcess} batch(es).");
                }

                if (totalToProcess == 0)
                {
                    var nextResumeIndex = startIndex;
                    while (completedIndexes.Contains(nextResumeIndex))
                        nextResumeIndex++;

                    onBatchCompleted?.Invoke(nextResumeIndex);
                    progress?.Invoke(100, "All remaining batches are already exported.");
                    LogInfo(
                        $"GenerateBatchPdf completed without pending work. ImportId={importId}, " +
                        $"BatchCount={batches.Count}, AlreadyExported={completedIndexes.Count}.");
                    return;
                }

                progress?.Invoke(6, "Initializing Crystal runtime...");
                CrystalRuntimeHelper.EnsureRuntimeAvailable();
                LogInfo("Crystal runtime pre-check passed for batch export.");
                OutputFolderHelper.PrepareCrystalTemp();

                var crystalExporterCapForLog = maxCrystalPdfExporters > 0
                    ? Math.Max(1, Math.Min(AbsoluteMaxCrystalPdfExporters, maxCrystalPdfExporters))
                    : Math.Min(
                        AbsoluteMaxCrystalPdfExporters,
                        Math.Max(DefaultMultipleCrystalPdfExporters, Math.Max(1, Environment.ProcessorCount) / 2));
                LogInfo(
                    "Tier-1 non-subscriber multi-batch: single pipelined run over all pending PDF batches (parallel SQL + parallel STA Crystal). " +
                    $"Pending={totalToProcess}, totalBatches={totalBatches}, requestedSqlWorkers={requestedWorkerCount}, " +
                    $"crystalExporterCap(config)={crystalExporterCapForLog}.");

                progress?.Invoke(
                    8,
                    "Starting reliable batch export (one batch SQL load, then PDF, then next batch).");

                PreparedBatchWorkItem BuildPreparedBatch(
                    (int Index, BatchRange Batch, IReadOnlyCollection<long> Prans) item,
                    string staWaveProgressTag)
                {
                    control?.WaitIfPaused();
                    control?.ThrowIfCanceled();

                    var batchNumber = item.Index + 1;
                    var selectedPrans = item.Prans;
                    var batchStartRow = (item.Index * effectiveBatchSize) + 1;
                    var batchEndRow = Math.Min(batchStartRow + effectiveBatchSize - 1, totalRecords);
                    var useRowWindowSql = streamRowWindowsOnly ||
                        Tier1MainReportSupportsRowParameters("SP_T1_NON_SUBSCRIBER_REPORT");

                    if (TryFindExistingBatchOutput(outputFolder, importId, batchNumber, effectiveBatchSize, out var skipExistingPdf))
                    {
                        LogInfo(
                            $"Batch load skipped: PDF already on disk (skips SQL and Crystal for this batch). " +
                            $"BatchNumber={batchNumber}, File='{skipExistingPdf}'.");
                        return new PreparedBatchWorkItem
                        {
                            Index = item.Index,
                            BatchNumber = batchNumber,
                            SelectedPrans = selectedPrans ?? Array.Empty<long>(),
                            DataSet = null
                        };
                    }

                    if ((selectedPrans == null || selectedPrans.Count == 0) && useRowWindowSql)
                    {
                        var rowWindowStartPercent = Math.Max(5, ((Math.Max(1, batchNumber) - 1) * 100) / Math.Max(1, totalBatches));
                        progress?.Invoke(
                            rowWindowStartPercent,
                            $"Batch {batchNumber}/{totalBatches}: {ProgressReportSqlClause} — global rows {batchStartRow}-{batchEndRow}...{staWaveProgressTag}");
                        LogInfo(
                            $"Batch SQL row-window load started. BatchNumber={batchNumber}, Rows={batchStartRow}-{batchEndRow}.");

                        var rowWindowLoadSw = Stopwatch.StartNew();
                        var rowWindowDataSet = ExecuteBatchSqlWithRetry(
                            $"load report data for batch {batchNumber}",
                            () => BuildDatasetForPrans(importId, Array.Empty<long>(), batchStartRow, batchEndRow));
                        rowWindowLoadSw.Stop();

                        selectedPrans = CompletedPranArchiver.ExtractPrans(rowWindowDataSet);
                        var rowWindowReportRows = rowWindowDataSet.Tables.Contains("ReportQuery") ? rowWindowDataSet.Tables["ReportQuery"].Rows.Count : 0;
                        LogInfo(
                            $"Batch SQL row-window load completed. BatchNumber={batchNumber}, Prans={selectedPrans.Count}, " +
                            $"ReportQueryRows={rowWindowReportRows}, ElapsedMs={rowWindowLoadSw.ElapsedMilliseconds}.");
                        if (rowWindowReportRows == 0)
                        {
                            LogWarning(
                                $"Batch {batchNumber}: ReportQuery is empty after row-window load. " +
                                $"Rows={batchStartRow}-{batchEndRow}, ImportId={importId}.");
                        }

                        return new PreparedBatchWorkItem
                        {
                            Index = item.Index,
                            BatchNumber = batchNumber,
                            SelectedPrans = selectedPrans,
                            DataSet = rowWindowDataSet
                        };
                    }

                    if (selectedPrans == null || selectedPrans.Count == 0)
                    {
                        var fetchPercent = Math.Max(5, ((Math.Max(1, batchNumber) - 1) * 100) / Math.Max(1, totalBatches));
                        progress?.Invoke(
                            Math.Min(95, fetchPercent),
                            $"Batch {batchNumber}/{totalBatches}: fetching PRAN list from database (this may take a while)...{staWaveProgressTag}");
                        selectedPrans = ExecuteBatchSqlWithRetry(
                            $"fetch PRAN list for batch {batchNumber}",
                            () => pranFeedLoader != null
                                ? pranFeedLoader.GetPransForPdfBatch(batchStartRow, effectiveBatchSize)
                                : GetEligiblePranBatch(importId, batchStartRow, effectiveBatchSize));
                        if (selectedPrans.Count == 0)
                            throw new InvalidOperationException($"Unable to resolve PRAN window for batch {batchNumber}.");
                    }

                    var batchStartPercent = Math.Max(5, ((Math.Max(1, batchNumber) - 1) * 100) / Math.Max(1, totalBatches));
                    progress?.Invoke(
                        batchStartPercent,
                        $"Batch {batchNumber}/{totalBatches}: {ProgressReportSqlClause} — {selectedPrans.Count} PRANs (11 procedures)...{staWaveProgressTag}");
                    var pranSpanLogged = TryGetPranMinMax(selectedPrans, out var logMinPran, out var logMaxPran);
                    LogInfo(
                        pranSpanLogged
                            ? $"Batch SQL load started. BatchNumber={batchNumber}, StartPran={logMinPran}, EndPran={logMaxPran}."
                            : $"Batch SQL load started. BatchNumber={batchNumber}, PRAN span n/a.");

                    var loadSw = Stopwatch.StartNew();
                    var dataSet = ExecuteBatchSqlWithRetry(
                        $"load report data for batch {batchNumber}",
                        () => BuildDatasetForPrans(importId, selectedPrans, batchStartRow, batchEndRow));
                    loadSw.Stop();

                    var reportRows = dataSet.Tables.Contains("ReportQuery") ? dataSet.Tables["ReportQuery"].Rows.Count : 0;
                    LogInfo(
                        $"Batch SQL load completed. BatchNumber={batchNumber}, Prans={selectedPrans.Count}, " +
                        $"ReportQueryRows={reportRows}, ElapsedMs={loadSw.ElapsedMilliseconds}.");
                    if (reportRows == 0)
                    {
                        LogWarning(
                            $"Batch {batchNumber}: ReportQuery is empty after BuildDatasetForPrans. " +
                            $"PransInBatch={selectedPrans.Count}, ImportId={importId}. " +
                            "If export continues with empty pages, check SP_T1_NON_SUBSCRIBER_REPORT range parameters and data.");
                    }

                    return new PreparedBatchWorkItem
                    {
                        Index = item.Index,
                        BatchNumber = batchNumber,
                        SelectedPrans = selectedPrans,
                        DataSet = dataSet
                    };
                }

                void ExportPreparedBatch(
                    PreparedBatchWorkItem prepared,
                    ref ReportDocument cachedReport,
                    string staWaveProgressTag,
                    Action<int, int> markBatchCompleted)
                {
                    var centralTemplateBatch =
                        CrystalCentralTemplateMemoryHelper.IsHighMemoryCentralTemplate(prepared.DataSet);
                    try
                    {
                        control?.WaitIfPaused();
                        control?.ThrowIfCanceled();

                        if (prepared.DataSet == null)
                        {
                            LogInfo(
                                $"Batch export skipped: no new DataSet (batch PDF already on disk after pre-check). " +
                                $"BatchNumber={prepared.BatchNumber}.");
                            markBatchCompleted(prepared.Index, prepared.BatchNumber);
                            return;
                        }

                        var batchStartPercent = Math.Max(5, ((Math.Max(1, prepared.BatchNumber) - 1) * 100) / Math.Max(1, totalBatches));
                        var exportStagePercent = Math.Min(95, Math.Max(6, batchStartPercent + 1));
                        progress?.Invoke(
                            exportStagePercent,
                            $"Batch {prepared.BatchNumber}/{totalBatches}: exporting PDF...{staWaveProgressTag}");

                        if (prepared.BatchNumber == 1)
                        {
                            LogHelper.WriteProcessCheckpoint(
                                "PipelinedExport",
                                "Handoff to Crystal (batch 1) - this is the first PDF in this run.");
                        }

                        if (centralTemplateBatch)
                        {
                            StateCrystalCentralReportDetectionHelper.TryAnalyze(prepared.DataSet, out var detection);
                            LogInfo(
                                $"Batch {prepared.BatchNumber}: crSGSS ({detection.ToLogSummary()}) — memory-safe export.");
                        }

                        var exportSw = Stopwatch.StartNew();
                        var batchReportPath = StateTier1CrystalReportPathHelper.ResolveReportPath(prepared.DataSet);
                        var fileName = ExportBatchReportReuseLoadedReport(
                            ref cachedReport,
                            batchReportPath,
                            prepared.DataSet,
                            outputFolder,
                            importId,
                            prepared.BatchNumber,
                            effectiveBatchSize,
                            fastPipelinedBatchExport: true);
                        exportSw.Stop();

                        fileName = OutputFolderHelper.RoutePdfByPageCount(fileName);
                        CompletedPranArchiver.ArchiveCompletedPrans(
                            importId,
                            prepared.SelectedPrans,
                            useProtean: true,
                            logTag: LogTag);
                        var exportMs = exportSw.ElapsedMilliseconds;
                        if (prepared.BatchNumber <= 2
                            || prepared.BatchNumber % CrystalExportCompletionLogEveryNBatches == 0
                            || exportMs >= CrystalExportCompletionSlowMs)
                        {
                            LogInfo(
                                $"Batch export completed. BatchNumber={prepared.BatchNumber}, " +
                                $"File='{fileName}', ExportMs={exportMs}.");
                        }

                        markBatchCompleted(prepared.Index, prepared.BatchNumber);
                    }
                    catch (Exception ex)
                    {
                        var detail = ex.GetBaseException().Message;
                        LogHelper.WriteProcessCheckpoint(
                            "ExportPreparedBatch",
                            $"Batch {prepared?.BatchNumber}: {ex.GetType().Name}: {detail}");
                        LogHelper.LogErrorToFile(LogFileName, LogTag, ex.ToString());
                        try
                        {
                            var batchLabel = Math.Max(1, prepared?.BatchNumber ?? 1);
                            var batchStartPercent = Math.Max(5, ((batchLabel - 1) * 100) / Math.Max(1, totalBatches));
                            var failPercent = Math.Min(95, Math.Max(6, batchStartPercent + 1));
                            progress?.Invoke(
                                failPercent,
                                $"Batch {batchLabel}/{totalBatches}: export failed - {detail}{staWaveProgressTag}");
                        }
                        catch
                        {
                            // never block error propagation on UI progress
                        }

                        throw;
                    }
                    finally
                    {
                        if (centralTemplateBatch && prepared.DataSet != null)
                        {
                            CrystalCentralTemplateMemoryHelper.DisposeExportDataSet(prepared.DataSet);
                            prepared.DataSet = null;
                            CrystalCentralTemplateMemoryHelper.TryReleaseProcessMemoryAfterCentralExport();
                        }
                    }
                }

                using var pipelineCts = CancellationTokenSource.CreateLinkedTokenSource(control?.Token ?? CancellationToken.None);
                var pipelineToken = pipelineCts.Token;

                lock (_nonSubscriberSqlPrewarmSessionLock)
                {
                    if (!_nonSubscriberSqlPrewarmSessionDone || _nonSubscriberSqlPrewarmSessionImportId != importId)
                    {
                        LogInfo(
                            "Tier-1 non-subscriber batch PDF: coordinator thread SQL metadata prewarm (STA workers skip duplicate DeriveParameters work).");
                        progress?.Invoke(9, "Preparing SQL (stored procedure metadata, one pass)...");
                        TryPrewarmNonSubscriberFillSqlCaches(importId, null, null, null, null, null);
                        _nonSubscriberSqlPrewarmSessionImportId = importId;
                        _nonSubscriberSqlPrewarmSessionDone = true;
                    }
                }

                var cpuForCrystal = Math.Max(1, Environment.ProcessorCount);
                var exporterCapLimit = maxCrystalPdfExporters > 0
                    ? Math.Max(1, Math.Min(AbsoluteMaxCrystalPdfExporters, maxCrystalPdfExporters))
                    : Math.Min(
                        AbsoluteMaxCrystalPdfExporters,
                        Math.Max(DefaultMultipleCrystalPdfExporters, cpuForCrystal / 2));

                // Size Crystal pool from total pending batches (not per sub-wave). Old PRAN-wave splitting could yield
                // waves of size 1 when each PDF held thousands of rows, which forced a single STA exporter.
                var crystalExportWorkers = Math.Max(1, Math.Min(totalToProcess, exporterCapLimit));
                if (effectiveBatchSize >= LargePdfBatchMemoryRiskRowThreshold)
                {
                    var before = crystalExportWorkers;
                    crystalExportWorkers = Math.Min(crystalExportWorkers, LargePdfBatchMaxParallelCrystalExporters);
                    if (before != crystalExportWorkers)
                    {
                        LogInfo(
                            $"Large PDF batch size ({effectiveBatchSize}): clamping Crystal STA exporters {before} → {crystalExportWorkers} for memory stability.");
                    }
                }

                crystalExportWorkers = StateTier1ExportConcurrencyLimits.ClampCrystalExporters(crystalExportWorkers, LogInfo);

                var effectiveSqlWorkers = ResolveEffectiveBatchWorkerCount(
                    requestedWorkerCount,
                    effectiveBatchSize,
                    totalToProcess);

                var cpuCapSql = Math.Max(16, Environment.ProcessorCount * 2);
                if (totalToProcess > 1)
                {
                    // Smaller PDF batches use less RAM per DataSet — allow more concurrent SQL loads per Crystal exporter
                    // so the bounded queue stays full and STA exporters spend less time idle.
                    var sqlLoadsPerCrystalExporter =
                        effectiveBatchSize > 0 && effectiveBatchSize < LargePdfBatchMemoryRiskRowThreshold ? 5 : 2;
                    var sqlToFeedPipeline = Math.Min(
                        totalToProcess,
                        Math.Max(
                            effectiveSqlWorkers,
                            Math.Min(cpuCapSql, Math.Max(2, crystalExportWorkers * sqlLoadsPerCrystalExporter))));
                    if (sqlToFeedPipeline > effectiveSqlWorkers)
                    {
                        LogInfo(
                            $"Multi-batch throughput: raising SQL parallelism {effectiveSqlWorkers} → {sqlToFeedPipeline} " +
                            $"(Crystal exporters={crystalExportWorkers}, pending batches={totalToProcess}).");
                        effectiveSqlWorkers = sqlToFeedPipeline;
                    }
                }

                if (effectiveBatchSize >= LargePdfBatchMemoryRiskRowThreshold && crystalExportWorkers > 0)
                {
                    var sqlCeiling = Math.Max(
                        4,
                        crystalExportWorkers * LargePdfBatchSqlParallelismPerCrystalExporter);
                    if (effectiveSqlWorkers > sqlCeiling)
                    {
                        LogInfo(
                            $"Large PDF batch size ({effectiveBatchSize}): limiting concurrent SQL dataset builds " +
                            $"{effectiveSqlWorkers} → {sqlCeiling} (fewer huge DataSets in flight at once).");
                        effectiveSqlWorkers = sqlCeiling;
                    }
                }

                effectiveSqlWorkers = StateTier1ExportConcurrencyLimits.ClampSqlWorkers(effectiveSqlWorkers, LogInfo);

                var rowEquivApprox = 0;
                foreach (var wit in workItems)
                    rowEquivApprox += EstimatePranCountForPdfWorkItem(wit, effectiveBatchSize, totalRecords);

                var queueCapacity = crystalExportWorkers <= 1
                    ? ReadyDatasetQueueCapacity
                    : Math.Max(
                        ReadyDatasetQueueCapacity,
                        Math.Min(NonSubscriberLargeVolumeQueueCap, effectiveSqlWorkers * crystalExportWorkers * 4));

                if (rowEquivApprox > NonSubscriberLargeVolumeRowThreshold)
                {
                    queueCapacity = Math.Max(
                        queueCapacity,
                        Math.Min(
                            NonSubscriberLargeVolumeQueueCap,
                            effectiveSqlWorkers * Math.Max(2, crystalExportWorkers) * 4));
                }

                if (crystalExportWorkers > 1)
                {
                    var prefetchSlots =
                        crystalExportWorkers
                        + effectiveSqlWorkers
                        + (crystalExportWorkers * PipelinePrefetchQueueSlotsPerCrystalExporter);
                    queueCapacity = Math.Max(
                        1,
                        Math.Min(NonSubscriberLargeVolumeQueueCap, Math.Max(queueCapacity, prefetchSlots)));
                }

                queueCapacity = StateTier1ExportConcurrencyLimits.ClampQueueDepth(queueCapacity);

                LogInfo(
                    $"Multi-batch pipeline: pending={totalToProcess}, ~{rowEquivApprox} PRAN-equiv rows, " +
                    $"SQL parallelism={effectiveSqlWorkers}, Crystal STA exporters={crystalExportWorkers}, queue={queueCapacity}.");

                try
                {
                    ThreadPool.GetMinThreads(out var currentMinWorkerThreads, out var currentMinIoThreads);
                    var targetMinWorkerThreads = Math.Max(
                        currentMinWorkerThreads,
                        effectiveSqlWorkers + crystalExportWorkers + NonSubscriberFillPipeline.Length + 16);
                    if (targetMinWorkerThreads > currentMinWorkerThreads &&
                        ThreadPool.SetMinThreads(targetMinWorkerThreads, currentMinIoThreads))
                    {
                        LogInfo(
                            $"Multi-batch pipeline: raised ThreadPool minimum worker threads " +
                            $"{currentMinWorkerThreads} -> {targetMinWorkerThreads} for SQL producer throughput.");
                    }
                }
                catch (Exception ex)
                {
                    LogWarning($"Unable to raise ThreadPool minimum threads for batch pipeline: {ex.GetBaseException().Message}");
                }

                const string pipelineTag = " [Reliable]";
                ReportDocument cachedBatchReport = null;

                StateTier1ReliableBatchExport.Run(
                    workItems,
                    requestedWorkerCount,
                    effectiveBatchSize,
                    totalBatches,
                    startIndex,
                    control,
                    progress,
                    onBatchCompleted,
                    LogInfo,
                    item =>
                    {
                        var built = BuildPreparedBatch(item, pipelineTag);
                        return new StateTier1ReliableBatchExport.PreparedBatch
                        {
                            Index = built.Index,
                            BatchNumber = built.BatchNumber,
                            SelectedPrans = built.SelectedPrans,
                            DataSet = built.DataSet
                        };
                    },
                    (prepared, markCompleted) =>
                    {
                        var work = new PreparedBatchWorkItem
                        {
                            Index = prepared.Index,
                            BatchNumber = prepared.BatchNumber,
                            SelectedPrans = prepared.SelectedPrans,
                            DataSet = prepared.DataSet
                        };
                        ExportPreparedBatch(work, ref cachedBatchReport, pipelineTag, markCompleted);
                    },
                    completedIndexes,
                    onRunFinished: () =>
                    {
                        if (cachedBatchReport != null)
                        {
                            try { cachedBatchReport.Close(); } catch { }
                            try { cachedBatchReport.Dispose(); } catch { }
                            cachedBatchReport = null;
                        }
                    });

                LogInfo(
                    $"GenerateBatchPdf completed. ImportId={importId}, BatchCount={batches.Count}, " +
                    $"Processed={totalToProcess}, RequestedSqlWorkers={requestedWorkerCount}.");
            }
            finally
            {
                try
                {
                    GCSettings.LatencyMode = prevGcLatency;
                }
                catch
                {
                }

                _batchPipelineTotalEligibleRecords = 0;
                _batchPipelineAssumeGlobalSortFresh = false;
                _batchPipelineAssumeGlobalSortImportId = 0;
                lock (_nonSubscriberSqlPrewarmSessionLock)
                {
                    _nonSubscriberSqlPrewarmSessionDone = false;
                    _nonSubscriberSqlPrewarmSessionImportId = 0;
                }
            }
            }
            finally
            {
            }
        }

        private static int ResolveEffectiveBatchWorkerCount(int requestedWorkerCount, int batchSize, int pendingBatchCount)
        {
            var effective = Math.Max(1, Math.Min(requestedWorkerCount, Math.Max(1, pendingBatchCount)));
            effective = StateTier1ExportConcurrencyLimits.ClampSqlWorkers(effective);
            return Math.Max(1, effective);
        }

        /// <summary>
        /// Replaces a generic <see cref="AggregateException"/> with a single exception whose message lists every worker failure.
        /// </summary>
        private static void ThrowIfPartitionWorkersFailed(ConcurrentQueue<Exception> partitionFailures)
        {
            if (partitionFailures.IsEmpty)
                return;

            var list = partitionFailures.ToArray();
            foreach (var ex in list)
                LogHelper.LogErrorToFile(LogFileName, LogTag, $"Partition STA failure:{Environment.NewLine}{ex}");

            var flattened = new AggregateException(list).Flatten();
            var innerList = flattened.InnerExceptions.ToList();
            if (innerList.Count == 0)
                throw new InvalidOperationException("Batch export failed: partition workers reported failure but no exception detail was captured.");

            Exception primary = null;
            foreach (var inner in innerList)
            {
                if (!(inner is OperationCanceledException) && !(inner is TaskCanceledException))
                {
                    primary = inner;
                    break;
                }
            }

            primary ??= innerList[0];

            var summary = string.Join(
                Environment.NewLine + Environment.NewLine,
                innerList.Select(
                    (ex, i) =>
                        $"Worker failure {i + 1} ({ex.GetType().Name}): {ex.GetBaseException().Message}"));

            throw new InvalidOperationException(
                "One or more partition workers failed. Details:" + Environment.NewLine + Environment.NewLine + summary,
                primary);
        }

        /// <summary>
        /// Approximate PRAN (or global-sort row) count for one PDF batch item — used for queue sizing / logging.
        /// </summary>
        private static int EstimatePranCountForPdfWorkItem(
            (int Index, BatchRange Batch, IReadOnlyCollection<long> Prans) item,
            int effectiveBatchSize,
            int totalRecords)
        {
            if (item.Prans != null && item.Prans.Count > 0)
                return item.Prans.Count;

            var batchStartRow = (item.Index * effectiveBatchSize) + 1;
            if (batchStartRow > totalRecords)
                return 0;

            var batchEndRow = Math.Min(batchStartRow + effectiveBatchSize - 1, totalRecords);
            return batchEndRow - batchStartRow + 1;
        }

        private static T ExecuteBatchSqlWithRetry<T>(string operation, Func<T> action)
        {
            if (action == null)
                throw new ArgumentNullException(nameof(action));

            Exception last = null;
            for (var attempt = 1; attempt <= BatchSqlRetryAttempts; attempt++)
            {
                try
                {
                    return action();
                }
                catch (Exception ex) when (attempt < BatchSqlRetryAttempts && IsTransientSqlWaitFailure(ex))
                {
                    last = ex;
                    var baseMessage = ex.GetBaseException().Message;
                    LogWarning(
                        $"Transient SQL wait while trying to {operation}. Attempt {attempt}/{BatchSqlRetryAttempts}. " +
                        $"Will retry. Error='{baseMessage}'.");

                    try { SqlConnection.ClearAllPools(); } catch { }
                    Thread.Sleep(BatchSqlRetryBaseDelayMs * attempt);
                }
            }

            throw last ?? new InvalidOperationException($"Batch SQL operation failed: {operation}.");
        }

        private static bool IsTransientSqlWaitFailure(Exception ex)
        {
            if (ex == null)
                return false;

            if (ex is SqlException sql)
            {
                foreach (SqlError error in sql.Errors)
                {
                    if (error.Number == -2 || error.Number == 1205 || error.Number == 1222 ||
                        error.Number == 10053 || error.Number == 10054 || error.Number == 10060)
                        return true;
                }
            }

            if (ex is TimeoutException)
                return true;

            if (ex is AggregateException aggregate)
                return aggregate.Flatten().InnerExceptions.Any(IsTransientSqlWaitFailure);

            var message = ex.GetBaseException().Message ?? string.Empty;
            return message.IndexOf("timeout", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   message.IndexOf("wait operation timed out", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   message.IndexOf("deadlock", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   message.IndexOf("transport-level", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   message.IndexOf("connection was forcibly closed", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private sealed class PreparedBatchWorkItem
        {
            public int Index { get; set; }
            public int BatchNumber { get; set; }
            public IReadOnlyCollection<long> SelectedPrans { get; set; }
            public SystemDataSet DataSet { get; set; }
        }

        private sealed class PreparedRangeWorkItem
        {
            public int Index { get; set; }
            public int ChunkNumber { get; set; }
            public int FromRow { get; set; }
            public int ToRow { get; set; }
            public IReadOnlyCollection<long> SelectedPrans { get; set; }
            public SystemDataSet DataSet { get; set; }
        }

        private static string ExportBatchReport(
            string reportPath,
            SystemDataSet dataSet,
            string outputFolder,
            long importId,
            int batchNumber,
            int batchSize)
        {
            // Crystal must run on STA.
            // If the caller is already STA (e.g. dedicated exporter STA threads), avoid spawning an extra thread per batch.
            if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA)
                return ExportBatchReportOnStaThread(reportPath, dataSet, outputFolder, importId, batchNumber, batchSize);

            // Otherwise, use a dedicated foreground STA for this batch (UI threads can be MTA).
            ExceptionDispatchInfo captured = null;
            var resultPath = (string)null;
            using var done = new ManualResetEventSlim(false);
            var exportThread = new Thread(() =>
            {
                try
                {
                    resultPath = ExportBatchReportOnStaThread(reportPath, dataSet, outputFolder, importId, batchNumber, batchSize);
                }
                catch (Exception ex)
                {
                    captured = ExceptionDispatchInfo.Capture(ex);
                }
                finally
                {
                    done.Set();
                }
            })
            {
                Name = "CrystalBatchPdfExportSTA",
                IsBackground = false
            };
            exportThread.SetApartmentState(ApartmentState.STA);
            exportThread.Start();
            done.Wait();
            captured?.Throw();
            return resultPath;
        }

        /// <summary>
        /// Export using a per-thread <see cref="ReportDocument"/>.
        /// Legacy mode reuses the loaded document across batches. Push IDataReader mode recycles the document each batch.
        /// Push per-table DataTable mode (default) may reuse the document in the fast pipeline like legacy, avoiding a Load per batch.
        /// If an export attempt fails, the cached report may be disposed and recreated for the retry.
        /// Must run on an STA thread.
        /// </summary>
        private static string ExportBatchReportReuseLoadedReport(
            ref ReportDocument cachedReport,
            string reportPath,
            SystemDataSet dataSet,
            string outputFolder,
            long importId,
            int batchNumber,
            int batchSize,
            bool fastPipelinedBatchExport)
        {
            if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
            {
                // Safety: if some caller invokes this from MTA, fall back to the existing safe path.
                return ExportBatchReport(reportPath, dataSet, outputFolder, importId, batchNumber, batchSize);
            }

            var fileName = BatchOutputFileNameHelper.BuildBatchPdfPath(
                outputFolder,
                importId,
                batchNumber,
                batchSize,
                useProtean: true,
                categoryToken: "T1_NONSUBSCRIBER");

            var contextLabel = $"Batch {batchNumber}";
            reportPath = StateTier1CrystalReportPathHelper.ResolveReportPath(dataSet);
            var highMemoryCentralTemplate = CrystalCentralTemplateMemoryHelper.IsHighMemoryCentralTemplate(dataSet);
            const int maxAttempts = 3;
            for (var attempt = 1; attempt <= maxAttempts; attempt++)
            {
                try
                {
                    if (StateTier1ExportConcurrencyLimits.ForceFreshCrystalReportPerBatch)
                        StateTier1CrystalReportPathHelper.DisposeStaCachedReport(ref cachedReport);

                    StateTier1CrystalReportPathHelper.EnsureStaReportPathMatches(ref cachedReport, reportPath);

                    // Reuse lifecycle: Tier-1 non-sub Crystal bind is full typed DataSet + Refresh (subscriber-style).
                    // Recycling the loaded ReportDocument across batches avoids repeated Load(..) overhead.
                    // crSGSS retains very large native heaps — never reuse across batches for central templates.
                    if (!Settings.Default.UseLegacyDataSetMode && cachedReport != null)
                    {
                        var recycleDocument =
                            highMemoryCentralTemplate
                            || StateTier1ExportConcurrencyLimits.ForceFreshCrystalReportPerBatch
                            || !CrystalPushReuseLoadedReportInFastPipeline
                            || !fastPipelinedBatchExport
                            || attempt > 1;

                        if (recycleDocument)
                            StateTier1CrystalReportPathHelper.DisposeStaCachedReport(ref cachedReport);
                    }

                    // Ensure report loaded (once per exporter thread / once per retry after dispose above).
                    if (cachedReport == null)
                    {
                        _crystalCachedReportReuseLogged = false;
                        LogHelper.WriteProcessCheckpoint(
                            "Crystal",
                            $"{contextLabel} attempt {attempt}/{maxAttempts}: create cached ReportDocument, load '{reportPath}'");
                        cachedReport = new ReportDocument();
                        cachedReport.Load(reportPath);
                        StateTier1CrystalReportPathHelper.RecordStaLoadedReportPath(reportPath);
                        cachedReport.PrintOptions.NoPrinter = true;
                        cachedReport.PrintOptions.PaperOrientation = PaperOrientation.Portrait;
                        cachedReport.ReportOptions.EnableSaveDataWithReport = false;
                        cachedReport.ReportOptions.EnableUseDummyData = false;
                    }
                    else if (fastPipelinedBatchExport && attempt == 1 && !_crystalCachedReportReuseLogged)
                    {
                        _crystalCachedReportReuseLogged = true;
                        LogInfo(
                            $"{contextLabel}: Reusing cached ReportDocument (STA thread {Thread.CurrentThread.ManagedThreadId}); " +
                            "skipping Load — SetDataSource + Refresh (subscriber-style bind) then Export.");
                    }

                    using (BindReportTablesForExport(
                        cachedReport,
                        dataSet,
                        skipRefreshAfterPushModel: SkipCrystalPushRefreshAfterBind(fastPipelinedBatchExport, attempt)))
                    {
                        LogHelper.WriteProcessCheckpoint("Crystal", $"{contextLabel}: Export (cached) -> '{fileName}'");
                        ExportPdfToDisk(cachedReport, fileName);
                    }

                    if (!FileLooksLikeNonEmptyPdf(fileName))
                        throw new InvalidOperationException("Crystal wrote a PDF that is missing or too small to be valid.");

                    if (highMemoryCentralTemplate)
                    {
                        StateTier1CrystalReportPathHelper.DisposeStaCachedReport(ref cachedReport);
                        CrystalCentralTemplateMemoryHelper.TryReleaseProcessMemoryAfterCentralExport();
                    }

                    return fileName;
                }
                catch (OutOfMemoryException) when (attempt < maxAttempts)
                {
                    TryDeleteFile(fileName);
                    // Cached report can retain a lot of native memory; recreate it after OOM.
                    StateTier1CrystalReportPathHelper.DisposeStaCachedReport(ref cachedReport);
                    if (highMemoryCentralTemplate)
                        CrystalCentralTemplateMemoryHelper.TryReleaseProcessMemoryAfterCentralExport();
                    Thread.Sleep(800 * attempt);
                }
                catch (Exception ex) when (attempt < maxAttempts && !IsNonRetriableCrystalExportAttempt(ex))
                {
                    TryDeleteFile(fileName);
                    // Tightened reuse: do NOT recreate the cached report on every retry.
                    // Only recreate on errors that strongly indicate native Crystal corruption.
                    if (ShouldRecreateCachedReportAfterFailure(ex))
                        StateTier1CrystalReportPathHelper.DisposeStaCachedReport(ref cachedReport);
                    Thread.Sleep(800 * attempt);
                }
            }

            throw new InvalidOperationException(
                $"{contextLabel}: Crystal PDF export failed after {maxAttempts} attempts. Output path was '{fileName}'.");
        }

        /// <summary>
        /// Row-range PDF on STA using the same ReportDocument lifecycle as <see cref="ExportBatchReportReuseLoadedReport"/>.
        /// </summary>
        private static string ExportRangeReportReuseLoadedReport(
            ref ReportDocument cachedReport,
            string reportPath,
            SystemDataSet dataSet,
            string fileName,
            string contextLabel,
            bool fastPipelinedBatchExport)
        {
            if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
                return ExportCrystalToDiskWithRetries(reportPath, dataSet, fileName, contextLabel, fastPipelinedBatchExport);

            reportPath = StateTier1CrystalReportPathHelper.ResolveReportPath(dataSet);
            var highMemoryCentralTemplate = CrystalCentralTemplateMemoryHelper.IsHighMemoryCentralTemplate(dataSet);
            const int maxAttempts = 3;
            for (var attempt = 1; attempt <= maxAttempts; attempt++)
            {
                try
                {
                    StateTier1CrystalReportPathHelper.EnsureStaReportPathMatches(ref cachedReport, reportPath);

                    if (!Settings.Default.UseLegacyDataSetMode && cachedReport != null)
                    {
                        var recycleDocument =
                            highMemoryCentralTemplate
                            || !CrystalPushReuseLoadedReportInFastPipeline
                            || !fastPipelinedBatchExport
                            || attempt > 1;

                        if (recycleDocument)
                            StateTier1CrystalReportPathHelper.DisposeStaCachedReport(ref cachedReport);
                    }

                    if (cachedReport == null)
                    {
                        _crystalCachedReportReuseLogged = false;
                        LogHelper.WriteProcessCheckpoint(
                            "Crystal",
                            $"{contextLabel} attempt {attempt}/{maxAttempts}: create cached ReportDocument, load '{reportPath}'");
                        cachedReport = new ReportDocument();
                        cachedReport.Load(reportPath);
                        StateTier1CrystalReportPathHelper.RecordStaLoadedReportPath(reportPath);
                        cachedReport.PrintOptions.NoPrinter = true;
                        cachedReport.PrintOptions.PaperOrientation = PaperOrientation.Portrait;
                        cachedReport.ReportOptions.EnableSaveDataWithReport = false;
                        cachedReport.ReportOptions.EnableUseDummyData = false;
                    }
                    else if (fastPipelinedBatchExport && attempt == 1 && !_crystalCachedReportReuseLogged)
                    {
                        _crystalCachedReportReuseLogged = true;
                        LogInfo(
                            $"{contextLabel}: Reusing cached ReportDocument (STA thread {Thread.CurrentThread.ManagedThreadId}); " +
                            "skipping Load — SetDataSource + Refresh (subscriber-style bind) then Export.");
                    }

                    using (BindReportTablesForExport(
                        cachedReport,
                        dataSet,
                        skipRefreshAfterPushModel: SkipCrystalPushRefreshAfterBind(fastPipelinedBatchExport, attempt)))
                    {
                        LogHelper.WriteProcessCheckpoint("Crystal", $"{contextLabel}: Export (cached) -> '{fileName}'");
                        ExportPdfToDisk(cachedReport, fileName);
                    }

                    if (!FileLooksLikeNonEmptyPdf(fileName))
                        throw new InvalidOperationException("Crystal wrote a PDF that is missing or too small to be valid.");

                    if (highMemoryCentralTemplate)
                    {
                        StateTier1CrystalReportPathHelper.DisposeStaCachedReport(ref cachedReport);
                        CrystalCentralTemplateMemoryHelper.TryReleaseProcessMemoryAfterCentralExport();
                    }

                    return fileName;
                }
                catch (OutOfMemoryException) when (attempt < maxAttempts)
                {
                    TryDeleteFile(fileName);
                    StateTier1CrystalReportPathHelper.DisposeStaCachedReport(ref cachedReport);
                    if (highMemoryCentralTemplate)
                        CrystalCentralTemplateMemoryHelper.TryReleaseProcessMemoryAfterCentralExport();
                    Thread.Sleep(800 * attempt);
                }
                catch (Exception ex) when (attempt < maxAttempts && !IsNonRetriableCrystalExportAttempt(ex))
                {
                    TryDeleteFile(fileName);
                    if (ShouldRecreateCachedReportAfterFailure(ex))
                        StateTier1CrystalReportPathHelper.DisposeStaCachedReport(ref cachedReport);
                    Thread.Sleep(800 * attempt);
                }
            }

            throw new InvalidOperationException(
                $"{contextLabel}: Crystal PDF export failed after {maxAttempts} attempts. Output path was '{fileName}'.");
        }

        private static bool ShouldRecreateCachedReportAfterFailure(Exception ex)
        {
            if (ex == null)
                return false;

            // Hard native/COM failures: safest to rebuild the ReportDocument.
            if (ex is AccessViolationException || ex is SEHException || ex is COMException || ex is CrystalExportHardFailException)
                return true;

            // Some Crystal failures wrap these in a TargetInvocationException/InnerException chain; check base.
            var baseEx = ex.GetBaseException();
            return baseEx is AccessViolationException || baseEx is SEHException || baseEx is COMException || baseEx is CrystalExportHardFailException;
        }

        /// <summary>
        /// Crystal ReportDocument must be created, bound, and exported on an STA thread. Batch and row-range
        /// exports share this path. Calling ExportToDisk from a thread-pool/MTA thread is a common cause of
        /// hard process crashes on the first or largest dataset (e.g. rows 1-500 / first batch).
        /// </summary>
        /// <param name="fastPipelinedBatchExport">
        /// When true: in-memory batch DataSet — skip <see cref="ReportDocument.Refresh"/> after <see cref="ReportDocument.SetDataSource"/>,
        /// use memory-aware GC (same as Tier-1 scheme), and explicit PDF <see cref="ReportDocument.Export"/> options.
        /// </param>
        private static string ExportCrystalToDiskWithRetries(
            string reportPath,
            SystemDataSet dataSet,
            string fileName,
            string contextLabel,
            bool fastPipelinedBatchExport = false)
        {
            reportPath = StateTier1CrystalReportPathHelper.ResolveReportPath(dataSet);
            const int maxAttempts = 3;
            for (var attempt = 1; attempt <= maxAttempts; attempt++)
            {
                ReportDocument report = null;
                try
                {
                    var process = Process.GetCurrentProcess();
                    var wsBefore = SafeGetWorkingSetBytes(process);
                    var managedBefore = SafeGetManagedBytes();

                    var totalSw = Stopwatch.StartNew();
                    var loadMs = 0L;
                    var bindMs = 0L;
                    var exportMs = 0L;
                    var validateMs = 0L;

                    LogHelper.WriteProcessCheckpoint(
                        "Crystal",
                        $"{contextLabel} attempt {attempt}/{maxAttempts}: new ReportDocument, load '{reportPath}'");
                    report = new ReportDocument();
                    var loadSw = Stopwatch.StartNew();
                    report.Load(reportPath);
                    loadSw.Stop();
                    loadMs = loadSw.ElapsedMilliseconds;
                    LogHelper.WriteProcessCheckpoint(
                        "Crystal",
                        $"{contextLabel}: Load OK; BindReportTables. RQ={GetRowCount(dataSet, "ReportQuery")}, " +
                        $"TQ={GetRowCount(dataSet, "TransactionQuery")}, CQ={GetRowCount(dataSet, "ContributionQuery")}");
                    var bindSw = Stopwatch.StartNew();
                    using (BindReportTablesForExport(
                        report,
                        dataSet,
                        skipRefreshAfterPushModel: SkipCrystalPushRefreshAfterBind(fastPipelinedBatchExport, attempt)))
                    {
                        bindSw.Stop();
                        bindMs = bindSw.ElapsedMilliseconds;
                        report.PrintOptions.NoPrinter = true;
                        report.PrintOptions.PaperOrientation = PaperOrientation.Portrait;
                        report.ReportOptions.EnableSaveDataWithReport = false;
                        report.ReportOptions.EnableUseDummyData = false;

                        LogInfo(
                            $"{contextLabel}: Crystal PDF export starting. " +
                            $"ReportQueryRows={GetRowCount(dataSet, "ReportQuery")}, " +
                            $"TransactionQueryRows={GetRowCount(dataSet, "TransactionQuery")}, " +
                            $"STA={Thread.CurrentThread.GetApartmentState()}, Thread={Thread.CurrentThread.ManagedThreadId}, " +
                            $"fastPipeline={fastPipelinedBatchExport}, skipRefreshAfterPushBind={SkipCrystalPushRefreshAfterBind(fastPipelinedBatchExport, attempt)}.");
                        LogHelper.WriteProcessCheckpoint("Crystal", $"{contextLabel}: Export -> '{fileName}'");
                        try
                        {
                            var exportSw = Stopwatch.StartNew();
                            ExportPdfToDisk(report, fileName);
                            exportSw.Stop();
                            exportMs = exportSw.ElapsedMilliseconds;
                        }
                        catch (AccessViolationException ex)
                        {
                            LogHelper.WriteProcessCheckpoint("Crystal.AV", $"{contextLabel}: {ex}");
                            throw new CrystalExportHardFailException(
                                $"{contextLabel}: Crystal Reports failed while writing the PDF (memory access fault). " +
                                "Try a smaller row range or batch size. Check last_operation_checkpoint.txt in the log folder.",
                                ex);
                        }
                        catch (SEHException ex)
                        {
                            LogHelper.WriteProcessCheckpoint("Crystal.SEH", $"{contextLabel}: {ex}");
                            throw new CrystalExportHardFailException(
                                $"{contextLabel}: Crystal Reports reported a low-level error while exporting the PDF. " +
                                "Try a smaller row range or batch size. See last_operation_checkpoint.txt in the log folder.",
                                ex);
                        }
                        catch (COMException ex)
                        {
                            LogHelper.WriteProcessCheckpoint(
                                "Crystal.COM",
                                $"{contextLabel}: HRESULT=0x{ex.ErrorCode:X8} {ex.Message}");
                            throw new CrystalExportHardFailException(
                                $"{contextLabel}: Crystal COM error while exporting (HRESULT 0x{ex.ErrorCode:X8}). {ex.Message}",
                                ex);
                        }
                    }

                    LogHelper.WriteProcessCheckpoint("Crystal", $"{contextLabel}: Export returned OK");
                    var validateSw = Stopwatch.StartNew();
                    if (!FileLooksLikeNonEmptyPdf(fileName))
                        throw new InvalidOperationException("Crystal wrote a PDF that is missing or too small to be valid.");
                    validateSw.Stop();
                    validateMs = validateSw.ElapsedMilliseconds;

                    totalSw.Stop();
                    var wsAfter = SafeGetWorkingSetBytes(process);
                    var managedAfter = SafeGetManagedBytes();
                    LogInfo(
                        $"{contextLabel}: Crystal export timing attempt {attempt}/{maxAttempts}: " +
                        $"loadMs={loadMs}, bindMs={bindMs}, exportMs={exportMs}, validateMs={validateMs}, totalMs={totalSw.ElapsedMilliseconds}, " +
                        $"managedMB={ToMb(managedBefore)}->{ToMb(managedAfter)}, wsMB={ToMb(wsBefore)}->{ToMb(wsAfter)}.");

                    return fileName;
                }
                catch (OutOfMemoryException oom)
                {
                    LogHelper.WriteProcessCheckpoint("Crystal.OOM", $"{contextLabel} attempt {attempt}: {oom.Message}");
                    if (fastPipelinedBatchExport && attempt == 1 && maxAttempts > 1)
                    {
                        LogWarning($"{contextLabel}: OOM on export attempt 1; retrying.");
                        TryDeleteFile(fileName);
                        Thread.Sleep(500);
                        continue;
                    }

                    throw;
                }
                catch (Exception ex) when (attempt < maxAttempts && !IsNonRetriableCrystalExportAttempt(ex))
                {
                    LogHelper.WriteProcessCheckpoint(
                        "Crystal.Retry",
                        $"{contextLabel} attempt {attempt}: {ex.GetType().Name}: {ex.Message}");
                    LogWarning(
                        $"{contextLabel}: Crystal export failed on attempt {attempt}/{maxAttempts} " +
                        $"({ex.GetType().Name}: {ex.Message}). Retrying after cleanup.");
                    TryDeleteFile(fileName);
                    Thread.Sleep(800 * attempt);
                }
                finally
                {
                    if (report != null)
                    {
                        try
                        {
                            report.Close();
                        }
                        catch
                        {
                        }

                        try
                        {
                            report.Dispose();
                        }
                        catch
                        {
                        }
                    }
                }
            }

            throw new InvalidOperationException(
                $"{contextLabel}: Crystal PDF export failed after {maxAttempts} attempts. Output path was '{fileName}'.");
        }

        private static void ExportPdfToDisk(ReportDocument report, string fileName)
        {
            if (report == null)
                throw new ArgumentNullException(nameof(report));
            if (string.IsNullOrWhiteSpace(fileName))
                throw new ArgumentNullException(nameof(fileName));

            var exportOptions = report.ExportOptions;
            exportOptions.ExportDestinationType = ExportDestinationType.DiskFile;
            exportOptions.ExportFormatType = ExportFormatType.PortableDocFormat;
            exportOptions.DestinationOptions = new DiskFileDestinationOptions { DiskFileName = fileName };

            var pdfOpts = new PdfRtfWordFormatOptions { UsePageRange = false };
            // Optional PDF features add work during export; disable when the Crystal build exposes writable properties.
            TrySetWritableBool(pdfOpts, "CreateBookmarksFromGroupTree", false);
            TrySetWritableBool(pdfOpts, "CreateBookmarks", false);
            TrySetWritableBool(pdfOpts, "EmbedFonts", false);
            exportOptions.FormatOptions = pdfOpts;

            report.Export();
        }

        private static void TrySetWritableBool(object target, string propertyName, bool value)
        {
            if (target == null || string.IsNullOrEmpty(propertyName))
                return;
            try
            {
                var p = target.GetType().GetProperty(propertyName, BindingFlags.Public | BindingFlags.Instance);
                if (p?.CanWrite == true && p.PropertyType == typeof(bool))
                    p.SetValue(target, value, null);
            }
            catch
            {
                // Property missing or not writable on this Crystal runtime — safe to ignore.
            }
        }

        private static long SafeGetWorkingSetBytes(Process process)
        {
            try
            {
                process?.Refresh();
                return process?.WorkingSet64 ?? 0;
            }
            catch
            {
                return 0;
            }
        }

        private static long SafeGetManagedBytes()
        {
            try
            {
                return GC.GetTotalMemory(false);
            }
            catch
            {
                return 0;
            }
        }

        private static long ToMb(long bytes)
        {
            if (bytes <= 0)
                return 0;
            return bytes / (1024L * 1024L);
        }

        private static string ExportBatchReportOnStaThread(
            string reportPath,
            SystemDataSet dataSet,
            string outputFolder,
            long importId,
            int batchNumber,
            int batchSize)
        {
            var fileName = BatchOutputFileNameHelper.BuildBatchPdfPath(
                outputFolder,
                importId,
                batchNumber,
                batchSize,
                useProtean: true,
                categoryToken: "T1_NONSUBSCRIBER");
            return ExportCrystalToDiskWithRetries(
                reportPath,
                dataSet,
                fileName,
                $"Batch {batchNumber}",
                fastPipelinedBatchExport: true);
        }

        private static string ExportRangeReportToPdf(
            string reportPath,
            SystemDataSet dataSet,
            string fileName,
            int fromRow,
            int toRow)
        {
            var context = $"State T1 row range {fromRow}-{toRow}";

            if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA)
                return ExportCrystalToDiskWithRetries(reportPath, dataSet, fileName, context, fastPipelinedBatchExport: true);

            ExceptionDispatchInfo captured = null;
            var resultPath = (string)null;
            using var done = new ManualResetEventSlim(false);
            var exportThread = new Thread(() =>
            {
                try
                {
                    resultPath = ExportCrystalToDiskWithRetries(reportPath, dataSet, fileName, context, fastPipelinedBatchExport: true);
                }
                catch (Exception ex)
                {
                    captured = ExceptionDispatchInfo.Capture(ex);
                }
                finally
                {
                    done.Set();
                }
            })
            {
                Name = "CrystalRangePdfExportSTA",
                IsBackground = false
            };
            exportThread.SetApartmentState(ApartmentState.STA);
            exportThread.Start();
            done.Wait();
            captured?.Throw();
            return resultPath;
        }

        private static bool IsNonRetriableCrystalExportAttempt(Exception ex) =>
            ex is CrystalExportHardFailException || ex is OperationCanceledException;

        private static void TryDeleteFile(string path)
        {
            try
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
            catch
            {
                // ignore cleanup failures
            }
        }

        private static bool TryFindExistingBatchOutput(
            string outputFolder,
            long importId,
            int batchNumber,
            int batchSize,
            out string existingPath)
        {
            existingPath = null;
            if (string.IsNullOrWhiteSpace(outputFolder))
                return false;

            var effSize = Math.Max(1, batchSize);
            var effBatch = Math.Max(1, batchNumber);
            var fromIndex = ((effBatch - 1) * effSize) + 1;
            var toIndex = fromIndex + effSize - 1;
            var rowRangeSuffix = $"_T1_NONSUBSCRIBER_{fromIndex}_{toIndex}.pdf";

            var expectedPath = BatchOutputFileNameHelper.BuildBatchPdfPath(
                outputFolder,
                importId,
                batchNumber,
                effSize,
                useProtean: true,
                categoryToken: "T1_NONSUBSCRIBER");

            var fileName = Path.GetFileName(expectedPath);
            if (string.IsNullOrWhiteSpace(fileName))
                return false;

            var candidates = new[]
            {
                expectedPath,
                Path.Combine(outputFolder, OutputFolderHelper.TwoPagesFolderName, fileName),
                Path.Combine(outputFolder, OutputFolderHelper.MoreThanTwoPagesFolderName, fileName)
            };

            foreach (var candidate in candidates)
            {
                if (!File.Exists(candidate) || !FileLooksLikeNonEmptyPdf(candidate))
                    continue;

                existingPath = candidate;
                return true;
            }

            // Import description (file stem) can change in DB while ImportId stays the same — exact expectedPath no longer matches.
            // Any prior batch PDF for this row window under the same category still counts as done.
            var searchRoots = new[]
            {
                outputFolder,
                Path.Combine(outputFolder, OutputFolderHelper.TwoPagesFolderName),
                Path.Combine(outputFolder, OutputFolderHelper.MoreThanTwoPagesFolderName)
            };

            foreach (var root in searchRoots)
            {
                if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
                    continue;

                try
                {
                    foreach (var path in Directory.EnumerateFiles(root, $"*{rowRangeSuffix}", SearchOption.TopDirectoryOnly))
                    {
                        if (!FileLooksLikeNonEmptyPdf(path))
                            continue;

                        existingPath = path;
                        return true;
                    }
                }
                catch
                {
                    // ignore IO enumeration failures
                }
            }

            return false;
        }

        private static bool TryFindExistingRangeOutput(
            string outputFolder,
            long importId,
            int fromRow,
            int toRow,
            out string existingPath)
        {
            existingPath = null;
            if (string.IsNullOrWhiteSpace(outputFolder))
                return false;

            var stem = BatchOutputFileNameHelper.BuildFileStem(importId, useProtean: true, categoryToken: "T1_NONSUBSCRIBER");
            var fileName = $"{stem}_RANGE_{fromRow}_{toRow}.pdf";
            var expectedPath = Path.Combine(outputFolder, fileName);
            var candidates = new[]
            {
                expectedPath,
                Path.Combine(outputFolder, OutputFolderHelper.TwoPagesFolderName, fileName),
                Path.Combine(outputFolder, OutputFolderHelper.MoreThanTwoPagesFolderName, fileName)
            };

            foreach (var candidate in candidates)
            {
                if (!File.Exists(candidate) || !FileLooksLikeNonEmptyPdf(candidate))
                    continue;

                existingPath = candidate;
                return true;
            }

            return false;
        }

        public void GenerateRowRangePdf(
            long importId,
            string outputFolder,
            int fromRow,
            int toRow,
            int rangeChunkSize,
            Action<int, string> progress,
            GenerationControl control = null,
            int workerCount = 0,
            int maxCrystalPdfExporters = 0,
            int startChunkIndex = 0,
            Action<int> onChunkCompleted = null)
        {
            var runOutputFolder = RunOutputFolderHelper.ResolvePerImportSubfolder(outputFolder, importId, useProtean: true);
            LogInfo(
                $"GenerateRowRangePdf started. ImportId={importId}, Rows={fromRow}-{toRow}, ChunkSize={rangeChunkSize}, " +
                $"StartChunk={startChunkIndex}, OutputFolder='{runOutputFolder}'.");
            GenerateRowRangePdfPipelined(
                importId,
                runOutputFolder,
                fromRow,
                toRow,
                rangeChunkSize,
                progress,
                control,
                workerCount,
                maxCrystalPdfExporters,
                startChunkIndex,
                onChunkCompleted);
        }

        private void GenerateRowRangePdfPipelined(
            long importId,
            string outputFolder,
            int overallFromRow,
            int overallToRow,
            int rangeChunkSize,
            Action<int, string> progress,
            GenerationControl control,
            int workerCount,
            int maxCrystalPdfExporters,
            int startChunkIndex,
            Action<int> onChunkCompleted)
        {
            if (overallFromRow <= 0 || overallToRow < overallFromRow)
                throw new ArgumentOutOfRangeException(nameof(overallFromRow), "Invalid row range.");

            var prevGcLatency = GCSettings.LatencyMode;
            try
            {
                try
                {
                    GCSettings.LatencyMode = GCLatencyMode.SustainedLowLatency;
                }
                catch
                {
                }

                Directory.CreateDirectory(outputFolder);
                progress?.Invoke(2, "Preparing row-range chunks (parallel SQL + Crystal pipeline)...");
                LogInfo("Tier-1 non-subscriber row range: parallel SQL + multi-STA Crystal pipeline.");

                var effectiveChunkSize = Math.Max(1, rangeChunkSize);
                if (effectiveChunkSize > 500)
                {
                    LogWarning(
                        "Range chunk size > 500: Crystal PDF export may fail with an abrupt process exit (native crash) or OutOfMemoryException. " +
                        "If the app closes with no error dialog, open D:\\NSDL_Protean_2026\\Logs\\last_operation_checkpoint.txt for the last step.");
                }

                var requestedWorkerCount = Math.Max(1, workerCount > 0 ? workerCount : ParallelBatchWorkerCount);

                var chunks = new List<(int Index, int From, int To)>();
                var idx = 0;
                for (var start = overallFromRow; start <= overallToRow; start += effectiveChunkSize)
                {
                    var end = Math.Min(start + effectiveChunkSize - 1, overallToRow);
                    chunks.Add((idx, start, end));
                    idx++;
                }

                var totalChunks = chunks.Count;
                var candidateItems = chunks.Where(c => c.Index >= startChunkIndex).ToList();
                var completedIndexes = new HashSet<int>();
                var workItems = new List<(int Index, int From, int To)>();
                foreach (var item in candidateItems)
                {
                    if (TryFindExistingRangeOutput(outputFolder, importId, item.From, item.To, out var existingFile))
                    {
                        completedIndexes.Add(item.Index);
                        LogInfo(
                            $"Range export skipped because output already exists. " +
                            $"Chunk={item.Index + 1}/{totalChunks}, Rows={item.From}-{item.To}, File='{existingFile}'.");
                        continue;
                    }

                    workItems.Add(item);
                }

                var totalToProcess = workItems.Count;
                if (completedIndexes.Count > 0)
                {
                    progress?.Invoke(
                        8,
                        $"Found {completedIndexes.Count} already exported range chunk(s). " +
                        $"Processing remaining {totalToProcess} chunk(s).");
                }

                if (totalToProcess == 0)
                {
                    var resumePointer = startChunkIndex;
                    while (resumePointer < totalChunks && completedIndexes.Contains(resumePointer))
                        resumePointer++;

                    onChunkCompleted?.Invoke(Math.Min(resumePointer, totalChunks));
                    progress?.Invoke(100, "All row-range chunks are already exported.");
                    LogInfo(
                        $"GenerateRowRangePdf completed without pending work. ImportId={importId}, " +
                        $"Chunks={totalChunks}, AlreadyExported={completedIndexes.Count}.");
                    return;
                }

                progress?.Invoke(6, "Initializing Crystal runtime...");
                CrystalRuntimeHelper.EnsureRuntimeAvailable();
                LogInfo("Crystal runtime pre-check passed for row-range export.");
                OutputFolderHelper.PrepareCrystalTemp();

                var rowSpanApprox = overallToRow - overallFromRow + 1;

                var cpuForCrystal = Math.Max(1, Environment.ProcessorCount);
                var exporterCapLimit = maxCrystalPdfExporters > 0
                    ? Math.Max(1, Math.Min(AbsoluteMaxCrystalPdfExporters, maxCrystalPdfExporters))
                    : Math.Min(
                        AbsoluteMaxCrystalPdfExporters,
                        Math.Max(DefaultRangeCrystalPdfExporters, cpuForCrystal / 2));
                var derivedCrystalParallelism = Math.Max(1, exporterCapLimit);
                var crystalExportWorkers = Math.Max(
                    1,
                    Math.Min(totalToProcess, Math.Min(exporterCapLimit, derivedCrystalParallelism)));
                if (effectiveChunkSize >= LargePdfBatchMemoryRiskRowThreshold)
                {
                    var before = crystalExportWorkers;
                    crystalExportWorkers = Math.Min(crystalExportWorkers, LargePdfBatchMaxParallelCrystalExporters);
                    if (before != crystalExportWorkers)
                    {
                        LogInfo(
                            $"Large row-range chunk size ({effectiveChunkSize}): clamping Crystal STA exporters {before} → {crystalExportWorkers} for memory stability.");
                    }
                }

                crystalExportWorkers = StateTier1ExportConcurrencyLimits.ClampCrystalExporters(crystalExportWorkers, LogInfo);

                var effectiveWorkerCount = ResolveEffectiveBatchWorkerCount(
                    requestedWorkerCount,
                    effectiveChunkSize,
                    totalToProcess);

                if (effectiveWorkerCount != requestedWorkerCount)
                {
                    LogWarning(
                        $"Adjusted SQL worker count from {requestedWorkerCount} to {effectiveWorkerCount}. " +
                        $"ChunkSize={effectiveChunkSize}, PendingChunks={totalToProcess}.");
                    progress?.Invoke(
                        7,
                        $"Adjusted SQL workers to {effectiveWorkerCount} for stable row-range export.");
                }

                var cpuCapSql = Math.Max(16, Environment.ProcessorCount * 2);
                var sqlLoadsPerCrystalExporter =
                    effectiveChunkSize > 0 && effectiveChunkSize < LargePdfBatchMemoryRiskRowThreshold ? 5 : 2;
                var sqlToFeedCrystal = Math.Min(
                    totalToProcess,
                    Math.Max(effectiveWorkerCount, Math.Min(cpuCapSql, crystalExportWorkers * sqlLoadsPerCrystalExporter)));
                if (sqlToFeedCrystal > effectiveWorkerCount && totalToProcess > 1)
                {
                    LogInfo(
                        $"Row range throughput: raising SQL workers {effectiveWorkerCount} → {sqlToFeedCrystal} " +
                        $"(Crystal exporters={crystalExportWorkers}).");
                    progress?.Invoke(
                        7,
                        $"Using {sqlToFeedCrystal} SQL loader(s) with {crystalExportWorkers} PDF exporter(s).");
                    effectiveWorkerCount = sqlToFeedCrystal;
                }

                if (effectiveChunkSize >= LargePdfBatchMemoryRiskRowThreshold && crystalExportWorkers > 0)
                {
                    var sqlCeiling = Math.Max(
                        4,
                        crystalExportWorkers * LargePdfBatchSqlParallelismPerCrystalExporter);
                    if (effectiveWorkerCount > sqlCeiling)
                    {
                        LogInfo(
                            $"Large row-range chunk size ({effectiveChunkSize}): limiting concurrent SQL dataset builds " +
                            $"{effectiveWorkerCount} → {sqlCeiling}.");
                        effectiveWorkerCount = sqlCeiling;
                    }
                }

                effectiveWorkerCount = StateTier1ExportConcurrencyLimits.ClampSqlWorkers(effectiveWorkerCount, LogInfo);

                var queueCapacity = crystalExportWorkers <= 1
                    ? RangeReadyDatasetQueueCapacity
                    : Math.Max(
                        ReadyDatasetQueueCapacity,
                        Math.Min(NonSubscriberLargeVolumeQueueCap, effectiveWorkerCount * crystalExportWorkers * 4));

                if (rowSpanApprox > NonSubscriberLargeVolumeRowThreshold)
                {
                    queueCapacity = Math.Max(
                        queueCapacity,
                        Math.Min(
                            NonSubscriberLargeVolumeQueueCap,
                            effectiveWorkerCount * Math.Max(2, crystalExportWorkers) * 4));
                    LogInfo(
                        $"Large-volume row-range pipeline: QueueCapacity={queueCapacity} " +
                        $"(rows≈{rowSpanApprox}, threshold={NonSubscriberLargeVolumeRowThreshold}).");
                }

                if (crystalExportWorkers > 1)
                {
                    var prefetchSlots = crystalExportWorkers
                        + effectiveWorkerCount
                        + (crystalExportWorkers * PipelinePrefetchQueueSlotsPerCrystalExporter);
                    queueCapacity = Math.Max(1, Math.Min(NonSubscriberLargeVolumeQueueCap, Math.Max(queueCapacity, prefetchSlots)));
                }

                queueCapacity = StateTier1ExportConcurrencyLimits.ClampQueueDepth(queueCapacity);

                progress?.Invoke(8, "Starting parallel report data load and PDF export for row range...");
                LogInfo(
                    $"Row-range pipeline configured. SQLWorkers={effectiveWorkerCount}, " +
                    $"ExporterCap={exporterCapLimit}, CrystalExporters={crystalExportWorkers}, " +
                    $"QueueCapacity={queueCapacity}.");

                try
                {
                    ThreadPool.GetMinThreads(out var currentMinWorkerThreads, out var currentMinIoThreads);
                    var targetMinWorkerThreads = Math.Max(
                        currentMinWorkerThreads,
                        effectiveWorkerCount + crystalExportWorkers + NonSubscriberFillPipeline.Length + 16);
                    if (targetMinWorkerThreads > currentMinWorkerThreads &&
                        ThreadPool.SetMinThreads(targetMinWorkerThreads, currentMinIoThreads))
                    {
                        LogInfo(
                            $"Row-range pipeline: raised ThreadPool minimum worker threads " +
                            $"{currentMinWorkerThreads} -> {targetMinWorkerThreads} for SQL producer throughput.");
                    }
                }
                catch (Exception ex)
                {
                    LogWarning($"Unable to raise ThreadPool minimum threads for row-range pipeline: {ex.GetBaseException().Message}");
                }

                var completedCount = 0;
                var contiguousNextIndex = startChunkIndex;
                while (contiguousNextIndex < totalChunks && completedIndexes.Contains(contiguousNextIndex))
                    contiguousNextIndex++;

                onChunkCompleted?.Invoke(contiguousNextIndex);
                var completionSync = new object();
                var rangeProgressUiLock = new object();
                var lastRangeProgressUiTick = 0L;

                void NotifyPipelinedRangeProgressUi(int percent, string message, bool forceFlush)
                {
                    if (progress == null)
                        return;

                    var now = PipelineUiThrottleClockMs();
                    if (!forceFlush && percent > 2 && percent < 100)
                    {
                        lock (rangeProgressUiLock)
                        {
                            if (now - lastRangeProgressUiTick < 110)
                                return;
                            lastRangeProgressUiTick = now;
                        }
                    }
                    else
                    {
                        lock (rangeProgressUiLock)
                            lastRangeProgressUiTick = now;
                    }

                    progress(Math.Min(100, percent), message);
                }

                void MarkChunkCompleted(int completedChunkIndex, int completedChunkNumber)
                {
                    var completedNow = Interlocked.Increment(ref completedCount);
                    int nextResumeIndex;
                    lock (completionSync)
                    {
                        completedIndexes.Add(completedChunkIndex);
                        while (contiguousNextIndex < totalChunks && completedIndexes.Contains(contiguousNextIndex))
                            contiguousNextIndex++;
                        nextResumeIndex = contiguousNextIndex;
                    }

                    onChunkCompleted?.Invoke(nextResumeIndex);
                    var percent = 5 + ((completedNow * 95) / Math.Max(1, totalToProcess));
                    var terminal = completedNow >= totalToProcess;
                    NotifyPipelinedRangeProgressUi(
                        Math.Min(100, percent),
                        $"Range chunk {completedChunkNumber}/{totalChunks} completed ({completedNow}/{totalToProcess})",
                        terminal);
                }

                var supportsDirectRowWindow = Tier1MainReportSupportsRowParameters("SP_T1_NON_SUBSCRIBER_REPORT");
                if (supportsDirectRowWindow)
                {
                    LogInfo(
                        "Row-range export uses SQL row windows aligned to global sort (direct row slicing in SQL where supported).");
                }
                else
                {
                    LogWarning(
                        "Row-range export cannot use direct SQL row-window mode because SP_T1_NON_SUBSCRIBER_REPORT " +
                        "does not expose @StartRow/@EndRow. Falling back to PRAN batch resolution.");
                }

                PreparedRangeWorkItem BuildPreparedRange((int Index, int From, int To) chunk)
                {
                    control?.WaitIfPaused();
                    control?.ThrowIfCanceled();

                    var chunkNumber = chunk.Index + 1;
                    var fetchPercent = Math.Max(5, ((Math.Max(1, chunkNumber) - 1) * 100) / Math.Max(1, totalChunks));
                    progress?.Invoke(
                        Math.Min(95, fetchPercent),
                            $"Range chunk {chunkNumber}/{totalChunks} (rows {chunk.From}-{chunk.To}): {ProgressReportSqlClause}...");

                    var requestedCount = chunk.To - chunk.From + 1;
                    IReadOnlyCollection<long> selectedPrans = Array.Empty<long>();

                    var loadSw = Stopwatch.StartNew();
                    var dataSet = supportsDirectRowWindow
                        ? BuildDatasetForPrans(importId, Array.Empty<long>(), chunk.From, chunk.To)
                        : null;

                    if (!supportsDirectRowWindow)
                    {
                        var fullPrans = GetEligiblePransInRange(importId, chunk.From, requestedCount);
                        if (fullPrans.Count == 0)
                        {
                            throw new InvalidOperationException(
                                $"No eligible state tier-1 non-subscriber records for rows {chunk.From}-{chunk.To}.");
                        }

                        selectedPrans = fullPrans;
                        dataSet = BuildDatasetForPrans(importId, fullPrans, chunk.From, chunk.To);
                    }

                    if (GetRowCount(dataSet, "ReportQuery") == 0)
                    {
                        dataSet.Dispose();
                        throw new InvalidOperationException(
                            $"No eligible state tier-1 non-subscriber records for rows {chunk.From}-{chunk.To}.");
                    }

                    loadSw.Stop();

                    LogInfo(
                        $"Row-range SQL load completed. Chunk={chunkNumber}, Rows={chunk.From}-{chunk.To}, " +
                        $"Prans={selectedPrans.Count}, DirectRowWindow={supportsDirectRowWindow}, ElapsedMs={loadSw.ElapsedMilliseconds}.");

                    return new PreparedRangeWorkItem
                    {
                        Index = chunk.Index,
                        ChunkNumber = chunkNumber,
                        FromRow = chunk.From,
                        ToRow = chunk.To,
                        SelectedPrans = selectedPrans,
                        DataSet = dataSet
                    };
                }

                void EnqueuePreparedRange(PreparedRangeWorkItem prepared, BlockingCollection<PreparedRangeWorkItem> queue, CancellationToken token)
                {
                    try
                    {
                        queue.Add(prepared, token);
                    }
                    catch
                    {
                        prepared.DataSet?.Dispose();
                        throw;
                    }
                }

                void ExportPreparedRange(PreparedRangeWorkItem prepared, ref ReportDocument cachedReport)
                {
                    try
                    {
                        control?.WaitIfPaused();
                        control?.ThrowIfCanceled();

                        var batchStartPercent = Math.Max(5, ((Math.Max(1, prepared.ChunkNumber) - 1) * 100) / Math.Max(1, totalChunks));
                        var exportStagePercent = Math.Min(95, Math.Max(6, batchStartPercent + 1));
                        progress?.Invoke(
                            exportStagePercent,
                            $"Range chunk {prepared.ChunkNumber}/{totalChunks} (rows {prepared.FromRow}-{prepared.ToRow}): exporting PDF...");

                        if (prepared.ChunkNumber == 1)
                        {
                            LogHelper.WriteProcessCheckpoint(
                                "PipelinedRangeExport",
                                "Handoff to Crystal (chunk 1) - first PDF in this row-range run.");
                        }

                        var stem = BatchOutputFileNameHelper.BuildFileStem(importId, useProtean: true, categoryToken: "T1_NONSUBSCRIBER");
                        var outPdf = Path.Combine(outputFolder, $"{stem}_RANGE_{prepared.FromRow}_{prepared.ToRow}.pdf");
                        var contextLabel = $"State T1 row range {prepared.FromRow}-{prepared.ToRow}";

                        var exportSw = Stopwatch.StartNew();
                        var chunkReportPath = StateTier1CrystalReportPathHelper.ResolveReportPath(prepared.DataSet);
                        outPdf = ExportRangeReportReuseLoadedReport(
                            ref cachedReport,
                            chunkReportPath,
                            prepared.DataSet,
                            outPdf,
                            contextLabel,
                            fastPipelinedBatchExport: true);
                        exportSw.Stop();

                        outPdf = OutputFolderHelper.RoutePdfByPageCount(outPdf);
                        CompletedPranArchiver.ArchiveCompletedPrans(
                            importId,
                            prepared.SelectedPrans,
                            useProtean: true,
                            logTag: LogTag);
                        var exportMs = exportSw.ElapsedMilliseconds;
                        if (prepared.ChunkNumber <= 2
                            || prepared.ChunkNumber % CrystalExportCompletionLogEveryNBatches == 0
                            || exportMs >= CrystalExportCompletionSlowMs)
                        {
                            LogInfo(
                                $"Row-range export completed. Chunk={prepared.ChunkNumber}, File='{outPdf}', ExportMs={exportMs}.");
                        }

                        MarkChunkCompleted(prepared.Index, prepared.ChunkNumber);
                    }
                    catch (Exception ex)
                    {
                        var detail = ex.GetBaseException().Message;
                        LogHelper.WriteProcessCheckpoint(
                            "ExportPreparedRange",
                            $"Range chunk {prepared?.ChunkNumber}: {ex.GetType().Name}: {detail}");
                        LogHelper.LogErrorToFile(LogFileName, LogTag, ex.ToString());
                        try
                        {
                            var chunkLabel = Math.Max(1, prepared?.ChunkNumber ?? 1);
                            var chunkStartPercent = Math.Max(5, ((chunkLabel - 1) * 100) / Math.Max(1, totalChunks));
                            var failPercent = Math.Min(95, Math.Max(6, chunkStartPercent + 1));
                            progress?.Invoke(
                                failPercent,
                                $"Range chunk {chunkLabel}/{totalChunks}: export failed - {detail}");
                        }
                        catch
                        {
                        }

                        throw;
                    }
                    finally
                    {
                        prepared.DataSet?.Dispose();
                    }
                }

                using var readyQueue = new BlockingCollection<PreparedRangeWorkItem>(queueCapacity);
                using var pipelineCts = CancellationTokenSource.CreateLinkedTokenSource(control?.Token ?? CancellationToken.None);
                var pipelineToken = pipelineCts.Token;
                Exception producerFailure = null;

                void RunProducer()
                {
                    try
                    {
                        if (totalToProcess <= 1 || effectiveWorkerCount <= 1)
                        {
                            foreach (var item in workItems)
                            {
                                var prepared = BuildPreparedRange(item);
                                EnqueuePreparedRange(prepared, readyQueue, pipelineToken);
                            }
                        }
                        else
                        {
                            var sqlParallelism = Math.Max(1, Math.Min(workItems.Count, effectiveWorkerCount));
                            LogInfo(
                                "Row-range pipelined producer: all pending chunks start SQL preparation immediately. " +
                                $"SQL parallelism={sqlParallelism}, pending={workItems.Count}, Crystal exporters={crystalExportWorkers}.");

                            var parallelOptions = new ParallelOptions
                            {
                                MaxDegreeOfParallelism = sqlParallelism,
                                CancellationToken = pipelineToken
                            };
                            Parallel.ForEach(workItems, parallelOptions, item =>
                            {
                                var prepared = BuildPreparedRange(item);
                                EnqueuePreparedRange(prepared, readyQueue, pipelineToken);
                            });
                        }
                    }
                    catch (AggregateException ex)
                    {
                        var flattened = ex.Flatten();
                        producerFailure = flattened.InnerExceptions
                            .FirstOrDefault(inner => !(inner is OperationCanceledException))
                            ?? new OperationCanceledException(pipelineToken);
                    }
                    catch (Exception ex)
                    {
                        producerFailure = ex;
                    }
                    finally
                    {
                        readyQueue.CompleteAdding();
                    }
                }

                if (effectiveWorkerCount > 1 && crystalExportWorkers > 1)
                {
                    progress?.Invoke(
                        8,
                        $"Starting {effectiveWorkerCount} parallel SQL workers and {crystalExportWorkers} parallel Crystal exporters for row range...");
                }
                else if (effectiveWorkerCount > 1)
                {
                    progress?.Invoke(
                        8,
                        $"Starting {effectiveWorkerCount} parallel SQL workers (report data) and {crystalExportWorkers} Crystal PDF exporter for row range...");
                }

                var producerTask = Task.Run((Action)RunProducer, pipelineToken);

                try
                {
                    var exporterFailures = new ConcurrentQueue<Exception>();
                    var exportThreads = new List<Thread>(crystalExportWorkers);
                    for (var w = 0; w < crystalExportWorkers; w++)
                    {
                        var workerIndex = w + 1;
                        var t = new Thread(() =>
                        {
                            ReportDocument cachedReport = null;
                            try
                            {
                                var lastHeartbeatUtc = DateTime.UtcNow;
                                while (true)
                                {
                                    control?.WaitIfPaused();
                                    control?.ThrowIfCanceled();

                                    if (readyQueue.TryTake(out var prepared, 1000, pipelineToken))
                                    {
                                        if (VerboseCrystalExporterTakeLogging)
                                            LogInfo($"Crystal range exporter #{workerIndex}: chunk {prepared.ChunkNumber}...");
                                        ExportPreparedRange(prepared, ref cachedReport);
                                        lastHeartbeatUtc = DateTime.UtcNow;
                                        continue;
                                    }

                                    if (readyQueue.IsCompleted)
                                        break;

                                    if ((DateTime.UtcNow - lastHeartbeatUtc).TotalSeconds >= 20)
                                    {
                                        var done = Volatile.Read(ref completedCount);
                                        var heartbeatPercent = Math.Min(95, 6 + ((done * 89) / Math.Max(1, totalToProcess)));
                                        var heartbeatMsg = done == 0
                                            ? "Parallel SQL + PDF export in progress (range chunks may load out of order). " +
                                              $"Exported {done}/{totalToProcess} so far."
                                            : $"Export in progress... completed {done}/{totalToProcess} range chunk(s).";
                                        progress?.Invoke(heartbeatPercent, heartbeatMsg);
                                        lastHeartbeatUtc = DateTime.UtcNow;
                                    }
                                }
                            }
                            catch (Exception ex)
                            {
                                exporterFailures.Enqueue(ex);
                            }
                            finally
                            {
                                if (cachedReport != null)
                                {
                                    try { cachedReport.Close(); } catch { }
                                    try { cachedReport.Dispose(); } catch { }
                                }
                            }
                        })
                        {
                            Name = $"CrystalRangeExporterSTA#{workerIndex}",
                            IsBackground = false
                        };
                        t.SetApartmentState(ApartmentState.STA);
                        t.Priority = ThreadPriority.AboveNormal;
                        exportThreads.Add(t);
                        t.Start();
                    }

                    producerTask.GetAwaiter().GetResult();
                    foreach (var t in exportThreads)
                        t.Join();

                    if (!exporterFailures.IsEmpty)
                        throw new AggregateException(exporterFailures);
                    if (producerFailure != null)
                        throw producerFailure;
                }
                catch
                {
                    pipelineCts.Cancel();
                    throw;
                }
                finally
                {
                    while (readyQueue.TryTake(out var leftover))
                        leftover.DataSet?.Dispose();
                }

                progress?.Invoke(100, $"All row-range chunks completed ({totalToProcess}/{totalToProcess}).");
                LogInfo(
                    $"GenerateRowRangePdf completed. ImportId={importId}, Chunks={totalChunks}, " +
                    $"Processed={totalToProcess}, SQLWorkers={effectiveWorkerCount}, CrystalExporters={crystalExportWorkers}.");
            }
            finally
            {
                try
                {
                    GCSettings.LatencyMode = prevGcLatency;
                }
                catch
                {
                }

            }
        }

        public void GenerateRangeSinglePdf(
            long importId,
            int fromRow,
            int toRow,
            string outputFolder,
            Action<int, string> progress)
        {
            var runOutputFolder = RunOutputFolderHelper.ResolvePerImportSubfolder(outputFolder, importId, useProtean: true);
            LogInfo($"GenerateRangeSinglePdf started. ImportId={importId}, FromRow={fromRow}, ToRow={toRow}, OutputFolder='{runOutputFolder}'.");
            CrystalRuntimeHelper.EnsureRuntimeAvailable();
            LogInfo("Crystal runtime pre-check passed for range export.");
            Directory.CreateDirectory(runOutputFolder);

            progress?.Invoke(10, "Fetching PRAN range...");
            var supportsRowWindow = Tier1MainReportSupportsRowParameters("SP_T1_NON_SUBSCRIBER_REPORT");

            var requestedCount = toRow - fromRow + 1;
            var fullPrans = GetEligiblePransInRange(importId, fromRow, requestedCount);
            if (fullPrans.Count == 0)
            {
                LogWarning($"GenerateRangeSinglePdf found no PRANs. ImportId={importId}, FromRow={fromRow}, ToRow={toRow}.");
                throw new InvalidOperationException("No eligible state tier-1 non-subscriber records found in the selected row range.");
            }

            IReadOnlyCollection<long> prans = fullPrans;
            var startPran = fullPrans.Min();
            var endPran = fullPrans.Max();
            var resolvedCount = fullPrans.Count;

            if (supportsRowWindow)
            {
                LogInfo(
                    $"GenerateRangeSinglePdf using full row-range PRAN list (row-window SQL). " +
                    $"Count={resolvedCount}, MinPran={startPran}, MaxPran={endPran}, Rows={fromRow}-{toRow}.");
            }
            else
            {
                LogInfo($"GenerateRangeSinglePdf resolved PRAN list (no row-window on main proc). Count={resolvedCount}, StartPran={startPran}, EndPran={endPran}.");
            }

            progress?.Invoke(35, $"{ProgressReportSqlClause} ({resolvedCount} PRANs)...");
            OutputFolderHelper.PrepareCrystalTemp();
            using var ds = BuildDatasetForPrans(importId, prans, fromRow, toRow);

            progress?.Invoke(65, "Preparing Crystal report (STA export thread)...");
            var reportPath = StateTier1CrystalReportPathHelper.ResolveReportPath(ds);
            var stem = BatchOutputFileNameHelper.BuildFileStem(importId, useProtean: true, categoryToken: "T1_NONSUBSCRIBER");
            var outPdf = Path.Combine(runOutputFolder, $"{stem}_RANGE_{fromRow}_{toRow}.pdf");
            progress?.Invoke(85, "Exporting PDF...");
            outPdf = ExportRangeReportToPdf(reportPath, ds, outPdf, fromRow, toRow);
            outPdf = OutputFolderHelper.RoutePdfByPageCount(outPdf);
            CompletedPranArchiver.ArchiveCompletedPrans(importId, CompletedPranArchiver.ExtractPrans(ds), useProtean: true, logTag: LogTag);

            progress?.Invoke(100, $"Completed: {outPdf}");
            LogInfo($"GenerateRangeSinglePdf completed. File='{outPdf}'.");
        }

        public void GenerateRangeSinglePdf(
            long importId,
            int fromRow,
            int toRow,
            string outputFolder,
            Action<int, string> progress,
            GenerationControl control)
        {
            var runOutputFolder = RunOutputFolderHelper.ResolvePerImportSubfolder(outputFolder, importId, useProtean: true);
            LogInfo($"GenerateRangeSinglePdf started. ImportId={importId}, FromRow={fromRow}, ToRow={toRow}, OutputFolder='{runOutputFolder}'.");
            CrystalRuntimeHelper.EnsureRuntimeAvailable();
            LogInfo("Crystal runtime pre-check passed for range export.");
            Directory.CreateDirectory(runOutputFolder);

            control?.WaitIfPaused();
            control?.ThrowIfCanceled();

            progress?.Invoke(10, "Fetching PRAN range...");
            var supportsRowWindow = Tier1MainReportSupportsRowParameters("SP_T1_NON_SUBSCRIBER_REPORT");

            var requestedCount = toRow - fromRow + 1;
            var fullPrans = GetEligiblePransInRange(importId, fromRow, requestedCount);
            if (fullPrans.Count == 0)
            {
                LogWarning($"GenerateRangeSinglePdf found no PRANs. ImportId={importId}, FromRow={fromRow}, ToRow={toRow}.");
                throw new InvalidOperationException("No eligible state tier-1 non-subscriber records found in the selected row range.");
            }

            IReadOnlyCollection<long> prans = fullPrans;
            var startPran = fullPrans.Min();
            var endPran = fullPrans.Max();
            var resolvedCount = fullPrans.Count;

            if (supportsRowWindow)
            {
                LogInfo(
                    $"GenerateRangeSinglePdf using full row-range PRAN list (row-window SQL). " +
                    $"Count={resolvedCount}, MinPran={startPran}, MaxPran={endPran}, Rows={fromRow}-{toRow}.");
            }
            else
            {
                LogInfo($"GenerateRangeSinglePdf resolved PRAN list (no row-window on main proc). Count={resolvedCount}, StartPran={startPran}, EndPran={endPran}.");
            }

            control?.WaitIfPaused();
            control?.ThrowIfCanceled();

            progress?.Invoke(35, $"{ProgressReportSqlClause} ({resolvedCount} PRANs)...");
            OutputFolderHelper.PrepareCrystalTemp();
            using var ds = BuildDatasetForPrans(importId, prans, fromRow, toRow);

            control?.WaitIfPaused();
            control?.ThrowIfCanceled();
            progress?.Invoke(65, "Preparing Crystal report (STA export thread)...");
            var reportPath = StateTier1CrystalReportPathHelper.ResolveReportPath(ds);
            var stem = BatchOutputFileNameHelper.BuildFileStem(importId, useProtean: true, categoryToken: "T1_NONSUBSCRIBER");
            var outPdf = Path.Combine(runOutputFolder, $"{stem}_RANGE_{fromRow}_{toRow}.pdf");
            progress?.Invoke(85, "Exporting PDF...");
            outPdf = ExportRangeReportToPdf(reportPath, ds, outPdf, fromRow, toRow);
            outPdf = OutputFolderHelper.RoutePdfByPageCount(outPdf);
            CompletedPranArchiver.ArchiveCompletedPrans(importId, CompletedPranArchiver.ExtractPrans(ds), useProtean: true, logTag: LogTag);

            control?.ThrowIfCanceled();

            progress?.Invoke(100, $"Completed: {outPdf}");
            LogInfo($"GenerateRangeSinglePdf completed. File='{outPdf}'.");
        }

        private static string CreateRangeTempFolder(string outputFolder, int fromRow, int toRow)
        {
            var tempFolder = Path.Combine(
                outputFolder,
                $"_tmp_STATE_T1_NONSUB_RANGE_{fromRow}_{toRow}_{DateTime.Now:yyyyMMddHHmmssfff}");
            Directory.CreateDirectory(tempFolder);
            return tempFolder;
        }

        private static string CreateBatchTempFolder(string outputFolder, long importId, int batchNumber)
        {
            var tempFolder = Path.Combine(
                outputFolder,
                $"_tmp_STATE_T1_NONSUB_BATCH_{importId}_{batchNumber}_{DateTime.Now:yyyyMMddHHmmssfff}");
            Directory.CreateDirectory(tempFolder);
            return tempFolder;
        }

        private static void MergePdfFiles(IReadOnlyCollection<string> inputFiles, string outputFile)
        {
            if (inputFiles == null || inputFiles.Count == 0)
                throw new InvalidOperationException("No PDFs provided for merge.");

            using var output = new PdfDocument();
            foreach (var file in inputFiles)
            {
                if (string.IsNullOrWhiteSpace(file) || !File.Exists(file))
                    continue;

                using var input = PdfReader.Open(file, PdfDocumentOpenMode.Import);
                for (var index = 0; index < input.PageCount; index++)
                    output.AddPage(input.Pages[index]);
            }

            output.Save(outputFile);
        }

        private static void CleanupTempFiles(string tempFolder, IReadOnlyCollection<string> tempFiles)
        {
            try
            {
                if (tempFiles != null)
                {
                    foreach (var file in tempFiles.Where(File.Exists))
                        File.Delete(file);
                }

                if (!string.IsNullOrWhiteSpace(tempFolder) && Directory.Exists(tempFolder))
                    Directory.Delete(tempFolder, true);
            }
            catch (Exception ex)
            {
                LogWarning($"Failed to clean up temp files at '{tempFolder}'. {ex.Message}");
            }
        }

        public BatchPlan BuildBatchPlan(long importId, int batchSize)
        {
            var effectiveBatchSize = Math.Max(1, batchSize);
            var count = GetEligiblePranCount(importId);
            if (count == 0)
                throw new InvalidOperationException("No eligible records found for the selected batch.");

            if (count > PranBatchingHelper.LargeImportAvoidFullMaterializationThreshold ||
                Tier1MainReportSupportsRowParameters("SP_T1_NON_SUBSCRIBER_REPORT"))
            {
                var (batches, totalRecords) =
                    PranBatchingHelper.CreatePlaceholderBatchRangesForPdfBatches(count, effectiveBatchSize);
                return new BatchPlan
                {
                    Batches = batches,
                    TotalRecords = totalRecords,
                    StreamRowWindowsOnly = true
                };
            }

            var eligiblePrans = GetEligiblePrans(importId);
            var (batchesFull, batchPranSets, totalFull) =
                PranBatchingHelper.CreateBatchPlanFromOrderedPrans(eligiblePrans, effectiveBatchSize);
            return new BatchPlan
            {
                Batches = batchesFull,
                TotalRecords = totalFull,
                BatchPranSets = batchPranSets,
                StreamRowWindowsOnly = false
            };
        }

        /// <summary>
        /// Rebuilds <c>State_GlobalSortIndex</c> when out of date and resolves non-subscriber report SP parameter metadata
        /// on one connection. Call from a worker thread after the user selects an import so the first PDF run overlaps
        /// this work with UI time instead of blocking entirely on Generate.
        /// </summary>
        public void PrewarmTier1NonSubscriberDatabaseCaches(long importId)
        {
            if (importId <= 0)
                return;

            try
            {
                LogInfo($"PrewarmTier1NonSubscriberDatabaseCaches started. ImportId={importId}.");
                StateTier1GlobalSortHelper.EnsureSortIndexFresh(importId, StateTier1SortCategory.NonSubscriber);
                // Warm the universe snapshot during the prewarm window so the first
                // batch that runs SP_T1_NON_SUBSCRIBER_REPORT doesn't pay the cost.
                StateTier1GlobalSortHelper.EnsureT1NonSubUniverseSnapshotFresh(importId);
                StateTier1GlobalSortHelper.EnsureT1NonSubSchemeSnapshotFresh(importId);
                StateTier1GlobalSortHelper.EnsureT1NonSubNomineeSnapshotFresh(importId);
                StateTier1GlobalSortHelper.EnsureT1NonSubStatementFySnapshotFresh(importId);
                TryPrewarmNonSubscriberFillSqlCaches(importId, null, null, null, null, null);
                LogInfo($"PrewarmTier1NonSubscriberDatabaseCaches completed. ImportId={importId}.");
            }
            catch (Exception ex)
            {
                LogWarning(
                    $"PrewarmTier1NonSubscriberDatabaseCaches failed (non-fatal). ImportId={importId}. " +
                    $"{ex.GetBaseException().Message}");
            }
        }

        public List<ApyDatasetItem> LoadEligibleDatasets()
        {
            LogInfo("LoadEligibleDatasets started.");
            var list = new List<ApyDatasetItem>();

            using var cn = Db.OpenProtean();
            using var cmd = new SqlCommand(@"
SELECT TOP (200)
    ih.ImportId,
    ih.Remarks,
    ih.ImportCompleted
FROM ImportHistory ih
ORDER BY ih.ImportId DESC;", cn);
            cmd.CommandTimeout = 300;

            using var rdr = cmd.ExecuteReader();
            while (rdr.Read())
                list.Add(ImportHistoryApyDatasetHelper.FromProteanTopRow(rdr));

            LogInfo($"LoadEligibleDatasets completed. DatasetCount={list.Count}.");
            return list;
        }

        public ApyDatasetItem TryGetEligibleDataset(long importId)
        {
            if (importId <= 0)
                return null;

            LogInfo($"TryGetEligibleDataset started. ImportId={importId}.");

            using var cn = Db.OpenProtean();
            using var cmd = new SqlCommand(@"
SELECT TOP 1
    ih.ImportId,
    ih.Remarks,
    ih.ImportCompleted
FROM ImportHistory ih
WHERE ih.ImportId = @ImportId
;", cn);
            cmd.CommandTimeout = 300;
            cmd.Parameters.Add("@ImportId", SqlDbType.BigInt).Value = importId;

            using var rdr = cmd.ExecuteReader();
            if (!rdr.Read())
            {
                LogWarning($"TryGetEligibleDataset metadata not found for ImportId={importId}. Returning fallback.");
                return new ApyDatasetItem
                {
                    ImportId = importId,
                    Description = $"Import #{importId}",
                    TimeStamp = DateTime.MinValue,
                    FilesImported = GetEligiblePranCount(importId),
                    IsSelected = false
                };
            }

            var item = new ApyDatasetItem
            {
                ImportId = rdr.GetInt64(0),
                Description = rdr.IsDBNull(1) ? $"Import #{importId}" : rdr.GetString(1),
                TimeStamp = rdr.IsDBNull(2) ? DateTime.MinValue : rdr.GetDateTime(2),
                FilesImported = GetEligiblePranCount(importId),
                IsSelected = false
            };

            LogInfo($"TryGetEligibleDataset completed. ImportId={item.ImportId}.");
            return item;
        }

        public bool TryFindEligiblePranBatch(long pran, long currentImportId, out long foundImportId)
        {
            LogInfo($"TryFindEligiblePranBatch started. Pran={pran}, CurrentImportId={currentImportId}.");
            if (currentImportId > 0 && HasPranInImport(currentImportId, pran))
            {
                foundImportId = currentImportId;
                LogInfo($"PRAN found in current import. Pran={pran}, ImportId={foundImportId}.");
                return true;
            }

            foundImportId = FindImportByPran(pran);
            if (foundImportId > 0)
            {
                LogInfo($"PRAN found in alternate import. Pran={pran}, ImportId={foundImportId}.");
                return true;
            }

            foundImportId = 0;
            LogWarning($"PRAN not found in eligible imports. Pran={pran}.");
            return false;
        }

        /// <summary>
        /// When false (modern mode): reuse a loaded cached <see cref="ReportDocument"/> in the fast batch pipeline when safe.
        /// </summary>
        private static bool CrystalPushReuseLoadedReportInFastPipeline =>
            !Settings.Default.UseLegacyDataSetMode;

        /// <summary>
        /// <see cref="BindReportTablesForExport"/> always calls <see cref="ReportDocument.Refresh"/> after
        /// <see cref="ReportDocument.SetDataSource(System.Data.DataSet)"/> (subscriber parity). Historical flags still pass
        /// through <see cref="SkipCrystalPushRefreshAfterBind"/> for logging compatibility; that hint is ignored for binding.
        /// </summary>
        private static bool SkipCrystalRefreshAfterPushBindUnlessLegacy =>
            !Settings.Default.UseLegacyDataSetMode;

        /// <summary>
        /// Legacy hint for callers (fast batch reuse). <see cref="BindReportTablesForExport"/> ignores this and always refreshes.
        /// </summary>
        private static bool SkipCrystalPushRefreshAfterBind(bool fastPipelinedBatchExport, int attempt)
        {
            if (Settings.Default.UseLegacyDataSetMode)
                return false;

            return fastPipelinedBatchExport && attempt == 1;
        }

        /// <summary>
        /// Binds Crystal to the typed <see cref="SystemDataSet"/>.
        /// </summary>
        /// <param name="skipRefreshAfterPushModel">
        /// When true, omit <see cref="ReportDocument.Refresh"/> after <see cref="ReportDocument.SetDataSource(System.Data.DataSet)"/>.
        /// Export paths use <see cref="BindReportTablesForExport"/>, which always passes false.
        /// </param>
        private static void BindReportTables(ReportDocument rpt, SystemDataSet ds, bool skipRefreshAfterPushModel = false)
        {
            rpt.SetDataSource(ds);
            if (!skipRefreshAfterPushModel)
                rpt.Refresh();
        }

        /// <summary>
        /// Tier-1 non-subscriber historically used per-table aliased binding (<see cref="CrystalPushModelBinder"/>), which could
        /// leave satellite Commands unmapped depending on Crystal embedded names, and optionally skipped <see cref="ReportDocument.Refresh"/>,
        /// blanking Summary/Nominee/Investment sections while <c>ReportQuery</c> still filled — unlike Tier-1 Subscriber and Central Tier-1
        /// non-subscriber, which always call <see cref="ReportDocument.SetDataSource(System.Data.DataSet)"/> + <see cref="ReportDocument.Refresh"/>.
        /// This matches the working Subscriber wiring.
        /// </summary>
        private static IDisposable BindReportTablesForExport(ReportDocument rpt, SystemDataSet ds, bool skipRefreshAfterPushModel = false)
        {
            _ = skipRefreshAfterPushModel;
            BindReportTables(rpt, ds, skipRefreshAfterPushModel: false);
            return EmptyDisposable.Instance;
        }

        private static DataTable FindMatchingTable(SystemDataSet ds, string tableName)
        {
            var clean = NormalizeTableIdentifier(tableName);

            var directMatch = ds.Tables
                .Cast<DataTable>()
                .FirstOrDefault(t => string.Equals(
                    NormalizeTableIdentifier(t.TableName),
                    clean,
                    StringComparison.OrdinalIgnoreCase));
            if (directMatch != null)
                return directMatch;

            var compactRequested = CompactIdentifier(clean);
            return ds.Tables
                .Cast<DataTable>()
                .FirstOrDefault(t => string.Equals(
                    CompactIdentifier(t.TableName),
                    compactRequested,
                    StringComparison.OrdinalIgnoreCase));
        }

        private static string NormalizeTableIdentifier(string tableName)
        {
            if (string.IsNullOrWhiteSpace(tableName))
                return string.Empty;

            var clean = tableName.Trim();
            if (clean.Contains(";"))
                clean = clean.Split(';')[0];
            if (clean.Contains("."))
                clean = clean.Split('.').Last();

            return clean.Trim('[', ']', ' ');
        }

        private static string CompactIdentifier(string tableName)
        {
            if (string.IsNullOrWhiteSpace(tableName))
                return string.Empty;

            var chars = NormalizeTableIdentifier(tableName)
                .Where(char.IsLetterOrDigit)
                .ToArray();

            return new string(chars);
        }

        private static string FindColumn(DataTable table, params string[] candidates)
        {
            foreach (DataColumn column in table.Columns)
            {
                if (candidates.Any(candidate => string.Equals(column.ColumnName, candidate, StringComparison.OrdinalIgnoreCase)))
                    return column.ColumnName;
            }

            return null;
        }

        private static void NormalizeLegacyCrystalColumns(SystemDataSet ds, string tableName)
        {
            if (ds == null || string.IsNullOrWhiteSpace(tableName) || !ds.Tables.Contains(tableName))
                return;

            var table = ds.Tables[tableName];

            switch (tableName)
            {
                case "ReportQuery":
                    NormalizeReportQuery(table);
                    break;
                case "FirstScheme":
                case "SecondScheme":
                case "ThirdScheme":
                case "ForthScheme":
                    NormalizeSchemeTable(table);
                    break;
                case "ContributionQuery":
                    NormalizeContributionQuery(table);
                    break;
                case "AcctManagement":
                    NormalizeAcctManagement(table);
                    break;
                case "TransactionQuery":
                    NormalizeTransactionQuery(table);
                    break;
                case "NomineeQuery":
                    NormalizeNomineeQuery(table);
                    break;
                case "StatementDate":
                    NormalizeStatementDate(table);
                    break;
                case "SummaryQuery":
                    NormalizeSummaryQuery(table);
                    break;
            }
        }

        private static void NormalizeReportQuery(DataTable table)
        {
            foreach (DataRow row in table.Rows)
            {
                CopyValue(row, "SID", "SId", "SID");
                CopyValue(row, "RW", "Rw", "RW");
                CopyValue(row, "ROW", "Row", "ROW");
                CopyValue(row, "ID", "ID", "PRAN");
                CopyValue(row, "ACTIVE", "ACTIVE", "Tier-1 Status");
                CopyValue(row, "ACTIVE1", "ACTIVE1", "Tier-2 Status");
                CopyValue(row, "T2TSS", "T2TSS", "Tier-2 Tax Saver Status");
                CopyValue(row, "PRANDATE", "PRANDATE", "Generation Date");
                CopyValue(row, "SCHEMESETUP", "SCHEMESETUP", "Investment Choice");
                CopyValue(row, "NAME", "NAME", "Subscriber First Name");
                CopyValue(row, "NAME1", "NAME1", "Subscriber Middle Name");
                CopyValue(row, "NAME2", "NAME2", "Subscriber Last Name");
                CopyValue(row, "ADDRESS", "ADDRESS", "Subscriber Correspondence Address Line 1");
                CopyValue(row, "ADDRESS1", "ADDRESS1", "Subscriber Correspondence Address Line 2");
                CopyValue(row, "ADDRESS2", "ADDRESS2", "Subscriber Correspondence Address Line 3");
                CopyValue(row, "F12", "F12", "Road/Street No.");
                CopyValue(row, "F14", "F14", "Landmark");
                CopyValue(row, "AREA", "AREA", "Subscriber Correspondence Address Line 4");
                CopyValue(row, "PINCODE", "PINCODE", "Subscriber Correspondence PIN Code");
                CopyValue(row, "STATE", "STATE", "Subscriber Correspondence State Code");
                CopyValue(row, "COUNTRY", "COUNTRY", "Subscriber Correspondence Country Code");
                CopyValue(row, "DDO_REG_NO", "DDO_REG_NO", "DDO Reg No");
                CopyValue(row, "DDONAME", "DDONAME", "DDO Office Name");
                CopyValue(row, "PAO_REG_NO", "PAO_REG_NO", "PAO Reg. No");
                CopyValue(row, "PAONAME", "PAONAME", "PAO Name");
                CopyValue(row, "F23", "F23", "IFA Status");
                CopyValue(row, "F24", "F24", "pao_gov_type");
                CopyValue(row, "F25", "F25", "pao_type");
                CopyValue(row, "F26", "F26", "Language Flag");
                CopyValue(row, "F27", "F27", "Subscriber Hindi First Name");
                CopyValue(row, "F28", "F28", "Subscriber Hindi Middle Name");
                CopyValue(row, "F29", "F29", "Subscriber Hindi Last Name");
                CopyValue(row, "MOBILE", "MOBILE", "Subscriber Mobile Number");
                CopyValue(row, "EMAIL", "EMAIL", "Subscriber e-mail ID");
                CopyValue(row, "DOB", "DOB");
                CopyValue(row, "T1VAS", "T1VAS", "Tier-1 Virtual Account status");
                CopyValue(row, "T2VAS", "T2VAS", "Tier-2 Virtual Account status");
                CopyValue(row, "T", "T", "UPS Status");
            }
        }

        private static void NormalizeStatementDate(DataTable table)
        {
            if (table == null)
                return;

            // CopyValue only writes when the target column already exists. SQL often returns FY_START/FY_END while
            // Crystal formulas use {StatementDate.FYStart}/{StatementDate.FYEnd}; add aliases so push-model readers expose them.
            EnsureStatementDateCrystalAliasColumns(table);

            foreach (DataRow row in table.Rows)
            {
                CopyValue(row, "SId", "SId", "SID", "SId_STR", "SID_STR");
                CopyValue(row, "PRAN", "PRAN", "PRAN_NO", "PRAN_NUMBER", "Id", "ID");
                CopyValue(row, "DATA_TIER", "DATA_TIER", "T_STR", "T");
                CopyValue(row, "FYStart", "FYStart", "FY_START");
                CopyValue(row, "FYEnd", "FYEnd", "FY_END");
                CopyValue(row, "SDate", "SDate", "STATEMENT_DATE", "StatementDate");
                CopyValue(row, "GDate", "GDate", "GENERATION_DATE", "GenerationDate");
            }
        }

        private static void EnsureStatementDateCrystalAliasColumns(DataTable table)
        {
            void EnsureDateAlias(string crystalName)
            {
                if (table.Columns.Contains(crystalName))
                    return;
                var col = table.Columns.Add(crystalName, typeof(DateTime));
                col.AllowDBNull = true;
            }

            EnsureDateAlias("FYStart");
            EnsureDateAlias("FYEnd");
        }

        private static void NormalizeSchemeTable(DataTable table)
        {
            foreach (DataRow row in table.Rows)
            {
                CopyValue(row, "Id", "Id", "PRAN");
                CopyValue(row, "INVDate", "INVDate", "STATEMENT_TO_DATE");
                CopyValue(row, "Scheme", "Scheme", "SCHEME_NAME");
                CopyValue(row, "TotalContribution", "TotalContribution", "TOTAL_CONTRIBUTION");
                CopyValue(row, "TotalUnits", "TotalUnits", "TOTAL_UNITS");
                CopyValue(row, "NAV", "NAV", "LATEST_NAV");
                CopyValue(row, "INVDate2", "INVDate2", "NAV_DATE");
                CopyValue(row, "HoldingValue", "HoldingValue", "VALUE_AT_NAV");
                CopyValue(row, "Interest", "Interest", "UNREALIZED_GAIN_LOSS");
                CopyValue(row, "Allocation", "Allocation", "ALLOCATION");
                CopyValue(row, "CT", "CT", "SCHEME_COUNT");
                CopyValue(row, "ROW", "ROW", "ROW_NO");
            }
        }

        private static void NormalizeContributionQuery(DataTable table)
        {
            foreach (DataRow row in table.Rows)
            {
                CopyValue(row, "Id", "Id", "PRAN");
                CopyValue(row, "REDEMDate", "REDEMDate", "Date");
                CopyValue(row, "REDEMHeading", "REDEMHeading", "Particulars");
                CopyValue(row, "Employee", "Employee", "Employee Contribution (in Rs.)");
                CopyValue(row, "Employer", "Employer", "Employer's Contribution (in Rs.)");
                CopyValue(row, "Total", "Total", "Total (in Rs.)");
                CopyValue(row, "Bank", "Bank", "UPLOADED_PROCESSED_BY");
                CopyValue(row, "T", "T", "DATA_TIER");
            }
        }

        private static void NormalizeAcctManagement(DataTable table)
        {
            foreach (DataRow row in table.Rows)
            {
                CopyValue(row, "Id", "Id", "PRAN");
                CopyValue(row, "T", "T", "DATA_TIER");
                CopyValue(row, "ChangeDate", "ChangeDate", "Change Date");
                CopyValue(row, "ChangeHeading", "ChangeHeading", "CHANGE_TYPE_DES");
                CopyValue(row, "PRAN", "PRAN", "Id", "ID");
                EnsureIdFromPran(row);
            }

            DeduplicateAcctManagement(table);
        }

        private static void DeduplicateAcctManagement(DataTable table)
        {
            if (table == null || table.Rows.Count == 0)
                return;

            var pranColumn = FindColumn(table, "PRAN", "PRAN_NO", "PRAN_NUMBER", "Id", "ID");
            var tierColumn = FindColumn(table, "T", "DATA_TIER");
            var dateColumn = FindColumn(table, "ChangeDate", "Change Date");
            var headingColumn = FindColumn(table, "ChangeHeading", "CHANGE_TYPE_DES");

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var rowsToRemove = new List<DataRow>();

            foreach (DataRow row in table.Rows)
            {
                var pranValue = pranColumn == null ? null : NormalizePran(row[pranColumn]);
                var tierValue = tierColumn == null ? string.Empty : row[tierColumn]?.ToString()?.Trim() ?? string.Empty;
                var headingValue = headingColumn == null ? string.Empty : row[headingColumn]?.ToString()?.Trim() ?? string.Empty;
                var dateValue = string.Empty;

                if (dateColumn != null && HasValue(row[dateColumn]))
                {
                    if (row[dateColumn] is DateTime dt)
                        dateValue = dt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                    else if (DateTime.TryParse(row[dateColumn].ToString(), out var parsed))
                        dateValue = parsed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                    else
                        dateValue = row[dateColumn].ToString()?.Trim() ?? string.Empty;
                }

                var key = $"{pranValue?.ToString() ?? "NULL"}|{tierValue}|{dateValue}|{headingValue}";
                if (!seen.Add(key))
                    rowsToRemove.Add(row);
            }

            if (rowsToRemove.Count == 0)
                return;

            foreach (var row in rowsToRemove)
                table.Rows.Remove(row);

            table.AcceptChanges();
            LogInfo($"Deduplicated AcctManagement rows. Removed={rowsToRemove.Count}.");
        }

        private static void NormalizeTransactionQuery(DataTable table)
        {
            foreach (DataRow row in table.Rows)
            {
                CopyValue(row, "Id", "Id", "PRAN");
                CopyValue(row, "T", "T", "DATA_TIER");
                CopyValue(row, "OBDate", "OBDate", "TXN_DATE");
                CopyValue(row, "OBHeading", "OBHeading", "TXN_PARTICULARS");
                CopyValue(row, "Scheme", "Scheme", "SCHEME_NAME");
                CopyValue(row, "Amount", "Amount", "TXN_AMOUNT");
                CopyValue(row, "NAV", "NAV", "TXN_NAV");
                CopyValue(row, "Units", "Units", "TXN_UNITS");
                CopyValue(row, "DeductionUnits", "DeductionUnits", "WITHDRAWAL_DEDUCTION_UNITS");
            }
        }

        private static void NormalizeNomineeQuery(DataTable table)
        {
            foreach (DataRow row in table.Rows)
            {
                CopyValue(row, "Id", "Id", "PRAN");
                CopyValue(row, "T", "T", "DATA_TIER");
                CopyValue(row, "Nominee", "Nominee", "NOMINEE_NAME");
                CopyValue(row, "Share", "Share", "NOMINEE_PERCENTAGE");
            }
        }

        private static void NormalizeSummaryQuery(DataTable table)
        {
            foreach (DataRow row in table.Rows)
            {
                CopyValue(row, "Id", "Id", "PRAN");
                CopyValue(row, "T", "T", "DATA_TIER");
                CopyValue(row, "INVDate", "INVDate", "Statement To Date");
                CopyValue(row, "HoldingValue", "HoldingValue", "Current Valuation (Rs.)");
                CopyValue(row, "TotalContribution", "TotalContribution", "Total Contribution (Rs.)");
                CopyValue(row, "Interest", "Interest", "Gain/Loss (Rs.)");
                CopyValue(row, "XIRR", "XIRR", "Return on investment (XIRR)");

                if (table.Columns.Contains("XIRR") && HasValue(row["XIRR"]))
                {
                    row["XIRR"] = FormatXirrPercent(row["XIRR"]);
                }
            }
        }

        private static string FormatXirrPercent(object value)
        {
            if (value == null || value == DBNull.Value)
                return string.Empty;

            if (!TryGetSignedXirrDecimal(value, out var parsed))
            {
                var raw = value.ToString()?.Trim();
                return string.IsNullOrWhiteSpace(raw) ? string.Empty : raw;
            }

            var abs = Math.Abs(parsed).ToString("0.00", CultureInfo.InvariantCulture);
            if (parsed < 0)
                return "(" + abs + ")%";
            return abs + "%";
        }

        private static bool TryGetSignedXirrDecimal(object value, out decimal parsed)
        {
            parsed = default;
            if (value is decimal d)
            {
                parsed = d;
                return true;
            }

            if (value is double dbl)
            {
                parsed = (decimal)dbl;
                return true;
            }

            if (value is float fl)
            {
                parsed = (decimal)fl;
                return true;
            }

            if (value is int || value is long || value is short || value is byte
                || value is uint || value is ulong)
            {
                parsed = Convert.ToDecimal(value, CultureInfo.InvariantCulture);
                return true;
            }

            var raw = value.ToString()?.Trim();
            if (string.IsNullOrWhiteSpace(raw))
                return false;

            var toParse = raw;
            while (true)
            {
                toParse = toParse.Trim();
                if (toParse.Length == 0)
                    return false;
                if (toParse.EndsWith("%", StringComparison.Ordinal))
                {
                    toParse = toParse.Substring(0, toParse.Length - 1).Trim();
                    continue;
                }

                if (toParse.Length >= 2 && toParse[0] == '(' && toParse[toParse.Length - 1] == ')')
                {
                    toParse = toParse.Substring(1, toParse.Length - 2).Trim();
                    continue;
                }

                break;
            }

            return decimal.TryParse(
                toParse.Replace(",", string.Empty),
                NumberStyles.Any,
                CultureInfo.InvariantCulture,
                out parsed);
        }

        private static void CopyValue(DataRow row, string targetColumn, params string[] sourceCandidates)
        {
            if (row?.Table == null || !row.Table.Columns.Contains(targetColumn))
                return;

            if (HasValue(row[targetColumn]))
                return;

            foreach (var sourceCandidate in sourceCandidates)
            {
                var sourceColumn = FindColumn(row.Table, sourceCandidate);
                if (sourceColumn == null || !HasValue(row[sourceColumn]))
                    continue;

                if (TryAssignConvertedValue(row, targetColumn, row[sourceColumn]))
                    return;
            }
        }

        private static bool TryAssignConvertedValue(DataRow row, string targetColumn, object value)
        {
            try
            {
                if (value == null || value == DBNull.Value)
                    return false;

                var targetType = row.Table.Columns[targetColumn].DataType;
                if (targetType == typeof(string))
                {
                    row[targetColumn] = value.ToString()?.Trim() ?? string.Empty;
                    return true;
                }

                if (targetType == typeof(DateTime))
                {
                    if (value is DateTime dt)
                    {
                        row[targetColumn] = dt;
                        return true;
                    }

                    if (DateTime.TryParse(value.ToString(), out var parsedDate))
                    {
                        row[targetColumn] = parsedDate;
                        return true;
                    }

                    return false;
                }

                if (targetType == typeof(decimal))
                {
                    if (decimal.TryParse(
                        value.ToString()?.Replace(",", string.Empty),
                        NumberStyles.Any,
                        CultureInfo.InvariantCulture,
                        out var parsedDecimal))
                    {
                        row[targetColumn] = parsedDecimal;
                        return true;
                    }

                    return false;
                }

                if (targetType == typeof(int))
                {
                    if (int.TryParse(value.ToString(), out var parsedInt))
                    {
                        row[targetColumn] = parsedInt;
                        return true;
                    }

                    return false;
                }

                if (targetType == typeof(long))
                {
                    if (long.TryParse(value.ToString(), out var parsedLong))
                    {
                        row[targetColumn] = parsedLong;
                        return true;
                    }

                    return false;
                }

                row[targetColumn] = Convert.ChangeType(value, targetType, CultureInfo.InvariantCulture);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static void EnsureIdFromPran(DataRow row)
        {
            if (row?.Table == null)
                return;

            var idColumn = FindColumn(row.Table, "Id", "ID");
            var pranColumn = FindColumn(row.Table, "PRAN", "PRAN_NO", "PRAN_NUMBER");
            if (idColumn == null || pranColumn == null)
                return;

            var pranValue = NormalizePran(row[pranColumn]);
            if (!pranValue.HasValue || pranValue.Value == 0)
                return;

            var idValue = NormalizePran(row[idColumn]);
            if (!idValue.HasValue || idValue.Value == 0)
                TryAssignConvertedValue(row, idColumn, pranValue.Value);
        }

        private static bool HasValue(object value)
        {
            if (value == null || value == DBNull.Value)
                return false;

            return value switch
            {
                string s => !string.IsNullOrWhiteSpace(s),
                // Typed DataSet columns default to DateTime.MinValue when unset; treat as empty so CopyValue can
                // populate FYStart/FYEnd from FY_START/FY_END for Crystal {StatementDate.FYStart} formulas.
                DateTime dt => dt != DateTime.MinValue,
                _ => true
            };
        }

        private static string DescribeReportQuerySample(DataTable table)
        {
            if (table == null || table.Rows.Count == 0)
                return "(empty)";

            var row = table.Rows[0];
            return string.Join(
                ", ",
                new[]
                {
                    $"ID={ReadValue(row, "ID")}",
                    $"NAME={ReadValue(row, "NAME")}",
                    $"ACTIVE={ReadValue(row, "ACTIVE")}",
                    $"DDO={ReadValue(row, "DDONAME")}",
                    $"PIN={ReadValue(row, "PINCODE")}"
                });
        }

        private static string ReadValue(DataRow row, string columnName)
        {
            if (row?.Table == null)
                return "(n/a)";

            var actualColumn = FindColumn(row.Table, columnName);
            if (actualColumn == null)
                return "(missing)";

            var value = row[actualColumn];
            return value == null || value == DBNull.Value ? "(null)" : value.ToString();
        }

        private static string GetQrFolder()
        {
            return QrImageHelper.QrFolder;
        }

        private static void EnsureQrCodes(IEnumerable<string> pincodes)
        {
            var pendingPincodes = pincodes
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (pendingPincodes.Count == 0)
            {
                LogInfo("EnsureQrCodes skipped because there were no pending pincodes.");
                return;
            }

            var qrDir = GetQrFolder();
            LogInfo($"EnsureQrCodes started. PendingCount={pendingPincodes.Count}, Folder='{qrDir}'.");

            foreach (var pincode in pendingPincodes)
            {
                var imagePath = Path.Combine(qrDir, $"{pincode}.png");
                if (File.Exists(imagePath))
                {
                    LogInfo($"QR code already exists. Pincode='{pincode}', Path='{imagePath}'.");
                    continue;
                }

                LogInfo($"Generating QR code for pincode '{pincode}'.");
                QrImageHelper.SaveQrPng(pincode, imagePath);
                LogInfo($"QR code saved. Pincode='{pincode}', Path='{imagePath}'.");
            }
        }

        private static string NormalizePincode(object value)
        {
            if (value == null || value == DBNull.Value)
                return string.Empty;

            return value switch
            {
                byte b => b.ToString(),
                short s => s.ToString(),
                int i => i.ToString(),
                long l => l.ToString(),
                decimal d => d.ToString("0"),
                double db => db.ToString("0"),
                float f => f.ToString("0"),
                _ => value.ToString()?.Trim() ?? string.Empty
            };
        }

        private static string NormalizeImagePath(object value)
        {
            if (value == null || value == DBNull.Value)
                return string.Empty;

            var path = value.ToString()?.Trim();
            if (string.IsNullOrWhiteSpace(path))
                return string.Empty;

            return Path.IsPathRooted(path)
                ? path
                : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, path);
        }

        private static bool HasPranInImport(long importId, long pran)
        {
            using var cn = Db.OpenProtean();
            var resolvedProcedure = ResolveProcedureName(cn, "usp_HasStateT1NonSubscriberPran", required: false);
            if (!string.IsNullOrWhiteSpace(resolvedProcedure))
            {
                using var cmd = new SqlCommand(resolvedProcedure, cn);
                cmd.CommandType = CommandType.StoredProcedure;
                cmd.Parameters.Add("@ImportId", SqlDbType.BigInt).Value = importId;
                cmd.Parameters.Add("@Pran", SqlDbType.BigInt).Value = pran;

                if (cmd.ExecuteScalar() != null)
                    return true;
            }

            return HasTier1PranInImport(importId, pran);
        }

        private static List<long> GetEligiblePrans(long importId)
        {
            if (importId <= 0)
                return new List<long>();

            StateTier1GlobalSortHelper.EnsureSortIndexFresh(importId, StateTier1SortCategory.NonSubscriber);

            if (EligiblePransCache.TryGetValue(importId, out var cached) && cached != null)
                return cached.ToList();

            var list = GetEligiblePransFromHelper(importId);
            if (list.Count == 0)
                list = GetTier1Prans(importId);

            var normalized = list
                .Where(pran => pran > 0)
                .Distinct()
                .ToList();

            EligiblePransCache[importId] = normalized;
            return normalized.ToList();
        }

        private static List<long> GetEligiblePransInRange(long importId, int startRow, int rowCount)
        {
            if (startRow <= 0 || rowCount <= 0)
                return new List<long>();

            if (EligiblePransCache.TryGetValue(importId, out var cached) && cached != null && cached.Count > 0)
            {
                var cachedOffset = Math.Max(0, startRow - 1);
                if (cachedOffset >= cached.Count)
                    return new List<long>();

                return cached
                    .Skip(cachedOffset)
                    .Take(rowCount)
                    .ToList();
            }

            // For common single-row/bounds lookups, prefer slicing the full cached PRAN list.
            if (rowCount == 1)
            {
                var sw = Stopwatch.StartNew();
                var allPransForBounds = GetEligiblePrans(importId);
                sw.Stop();
                LogInfo($"GetEligiblePransInRange(rowCount=1) loaded EligiblePrans in ElapsedMs={sw.ElapsedMilliseconds} (ImportId={importId}, StartRow={startRow}).");
                var offsetForBounds = Math.Max(0, startRow - 1);
                if (offsetForBounds >= allPransForBounds.Count)
                    return new List<long>();

                return new List<long> { allPransForBounds[offsetForBounds] };
            }

            using var cn = Db.OpenProtean();
            var resolvedBatchProcedure = ResolveProcedureName(cn, "usp_GetStateT1NonSubscriberBatch", required: false);
            if (!string.IsNullOrWhiteSpace(resolvedBatchProcedure))
            {
                var batch = GetEligiblePranBatch(importId, startRow, rowCount, resolvedBatchProcedure);
                if (batch.Count > 0)
                    return batch;

                StateTier1GlobalSortHelper.EnsureSortIndexFresh(importId, StateTier1SortCategory.NonSubscriber);
                batch = GetEligiblePranBatch(importId, startRow, rowCount, resolvedBatchProcedure);
                if (batch.Count > 0)
                    return batch;
            }

            var allPrans = GetEligiblePrans(importId);
            var offset = Math.Max(0, startRow - 1);

            if (offset >= allPrans.Count)
                return new List<long>();

            return allPrans
                .Skip(offset)
                .Take(rowCount)
                .ToList();
        }

        private static void RestrictDatasetToPrans(SystemDataSet ds, IReadOnlyCollection<long> allowedPrans)
        {
            if (ds == null || allowedPrans == null || allowedPrans.Count == 0)
                return;

            var allowed = new HashSet<long>(allowedPrans);
            foreach (DataTable table in ds.Tables)
            {
                var pranColumn = FindColumn(table, "PRAN", "PRAN_NO", "PRAN_NUMBER");
                if (pranColumn == null && string.Equals(table.TableName, "TransactionQuery", StringComparison.OrdinalIgnoreCase))
                    pranColumn = FindColumn(table, "Id", "ID");

                if (pranColumn == null)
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

        private static int GetEligiblePranCount(long importId)
        {
            StateTier1GlobalSortHelper.EnsureSortIndexFresh(importId, StateTier1SortCategory.NonSubscriber);

            using var cn = Db.OpenProtean();
            var resolvedCountProcedure = ResolveProcedureName(cn, "usp_GetStateT1NonSubscriberCount", required: false);

            if (!string.IsNullOrWhiteSpace(resolvedCountProcedure))
            {
            using var cmd = new SqlCommand(resolvedCountProcedure, cn);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.Add("@ImportId", SqlDbType.BigInt).Value = importId;
            cmd.CommandTimeout = 1800;

            var result = cmd.ExecuteScalar();
            var helperCount = result == null || result == DBNull.Value ? 0 : Convert.ToInt32(result);
                if (helperCount > 0)
                    return helperCount;

                var fallbackCount = GetTier1PranCount(importId);
                if (fallbackCount > 0)
                {
                    LogWarning(
                        $"Helper procedure '{resolvedCountProcedure}' returned zero eligible PRANs for ImportId={importId}, " +
                        $"but direct SQL found {fallbackCount}. Falling back to direct count.");
                }

                return fallbackCount;
            }

            return GetTier1PranCount(importId);
        }

        private static List<long> GetEligiblePransFromHelper(long importId)
        {
            using var cn = Db.OpenProtean();
            var resolvedCountProcedure = ResolveProcedureName(cn, "usp_GetStateT1NonSubscriberCount", required: false);
            var resolvedBatchProcedure = ResolveProcedureName(cn, "usp_GetStateT1NonSubscriberBatch", required: false);

            if (string.IsNullOrWhiteSpace(resolvedCountProcedure) || string.IsNullOrWhiteSpace(resolvedBatchProcedure))
                return new List<long>();

            using var cmd = new SqlCommand(resolvedCountProcedure, cn);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.Add("@ImportId", SqlDbType.BigInt).Value = importId;
            cmd.CommandTimeout = 1800;

            var result = cmd.ExecuteScalar();
            var totalCount = result == null || result == DBNull.Value ? 0 : Convert.ToInt32(result);
            if (totalCount == 0)
                return new List<long>();

            var list = GetEligiblePranBatch(importId, 1, totalCount, resolvedBatchProcedure);

            if (list.Count != totalCount)
            {
                LogWarning(
                    $"Helper procedures returned an unexpected PRAN list size for ImportId={importId}. " +
                    $"HelperCount={totalCount}, Retrieved={list.Count}. Falling back to direct SQL.");
                return new List<long>();
            }

            return list
                .Where(pran => pran > 0)
                .Distinct()
                .ToList();
        }

        private static List<long> GetEligiblePranBatch(long importId, int startRow, int batchSize, string resolvedProcedure = null)
        {
            StateTier1GlobalSortHelper.EnsureSortIndexFresh(importId, StateTier1SortCategory.NonSubscriber);

            var list = new List<long>();

            using var cn = Db.OpenProtean();
            try
            {
                using var cmd = new SqlCommand(@"
SELECT s.PRAN
FROM dbo.State_GlobalSortIndex s
WHERE
    s.ImportId = @ImportId
    AND s.TierNo = 1
    AND s.Category = @Category
    AND s.PRAN > 0
    AND s.RowNo BETWEEN @StartRow AND (@StartRow + @BatchSize - 1)
ORDER BY s.RowNo;", cn);
                cmd.CommandType = CommandType.Text;
                cmd.Parameters.Add("@ImportId", SqlDbType.BigInt).Value = importId;
                cmd.Parameters.Add("@Category", SqlDbType.VarChar, 20).Value = "NON_SUBSCRIBER";
                cmd.Parameters.Add("@StartRow", SqlDbType.Int).Value = startRow;
                cmd.Parameters.Add("@BatchSize", SqlDbType.Int).Value = batchSize;
                cmd.CommandTimeout = 1800;

                using var rdr = cmd.ExecuteReader();
                while (rdr.Read())
                    if (!rdr.IsDBNull(0))
                        list.Add(rdr.GetInt64(0));
            }
            catch (Exception ex)
            {
                resolvedProcedure ??= ResolveProcedureName(cn, "usp_GetStateT1NonSubscriberBatch", required: true);

                using var cmd = new SqlCommand(resolvedProcedure, cn);
                cmd.CommandType = CommandType.StoredProcedure;
                cmd.Parameters.Add("@ImportId", SqlDbType.BigInt).Value = importId;
                cmd.Parameters.Add("@StartRow", SqlDbType.Int).Value = startRow;
                cmd.Parameters.Add("@BatchSize", SqlDbType.Int).Value = batchSize;
                cmd.CommandTimeout = 1800;

                LogWarning($"GetEligiblePranBatch sort-index fast-path failed. Falling back to '{resolvedProcedure}'. Error='{ex.Message}'.");

                using var rdr = cmd.ExecuteReader();
                while (rdr.Read())
                    if (!rdr.IsDBNull(0))
                        list.Add(rdr.GetInt64(0));
            }

            return list;
        }

        private static bool TryBuildEligiblePranBatches(
            long importId,
            int batchSize,
            out List<(long StartPran, long EndPran)> batches,
            out int totalRecords)
        {
            batches = new List<(long StartPran, long EndPran)>();
            totalRecords = 0;

            StateTier1GlobalSortHelper.EnsureSortIndexFresh(importId, StateTier1SortCategory.NonSubscriber);

            using var cn = Db.OpenProtean();
            var resolvedCountProcedure = ResolveProcedureName(cn, "usp_GetStateT1NonSubscriberCount", required: false);
            var resolvedBatchProcedure = ResolveProcedureName(cn, "usp_GetStateT1NonSubscriberBatch", required: false);

            if (string.IsNullOrWhiteSpace(resolvedCountProcedure) || string.IsNullOrWhiteSpace(resolvedBatchProcedure))
                return false;

            using (var cmd = new SqlCommand(resolvedCountProcedure, cn))
            {
                cmd.CommandType = CommandType.StoredProcedure;
                cmd.Parameters.Add("@ImportId", SqlDbType.BigInt).Value = importId;
                cmd.CommandTimeout = 1800;

                var result = cmd.ExecuteScalar();
                totalRecords = result == null || result == DBNull.Value ? 0 : Convert.ToInt32(result);
            }

            if (totalRecords == 0)
            {
                var fallbackCount = GetTier1PranCount(importId);
                if (fallbackCount > 0)
                {
                    LogWarning(
                        $"Helper procedures reported zero batchable PRANs for ImportId={importId}, " +
                        $"but direct SQL found {fallbackCount}. Falling back to direct batching.");
                    totalRecords = fallbackCount;
                    return false;
                }

                return true;
            }

            var totalBatches = (int)Math.Ceiling(totalRecords / (double)Math.Max(1, batchSize));
            for (var index = 0; index < totalBatches; index++)
            {
                // Keep startup O(1): resolve each batch's exact PRAN window inside ProcessBatch.
                // The old path queried every batch range here, delaying the first PDF for large imports.
                batches.Add((0, 0));
            }

            return true;
        }

        private static (long StartPran, long EndPran, int Count) GetEligiblePranBatchRange(
            SqlConnection connection,
            string resolvedProcedure,
            long importId,
            int startRow,
            int batchSize)
        {
            using var cmd = new SqlCommand(resolvedProcedure, connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.Add("@ImportId", SqlDbType.BigInt).Value = importId;
            cmd.Parameters.Add("@StartRow", SqlDbType.Int).Value = startRow;
            cmd.Parameters.Add("@BatchSize", SqlDbType.Int).Value = batchSize;
            cmd.CommandTimeout = 1800;

            long startPran = 0;
            long endPran = 0;
            var count = 0;

            using var rdr = cmd.ExecuteReader();
            while (rdr.Read())
            {
                if (rdr.IsDBNull(0))
                    continue;

                var current = rdr.GetInt64(0);
                if (count == 0)
                    startPran = current;

                endPran = current;
                count++;
            }

            return (startPran, endPran, count);
        }

        private static long FindImportByPran(long pran)
        {
            using var cn = Db.OpenProtean();
            var resolvedProcedure = ResolveProcedureName(cn, "usp_FindStateT1NonSubscriberImportByPran", required: false);
            if (!string.IsNullOrWhiteSpace(resolvedProcedure))
            {
                using var cmd = new SqlCommand(resolvedProcedure, cn);
                cmd.CommandType = CommandType.StoredProcedure;
                cmd.Parameters.Add("@Pran", SqlDbType.BigInt).Value = pran;

                var helperResult = cmd.ExecuteScalar();
                if (helperResult != null && helperResult != DBNull.Value)
                    return Convert.ToInt64(helperResult);
            }

            return FindImportByTier1Pran(pran);
        }

        public (int T1, int T2, int T3, int T4, int Total) GetSubscriberDocumentCounts(long importId)
        {
            if (importId <= 0)
            {
                LogInfo($"GetSubscriberDocumentCounts skipped because ImportId={importId}.");
                return (0, 0, 0, 0, 0);
            }

            using var cn = Db.OpenProtean();
            using var cmd = new SqlCommand(@"
SELECT
    COUNT(DISTINCT CASE
        WHEN UPPER(LTRIM(RTRIM(ISNULL(TIER1_STATUS, '')))) = 'ACTIVE'
        THEN TRY_CAST(PRAN AS bigint) END) AS T1Count,
    COUNT(DISTINCT CASE
        WHEN UPPER(LTRIM(RTRIM(ISNULL(TIER2_STATUS, '')))) = 'ACTIVE'
        THEN TRY_CAST(PRAN AS bigint) END) AS T2Count,
    COUNT(DISTINCT CASE
        WHEN UPPER(LTRIM(RTRIM(ISNULL(TIER2_TAX_SAVER_STATUS, '')))) = 'ACTIVE'
        THEN TRY_CAST(PRAN AS bigint) END) AS T3Count,
    COUNT(DISTINCT CASE
        WHEN UPPER(LTRIM(RTRIM(ISNULL(UPS_STATUS, '')))) = 'ACTIVE'
        THEN TRY_CAST(PRAN AS bigint) END) AS T4Count,
    COUNT(DISTINCT CASE
        WHEN
            UPPER(LTRIM(RTRIM(ISNULL(TIER1_STATUS, '')))) = 'ACTIVE' OR
            UPPER(LTRIM(RTRIM(ISNULL(TIER2_STATUS, '')))) = 'ACTIVE' OR
            UPPER(LTRIM(RTRIM(ISNULL(TIER2_TAX_SAVER_STATUS, '')))) = 'ACTIVE' OR
            UPPER(LTRIM(RTRIM(ISNULL(UPS_STATUS, '')))) = 'ACTIVE'
        THEN TRY_CAST(PRAN AS bigint) END) AS TotalCount
FROM dbo.PRAN_MASTER
WHERE ImportId = @ImportId
  AND TRY_CAST(PRAN AS bigint) IS NOT NULL
  AND NOT EXISTS
  (
      SELECT 1
      FROM dbo.ExcludedPRAN e
      WHERE TRY_CAST(e.PRAN AS bigint) = TRY_CAST(PRAN_MASTER.PRAN AS bigint)
  );", cn);

            cmd.Parameters.Add("@ImportId", SqlDbType.BigInt).Value = importId;
            cmd.CommandTimeout = 300;

            using var rdr = cmd.ExecuteReader();
            if (!rdr.Read())
            {
                LogWarning($"GetSubscriberDocumentCounts returned no rows. ImportId={importId}.");
                return (0, 0, 0, 0, 0);
            }

            var counts =
            (
                rdr.IsDBNull(0) ? 0 : rdr.GetInt32(0),
                rdr.IsDBNull(1) ? 0 : rdr.GetInt32(1),
                rdr.IsDBNull(2) ? 0 : rdr.GetInt32(2),
                rdr.IsDBNull(3) ? 0 : rdr.GetInt32(3),
                rdr.IsDBNull(4) ? 0 : rdr.GetInt32(4)
            );
            LogInfo($"GetSubscriberDocumentCounts completed. ImportId={importId}, T1={counts.Item1}, T2={counts.Item2}, T3={counts.Item3}, T4={counts.Item4}, Total={counts.Item5}.");
            return counts;
        }

        private static bool HasPranInReportData(long importId, long pran)
        {
            using var ds = new SystemDataSet();
            using var cn = Db.OpenProtean();

            Fill(ds, cn, "SP_T1_NON_SUBSCRIBER_REPORT", "ReportQuery", importId, pran, null, null, required: false);

            return ds.Tables.Contains("ReportQuery") && ds.Tables["ReportQuery"].Rows.Count > 0;
        }

        private static long FindImportByReportData(long pran)
        {
            using var cn = Db.OpenProtean();
            using var cmd = new SqlCommand(@"
SELECT ImportId
FROM dbo.ImportHistory
ORDER BY ImportId DESC;", cn);

            var importIds = new List<long>();
            using (var rdr = cmd.ExecuteReader())
            {
                while (rdr.Read())
                {
                    if (!rdr.IsDBNull(0))
                        importIds.Add(rdr.GetInt64(0));
                }
            }

            return importIds.FirstOrDefault(importId => HasPranInReportData(importId, pran));
        }

        private static bool HasTier1PranInImport(long importId, long pran)
        {
            using var cn = Db.OpenProtean();
            using var cmd = new SqlCommand(@"
SELECT TOP 1 1
FROM dbo.PRAN_MASTER
WHERE ImportId = @ImportId
  AND TRY_CAST(PRAN AS bigint) = @Pran
  AND NULLIF(LTRIM(RTRIM(ISNULL(TIER1_STATUS, ''))), '') IS NOT NULL
  AND NOT EXISTS
  (
      SELECT 1
      FROM dbo.ExcludedPRAN e
      WHERE TRY_CAST(e.PRAN AS bigint) = TRY_CAST(PRAN_MASTER.PRAN AS bigint)
  );", cn);

            cmd.Parameters.Add("@ImportId", SqlDbType.BigInt).Value = importId;
            cmd.Parameters.Add("@Pran", SqlDbType.BigInt).Value = pran;

            return cmd.ExecuteScalar() != null;
        }

        private static long FindImportByTier1Pran(long pran)
        {
            using var cn = Db.OpenProtean();
            using var cmd = new SqlCommand(@"
SELECT TOP 1 ImportId
FROM dbo.PRAN_MASTER
WHERE TRY_CAST(PRAN AS bigint) = @Pran
  AND NULLIF(LTRIM(RTRIM(ISNULL(TIER1_STATUS, ''))), '') IS NOT NULL
  AND NOT EXISTS
  (
      SELECT 1
      FROM dbo.ExcludedPRAN e
      WHERE TRY_CAST(e.PRAN AS bigint) = TRY_CAST(PRAN_MASTER.PRAN AS bigint)
  )
ORDER BY ImportId DESC;", cn);

            cmd.Parameters.Add("@Pran", SqlDbType.BigInt).Value = pran;

            var result = cmd.ExecuteScalar();
            return result == null || result == DBNull.Value ? 0 : Convert.ToInt64(result);
        }

        private static List<long> GetTier1Prans(long importId)
        {
            var list = new List<long>();

            using var cn = Db.OpenProtean();
            using var cmd = new SqlCommand(@"
SELECT u.PRAN
FROM dbo.vw_State_T1NonSubscriberUniverse u
WHERE u.ImportId = @ImportId
  AND u.SID IS NOT NULL
ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(20)), u.PRAN;", cn);

            cmd.Parameters.Add("@ImportId", SqlDbType.BigInt).Value = importId;
            cmd.CommandTimeout = 1800;

            using var rdr = cmd.ExecuteReader();
            while (rdr.Read())
            {
                if (!rdr.IsDBNull(0))
                    list.Add(rdr.GetInt64(0));
            }

            return list;
        }

        private static List<long> GetTier1PransRange(long importId, int startRow, int rowCount)
        {
            var list = new List<long>();

            using var cn = Db.OpenProtean();
            using var cmd = new SqlCommand(@"
SELECT u.PRAN
FROM dbo.vw_State_T1NonSubscriberUniverse u
WHERE u.ImportId = @ImportId
  AND u.SID IS NOT NULL
ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(20)), u.PRAN
OFFSET @Offset ROWS FETCH NEXT @Fetch ROWS ONLY;", cn);

            cmd.Parameters.Add("@ImportId", SqlDbType.BigInt).Value = importId;
            cmd.Parameters.Add("@Offset", SqlDbType.Int).Value = Math.Max(0, startRow - 1);
            cmd.Parameters.Add("@Fetch", SqlDbType.Int).Value = rowCount;
            cmd.CommandTimeout = 1800;

            using var rdr = cmd.ExecuteReader();
            while (rdr.Read())
            {
                if (!rdr.IsDBNull(0))
                    list.Add(rdr.GetInt64(0));
            }

            return list;
        }

        private static int GetTier1PranCount(long importId)
        {
            using var cn = Db.OpenProtean();
            using var cmd = new SqlCommand(@"
SELECT CAST(COUNT_BIG(1) AS int)
FROM dbo.vw_State_T1NonSubscriberUniverse u
WHERE u.ImportId = @ImportId
  AND u.SID IS NOT NULL;", cn);

            cmd.Parameters.Add("@ImportId", SqlDbType.BigInt).Value = importId;
            cmd.CommandTimeout = 1800;

            var result = cmd.ExecuteScalar();
            return result == null || result == DBNull.Value ? 0 : Convert.ToInt32(result);
        }

        private static int PrepareStoredProcedureParameters(
            SqlCommand command,
            long importId,
            long? pran,
            long? startPran,
            long? endPran,
            int? reportRowStart = null,
            int? reportRowEnd = null)
        {
            foreach (var prototype in GetCachedParameters(command))
                command.Parameters.Add(CloneParameter(prototype));

            var inputParameterCount = command.Parameters
                .Cast<SqlParameter>()
                .Count(parameter =>
                    parameter.Direction == ParameterDirection.Input ||
                    parameter.Direction == ParameterDirection.InputOutput);

            if (inputParameterCount == 0)
                return 0;

            SetParameterValue(command, "@ImportId", importId);
            SetParameterValue(command, "@Pran", pran.HasValue ? pran.Value : (object)DBNull.Value);
            SetParameterValue(command, "@StartPran", startPran.HasValue ? startPran.Value : (object)DBNull.Value);
            SetParameterValue(command, "@EndPran", endPran.HasValue ? endPran.Value : (object)DBNull.Value);

            var useRowWindow = reportRowStart.HasValue && reportRowEnd.HasValue;
            SetParameterValue(
                command,
                "@StartRow",
                useRowWindow ? reportRowStart.Value : (object)DBNull.Value);
            SetParameterValue(
                command,
                "@EndRow",
                useRowWindow ? reportRowEnd.Value : (object)DBNull.Value);

            return inputParameterCount;
        }

        private static SqlParameter[] GetCachedParameters(SqlCommand command)
        {
            if (command.Connection == null)
                throw new InvalidOperationException("Command connection is required to derive parameters.");

            return GetOrAddParameterPrototypes(command.CommandText, command.Connection);
        }

        private static SqlParameter[] GetOrAddParameterPrototypes(string resolvedProcedureName, SqlConnection connection)
        {
            if (string.IsNullOrWhiteSpace(resolvedProcedureName) || connection == null)
                throw new InvalidOperationException("Resolved procedure name and connection are required.");

            return ParameterCache.GetOrAdd(resolvedProcedureName, _ =>
            {
                var deriveStopwatch = Stopwatch.StartNew();
                using var derive = new SqlCommand(resolvedProcedureName, connection)
                {
                    CommandType = CommandType.StoredProcedure
                };

                CrystalSqlFill.DeriveParametersWithCheckpoint(derive, resolvedProcedureName);
                deriveStopwatch.Stop();
                if (deriveStopwatch.ElapsedMilliseconds > 200)
                {
                    LogInfo(
                        $"DeriveParameters completed for '{resolvedProcedureName}': ElapsedMs={deriveStopwatch.ElapsedMilliseconds}.");
                }

                return derive.Parameters
                    .Cast<SqlParameter>()
                    .Select(p => (SqlParameter)((ICloneable)p).Clone())
                    .ToArray();
            });
        }

        private static SqlParameter CloneParameter(SqlParameter prototype)
        {
            return (SqlParameter)((ICloneable)prototype).Clone();
        }

        private static void SetParameterValue(SqlCommand command, string parameterName, object value)
        {
            if (!command.Parameters.Contains(parameterName))
                return;

            command.Parameters[parameterName].Value = value ?? DBNull.Value;
        }

        private static string ResolveProcedureName(SqlConnection connection, string procedureName, bool required)
        {
            var cacheKey = $"{connection?.Database ?? string.Empty}|{procedureName}";
            if (ProcedureNameCache.TryGetValue(cacheKey, out var cached))
                return cached;

            var candidates = new[]
            {
                $"dbo.{procedureName}",
                procedureName
            }.Distinct(StringComparer.OrdinalIgnoreCase);

            foreach (var candidate in candidates)
            {
                using var cmd = new SqlCommand(
                    "SELECT OBJECT_ID(@ObjectName, 'P')",
                    connection);

                cmd.Parameters.Add("@ObjectName", SqlDbType.NVarChar, 256).Value = candidate;

                var objectId = cmd.ExecuteScalar();
                if (objectId != null && objectId != DBNull.Value)
                {
                    ProcedureNameCache[cacheKey] = candidate;
                    return candidate;
                }
            }

            if (required)
                throw new InvalidOperationException($"The stored procedure '{procedureName}' doesn't exist.");

            return null;
        }

        /// <summary>
        /// True when the deployed main Tier-1 report proc accepts @StartRow/@EndRow (global sort row slice).
        /// Cached per resolved procedure name so batch loads do not run full-import ReportQuery pulls by mistake.
        /// </summary>
        private static bool Tier1MainReportSupportsRowParameters(string mainReportLogicalProcedureName)
        {
            if (RowWindowSupportCache.TryGetValue(mainReportLogicalProcedureName, out var cached))
                return cached;

            try
            {
                using var cn = Db.OpenProtean();
                var resolved = ResolveProcedureName(cn, mainReportLogicalProcedureName, required: true);
                var ok = Tier1ReportRowWindowParamSupport.ProcedureHasRowWindowParameters(cn, resolved);
                RowWindowSupportCache[mainReportLogicalProcedureName] = ok;
                if (!ok)
                {
                    LogInfo(
                        $"Tier-1 row-window probe: '{resolved}' does not expose both @StartRow and @EndRow. " +
                        "Deploy SQL_State_Report_Objects.sql for correct batch slicing.");
                }

                return ok;
            }
            catch (Exception ex)
            {
                LogWarning($"Tier-1 row-window probe failed for '{mainReportLogicalProcedureName}': {ex.Message}");
                RowWindowSupportCache[mainReportLogicalProcedureName] = false;
                return false;
            }
        }

        /// <summary>
        /// Direct row-window range export is only safe when every table proc honors the same SQL row slice.
        /// </summary>
        private static bool Tier1NonSubscriberAllReportTablesSupportRowParameters()
        {
            const string cacheKey = "StateTier1NonSubscriber.AllRowWindowProcedures";
            if (RowWindowSupportCache.TryGetValue(cacheKey, out var cached))
                return cached;

            try
            {
                using var cn = Db.OpenProtean();
                foreach (var spec in NonSubscriberFillPipeline)
                {
                    var resolved = ResolveProcedureName(cn, spec.Procedure, required: spec.Required);
                    if (string.IsNullOrWhiteSpace(resolved))
                    {
                        LogWarning(
                            $"Tier-1 non-subscriber row-window probe: '{spec.Procedure}' could not be resolved.");
                        RowWindowSupportCache[cacheKey] = false;
                        return false;
                    }

                    if (Tier1ReportRowWindowParamSupport.ProcedureHasRowWindowParameters(cn, resolved))
                        continue;

                    LogInfo(
                        $"Tier-1 non-subscriber row-window probe: '{resolved}' does not expose both @StartRow and @EndRow. " +
                        "Direct range streaming will use the PRAN fallback until row-window SQL is deployed for all tables.");
                    RowWindowSupportCache[cacheKey] = false;
                    return false;
                }

                RowWindowSupportCache[cacheKey] = true;
                return true;
            }
            catch (Exception ex)
            {
                LogWarning($"Tier-1 non-subscriber row-window probe failed: {ex.Message}");
                RowWindowSupportCache[cacheKey] = false;
                return false;
            }
        }

        private static bool FileLooksLikeNonEmptyPdf(string path)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                    return false;

                var len = new FileInfo(path).Length;
                if (len < MinimumBatchPdfByteLength)
                    return false;

                var hdr = new byte[5];
                using (var fs = File.OpenRead(path))
                {
                    if (fs.Read(hdr, 0, 5) < 5)
                        return false;
                }

                return hdr[0] == (byte)'%' && hdr[1] == (byte)'P' && hdr[2] == (byte)'D' && hdr[3] == (byte)'F';
            }
            catch
            {
                return false;
            }
        }

        private static int GetRowCount(SystemDataSet ds, string tableName)
        {
            if (ds == null || string.IsNullOrWhiteSpace(tableName) || !ds.Tables.Contains(tableName))
                return 0;

            return ds.Tables[tableName].Rows.Count;
        }

        private static int GetDistinctPranCount(SystemDataSet ds, string tableName)
        {
            if (ds == null || string.IsNullOrWhiteSpace(tableName) || !ds.Tables.Contains(tableName))
                return 0;

            var table = ds.Tables[tableName];
            var pranColumn = FindColumn(table, "PRAN");
            if (pranColumn == null)
                return 0;

            return table.Rows
                .Cast<DataRow>()
                .Select(row => NormalizePran(row[pranColumn]))
                .Where(pran => pran.HasValue)
                .Select(pran => pran.Value)
                .Distinct()
                .Count();
        }

        private static string GetPranSample(SystemDataSet ds, string tableName)
        {
            if (ds == null || string.IsNullOrWhiteSpace(tableName) || !ds.Tables.Contains(tableName))
                return "(n/a)";

            var table = ds.Tables[tableName];
            var pranColumn = FindColumn(table, "PRAN");
            if (pranColumn == null)
                return "(no PRAN column)";

            var sample = table.Rows
                .Cast<DataRow>()
                .Select(row => NormalizePran(row[pranColumn]))
                .Where(pran => pran.HasValue)
                .Select(pran => pran.Value.ToString())
                .Distinct()
                .Take(5)
                .ToList();

            return sample.Count == 0 ? "(empty)" : string.Join(", ", sample);
        }

        private static List<long> GetDistinctPrans(SystemDataSet ds, string tableName)
        {
            var list = new List<long>();
            if (ds == null || string.IsNullOrWhiteSpace(tableName) || !ds.Tables.Contains(tableName))
                return list;

            var table = ds.Tables[tableName];
            var pranColumn = FindColumn(table, "PRAN", "PRAN_NO", "PRAN_NUMBER", "Id", "ID");
            if (pranColumn == null)
                return list;

            list.AddRange(table.Rows
                .Cast<DataRow>()
                .Select(row => NormalizePran(row[pranColumn]))
                .Where(pran => pran.HasValue)
                .Select(pran => pran.Value)
                .Distinct());

            return list;
        }

        private static void EnsureStatementDateLinkKeys(SystemDataSet ds, long? pran)
        {
            if (ds == null || !ds.Tables.Contains("StatementDate"))
                return;

            var table = ds.Tables["StatementDate"];
            var pranColumn = FindColumn(table, "PRAN");
            if (pranColumn == null)
            {
                NormalizeStatementDate(table);
                return;
            }

            try
            {
                var hasPranBefore = table.Rows
                    .Cast<DataRow>()
                    .Any(row => HasValue(row[pranColumn]) && NormalizePran(row[pranColumn]).HasValue);

                if (hasPranBefore)
                {
                    LogInfo($"StatementDate PRAN check: hasPranBefore=true, hasPranAfter=true, rows={table.Rows.Count}.");
                    return;
                }

                if (pran.HasValue && pran.Value > 0)
                {
                    foreach (DataRow row in table.Rows)
                        TryAssignConvertedValue(row, pranColumn, pran.Value);

                    var hasPranAfter = table.Rows
                        .Cast<DataRow>()
                        .Any(row => HasValue(row[pranColumn]) && NormalizePran(row[pranColumn]).HasValue);
                    LogInfo($"StatementDate PRAN check: hasPranBefore=false, hasPranAfter={hasPranAfter}, rows={table.Rows.Count}.");
                    LogInfo($"StatementDate PRAN values were empty; filled with single PRAN={pran.Value}.");
                    return;
                }

                var reportPrans = GetDistinctPrans(ds, "ReportQuery");
                if (reportPrans.Count == 0 || table.Rows.Count == 0)
                {
                    LogInfo($"StatementDate PRAN check: hasPranBefore=false, hasPranAfter=false, rows={table.Rows.Count}.");
                    return;
                }

                var templateRows = table.Rows.Cast<DataRow>().ToList();
                table.Clear();

                foreach (var reportPran in reportPrans)
                {
                    foreach (var template in templateRows)
                    {
                        var newRow = table.NewRow();
                        newRow.ItemArray = template.ItemArray.Clone() as object[] ?? template.ItemArray;
                        TryAssignConvertedValue(newRow, pranColumn, reportPran);
                        table.Rows.Add(newRow);
                    }
                }

                table.AcceptChanges();
                var hasPranAfterExpanded = table.Rows
                    .Cast<DataRow>()
                    .Any(row => HasValue(row[pranColumn]) && NormalizePran(row[pranColumn]).HasValue);
                LogInfo($"StatementDate PRAN check: hasPranBefore=false, hasPranAfter={hasPranAfterExpanded}, rows={table.Rows.Count}.");
                LogInfo($"StatementDate PRAN values were empty; expanded rows for {reportPrans.Count} PRANs.");
            }
            finally
            {
                if (ds.Tables.Contains("StatementDate"))
                    NormalizeStatementDate(ds.Tables["StatementDate"]);
            }
        }

        private static void EnsureTransactionQueryLinkKeys(DataTable table, long? pran)
        {
            if (table == null)
                return;

            var pranColumn = FindColumn(table, "PRAN");
            if (pranColumn == null)
            {
                table.Columns.Add("PRAN", typeof(long));
                pranColumn = "PRAN";
            }

            var altPranColumn = FindColumn(table, "PRAN_NO", "PRAN_NUMBER", "Id", "ID");

            foreach (DataRow row in table.Rows)
            {
                if (!HasValue(row[pranColumn]))
                {
                    if (altPranColumn != null && HasValue(row[altPranColumn]))
                        TryAssignConvertedValue(row, pranColumn, row[altPranColumn]);
                    else if (pran.HasValue)
                        TryAssignConvertedValue(row, pranColumn, pran.Value);
                }

                if (HasValue(row[pranColumn]))
                    TryAssignConvertedValue(row, "Id", row[pranColumn]);
            }
        }

        private static bool HasAnyPranValues(DataTable table)
        {
            if (table == null)
                return false;

            var pranColumn = FindColumn(table, "PRAN");
            if (pranColumn == null)
                return false;

            return table.Rows
                .Cast<DataRow>()
                .Any(row => HasValue(row[pranColumn]));
        }

        private static int ApplyRequestedFilters(
            SystemDataSet ds,
            string tableName,
            long importId,
            long? pran,
            long? startPran,
            long? endPran,
            bool skipPranFilter = false)
        {
            if (ds == null || string.IsNullOrWhiteSpace(tableName) || !ds.Tables.Contains(tableName))
                return 0;

            var table = ds.Tables[tableName];
            var importColumn = FindColumn(table, "ImportId", "IMPORTID");
            var pranColumn = FindColumn(table, "PRAN", "PRAN_NO", "PRAN_NUMBER");
            if (pranColumn == null && string.Equals(tableName, "TransactionQuery", StringComparison.OrdinalIgnoreCase))
                pranColumn = FindColumn(table, "Id", "ID");
            if (importColumn == null && (pranColumn == null || skipPranFilter))
                return 0;

            var rowsToRemove = table.Rows
                .Cast<DataRow>()
                .Where(row =>
                {
                    if (importColumn != null)
                    {
                        var rowImportId = NormalizePran(row[importColumn]);
                        if (rowImportId.HasValue && rowImportId.Value != importId)
                            return true;
                    }

                    if (pranColumn == null || skipPranFilter)
                        return false;

                    var rowPran = NormalizePran(row[pranColumn]);
                    if (pran.HasValue && rowPran != pran.Value)
                        return true;

                    if (startPran.HasValue && (!rowPran.HasValue || rowPran.Value < startPran.Value))
                        return true;

                    if (endPran.HasValue && (!rowPran.HasValue || rowPran.Value > endPran.Value))
                        return true;

                    return false;
                })
                .ToList();

            foreach (var row in rowsToRemove)
                table.Rows.Remove(row);

            table.AcceptChanges();
            return rowsToRemove.Count;
        }

        private static long? NormalizePran(object value)
        {
            if (value == null || value == DBNull.Value)
                return null;

            return value switch
            {
                byte b => b,
                short s => s,
                int i => i,
                long l => l,
                decimal d => Convert.ToInt64(d),
                double db => Convert.ToInt64(db),
                float f => Convert.ToInt64(f),
                _ => long.TryParse(value.ToString()?.Trim(), out var parsed) ? parsed : null
            };
        }

        private static string DescribeParameters(SqlCommand command)
        {
            if (command?.Parameters == null || command.Parameters.Count == 0)
                return "(none)";

            return string.Join(
                ", ",
                command.Parameters
                    .Cast<SqlParameter>()
                    .Select(parameter =>
                    {
                        var value = parameter.Value == null || parameter.Value == DBNull.Value
                            ? "NULL"
                            : parameter.Value.ToString();
                        return $"{parameter.ParameterName}={value}";
                    }));
        }

        private static void LogInfo(string message)
        {
            if (IsHighVolumeBatchDiagnostic(message))
                return;

            LogHelper.LogInfoToFile(LogFileName, LogTag, message);
        }

        private static bool IsHighVolumeBatchDiagnostic(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
                return false;

            return message.StartsWith("Fill", StringComparison.Ordinal) ||
                   message.StartsWith("Resolved parameter snapshot", StringComparison.Ordinal) ||
                   message.StartsWith("ReportQuery sample", StringComparison.Ordinal) ||
                   message.StartsWith("StatementDate PRAN", StringComparison.Ordinal) ||
                   message.StartsWith("EnsureQrImagePaths resolved", StringComparison.Ordinal) ||
                   message.StartsWith("QR code already exists", StringComparison.Ordinal) ||
                   message.StartsWith("EnsureQrCodes started", StringComparison.Ordinal) ||
                   message.StartsWith("EnsureQrCodes skipped", StringComparison.Ordinal) ||
                   message.StartsWith("Generating QR code", StringComparison.Ordinal) ||
                   message.StartsWith("QR code saved", StringComparison.Ordinal) ||
                   message.StartsWith("Deduplicated AcctManagement", StringComparison.Ordinal);
        }

        private static void LogWarning(string message)
        {
            LogHelper.LogWarningToFile(LogFileName, LogTag, message);
        }

    }
}
