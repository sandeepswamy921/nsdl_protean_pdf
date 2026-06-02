using CrystalDecisions.CrystalReports.Engine;
using CrystalDecisions.Shared;
using Microsoft.Data.SqlClient;
using NSDL_Protean_DNF.Infrastructure;
using NSDL_Protean_DNF.Models;
using NSDL_Protean_DNF.ReportData;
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
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;

namespace NSDL_Protean_DNF.Services
{
    using SystemDataSet = global::System.Data.DataSet;

    public partial class StateTier2SubscribersCrystalService
    {
        [ThreadStatic]
        private const string LogFileName = "StateTier2SubscribersPage.txt";
        private const string LogTag = nameof(StateTier2SubscribersCrystalService);
        private const bool EnableSchemeSuppressionFix = true;
        private static readonly bool EnableVerboseBatchDiagnostics = false;
        private const int ParallelBatchWorkerCount = 3;
        private const int HelperProcedureTimeoutSeconds = 0;
        private const int ArchiveFlushBatchInterval = 8;
        private const int ArchiveFlushPranThreshold = 2000;
        private const int Tier2SubscriberSqlPrewarmCommandTimeoutSeconds = 120;
        private static int _tier1IndexesPrepared;
        private static readonly string[] SchemeTableNames = { "FirstScheme", "SecondScheme", "ThirdScheme", "ForthScheme" };
        private static readonly object Tier2SubscriberSqlPrewarmSessionLock = new object();
        private static long Tier2SubscriberSqlPrewarmSessionImportId;
        private static bool Tier2SubscriberSqlPrewarmSessionDone;
        private static readonly (string Procedure, bool Required)[] Tier2SubscriberFillProcedures =
        {
            ("SP_T2_SUBSCRIBER_REPORT", true),
            ("SP_STATEMENT_DATET2", false),
            ("SP_FIRST_SCHEMET2", false),
            ("SP_SECOND_SCHEMET2", false),
            ("SP_THIRD_SCHEMET2", false),
            ("SP_FORTH_SCHEMET2", false),
            ("SP_CONTRIBUTION_QUERYT2", false),
            ("SP_ACCT_MANAGEMENTT2", false),
            ("SP_TRANSACTION_QUERYT2", false),
            ("SP_NOMINEE_QUERYT2", false),
            ("SP_SUMMARY_QUERYT2", false),
            ("SP_SCHEME_LAYOUT", false),
        };
        private static readonly Dictionary<string, string> TableAliases =
            Tier2CrystalTableAliases.CreateForSubscriber();

        private static readonly ConcurrentDictionary<string, SqlParameter[]> ParameterCache =
            new ConcurrentDictionary<string, SqlParameter[]>(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<string, string> ProcedureNameCache =
            new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<string, bool> RowWindowSupportCache =
            new ConcurrentDictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<long, IReadOnlyList<long>> EligiblePransCache =
            new ConcurrentDictionary<long, IReadOnlyList<long>>();

        public static void InvalidateEligiblePransCache(long importId)
        {
            EligiblePransCache.TryRemove(importId, out _);
        }

        public int CountEligiblePrans(long importId) => GetEligiblePranCount(importId);

        private SystemDataSet BuildDataset(long importId, long? pran)
        {
            LogInfo($"BuildDataset started. ImportId={importId}, Pran={pran?.ToString() ?? "(null)"}.");
            StateTier2GlobalSortHelper.EnsureSortIndexFresh(importId, StateTier2SortCategory.Subscriber);
            var ds = StateTier2SubscribersReportDataSetBuilder.CreateStructure();

            using var cn = Db.OpenProtean();

            Fill(ds, cn, "SP_T2_SUBSCRIBER_REPORT", "ReportQuery", importId, pran, null, null, required: true);
            Fill(ds, cn, "SP_STATEMENT_DATET2", "StatementDate", importId, pran, null, null);
            Fill(ds, cn, "SP_FIRST_SCHEMET2", "FirstScheme", importId, pran, null, null);
            Fill(ds, cn, "SP_SECOND_SCHEMET2", "SecondScheme", importId, pran, null, null);
            Fill(ds, cn, "SP_THIRD_SCHEMET2", "ThirdScheme", importId, pran, null, null);
            Fill(ds, cn, "SP_FORTH_SCHEMET2", "ForthScheme", importId, pran, null, null);
            Fill(ds, cn, "SP_CONTRIBUTION_QUERYT2", "ContributionQuery", importId, pran, null, null);
            Fill(ds, cn, "SP_ACCT_MANAGEMENTT2", "AcctManagement", importId, pran, null, null);
            Fill(ds, cn, "SP_TRANSACTION_QUERYT2", "TransactionQuery", importId, pran, null, null);
            Fill(ds, cn, "SP_NOMINEE_QUERYT2", "NomineeQuery", importId, pran, null, null);
            Fill(ds, cn, "SP_SUMMARY_QUERYT2", "SummaryQuery", importId, pran, null, null);
            Fill(ds, cn, "SP_SCHEME_LAYOUT", "SchemeLayout", importId, pran, null, null);
            EnsureQrImagePaths(ds);
            EnsureStatementDateLinkKeys(ds, pran);
            FinalizeCrystalLinkKeys(ds);
            PranBatchingHelper.EnsureReportQueryGlobalSortFields(ds);
            ApplySchemeSuppressionFix(ds);
            LogInfo($"BuildDataset completed. ReportQueryRows={GetRowCount(ds, "ReportQuery")}.");

            return ds;
        }

        private SystemDataSet BuildDatasetRange(long importId, long startPran, long endPran)
        {
            LogInfo($"BuildDatasetRange started. ImportId={importId}, StartPran={startPran}, EndPran={endPran}.");
            StateTier2GlobalSortHelper.EnsureSortIndexFresh(importId, StateTier2SortCategory.Subscriber);
            var ds = StateTier2SubscribersReportDataSetBuilder.CreateStructure();

            using var cn = Db.OpenProtean();

            Fill(ds, cn, "SP_T2_SUBSCRIBER_REPORT", "ReportQuery", importId, null, startPran, endPran, required: true);
            Fill(ds, cn, "SP_STATEMENT_DATET2", "StatementDate", importId, null, startPran, endPran);
            Fill(ds, cn, "SP_FIRST_SCHEMET2", "FirstScheme", importId, null, startPran, endPran);
            Fill(ds, cn, "SP_SECOND_SCHEMET2", "SecondScheme", importId, null, startPran, endPran);
            Fill(ds, cn, "SP_THIRD_SCHEMET2", "ThirdScheme", importId, null, startPran, endPran);
            Fill(ds, cn, "SP_FORTH_SCHEMET2", "ForthScheme", importId, null, startPran, endPran);
            Fill(ds, cn, "SP_CONTRIBUTION_QUERYT2", "ContributionQuery", importId, null, startPran, endPran);
            Fill(ds, cn, "SP_ACCT_MANAGEMENTT2", "AcctManagement", importId, null, startPran, endPran);
            Fill(ds, cn, "SP_TRANSACTION_QUERYT2", "TransactionQuery", importId, null, startPran, endPran);
            Fill(ds, cn, "SP_NOMINEE_QUERYT2", "NomineeQuery", importId, null, startPran, endPran);
            Fill(ds, cn, "SP_SUMMARY_QUERYT2", "SummaryQuery", importId, null, startPran, endPran);
            Fill(ds, cn, "SP_SCHEME_LAYOUT", "SchemeLayout", importId, null, startPran, endPran);
            EnsureQrImagePaths(ds);
            EnsureStatementDateLinkKeys(ds, null);
            FinalizeCrystalLinkKeys(ds);
            PranBatchingHelper.EnsureReportQueryGlobalSortFields(ds);
            ApplySchemeSuppressionFix(ds);
            LogInfo($"BuildDatasetRange completed. ReportQueryRows={GetRowCount(ds, "ReportQuery")}.");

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

            StateTier2GlobalSortHelper.EnsureSortIndexFresh(importId, StateTier2SortCategory.Subscriber);

            var globalPranOrder = PranBatchingHelper.DeduplicatePreserveOrder(selectedPrans ?? Array.Empty<long>());

            if (globalPranOrder.Count == 0)
                throw new InvalidOperationException("No PRANs were provided for dataset loading.");

            if (globalStartRow.HasValue != globalEndRow.HasValue)
                throw new ArgumentException("globalStartRow and globalEndRow must both be provided or both omitted.");

            if (globalStartRow.HasValue && globalEndRow.HasValue)
            {
                if (Tier2MainReportSupportsRowParameters("SP_T2_SUBSCRIBER_REPORT"))
                {
                    var windowed = BuildDatasetRowWindow(importId, globalPranOrder, globalStartRow.Value, globalEndRow.Value);
                    LogInfo($"BuildDatasetForPrans completed (row window). ReportQueryRows={GetRowCount(windowed, "ReportQuery")}.");
                    return windowed;
                }

                LogWarning(
                    "SP_T2_SUBSCRIBER_REPORT does not expose @StartRow and @EndRow on the database (or probe failed). " +
                    "Using PRAN-range batch load instead. Deploy T2 report/satellite procs with RowNo window (TierNo = 2, SUBSCRIBER) " +
                    "so main report honors @StartRow/@EndRow; until then exports use wider SQL scans but correct PRAN slicing.");
                return BuildDatasetForPrans(importId, selectedPrans, null, null);
            }

            var pransSorted = globalPranOrder.OrderBy(p => p).ToList();
            var minPran = pransSorted[0];
            var maxPran = pransSorted[pransSorted.Count - 1];

            var shardRanges = BuildPranRangeShards(pransSorted);
            if (shardRanges.Count <= 1)
            {
                var raw = BuildDatasetRange(importId, minPran, maxPran);
                LogInfo(
                    $"Before slice: SummaryQueryRows={GetRowCount(raw, "SummaryQuery")}, FirstSchemeRows={GetRowCount(raw, "FirstScheme")}.");
                var sliced = PranBatchingHelper.SliceDatasetByPrans(raw, globalPranOrder);
                raw.Dispose();
                LogInfo(
                    $"After slice: SummaryQueryRows={GetRowCount(sliced, "SummaryQuery")}, FirstSchemeRows={GetRowCount(sliced, "FirstScheme")}.");
                PranBatchingHelper.ReorderDataSetByPranOrder(sliced, globalPranOrder);
                FinalizeCrystalLinkKeys(sliced);
                PranBatchingHelper.EnsureReportQueryGlobalSortFields(sliced);
                ApplySchemeSuppressionFix(sliced);
                return sliced;
            }

            LogInfo(
                $"BuildDatasetForPrans using sharded range load. ImportId={importId}, Prans={globalPranOrder.Count}, " +
                $"Shards={shardRanges.Count}, MinPran={minPran}, MaxPran={maxPran}.");

            var shardWorkerCount = 1;
            var shardDatasets = new SystemDataSet[shardRanges.Count];
            var shardOptions = new ParallelOptions { MaxDegreeOfParallelism = shardWorkerCount };
            Parallel.For(0, shardRanges.Count, shardOptions, index =>
            {
                var shard = shardRanges[index];
                shardDatasets[index] = BuildDatasetRange(importId, shard.StartPran, shard.EndPran);
            });

            SystemDataSet merged = null;
            try
            {
                foreach (var shardDs in shardDatasets.Where(ds => ds != null))
                {
                    if (merged == null)
                        merged = shardDs.Copy();
                    else
                        MergeDatasetTables(merged, shardDs);
                }
            }
            finally
            {
                foreach (var shardDs in shardDatasets.Where(ds => ds != null))
                    shardDs.Dispose();
            }

            if (merged == null)
                return BuildDatasetRange(importId, minPran, maxPran);

            var exact = PranBatchingHelper.SliceDatasetByPrans(merged, globalPranOrder);
            merged.Dispose();
            PranBatchingHelper.ReorderDataSetByPranOrder(exact, globalPranOrder);
            FinalizeCrystalLinkKeys(exact);
            PranBatchingHelper.EnsureReportQueryGlobalSortFields(exact);
            ApplySchemeSuppressionFix(exact);
            return exact;
        }

        private SystemDataSet BuildDatasetRowWindow(
            long importId,
            IReadOnlyList<long> globalPranOrder,
            int startRow,
            int endRow)
        {
            // APY-style: prefer global RowNo window only (null PRAN bounds). Wide min/max PRAN spans force huge SQL scans
            // when pincode ordering is not PRAN-contiguous.
            SystemDataSet ds = CreateAndFillTier2SubscriberRowWindow(importId, startRow, endRow, null, null);
            if (GetRowCount(ds, "ReportQuery") == 0)
            {
                ds.Dispose();
                var pransSorted = globalPranOrder.OrderBy(p => p).ToList();
                var minPran = pransSorted[0];
                var maxPran = pransSorted[pransSorted.Count - 1];
                LogInfo(
                    $"Tier-2 subscriber row-window: index-only SQL returned 0 rows; retrying with PRAN bounds " +
                    $"Min={minPran}, Max={maxPran} (ImportId={importId}, StartRow={startRow}, EndRow={endRow}).");
                ds = CreateAndFillTier2SubscriberRowWindow(importId, startRow, endRow, minPran, maxPran);
            }

            if (GetRowCount(ds, "ReportQuery") == 0)
            {
                LogWarning(
                    $"Row-window Tier-2 subscriber load returned no ReportQuery rows (ImportId={importId}, StartRow={startRow}, EndRow={endRow}). " +
                    "Falling back to PRAN-range batch without @StartRow/@EndRow (check State_GlobalSortIndex TierNo=2 and T2 SQL patches).");
                ds.Dispose();
                return BuildDatasetForPrans(importId, globalPranOrder, null, null);
            }

            EnsureQrImagePaths(ds);
            EnsureStatementDateLinkKeys(ds, null);
            ApplySchemeSuppressionFix(ds);

            LogInfo(
                $"Row-window before slice: SummaryQueryRows={GetRowCount(ds, "SummaryQuery")}, FirstSchemeRows={GetRowCount(ds, "FirstScheme")}.");
            var sliced = PranBatchingHelper.SliceDatasetByPrans(ds, globalPranOrder);
            ds.Dispose();
            LogInfo(
                $"Row-window after slice: SummaryQueryRows={GetRowCount(sliced, "SummaryQuery")}, FirstSchemeRows={GetRowCount(sliced, "FirstScheme")}.");
            PranBatchingHelper.RestrictDatasetToPrans(sliced, globalPranOrder);
            PranBatchingHelper.ReorderDataSetByPranOrder(sliced, globalPranOrder);
            FinalizeCrystalLinkKeys(sliced);
            PranBatchingHelper.EnsureReportQueryGlobalSortFields(sliced);
            ApplySchemeSuppressionFix(sliced);
            return sliced;
        }

        private SystemDataSet CreateAndFillTier2SubscriberRowWindow(
            long importId,
            int startRow,
            int endRow,
            long? minPran,
            long? maxPran)
        {
            var ds = StateTier2SubscribersReportDataSetBuilder.CreateStructure();
            using var cn = Db.OpenProtean();

            Fill(ds, cn, "SP_T2_SUBSCRIBER_REPORT", "ReportQuery", importId, null, minPran, maxPran, required: true, startRow, endRow);
            Fill(ds, cn, "SP_STATEMENT_DATET2", "StatementDate", importId, null, minPran, maxPran, required: false, startRow, endRow);
            Fill(ds, cn, "SP_FIRST_SCHEMET2", "FirstScheme", importId, null, minPran, maxPran, required: false, startRow, endRow);
            Fill(ds, cn, "SP_SECOND_SCHEMET2", "SecondScheme", importId, null, minPran, maxPran, required: false, startRow, endRow);
            Fill(ds, cn, "SP_THIRD_SCHEMET2", "ThirdScheme", importId, null, minPran, maxPran, required: false, startRow, endRow);
            Fill(ds, cn, "SP_FORTH_SCHEMET2", "ForthScheme", importId, null, minPran, maxPran, required: false, startRow, endRow);
            Fill(ds, cn, "SP_CONTRIBUTION_QUERYT2", "ContributionQuery", importId, null, minPran, maxPran, required: false, startRow, endRow);
            Fill(ds, cn, "SP_ACCT_MANAGEMENTT2", "AcctManagement", importId, null, minPran, maxPran, required: false, startRow, endRow);
            Fill(ds, cn, "SP_TRANSACTION_QUERYT2", "TransactionQuery", importId, null, minPran, maxPran, required: false, startRow, endRow);
            Fill(ds, cn, "SP_NOMINEE_QUERYT2", "NomineeQuery", importId, null, minPran, maxPran, required: false, startRow, endRow);
            Fill(ds, cn, "SP_SUMMARY_QUERYT2", "SummaryQuery", importId, null, minPran, maxPran, required: false, startRow, endRow);
            Fill(ds, cn, "SP_SCHEME_LAYOUT", "SchemeLayout", importId, null, minPran, maxPran, required: false, startRow, endRow);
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
        /// True when the deployed main Tier-2 report proc accepts @StartRow/@EndRow (global sort row slice; TierNo = 2).
        /// </summary>
        private static bool Tier2MainReportSupportsRowParameters(string mainReportLogicalProcedureName)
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
                        $"Tier-2 row-window probe: '{resolved}' does not expose both @StartRow and @EndRow. " +
                        "Deploy T2 SQL row-window patches for correct batch slicing.");
                }

                return ok;
            }
            catch (Exception ex)
            {
                LogWarning($"Tier-2 row-window probe failed for '{mainReportLogicalProcedureName}': {ex.Message}");
                RowWindowSupportCache[mainReportLogicalProcedureName] = false;
                return false;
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

                var targetTable = target.Tables[sourceTable.TableName];
                foreach (DataRow row in sourceTable.Rows)
                    targetTable.ImportRow(row);
            }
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
            var resolvedProcedure = ResolveProcedureName(cn, procedure, required);
            if (resolvedProcedure == null)
            {
                LogWarning($"Stored procedure '{procedure}' could not be resolved. Required={required}.");
                return;
            }

            using var cmd = new SqlCommand(resolvedProcedure, cn)
            {
                CommandType = CommandType.StoredProcedure,
                CommandTimeout = Tier2CrystalSqlHelper.BatchFillCommandTimeoutSeconds
            };

            LogVerbose(
                $"Fill started. Procedure='{resolvedProcedure}', Table='{table}', ImportId={importId}, " +
                $"Pran={pran?.ToString() ?? "(null)"}, StartPran={startPran?.ToString() ?? "(null)"}, EndPran={endPran?.ToString() ?? "(null)"}, " +
                $"ReportRows={reportRowStart?.ToString() ?? "(null)"}-{reportRowEnd?.ToString() ?? "(null)"}.");
            var inputParameterCount = PrepareStoredProcedureParameters(cmd, importId, pran, startPran, endPran, reportRowStart, reportRowEnd);
            if (inputParameterCount == 0)
            {
                LogWarning(
                    $"Procedure '{resolvedProcedure}' exposes no input parameters. " +
                    "Executing without SQL-side filters.");
            }

            LogVerbose($"Resolved parameter snapshot for '{resolvedProcedure}': {DescribeParameters(cmd)}.");

            using var da = new SqlDataAdapter(cmd);
            Tier2CrystalSqlHelper.FillDataSetTableWithRetry(da, ds, table, procedure, resolvedProcedure, importId);
            NormalizeLegacyCrystalColumns(ds, table);

            if (string.Equals(table, "TransactionQuery", StringComparison.OrdinalIgnoreCase))
            {
                var dataTable = ds.Tables[table];
                EnsureTransactionQueryLinkKeys(dataTable, pran);
            }

            LogVerbose($"Fill completed. Table='{table}', Rows={GetRowCount(ds, table)}, DistinctPrans={GetDistinctPranCount(ds, table)}, PranSample={GetPranSample(ds, table)}.");
            if (string.Equals(table, "ReportQuery", StringComparison.OrdinalIgnoreCase))
                LogVerbose($"ReportQuery sample after normalization: {DescribeReportQuerySample(ds.Tables[table])}.");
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

            Tier2CrystalSchemeSuppressionHelper.Apply(ds, LogTag);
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
                throw new InvalidOperationException("No state tier-2 subscriber data found for this PRAN.");
            }

            using var rpt = new ReportDocument();
            rpt.Load(StateTier2CrystalReportPathHelper.ResolveReportPath(ds));
            LogInfo("Crystal report loaded for single PRAN export.");

            BindReportTables(rpt, ds);

            Directory.CreateDirectory(runOutputFolder);

            var stem = BatchOutputFileNameHelper.BuildFileStem(importId, useProtean: true, categoryToken: "T2_SUBSCRIBER");
            var fileName = Path.Combine(runOutputFolder, $"{stem}_{pran}.pdf");

            rpt.PrintOptions.NoPrinter = true;
            rpt.PrintOptions.PaperOrientation = PaperOrientation.Portrait;
            rpt.ReportOptions.EnableSaveDataWithReport = false;
            rpt.ReportOptions.EnableUseDummyData = false;
            rpt.ExportToDisk(ExportFormatType.PortableDocFormat, fileName);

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
                throw new InvalidOperationException("No state tier-2 subscriber data found for this PRAN.");
            }

            using var rpt = new ReportDocument();
            rpt.Load(StateTier2CrystalReportPathHelper.ResolveReportPath(ds));
            LogInfo("Crystal report loaded for single PRAN export.");

            BindReportTables(rpt, ds);

            Directory.CreateDirectory(runOutputFolder);

            var stem = BatchOutputFileNameHelper.BuildFileStem(importId, useProtean: true, categoryToken: "T2_SUBSCRIBER");
            var fileName = Path.Combine(runOutputFolder, $"{stem}_{pran}.pdf");

            rpt.PrintOptions.NoPrinter = true;
            rpt.PrintOptions.PaperOrientation = PaperOrientation.Portrait;
            rpt.ReportOptions.EnableSaveDataWithReport = false;
            rpt.ReportOptions.EnableUseDummyData = false;
            control?.WaitIfPaused();
            control?.ThrowIfCanceled();
            rpt.ExportToDisk(ExportFormatType.PortableDocFormat, fileName);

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
            using var ds = StateTier2SubscribersReportDataSetBuilder.CreateStructure();
            using var cn = Db.OpenProtean();

            Fill(ds, cn, "SP_T2_SUBSCRIBER_REPORT", "ReportQuery", importId, pran, null, null, required: true);

            var hasRow = ds.Tables.Contains("ReportQuery") && ds.Tables["ReportQuery"].Rows.Count > 0;
            LogInfo($"HasReportData completed. ImportId={importId}, Pran={pran}, HasRow={hasRow}.");
            return hasRow;
        }

        public void GenerateBatchPdf(long importId, string outputFolder, int batchSize, Action<int, string> progress, int workerCount = 0)
        {
            GenerateBatchPdf(importId, outputFolder, batchSize, progress, null, null, 0, null, workerCount);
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
            int maxCrystalPdfExporters = 0)
        {
            var runOutputFolder = RunOutputFolderHelper.ResolvePerImportSubfolder(outputFolder, importId, useProtean: true);
            LogInfo($"GenerateBatchPdf started. ImportId={importId}, OutputFolder='{runOutputFolder}', BatchSize={batchSize}.");
            CrystalRuntimeHelper.EnsureRuntimeAvailable();
            LogInfo("Crystal runtime pre-check passed for batch export.");
            progress?.Invoke(2, "Verifying sort index...");
            StateTier2BatchSortSession.PrepareForBatchExport(importId, StateTier2SortCategory.Subscriber);
            OutputFolderHelper.PrepareCrystalTemp();
            Directory.CreateDirectory(runOutputFolder);
            progress?.Invoke(3, "Initializing export pipeline...");
            LogInfo("Batch export initialization completed.");
            var effectiveBatchSize = Math.Max(1, batchSize);
            var requestedWorkerCount = Math.Max(1, workerCount > 0 ? workerCount : ParallelBatchWorkerCount);
            List<BatchRange> batches;
            List<IReadOnlyCollection<long>> batchPranSets;
            int totalRecords;
            var eligibleCount = GetEligiblePranCount(importId);
            if (eligibleCount == 0)
            {
                throw new InvalidOperationException(
                    Tier2ExportMessages.NoEligiblePransForBatch(
                        Tier2ExportAudience.State,
                        Tier2ExportReportType.Subscriber,
                        importId));
            }
            if (eligibleCount > PranBatchingHelper.LargeImportAvoidFullMaterializationThreshold)
            {
                progress?.Invoke(
                    5,
                    $"Preparing batch plan (large import: {eligibleCount} PRANs — streamed SQL windows, PDF batch size {effectiveBatchSize})...");
                (batches, totalRecords) = PranBatchingHelper.CreatePlaceholderBatchRangesForPdfBatches(eligibleCount, effectiveBatchSize);
                batchPranSets = null;
                LogInfo(
                    $"Batch plan ready (streamed). ImportId={importId}, EligibleCount={totalRecords}, BatchCount={batches.Count}.");
            }
            else
            {
                progress?.Invoke(5, "Preparing PRAN batches (single eligible-PRAN list)...");
                var eligiblePrans = GetEligiblePrans(importId);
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
            LogInfo(
                $"GenerateBatchPdf prepared post-SQL batches. TotalRecords={totalRecords}, " +
                $"BatchCount={batches.Count}, BatchSize={effectiveBatchSize}.");
            var totalBatches = batches.Count;
            if (startIndex < 0)
                startIndex = 0;
            if (startIndex >= totalBatches)
                return;
            var candidateItems = batches
                .Select((batch, index) => (Index: index, Batch: batch, Prans: batchPranSets == null ? null : batchPranSets[index]))
                .Where(item => item.Index >= startIndex)
                .ToList();
            const string tier2BatchCategoryToken = "T2_SUBSCRIBER";
            var skippedExistingIndexes = new HashSet<int>();
            var workItems = new List<(int Index, BatchRange Batch, IReadOnlyCollection<long> Prans)>();
            foreach (var item in candidateItems)
            {
                if (Tier2BatchExistingOutputHelper.TryFindExisting(
                        runOutputFolder,
                        importId,
                        item.Index + 1,
                        batchSize,
                        tier2BatchCategoryToken,
                        out var existingFile))
                {
                    skippedExistingIndexes.Add(item.Index);
                    LogInfo(
                        $"Batch export skipped because output already exists. " +
                        $"BatchNumber={item.Index + 1}, File='{existingFile}'.");
                    continue;
                }

                workItems.Add(item);
            }

            var totalToProcess = workItems.Count;
            if (skippedExistingIndexes.Count > 0)
            {
                progress?.Invoke(
                    8,
                    $"Found {skippedExistingIndexes.Count} already exported batch(es). " +
                    $"Processing remaining {totalToProcess} batch(es).");
            }

            if (totalToProcess == 0)
            {
                var nextResumeIndex = startIndex;
                while (skippedExistingIndexes.Contains(nextResumeIndex))
                    nextResumeIndex++;

                onBatchCompleted?.Invoke(nextResumeIndex);
                progress?.Invoke(100, "All remaining batches are already exported.");
                LogInfo(
                    $"GenerateBatchPdf completed without pending work. ImportId={importId}, " +
                    $"BatchCount={batches.Count}, AlreadyExported={skippedExistingIndexes.Count}.");
                return;
            }

            Tier2LaneProgressSignals.EmitLaneTotalsTelemetry(
                progress,
                totalBatches,
                workItems.ConvertAll(w => w.Index + 1),
                requestedWorkerCount,
                useModuloBatchLanesForUiTotals: true);

            if (totalToProcess > 0)
            {
                progress?.Invoke(5, "Checking global sort index (Tier-2 subscriber)…");
                StateTier2GlobalSortHelper.EnsureSortIndexFresh(importId, StateTier2SortCategory.Subscriber);
                lock (Tier2SubscriberSqlPrewarmSessionLock)
                {
                    if (!Tier2SubscriberSqlPrewarmSessionDone || Tier2SubscriberSqlPrewarmSessionImportId != importId)
                    {
                        progress?.Invoke(6, "Preparing SQL metadata (one pass)...");
                        TryPrewarmTier2SubscriberFillSqlCaches(importId);
                        Tier2SubscriberSqlPrewarmSessionImportId = importId;
                        Tier2SubscriberSqlPrewarmSessionDone = true;
                    }
                }
                progress?.Invoke(6, "Starting pipelined report data load (SQL)…");
            }

            StateTier2BatchExportPipeline.PreparedBatch BuildPreparedBatch((int Index, BatchRange Batch, IReadOnlyCollection<long> Prans) item)
            {
                control?.WaitIfPaused();
                control?.ThrowIfCanceled();
                var batchNumber = item.Index + 1;
                var selectedPrans = item.Prans;
                var batchStartRow = (item.Index * effectiveBatchSize) + 1;
                var batchEndRow = Math.Min(batchStartRow + effectiveBatchSize - 1, totalRecords);
                if (selectedPrans == null || selectedPrans.Count == 0)
                {
                    selectedPrans = GetEligiblePranBatch(importId, batchStartRow, effectiveBatchSize);
                    if (selectedPrans.Count == 0)
                        throw new InvalidOperationException($"Unable to resolve PRAN window for batch {batchNumber}.");
                }

                var batchStartPercent = Math.Max(5, ((Math.Max(1, batchNumber) - 1) * 100) / Math.Max(1, totalBatches));
                progress?.Invoke(batchStartPercent, $"Loading dataset for batch {batchNumber}/{totalBatches}...");
                LogInfo($"Batch SQL load started. BatchNumber={batchNumber}, StartPran={item.Batch.StartPran}, EndPran={item.Batch.EndPran}.");

                var loadSw = Stopwatch.StartNew();
                var ds = BuildDatasetForPrans(importId, selectedPrans, batchStartRow, batchEndRow);
                loadSw.Stop();
                var batchPranOrder = PranBatchingHelper.DeduplicatePreserveOrder(selectedPrans);
                PranBatchingHelper.RestrictDatasetToPrans(ds, batchPranOrder);
                PranBatchingHelper.ReorderDataSetByPranOrder(ds, batchPranOrder);
                LogInfo(
                    $"Batch SQL load completed. BatchNumber={batchNumber}, Prans={selectedPrans.Count}, " +
                    $"ReportQueryRows={GetRowCount(ds, "ReportQuery")}, ElapsedMs={loadSw.ElapsedMilliseconds}.");

                return new StateTier2BatchExportPipeline.PreparedBatch
                {
                    Index = item.Index,
                    BatchNumber = batchNumber,
                    SelectedPrans = selectedPrans,
                    DataSet = ds
                };
            }

            void ExportPreparedBatch(StateTier2BatchExportPipeline.PreparedBatch prepared, Action<int, int> markBatchCompleted)
            {
                control?.WaitIfPaused();
                control?.ThrowIfCanceled();

                var batchNumber = prepared.BatchNumber;
                var exportPercent = Math.Max(5, ((Math.Max(1, batchNumber) - 1) * 100) / Math.Max(1, totalBatches));
                progress?.Invoke(
                    Math.Min(95, Math.Max(6, exportPercent + 1)),
                    $"Batch {batchNumber}/{totalBatches}: exporting PDF…");

                if (batchNumber == 1)
                {
                    LogHelper.WriteProcessCheckpoint(
                        "Tier2PipelinedExport",
                        "Handoff to Crystal (batch 1) — first PDF in this Tier-2 subscriber run.");
                }

                try
                {
                    var fileName = BatchOutputFileNameHelper.BuildBatchPdfPath(
                        runOutputFolder, importId, batchNumber, batchSize, useProtean: true, categoryToken: "T2_SUBSCRIBER");
                    var batchReportPath = StateTier2CrystalReportPathHelper.ResolveReportPath(prepared.DataSet);
                    fileName = ExportBatchReportToPdfWithStaThread(batchReportPath, prepared.DataSet, fileName, batchNumber);
                    fileName = OutputFolderHelper.RoutePdfByPageCount(fileName);
                    CompletedPranArchiver.ArchiveCompletedPrans(importId, prepared.SelectedPrans, useProtean: true, logTag: LogTag);
                    LogInfo($"Batch export completed. BatchNumber={batchNumber}, File='{fileName}'.");
                    markBatchCompleted(prepared.Index, batchNumber);
                }
                catch (Exception ex)
                {
                    var detail = ex.GetBaseException().Message;
                    LogHelper.WriteProcessCheckpoint(
                        "Tier2ExportPreparedBatch",
                        $"Batch {batchNumber}: {ex.GetType().Name}: {detail}");
                    try
                    {
                        var failPercent = Math.Min(95, Math.Max(6, exportPercent + 1));
                        progress?.Invoke(failPercent, $"Batch {batchNumber}/{totalBatches}: export failed — {detail}");
                    }
                    catch
                    {
                    }

                    throw;
                }
            }

            StateTier2BatchExportPipeline.Run(
                workItems,
                requestedWorkerCount,
                effectiveBatchSize,
                totalBatches,
                startIndex,
                maxCrystalPdfExporters,
                control,
                progress,
                onBatchCompleted,
                LogInfo,
                BuildPreparedBatch,
                ExportPreparedBatch,
                skippedExistingIndexes);

            LogInfo(
                $"GenerateBatchPdf completed. ImportId={importId}, BatchCount={batches.Count}, " +
                $"Processed={totalToProcess}, RequestedWorkers={requestedWorkerCount}.");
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
            LogInfo(
                $"GenerateRowRangePdf started. ImportId={importId}, Rows={fromRow}-{toRow}, ChunkSize={rangeChunkSize}, " +
                $"StartChunk={startChunkIndex}.");
            StateTier2RowRangeExportHelper.Run(new StateTier2RowRangeExportHelper.Request
            {
                ImportId = importId,
                OutputFolder = outputFolder,
                CategoryToken = "T2_SUBSCRIBER",
                ExportContextLabel = "State T2 subscriber",
                FromRow = fromRow,
                ToRow = toRow,
                ChunkSize = rangeChunkSize,
                StartChunkIndex = startChunkIndex,
                WorkerCount = workerCount,
                MaxCrystalPdfExporters = maxCrystalPdfExporters,
                Control = control,
                Progress = progress,
                OnChunkCompleted = onChunkCompleted,
                LogInfo = LogInfo,
                LogWarning = LogWarning,
                GetPransInRange = GetEligiblePransInRange,
                BuildDataset = BuildDatasetForPrans,
                EnsureReportQuery = EnsureReportQueryHasRowsForCrystal,
                ResolveReportPath = StateTier2CrystalReportPathHelper.ResolveReportPath,
                BindReport = BindReportTables,
                ArchivePrans = (id, prans) => CompletedPranArchiver.ArchiveCompletedPrans(id, prans, useProtean: true, logTag: LogTag)
            });
            LogInfo($"GenerateRowRangePdf completed. ImportId={importId}, Rows={fromRow}-{toRow}.");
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

            var requestedCount = toRow - fromRow + 1;
            var prans = GetEligiblePransInRange(importId, fromRow, requestedCount);
            if (prans.Count == 0)
            {
                LogWarning($"GenerateRangeSinglePdf found no PRANs. ImportId={importId}, FromRow={fromRow}, ToRow={toRow}.");
                throw new InvalidOperationException(
                    Tier2ExportMessages.NoEligiblePransInRowRange(
                        Tier2ExportAudience.State,
                        Tier2ExportReportType.Subscriber,
                        fromRow,
                        toRow));
            }

            var startPran = prans.First();
            var endPran = prans.Last();
            var resolvedCount = prans.Count;
            LogInfo($"GenerateRangeSinglePdf resolved PRAN range. Count={resolvedCount}, StartPran={startPran}, EndPran={endPran}.");

            progress?.Invoke(35, $"Loading dataset ({resolvedCount} records)...");
            using var ds = BuildDatasetForPrans(importId, prans, fromRow, toRow);
            EnsureReportQueryHasRowsForCrystal(ds, importId, fromRow, toRow);

            progress?.Invoke(65, "Preparing Crystal report (STA export thread)...");
            var reportPath = StateTier2CrystalReportPathHelper.ResolveReportPath(ds);
            var stem = BatchOutputFileNameHelper.BuildFileStem(importId, useProtean: true, categoryToken: "T2_SUBSCRIBER");
            var fileName = Path.Combine(runOutputFolder, $"{stem}_RANGE_{fromRow}_{toRow}.pdf");
            progress?.Invoke(85, "Exporting PDF...");
            fileName = CrystalStaPdfExportHelper.ExportRangeReportToPdf(
                reportPath,
                ds,
                fileName,
                $"State T2 row range {fromRow}-{toRow}",
                BindReportTables);
            fileName = OutputFolderHelper.RoutePdfByPageCount(fileName);
CompletedPranArchiver.ArchiveCompletedPrans(importId, prans, useProtean: true, logTag: LogTag);

            progress?.Invoke(100, $"Completed: {fileName}");
            LogInfo($"GenerateRangeSinglePdf completed. File='{fileName}'.");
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

            var requestedCount = toRow - fromRow + 1;
            var prans = GetEligiblePransInRange(importId, fromRow, requestedCount);
            if (prans.Count == 0)
            {
                LogWarning($"GenerateRangeSinglePdf found no PRANs. ImportId={importId}, FromRow={fromRow}, ToRow={toRow}.");
                throw new InvalidOperationException(
                    Tier2ExportMessages.NoEligiblePransInRowRange(
                        Tier2ExportAudience.State,
                        Tier2ExportReportType.Subscriber,
                        fromRow,
                        toRow));
            }

            var startPran = prans.First();
            var endPran = prans.Last();
            var resolvedCount = prans.Count;
            LogInfo($"GenerateRangeSinglePdf resolved PRAN range. Count={resolvedCount}, StartPran={startPran}, EndPran={endPran}.");

            control?.WaitIfPaused();
            control?.ThrowIfCanceled();

            progress?.Invoke(35, $"Loading dataset ({resolvedCount} records)...");
            OutputFolderHelper.PrepareCrystalTemp();
            using var ds = BuildDatasetForPrans(importId, prans, fromRow, toRow);
            EnsureReportQueryHasRowsForCrystal(ds, importId, fromRow, toRow);

            control?.WaitIfPaused();
            control?.ThrowIfCanceled();

            progress?.Invoke(65, "Preparing Crystal report (STA export thread)...");
            var reportPath = StateTier2CrystalReportPathHelper.ResolveReportPath(ds);
            var stem = BatchOutputFileNameHelper.BuildFileStem(importId, useProtean: true, categoryToken: "T2_SUBSCRIBER");
            var fileName = Path.Combine(runOutputFolder, $"{stem}_RANGE_{fromRow}_{toRow}.pdf");
            progress?.Invoke(85, "Exporting PDF...");
            fileName = CrystalStaPdfExportHelper.ExportRangeReportToPdf(
                reportPath,
                ds,
                fileName,
                $"State T2 row range {fromRow}-{toRow}",
                BindReportTables);
            fileName = OutputFolderHelper.RoutePdfByPageCount(fileName);
CompletedPranArchiver.ArchiveCompletedPrans(importId, prans, useProtean: true, logTag: LogTag);

            control?.ThrowIfCanceled();

            progress?.Invoke(100, $"Completed: {fileName}");
            LogInfo($"GenerateRangeSinglePdf completed. File='{fileName}'.");
        }

        public BatchPlan BuildBatchPlan(long importId, int batchSize)
        {
            var effectiveBatchSize = Math.Max(1, batchSize);
            var eligiblePrans = GetEligiblePrans(importId);
            if (eligiblePrans.Count == 0)
            {
                throw new InvalidOperationException(
                    Tier2ExportMessages.NoEligiblePransForBatch(
                        Tier2ExportAudience.State,
                        Tier2ExportReportType.Subscriber,
                        importId));
            }

            var (batches, _, totalRecords) =
                PranBatchingHelper.CreateBatchPlanFromOrderedPrans(eligiblePrans, effectiveBatchSize);
            return new BatchPlan
            {
                Batches = batches,
                TotalRecords = totalRecords
            };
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
        /// Crystal must load, bind, and export on an STA thread. Parallel batch workers use the thread pool (MTA);
        /// ReportDocument ExportToDisk from there often fails or crashes the process (same as State T1 batch handling).
        /// </summary>
        private static string ExportBatchReportToPdfWithStaThread(
            string reportPath,
            SystemDataSet dataSet,
            string fileName,
            int batchNumber)
        {
            if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA)
                return ExportBatchReportToPdfOnStaThread(reportPath, dataSet, fileName, batchNumber);

            ExceptionDispatchInfo captured = null;
            var resultPath = (string)null;
            using var done = new ManualResetEventSlim(false);
            var exportThread = new Thread(() =>
            {
                try
                {
                    resultPath = ExportBatchReportToPdfOnStaThread(reportPath, dataSet, fileName, batchNumber);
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
                Name = "CrystalStateT2BatchPdfExportSTA",
                IsBackground = false
            };
            exportThread.SetApartmentState(ApartmentState.STA);
            exportThread.Start();
            done.Wait();
            captured?.Throw();
            return resultPath;
        }

        private static string ExportBatchReportToPdfOnStaThread(
            string reportPath,
            SystemDataSet dataSet,
            string fileName,
            int batchNumber)
        {
            using var rpt = new ReportDocument();
            rpt.Load(reportPath);
            rpt.PrintOptions.NoPrinter = true;
            rpt.PrintOptions.PaperOrientation = PaperOrientation.Portrait;
            rpt.ReportOptions.EnableSaveDataWithReport = false;
            rpt.ReportOptions.EnableUseDummyData = false;
            BindReportTables(rpt, dataSet);
            LogInfo(
                $"T2 batch Crystal export on STA. BatchNumber={batchNumber}, " +
                $"ApartmentState={Thread.CurrentThread.GetApartmentState()}, File='{fileName}'.");
            rpt.ExportToDisk(ExportFormatType.PortableDocFormat, fileName);

            return fileName;
        }

        private static void BindReportTables(ReportDocument rpt, SystemDataSet ds) =>
            Tier2CrystalReportBinding.ApplyPushModelBind(rpt, ds, TableAliases);

        private static DataTable FindMatchingTable(SystemDataSet ds, string tableName)
        {
            var clean = NormalizeTableIdentifier(tableName);

            if (TableAliases.TryGetValue(clean, out var alias))
                return ds.Tables
                    .Cast<DataTable>()
                    .FirstOrDefault(t => string.Equals(t.TableName, alias, StringComparison.OrdinalIgnoreCase));

            var directMatch = ds.Tables
                .Cast<DataTable>()
                .FirstOrDefault(t => string.Equals(
                    NormalizeTableIdentifier(t.TableName),
                    clean,
                    StringComparison.OrdinalIgnoreCase));
            if (directMatch != null)
                return directMatch;

            var compactRequested = CompactIdentifier(clean);
            var compactMatch = ds.Tables
                .Cast<DataTable>()
                .FirstOrDefault(t => string.Equals(
                    CompactIdentifier(t.TableName),
                    compactRequested,
                    StringComparison.OrdinalIgnoreCase));
            if (compactMatch != null)
                return compactMatch;

            var canonicalRequested = CanonicalIdentifier(clean);
            if (TableAliases.TryGetValue(canonicalRequested, out var canonicalAlias))
                return ds.Tables
                    .Cast<DataTable>()
                    .FirstOrDefault(t => string.Equals(t.TableName, canonicalAlias, StringComparison.OrdinalIgnoreCase));

            return ds.Tables
                .Cast<DataTable>()
                .FirstOrDefault(t => string.Equals(
                    CanonicalIdentifier(t.TableName),
                    canonicalRequested,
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

        private static string CanonicalIdentifier(string tableName)
        {
            if (string.IsNullOrWhiteSpace(tableName))
                return string.Empty;

            var compact = CompactIdentifier(tableName).ToUpperInvariant();

            if (compact.StartsWith("USP", StringComparison.Ordinal))
                compact = compact.Substring(3);
            else if (compact.StartsWith("SP", StringComparison.Ordinal))
                compact = compact.Substring(2);

            var suffixes = new[] { "TIER1", "TIER2", "TIER3", "TIER4", "T1", "T2", "T3", "T4" };
            foreach (var suffix in suffixes)
            {
                if (compact.EndsWith(suffix, StringComparison.Ordinal))
                {
                    compact = compact.Substring(0, compact.Length - suffix.Length);
                    break;
                }
            }

            return compact;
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
                case "StatementDate":
                    NormalizeStatementDate(table);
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
                case "SummaryQuery":
                    NormalizeSummaryQuery(table);
                    break;
            }
        }

        private static void NormalizeReportQuery(DataTable table)
        {
            foreach (DataRow row in table.Rows)
            {
                CopyValue(row, "SId", "SId", "SId");
                CopyValue(row, "SId_STR", "SId_STR", "SID_STR");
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
                CopyValue(row, "T", "T", "T");
                CopyValue(row, "T_STR", "T_STR", "DATA_TIER", "T");
            }
        }

        private static void NormalizeStatementDate(DataTable table)
        {
            foreach (DataRow row in table.Rows)
            {
                CopyValue(row, "SId", "SId", "SID", "SId_STR", "SID_STR");
                CopyValue(row, "SId_STR", "SId_STR", "SID_STR");
                CopyValue(row, "PRAN", "PRAN", "PRAN_NO", "PRAN_NUMBER", "Id", "ID");
                CopyValue(row, "DATA_TIER", "DATA_TIER", "T_STR", "T");
                CopyValue(row, "T_STR", "T_STR", "DATA_TIER", "T");
                CopyValue(row, "FYStart", "FYStart", "FY_START");
                CopyValue(row, "FYEnd", "FYEnd", "FY_END");
                CopyValue(row, "SDate", "SDate", "STATEMENT_DATE", "StatementDate");
                CopyValue(row, "GDate", "GDate", "GENERATION_DATE", "GenerationDate");
            }
        }

        private static void NormalizeSchemeTable(DataTable table)
        {
            foreach (DataRow row in table.Rows)
            {
                CopyValue(row, "Id", "Id", "Id");
                CopyValue(row, "SId", "SId", "SID", "SId_STR", "SID_STR");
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
                CopyValue(row, "SId_STR", "SId_STR", "SID_STR");
                CopyValue(row, "T_STR", "T_STR", "DATA_TIER", "T");
            }
        }

        private static void NormalizeContributionQuery(DataTable table)
        {
            foreach (DataRow row in table.Rows)
            {
                CopyValue(row, "Id", "Id", "Id");
                CopyValue(row, "REDEMDate", "REDEMDate", "Date");
                CopyValue(row, "REDEMHeading", "REDEMHeading", "Particulars");
                CopyValue(row, "Employee", "Employee", "Employee Contribution (in Rs.)");
                CopyValue(row, "Employer", "Employer", "Employer's Contribution (in Rs.)");
                CopyValue(row, "Total", "Total", "Total (in Rs.)");
                CopyValue(row, "Bank", "Bank", "UPLOADED_PROCESSED_BY");
                CopyValue(row, "T", "T", "DATA_TIER", "T_STR");
                CopyValue(row, "T_STR", "T_STR", "DATA_TIER", "T");
                CopyValue(row, "PRAN", "PRAN", "PRAN_NO", "PRAN_NUMBER", "Id", "ID");
                CopyValue(row, "DATA_TIER", "DATA_TIER", "T_STR", "T");
                CopyValue(row, "SId_STR", "SId_STR", "SID_STR", "SId", "SID");
            }
        }

        private static void NormalizeAcctManagement(DataTable table)
        {
            foreach (DataRow row in table.Rows)
            {
                CopyValue(row, "Id", "Id", "PRAN");
                CopyValue(row, "T", "T", "T_STR", "DATA_TIER");
                CopyValue(row, "SId_STR", "SId_STR", "SId");
                CopyValue(row, "ChangeDate", "ChangeDate", "Change Date");
                CopyValue(row, "ChangeHeading", "ChangeHeading", "CHANGE_TYPE_DES");
                CopyValue(row, "PRAN", "PRAN", "Id", "ID");
                CopyValue(row, "T_STR", "T_STR", "DATA_TIER", "T");
                CopyValue(row, "DATA_TIER", "DATA_TIER", "T_STR", "T");
                EnsureIdFromPran(row);

                // Normalize tier fields so T (numeric) and T_STR (T1/T2) stay aligned.
                var tStrColumn = FindColumn(row.Table, "T_STR");
                var tColumn = FindColumn(row.Table, "T", "DATA_TIER");
                var sidStrColumn = FindColumn(row.Table, "SId_STR", "SID_STR");
                var sidColumn = FindColumn(row.Table, "SId", "SID");

                var tStrValue = tStrColumn == null ? null : NormalizeStringValue(row[tStrColumn]);
                var tierFromSid = TryExtractTierFromSid(sidStrColumn == null ? null : NormalizeStringValue(row[sidStrColumn]))
                    ?? TryExtractTierFromSid(sidColumn == null ? null : NormalizeStringValue(row[sidColumn]));

                if (!string.IsNullOrWhiteSpace(tierFromSid))
                    tStrValue = tierFromSid;
                else if (string.IsNullOrWhiteSpace(tStrValue) && tColumn != null)
                    tStrValue = NormalizeTierValue(row[tColumn]);

                if (!string.IsNullOrWhiteSpace(tStrValue) && tStrColumn != null)
                    row[tStrColumn] = tStrValue;

                if (tColumn != null && TryParseTierNumber(tStrValue, out var tierNumber))
                    row[tColumn] = tierNumber;
            }

            DeduplicateAcctManagement(table);
        }

        private static void DeduplicateAcctManagement(DataTable table)
        {
            if (table == null || table.Rows.Count == 0)
                return;

            var pranColumn = FindColumn(table, "PRAN", "PRAN_NO", "PRAN_NUMBER", "Id", "ID");
            var tierColumn = FindColumn(table, "T", "DATA_TIER", "T_STR");
            var dateColumn = FindColumn(table, "ChangeDate", "Change Date");
            var headingColumn = FindColumn(table, "ChangeHeading", "CHANGE_TYPE_DES");
            var sidColumn = FindColumn(table, "SId", "SID");
            var sidStrColumn = FindColumn(table, "SId_STR", "SID_STR");

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var rowsToRemove = new List<DataRow>();

            foreach (DataRow row in table.Rows)
            {
                var pranValue = pranColumn == null ? null : NormalizePran(row[pranColumn]);
                var tierValue = tierColumn == null ? null : NormalizeTierValue(row[tierColumn]);
                if (string.IsNullOrWhiteSpace(tierValue))
                    tierValue = TryExtractTierFromSid(sidStrColumn == null ? null : NormalizeStringValue(row[sidStrColumn]))
                        ?? TryExtractTierFromSid(sidColumn == null ? null : NormalizeStringValue(row[sidColumn]));
                if (string.IsNullOrWhiteSpace(tierValue))
                    tierValue = string.Empty;

                var headingValue = headingColumn == null ? string.Empty : NormalizeStringValue(row[headingColumn]) ?? string.Empty;
                if (!string.IsNullOrWhiteSpace(headingValue))
                    headingValue = string.Join(" ", headingValue.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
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

                var key = string.Join(
                    "|",
                    pranValue?.ToString() ?? "NULL",
                    tierValue,
                    dateValue,
                    headingValue);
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
                CopyValue(row, "Id", "Id", "Id");
                CopyValue(row, "T", "T", "DATA_TIER");
                CopyValue(row, "T_STR", "T_STR", "DATA_TIER", "T");
                CopyValue(row, "SId", "SId", "SID", "SId_STR", "SID_STR");
                CopyValue(row, "SId_STR", "SId_STR", "SID_STR");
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
                CopyValue(row, "Id", "Id", "Id");
                CopyValue(row, "T", "T", "DATA_TIER");
                CopyValue(row, "T_STR", "T_STR", "DATA_TIER", "T");
                CopyValue(row, "SId_STR", "SId_STR", "SID_STR");
                CopyValue(row, "Nominee", "Nominee", "NOMINEE_NAME");
                CopyValue(row, "Share", "Share", "NOMINEE_PERCENTAGE");
            }
        }

        private static void NormalizeSummaryQuery(DataTable table)
        {
            foreach (DataRow row in table.Rows)
            {
                CopyValue(row, "Id", "Id", "Id");
                CopyValue(row, "SId", "SId", "SID");
                CopyValue(row, "T", "T", "DATA_TIER");
                CopyValue(row, "T_STR", "T_STR", "DATA_TIER", "T");
                CopyValue(row, "SId_STR", "SId_STR", "SID_STR");
                CopyValue(row, "INVDate", "INVDate", "Statement To Date");
                CopyValue(row, "HoldingValue", "HoldingValue", "Current Valuation (Rs.)");
                CopyValue(row, "TotalContribution", "TotalContribution", "Total Contribution (Rs.)");
                CopyValue(row, "Interest", "Interest", "Gain/Loss (Rs.)");
                CopyValue(row, "XIRR", "XIRR", "Return on investment (XIRR)");

                var tStrColumn = FindColumn(row.Table, "T_STR");
                var tColumn = FindColumn(row.Table, "T", "DATA_TIER");
                var sidStrColumn = FindColumn(row.Table, "SId_STR", "SID_STR");
                var sidColumn = FindColumn(row.Table, "SId", "SID");

                var tStrValue = tStrColumn == null ? null : NormalizeStringValue(row[tStrColumn]);
                var tierFromSid = TryExtractTierFromSid(sidStrColumn == null ? null : NormalizeStringValue(row[sidStrColumn]))
                    ?? TryExtractTierFromSid(sidColumn == null ? null : NormalizeStringValue(row[sidColumn]));

                if (!string.IsNullOrWhiteSpace(tierFromSid))
                    tStrValue = tierFromSid;
                else if (string.IsNullOrWhiteSpace(tStrValue) && tColumn != null)
                    tStrValue = NormalizeTierValue(row[tColumn]);

                if (!string.IsNullOrWhiteSpace(tStrValue) && tStrColumn != null)
                    row[tStrColumn] = tStrValue;

                if (tColumn != null && !string.IsNullOrWhiteSpace(tStrValue))
                {
                    var numericTier = string.Equals(tStrValue, "T1", StringComparison.OrdinalIgnoreCase) ? 1 : 2;
                    if (row.Table.Columns[tColumn].DataType == typeof(int))
                        row[tColumn] = numericTier;
                    else
                        TryAssignConvertedValue(row, tColumn, numericTier);
                }
            }

            CrystalXirrValueHelper.CoerceSummaryQueryXirrFallback(table);
        }

        private static bool TryGetSignedXirrDecimal(object value, out decimal parsed)
            => CrystalXirrValueHelper.TryParseDecimal(value, out parsed);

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
            var resolvedProcedure = ResolveProcedureName(cn, "usp_HasStateT2SubscriberPran", required: false);
            if (!string.IsNullOrWhiteSpace(resolvedProcedure))
            {
                using var cmd = new SqlCommand(resolvedProcedure, cn);
                cmd.CommandType = CommandType.StoredProcedure;
                cmd.Parameters.Add("@ImportId", SqlDbType.BigInt).Value = importId;
                cmd.Parameters.Add("@Pran", SqlDbType.BigInt).Value = pran;

                if (cmd.ExecuteScalar() != null)
                    return true;
            }

            return HasTier2SubscriberPranInSortIndex(importId, pran);
        }

        private static List<long> GetEligiblePrans(long importId)
        {
            if (importId <= 0)
                return new List<long>();

            StateTier2GlobalSortHelper.EnsureSortIndexFresh(importId, StateTier2SortCategory.Subscriber);

            if (EligiblePransCache.TryGetValue(importId, out var cached) && cached != null)
                return cached.ToList();

            List<long> list;
            try
            {
                list = GetEligiblePransFromHelper(importId);
            }
            catch (Exception ex)
            {
                LogWarning(
                    $"GetEligiblePrans helper pipeline failed for ImportId={importId}. " +
                    $"Falling back to sort index. {ex.Message}");
                list = new List<long>();
            }

            if (list.Count == 0)
            {
                list = LoadEligiblePransFromSortIndex(importId);
                if (list.Count > 0)
                {
                    LogInfo(
                        $"GetEligiblePrans loaded {list.Count} PRAN(s) from State_GlobalSortIndex " +
                        $"(helper count SP returned none). ImportId={importId}.");
                }
            }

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

            // For single-row/bounds resolve, prefer slicing the full cached PRAN list.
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
            var resolvedBatchProcedure = ResolveProcedureName(cn, "usp_GetStateT2SubscriberBatch", required: false);
            if (!string.IsNullOrWhiteSpace(resolvedBatchProcedure))
            {
                var batch = GetEligiblePranBatch(importId, startRow, rowCount, resolvedBatchProcedure);
                if (batch.Count > 0)
                    return batch;

                StateTier2GlobalSortHelper.EnsureSortIndexFresh(importId, StateTier2SortCategory.Subscriber);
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

        private static bool TryResolveEligiblePranRange(
            long importId,
            int fromRow,
            int toRow,
            out long startPran,
            out long endPran,
            out int resolvedCount)
        {
            startPran = 0;
            endPran = 0;
            resolvedCount = 0;

            var first = GetEligiblePransInRange(importId, fromRow, 1);
            if (first.Count == 0)
                return false;

            startPran = first[0];

            var last = GetEligiblePransInRange(importId, toRow, 1);
            if (last.Count > 0)
            {
                endPran = last[0];
                resolvedCount = toRow - fromRow + 1;
                return true;
            }

            var totalCount = GetEligiblePranCount(importId);
            if (totalCount < fromRow)
                return false;

            var tail = GetEligiblePransInRange(importId, totalCount, 1);
            if (tail.Count == 0)
                return false;

            endPran = tail[0];
            resolvedCount = (totalCount - fromRow) + 1;
            return true;
        }

        private static int GetEligiblePranCount(long importId)
        {
            StateTier2GlobalSortHelper.EnsureSortIndexFresh(importId, StateTier2SortCategory.Subscriber);

            using var cn = Db.OpenProtean();
            var resolvedCountProcedure = ResolveProcedureName(cn, "usp_GetStateT2SubscriberCount", required: false);

            if (!string.IsNullOrWhiteSpace(resolvedCountProcedure))
            {
                using var cmd = new SqlCommand(resolvedCountProcedure, cn);
                cmd.CommandType = CommandType.StoredProcedure;
                cmd.Parameters.Add("@ImportId", SqlDbType.BigInt).Value = importId;
                cmd.CommandTimeout = HelperProcedureTimeoutSeconds;

                var result = cmd.ExecuteScalar();
                var helperCount = result == null || result == DBNull.Value ? 0 : Convert.ToInt32(result);
                if (helperCount > 0)
                    return helperCount;

                var sortIndexCount = GetTier2SortIndexEligibleCountSubscriber(importId);
                if (sortIndexCount > 0)
                {
                    LogInfo(
                        $"Helper '{resolvedCountProcedure}' returned 0 for ImportId={importId}; " +
                        $"using State_GlobalSortIndex count={sortIndexCount}.");
                }

                return sortIndexCount;
            }

            return GetTier2SortIndexEligibleCountSubscriber(importId);
        }

        private static List<long> LoadEligiblePransFromSortIndex(long importId) =>
            StateTier2GlobalSortHelper.LoadTier2PransFromSortIndex(
                importId,
                StateTier2SortCategory.Subscriber,
                (id, startRow, batchSize) => GetEligiblePranBatch(id, startRow, batchSize, null));

        private static List<long> GetEligiblePransFromHelper(long importId)
        {
            using var cn = Db.OpenProtean();
            var resolvedCountProcedure = ResolveProcedureName(cn, "usp_GetStateT2SubscriberCount", required: false);
            var resolvedBatchProcedure = ResolveProcedureName(cn, "usp_GetStateT2SubscriberBatch", required: false);

            if (string.IsNullOrWhiteSpace(resolvedCountProcedure) || string.IsNullOrWhiteSpace(resolvedBatchProcedure))
                return LoadEligiblePransFromSortIndex(importId);

            using var cmd = new SqlCommand(resolvedCountProcedure, cn);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.Add("@ImportId", SqlDbType.BigInt).Value = importId;
            cmd.CommandTimeout = HelperProcedureTimeoutSeconds;

            var result = cmd.ExecuteScalar();
            var totalCount = result == null || result == DBNull.Value ? 0 : Convert.ToInt32(result);
            if (totalCount == 0)
                return LoadEligiblePransFromSortIndex(importId);

            var list = GetEligiblePranBatch(importId, 1, totalCount, resolvedBatchProcedure);

            if (list.Count != totalCount)
            {
                LogWarning(
                    $"Helper procedures returned an unexpected PRAN list size for ImportId={importId}. " +
                    $"HelperCount={totalCount}, Retrieved={list.Count}. Falling back to State_GlobalSortIndex.");
                return LoadEligiblePransFromSortIndex(importId);
            }

            return list
                .Where(pran => pran > 0)
                .Distinct()
                .ToList();
        }

        private static List<long> GetEligiblePranBatch(long importId, int startRow, int batchSize, string resolvedProcedure = null)
        {
            StateTier2GlobalSortHelper.EnsureSortIndexFresh(importId, StateTier2SortCategory.Subscriber);

            var list = new List<long>();

            using var cn = Db.OpenProtean();
            try
            {
                using var cmd = new SqlCommand(@"
SELECT s.PRAN
FROM dbo.State_GlobalSortIndex s
WHERE
    s.ImportId = @ImportId
    AND s.TierNo = 2
    AND s.Category = @Category
    AND s.PRAN > 0
    AND s.RowNo BETWEEN @StartRow AND (@StartRow + @BatchSize - 1)
ORDER BY s.RowNo;", cn);
                cmd.CommandType = CommandType.Text;
                cmd.Parameters.Add("@ImportId", SqlDbType.BigInt).Value = importId;
                cmd.Parameters.Add("@Category", SqlDbType.VarChar, 20).Value = "SUBSCRIBER";
                cmd.Parameters.Add("@StartRow", SqlDbType.Int).Value = startRow;
                cmd.Parameters.Add("@BatchSize", SqlDbType.Int).Value = batchSize;
                cmd.CommandTimeout = HelperProcedureTimeoutSeconds;

                using var rdr = cmd.ExecuteReader();
                while (rdr.Read())
                    if (!rdr.IsDBNull(0))
                        list.Add(rdr.GetInt64(0));
            }
            catch (Exception ex)
            {
                resolvedProcedure ??= ResolveProcedureName(cn, "usp_GetStateT2SubscriberBatch", required: true);

                using var cmd = new SqlCommand(resolvedProcedure, cn);
                cmd.CommandType = CommandType.StoredProcedure;
                cmd.Parameters.Add("@ImportId", SqlDbType.BigInt).Value = importId;
                cmd.Parameters.Add("@StartRow", SqlDbType.Int).Value = startRow;
                cmd.Parameters.Add("@BatchSize", SqlDbType.Int).Value = batchSize;
                cmd.CommandTimeout = HelperProcedureTimeoutSeconds;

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

            StateTier2GlobalSortHelper.EnsureSortIndexFresh(importId, StateTier2SortCategory.Subscriber);

            using var cn = Db.OpenProtean();
            var resolvedCountProcedure = ResolveProcedureName(cn, "usp_GetStateT2SubscriberCount", required: false);
            var resolvedBatchProcedure = ResolveProcedureName(cn, "usp_GetStateT2SubscriberBatch", required: false);

            if (string.IsNullOrWhiteSpace(resolvedCountProcedure) || string.IsNullOrWhiteSpace(resolvedBatchProcedure))
                return false;

            using (var cmd = new SqlCommand(resolvedCountProcedure, cn))
            {
                cmd.CommandType = CommandType.StoredProcedure;
                cmd.Parameters.Add("@ImportId", SqlDbType.BigInt).Value = importId;
                cmd.CommandTimeout = HelperProcedureTimeoutSeconds;

                var result = cmd.ExecuteScalar();
                totalRecords = result == null || result == DBNull.Value ? 0 : Convert.ToInt32(result);
            }

            if (totalRecords == 0)
                return true;

            var startRow = 1;
            while (startRow <= totalRecords)
            {
                var (startPran, endPran, count) = GetEligiblePranBatchRange(
                    cn,
                    resolvedBatchProcedure,
                    importId,
                    startRow,
                    batchSize);

                if (count == 0)
                {
                    LogWarning(
                        $"Helper batch procedure '{resolvedBatchProcedure}' returned no rows for ImportId={importId}, " +
                        $"StartRow={startRow}, BatchSize={batchSize}. Clearing Tier-2 batch plan.");
                    batches.Clear();
                    totalRecords = 0;
                    return true;
                }

                batches.Add((startPran, endPran));
                startRow += batchSize;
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
            cmd.CommandTimeout = HelperProcedureTimeoutSeconds;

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
            var resolvedProcedure = ResolveProcedureName(cn, "usp_FindStateT2SubscriberImportByPran", required: false);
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

            Fill(ds, cn, "SP_T2_SUBSCRIBER_REPORT", "ReportQuery", importId, pran, null, null, required: false);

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

        private static void EnsureReportQueryHasRowsForCrystal(SystemDataSet ds, long importId, int fromRow, int toRow)
        {
            var reportRows = ds != null && ds.Tables.Contains("ReportQuery")
                ? ds.Tables["ReportQuery"].Rows.Count
                : 0;
            if (reportRows > 0)
                return;

            var message =
                $"No Tier-2 subscriber report rows were loaded for ImportId={importId}, row range {fromRow}-{toRow}. " +
                "Crystal parameters Pm-ReportQuery.SId_STR and Pm-ReportQuery.T_STR are generated from ReportQuery rows, " +
                "so exporting an empty ReportQuery would fail with 'Missing parameter values'.";
            LogWarning(message);
            throw new InvalidOperationException(message);
        }

        private static int GetTier2SortIndexEligibleCountSubscriber(long importId)
        {
            if (importId <= 0)
                return 0;

            StateTier2GlobalSortHelper.EnsureSortIndexFresh(importId, StateTier2SortCategory.Subscriber);

            using var cn = Db.OpenProtean();
            using var cmd = new SqlCommand(@"
SELECT CAST(COUNT_BIG(1) AS INT)
FROM dbo.State_GlobalSortIndex
WHERE ImportId = @ImportId
  AND TierNo = 2
  AND Category = @Category
  AND PRAN > 0", cn)
            {
                CommandTimeout = HelperProcedureTimeoutSeconds
            };
            cmd.Parameters.Add("@ImportId", SqlDbType.BigInt).Value = importId;
            cmd.Parameters.Add("@Category", SqlDbType.NVarChar, 32).Value = "SUBSCRIBER";

            var o = cmd.ExecuteScalar();
            return o == null || o == DBNull.Value ? 0 : Convert.ToInt32(o);
        }

        private static bool HasTier2SubscriberPranInSortIndex(long importId, long pran)
        {
            if (importId <= 0 || pran <= 0)
                return false;

            StateTier2GlobalSortHelper.EnsureSortIndexFresh(importId, StateTier2SortCategory.Subscriber);

            using var cn = Db.OpenProtean();
            using var cmd = new SqlCommand(@"
SELECT TOP 1 1
FROM dbo.State_GlobalSortIndex
WHERE ImportId = @ImportId
  AND TierNo = 2
  AND Category = @Category
  AND PRAN = @Pran", cn)
            {
                CommandTimeout = HelperProcedureTimeoutSeconds
            };
            cmd.Parameters.Add("@ImportId", SqlDbType.BigInt).Value = importId;
            cmd.Parameters.Add("@Pran", SqlDbType.BigInt).Value = pran;
            cmd.Parameters.Add("@Category", SqlDbType.NVarChar, 32).Value = "SUBSCRIBER";

            return cmd.ExecuteScalar() != null;
        }

        private static bool HasTier1PranInImport(long importId, long pran)
        {
            using var cn = Db.OpenProtean();
            using var cmd = new SqlCommand(@"
SELECT TOP 1 1
FROM dbo.PRAN_MASTER
WHERE ImportId = @ImportId
  AND TRY_CAST(PRAN AS bigint) = @Pran
  AND UPPER(LTRIM(RTRIM(ISNULL(TIER2_STATUS, '')))) = 'ACTIVE'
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
  AND UPPER(LTRIM(RTRIM(ISNULL(TIER2_STATUS, '')))) = 'ACTIVE'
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

        private static void EnsureTier1QueryIndexes()
        {
            if (Interlocked.Exchange(ref _tier1IndexesPrepared, 1) == 1)
                return;

            try
            {
                using var cn = Db.OpenProtean();
                using var cmd = new SqlCommand(@"
IF OBJECT_ID('dbo.PRAN_MASTER', 'U') IS NOT NULL
BEGIN
    IF COL_LENGTH('dbo.PRAN_MASTER', 'ImportId') IS NOT NULL
       AND COL_LENGTH('dbo.PRAN_MASTER', 'Id') IS NOT NULL
       AND NOT EXISTS (
            SELECT 1
            FROM sys.indexes
            WHERE object_id = OBJECT_ID('dbo.PRAN_MASTER')
              AND name = 'IX_PRAN_MASTER_ImportId_Id')
    BEGIN
        CREATE NONCLUSTERED INDEX [IX_PRAN_MASTER_ImportId_Id]
        ON dbo.PRAN_MASTER ([ImportId], [Id]);
    END;

    IF COL_LENGTH('dbo.PRAN_MASTER', 'ImportId') IS NOT NULL
       AND COL_LENGTH('dbo.PRAN_MASTER', 'PRAN') IS NOT NULL
       AND NOT EXISTS (
            SELECT 1
            FROM sys.indexes
            WHERE object_id = OBJECT_ID('dbo.PRAN_MASTER')
              AND name = 'IX_PRAN_MASTER_ImportId_PRAN')
    BEGIN
        CREATE NONCLUSTERED INDEX [IX_PRAN_MASTER_ImportId_PRAN]
        ON dbo.PRAN_MASTER ([ImportId], [PRAN]);
    END;
END;

IF OBJECT_ID('dbo.ExcludedPRAN', 'U') IS NOT NULL
   AND COL_LENGTH('dbo.ExcludedPRAN', 'Id') IS NOT NULL
   AND NOT EXISTS (
        SELECT 1
        FROM sys.indexes
        WHERE object_id = OBJECT_ID('dbo.ExcludedPRAN')
          AND name = 'IX_ExcludedPRAN_Id')
BEGIN
    CREATE NONCLUSTERED INDEX [IX_ExcludedPRAN_Id]
    ON dbo.ExcludedPRAN ([Id]);
END;", cn);
                cmd.CommandTimeout = 0;
                cmd.ExecuteNonQuery();
                LogInfo("Verified Tier-1 query performance indexes.");
            }
            catch (Exception ex)
            {
                LogWarning($"Could not verify/create Tier-1 performance indexes: {ex.Message}");
            }
        }

        private static List<long> GetTier1Prans(long importId)
        {
            EnsureTier1QueryIndexes();
            var list = new List<long>();

            using var cn = Db.OpenProtean();
            using var cmd = new SqlCommand(@"
SELECT DISTINCT TRY_CAST(PRAN AS bigint) AS PRAN
FROM dbo.PRAN_MASTER
WHERE ImportId = @ImportId
  AND TRY_CAST(PRAN AS bigint) IS NOT NULL
  AND UPPER(LTRIM(RTRIM(ISNULL(TIER2_STATUS, '')))) = 'ACTIVE'
  AND NOT EXISTS
  (
      SELECT 1
      FROM dbo.ExcludedPRAN e
      WHERE TRY_CAST(e.PRAN AS bigint) = TRY_CAST(PRAN_MASTER.PRAN AS bigint)
  )
ORDER BY TRY_CAST(PRAN AS bigint);", cn);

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
            EnsureTier1QueryIndexes();
            var list = new List<long>();

            using var cn = Db.OpenProtean();
            using var cmd = new SqlCommand(@"
SELECT DISTINCT TRY_CAST(PRAN AS bigint) AS PRAN
FROM dbo.PRAN_MASTER
WHERE ImportId = @ImportId
  AND TRY_CAST(PRAN AS bigint) IS NOT NULL
  AND UPPER(LTRIM(RTRIM(ISNULL(TIER2_STATUS, '')))) = 'ACTIVE'
  AND NOT EXISTS
  (
      SELECT 1
      FROM dbo.ExcludedPRAN e
      WHERE TRY_CAST(e.PRAN AS bigint) = TRY_CAST(PRAN_MASTER.PRAN AS bigint)
  )
ORDER BY TRY_CAST(PRAN AS bigint)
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
            EnsureTier1QueryIndexes();
            using var cn = Db.OpenProtean();
            using var cmd = new SqlCommand(@"
SELECT COUNT(DISTINCT TRY_CAST(PRAN AS bigint))
FROM dbo.PRAN_MASTER
WHERE ImportId = @ImportId
  AND TRY_CAST(PRAN AS bigint) IS NOT NULL
  AND UPPER(LTRIM(RTRIM(ISNULL(TIER2_STATUS, '')))) = 'ACTIVE'
  AND NOT EXISTS
  (
      SELECT 1
      FROM dbo.ExcludedPRAN e
      WHERE TRY_CAST(e.PRAN AS bigint) = TRY_CAST(PRAN_MASTER.PRAN AS bigint)
  );", cn);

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

            return ParameterCache.GetOrAdd(command.CommandText, _ =>
            {
                using var derive = new SqlCommand(command.CommandText, command.Connection)
                {
                    CommandType = CommandType.StoredProcedure
                };

                CrystalSqlFill.DeriveParametersWithCheckpoint(derive, command.CommandText);

                return derive.Parameters
                    .Cast<SqlParameter>()
                    .Select(p => (SqlParameter)((ICloneable)p).Clone())
                    .ToArray();
            });
        }

        private static void TryPrewarmTier2SubscriberFillSqlCaches(long importId)
        {
            try
            {
                using var cn = Db.OpenProtean();
                foreach (var spec in Tier2SubscriberFillProcedures)
                {
                    var resolved = ResolveProcedureName(cn, spec.Procedure, spec.Required);
                    if (string.IsNullOrWhiteSpace(resolved))
                        continue;

                    using var cmd = new SqlCommand(resolved, cn)
                    {
                        CommandType = CommandType.StoredProcedure,
                        CommandTimeout = Tier2SubscriberSqlPrewarmCommandTimeoutSeconds
                    };

                    _ = GetCachedParameters(cmd);
                }

                LogInfo($"Tier-2 subscriber SQL metadata prewarm completed. ImportId={importId}, Procedures={Tier2SubscriberFillProcedures.Length}.");
            }
            catch (Exception ex)
            {
                LogWarning($"Tier-2 subscriber SQL metadata prewarm skipped: {ex.GetBaseException().Message}");
            }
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
            var pranColumn = FindColumn(table, "PRAN");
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

        private static List<long> GetOrderedPransFromReportQuery(SystemDataSet ds)
        {
            var ordered = new List<long>();
            if (ds == null || !ds.Tables.Contains("ReportQuery"))
                return ordered;

            var reportTable = ds.Tables["ReportQuery"];
            var pranColumn = FindColumn(reportTable, "PRAN", "PRAN_NO", "PRAN_NUMBER", "Id", "ID");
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

        private static SystemDataSet SliceDatasetByPrans(SystemDataSet source, IReadOnlyCollection<long> selectedPrans)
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
                var pranColumn = FindColumn(sourceTable, "PRAN", "PRAN_NO", "PRAN_NUMBER", "Id", "ID");
                if (pranColumn == null)
                {
                    foreach (DataRow row in sourceTable.Rows)
                        targetTable.ImportRow(row);

                    continue;
                }

                foreach (DataRow row in sourceTable.Rows)
                {
                    var pran = NormalizePran(row[pranColumn]);
                    if (!pran.HasValue || pranSet.Contains(pran.Value))
                        targetTable.ImportRow(row);
                }
            }

            return sliced;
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

        private static void EnsureStatementDateLinkKeys(SystemDataSet ds, long? pran)
        {
            if (ds == null || !ds.Tables.Contains("StatementDate"))
                return;

            var table = ds.Tables["StatementDate"];
            var pranColumn = FindColumn(table, "PRAN");
            if (pranColumn == null)
                return;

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

        private static string NormalizeStringValue(object value)
        {
            if (value == null || value == DBNull.Value)
                return null;

            var text = value.ToString()?.Trim();
            return string.IsNullOrWhiteSpace(text) ? null : text;
        }

        private static string NormalizeTierValue(object value)
        {
            if (value == null || value == DBNull.Value)
                return null;

            switch (value)
            {
                case int i:
                    return "T" + i;
                case long l:
                    return "T" + l;
                case decimal d:
                    return "T" + Convert.ToInt64(d);
                case double db:
                    return "T" + Convert.ToInt64(db);
                case float f:
                    return "T" + Convert.ToInt64(f);
                default:
                    var text = value.ToString()?.Trim();
                    if (string.IsNullOrWhiteSpace(text))
                        return null;

                    if (text.StartsWith("T", StringComparison.OrdinalIgnoreCase))
                        return text.ToUpperInvariant();

                    if (long.TryParse(text, out var parsed))
                        return "T" + parsed;

                    return text;
            }
        }

        private static string TryExtractTierFromSid(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;

            var trimmed = value.Trim();
            var suffixes = new[] { "T1", "T2", "T3", "T4" };
            foreach (var suffix in suffixes)
            {
                if (trimmed.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                    return suffix;
            }

            return null;
        }

        private static bool TryParseTierNumber(string tierValue, out int number)
        {
            number = 0;
            if (string.IsNullOrWhiteSpace(tierValue))
                return false;

            var text = tierValue.Trim();
            if (text.StartsWith("T", StringComparison.OrdinalIgnoreCase))
                text = text.Substring(1);

            return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out number);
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

    }
}

