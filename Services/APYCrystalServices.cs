using CrystalDecisions.CrystalReports.Engine;
using CrystalDecisions.Shared;  // Add this line
using Microsoft.Data.SqlClient;
using NSDL_Protean_DNF.Infrastructure;
using NSDL_Protean_DNF.Models;
using NSDL_Protean_DNF.ReportData;
using QRCoder;
using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Data;
using System.Data.Common;
using System.Diagnostics;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using static System.Windows.Forms.VisualStyles.VisualStyleElement.Rebar;
namespace NSDL_Protean_DNF.Services

{
    using SystemDataSet = global::System.Data.DataSet;

    public class ApyCrystalService
    {
        private const string SingleLogTag = "APY Inland Single";
        private const string BatchLogTag = "APY Inland Batch";
        private const string RangeLogTag = "APY Inland Range";
        private const int ParallelBatchWorkerCount = 6;
        private static readonly ConcurrentDictionary<long, IReadOnlyList<long>> OrderedPransCache =
            new ConcurrentDictionary<long, IReadOnlyList<long>>();
        private static readonly Dictionary<string, string> TableAliases =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "USP_REPORTQUERY", "ReportQuery" },
                { "SP_REPORTQUERY", "ReportQuery" },
                { "REPORTQUERY", "ReportQuery" },
                { "USP_MAINQUERY", "MainQuery" },
                { "SP_MAINQUERY", "MainQuery" },
                { "MAINQUERY", "MainQuery" },
                { "USP_NOMINEEQUERY", "NomineeQuery" },
                { "SP_NOMINEEQUERY", "NomineeQuery" },
                { "NOMINEEQUERY", "NomineeQuery" },
                { "USP_INVDETAILSQUERY", "InvDetailsQuery" },
                { "SP_INVDETAILSQUERY", "InvDetailsQuery" },
                { "INVDETAILSQUERY", "InvDetailsQuery" },
                { "USP_SUBSCRIBERQUERY", "SubscriberQuery" },
                { "SP_SUBSCRIBERQUERY", "SubscriberQuery" },
                { "SUBSCRIBERQUERY", "SubscriberQuery" },
                { "USP_SUMMARYQUERY", "SummaryQuery" },
                { "SP_SUMMARYQUERY", "SummaryQuery" },
                { "SUMMARYQUERY", "SummaryQuery" },
                { "USP_STATEMENTDATE", "StatementDate" },
                { "SP_STATEMENTDATE", "StatementDate" },
                { "STATEMENTDATE", "StatementDate" }
            };

        /// <summary>
        /// Caches QR image path normalization results across batches to avoid repeated disk probing.
        /// </summary>
        private static readonly ConcurrentDictionary<string, string> InlandImagePathCache =
            new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        private SystemDataSet BuildDataset(long importId, long? pran)
        {
            var ds = ApyReportDataSetBuilder.CreateStructure();
            LogHelper.LogInfo(SingleLogTag, $"BuildDataset started. ImportId={importId}, Pran={(pran.HasValue ? pran.Value.ToString() : "ALL")}.");

            using var cn = Db.Open();

            void Fill(SystemDataSet ds, string procedure, string table, long importId, long? pran)
            {
                LogHelper.LogInfo(SingleLogTag, $"Executing stored procedure '{procedure}' for table '{table}'.");
                using var da = new SqlDataAdapter(procedure, cn);

                da.SelectCommand.CommandType = CommandType.StoredProcedure;
                da.SelectCommand.CommandTimeout = 300;

                da.SelectCommand.Parameters.Add("@ImportId", SqlDbType.BigInt).Value = importId;

                var p = da.SelectCommand.Parameters.Add("@Pran", SqlDbType.BigInt);
                p.Value = pran.HasValue ? pran.Value : DBNull.Value;

                CrystalSqlFill.FillDataSetTable(da, ds, table, procedure, procedure, importId);
                LogHelper.LogInfo(SingleLogTag, $"Stored procedure '{procedure}' filled table '{table}' with {ds.Tables[table].Rows.Count} rows.");
            }

            Fill(ds, "usp_ReportQuery", "ReportQuery", importId, pran);
            Fill(ds, "usp_MainQuery", "MainQuery", importId, pran);
            Fill(ds, "usp_NomineeQuery", "NomineeQuery", importId, pran);
            Fill(ds, "usp_InvDetailsQuery", "InvDetailsQuery", importId, pran);
            Fill(ds, "usp_SubscriberQuery", "SubscriberQuery", importId, pran);
            Fill(ds, "usp_SummaryQuery", "SummaryQuery", importId, pran);
            Fill(ds, "usp_StatementDate", "StatementDate", importId, pran);

            EnsureQrImagePaths(ds, SingleLogTag);
            LogDataSetTables(SingleLogTag, ds);
            return ds;
        }

        private SystemDataSet BuildDatasetWindow(long importId, int startRow, int endRow, string logTag)
        {
            var ds = ApyReportDataSetBuilder.CreateStructure();
            if (!string.Equals(logTag, BatchLogTag, StringComparison.Ordinal))
                LogHelper.LogInfo(logTag, $"BuildDatasetWindow started. ImportId={importId}, StartRow={startRow}, EndRow={endRow}.");

            var jobs = new (string Procedure, string Table)[]
            {
                ("usp_ReportQuery", "ReportQuery"),
                ("usp_MainQuery", "MainQuery"),
                ("usp_NomineeQuery", "NomineeQuery"),
                ("usp_InvDetailsQuery", "InvDetailsQuery"),
                ("usp_SubscriberQuery", "SubscriberQuery"),
                ("usp_SummaryQuery", "SummaryQuery"),
                ("usp_StatementDate", "StatementDate")
            };

            var swTotal = Stopwatch.StartNew();

            using (var cn = Db.Open())
            {
                foreach (var job in jobs)
                    FillWindowSingleConnection(cn, ds, importId, startRow, endRow, logTag, job.Procedure, job.Table);
            }

            swTotal.Stop();
            if (!string.Equals(logTag, BatchLogTag, StringComparison.Ordinal))
            {
                LogHelper.LogInfo(
                    logTag,
                    $"BuildDatasetWindow finished. ImportId={importId}, StartRow={startRow}, EndRow={endRow}, " +
                    $"ElapsedMs={swTotal.ElapsedMilliseconds}.");
            }
            else if (swTotal.ElapsedMilliseconds >= 10000)
            {
                LogHelper.LogWarning(
                    logTag,
                    $"Slow BuildDatasetWindow. ImportId={importId}, StartRow={startRow}, EndRow={endRow}, ElapsedMs={swTotal.ElapsedMilliseconds}.");
            }

            EnsureQrImagePaths(ds, logTag);
            // Batch generation produces huge log volume if we dump per-table row counts for every batch.
            if (!string.Equals(logTag, BatchLogTag, StringComparison.Ordinal))
                LogDataSetTables(logTag, ds);
            return ds;
        }

        private static void FillWindowSingleConnection(
            SqlConnection cn,
            SystemDataSet ds,
            long importId,
            int startRow,
            int endRow,
            string logTag,
            string procedure,
            string table)
        {
            if (!string.Equals(logTag, BatchLogTag, StringComparison.Ordinal))
                LogHelper.LogInfo(logTag, $"Executing window stored procedure '{procedure}' for table '{table}'.");
            using var da = new SqlDataAdapter(procedure, cn);

            da.SelectCommand.CommandType = CommandType.StoredProcedure;
            da.SelectCommand.CommandTimeout = 1800;

            da.SelectCommand.Parameters.Add("@ImportId", SqlDbType.BigInt).Value = importId;
            da.SelectCommand.Parameters.Add("@Pran", SqlDbType.BigInt).Value = DBNull.Value;
            da.SelectCommand.Parameters.Add("@StartRow", SqlDbType.Int).Value = startRow;
            da.SelectCommand.Parameters.Add("@EndRow", SqlDbType.Int).Value = endRow;

            var sw = Stopwatch.StartNew();
            try
            {
                CrystalSqlFill.FillDataSetTable(
                    da,
                    ds,
                    table,
                    procedure,
                    procedure,
                    importId,
                    $"APY window StartRow={startRow} EndRow={endRow}");
            }
            finally
            {
                sw.Stop();
            }

            var rows = ds.Tables.Contains(table) ? ds.Tables[table].Rows.Count : 0;
            if (!string.Equals(logTag, BatchLogTag, StringComparison.Ordinal))
            {
                LogHelper.LogInfo(
                    logTag,
                    $"Stored procedure '{procedure}' filled table '{table}' with {rows} rows. ElapsedMs={sw.ElapsedMilliseconds}.");
            }
            else if (sw.ElapsedMilliseconds >= 5000)
            {
                LogHelper.LogWarning(
                    logTag,
                    $"Slow window procedure '{procedure}' for '{table}'. Rows={rows}, ElapsedMs={sw.ElapsedMilliseconds}.");
            }
        }

        public void GenerateSinglePranPdf(long pran, long importId, string outputFolder)
        {
            var runOutputFolder = RunOutputFolderHelper.ResolvePerImportSubfolder(outputFolder, importId, useProtean: false);
            LogHelper.LogInfo(SingleLogTag, $"GenerateSinglePranPdf started. PRAN={pran}, ImportId={importId}, OutputFolder='{runOutputFolder}'.");
            CrystalRuntimeHelper.EnsureRuntimeAvailable();
            LogHelper.LogInfo(SingleLogTag, "Crystal runtime pre-check passed.");
            Environment.SetEnvironmentVariable("TEMP", OutputFolderHelper.CrystalTempPath, EnvironmentVariableTarget.Process);
            Environment.SetEnvironmentVariable("TMP", OutputFolderHelper.CrystalTempPath, EnvironmentVariableTarget.Process);
            Directory.CreateDirectory(OutputFolderHelper.CrystalTempPath);
            LogHelper.LogInfo(SingleLogTag, $"Crystal temp folder prepared at '{OutputFolderHelper.CrystalTempPath}'.");

            var ds = BuildDataset(importId, pran);

            if (ds.Tables["ReportQuery"].Rows.Count == 0)
            {
                LogHelper.LogWarning(SingleLogTag, $"No report data found for PRAN={pran}, ImportId={importId}.");
                throw new Exception("No data found for this PRAN.");
            }

            using var rpt = new ReportDocument();

            var reportPath = CrystalReportPathHelper.Resolve("crAPY.rpt");

            rpt.Load(reportPath);
            rpt.PrintOptions.NoPrinter = true;
            rpt.ReportOptions.EnableSaveDataWithReport = false;
            rpt.ReportOptions.EnableUseDummyData = false;
            LogHelper.LogInfo(SingleLogTag, $"Crystal report loaded from '{reportPath}'.");

            BindReportTables(rpt, ds, SingleLogTag);

            // ----------------------------
            // EXPORT
            // ----------------------------
            Directory.CreateDirectory(runOutputFolder);
            var fileName = Path.Combine(runOutputFolder, $"APY_{pran}.pdf");
            LogHelper.LogInfo(SingleLogTag, $"Exporting inland single PDF to '{fileName}'.");

            rpt.PrintOptions.PaperOrientation = PaperOrientation.Portrait;

            rpt.ExportToDisk(ExportFormatType.PortableDocFormat, fileName);
            LogHelper.LogInfo(SingleLogTag, $"Inland single PDF export completed: '{fileName}'.");

            rpt.Close();
            ds.Dispose();
            LogHelper.LogInfo(SingleLogTag, $"GenerateSinglePranPdf finished. PRAN={pran}, ImportId={importId}.");
        }

        private int GetTotalPranCount(long importId)
        {
            using var cn = Db.Open();
            return GetTotalPranCount(cn, importId);
        }

        private int GetTotalPranCount(SqlConnection cn, long importId)
        {
            using var cmd = new SqlCommand(@"
        SELECT COUNT_BIG(1)
        FROM dbo.PRAN_MASTER p
        INNER JOIN dbo.APYQueryInLand q
            ON TRY_CAST(p.Id AS bigint) = TRY_CAST(q.Id AS bigint)
        WHERE p.ImportId = @ImportId
          AND TRY_CAST(p.Id AS bigint) IS NOT NULL
          AND TRY_CAST(q.Id AS bigint) IS NOT NULL;", cn);

            cmd.Parameters.Add("@ImportId", SqlDbType.BigInt).Value = importId;
            cmd.CommandTimeout = 1800;

            var value = cmd.ExecuteScalar();
            if (value == null || value == DBNull.Value)
                return 0;

            var count = Convert.ToInt64(value);
            if (count <= 0)
                return 0;
            if (count >= int.MaxValue)
                return int.MaxValue;

            return (int)count;
        }

        private List<long> GetOrderedPrans(long importId)
        {
            if (importId <= 0)
                return new List<long>();

            if (OrderedPransCache.TryGetValue(importId, out var cached) && cached != null)
                return cached.ToList();

            var list = new List<long>();

            using var cn = Db.Open();
            using var cmd = new SqlCommand(@"
        SELECT DISTINCT TRY_CAST(Id AS bigint) AS Pran
        FROM dbo.PRAN_MASTER
        WHERE ImportId = @ImportId
          AND TRY_CAST(Id AS bigint) IS NOT NULL
        ORDER BY TRY_CAST(Id AS bigint);", cn);
            cmd.Parameters.Add("@ImportId", SqlDbType.BigInt).Value = importId;
            cmd.CommandTimeout = 1800;

            using var rdr = cmd.ExecuteReader();
            while (rdr.Read())
            {
                if (!rdr.IsDBNull(0))
                    list.Add(rdr.GetInt64(0));
            }

            var normalized = list
                .Where(pran => pran > 0)
                .Distinct()
                .ToList();

            OrderedPransCache[importId] = normalized;
            return normalized.ToList();
        }

        public BatchPlan BuildBatchPlan(long importId, int batchSize)
        {
            if (importId <= 0)
                throw new ArgumentOutOfRangeException(nameof(importId));
            if (batchSize <= 0)
                throw new ArgumentOutOfRangeException(nameof(batchSize));

            LogHelper.LogInfo(BatchLogTag, $"BuildBatchPlan started. ImportId={importId}, BatchSize={batchSize}.");

            var orderedPrans = GetOrderedPrans(importId);
            var plan = new BatchPlan
            {
                TotalRecords = orderedPrans.Count
            };

            for (var index = 0; index < orderedPrans.Count; index += batchSize)
            {
                var pranList = orderedPrans.Skip(index).Take(batchSize).ToList();
                if (pranList.Count == 0)
                    continue;

                plan.Batches.Add(new BatchRange
                {
                    StartPran = pranList.First(),
                    EndPran = pranList.Last()
                });
            }

            LogHelper.LogInfo(BatchLogTag, $"BuildBatchPlan finished. ImportId={importId}, TotalRecords={plan.TotalRecords}, BatchCount={plan.Batches.Count}.");
            return plan;
        }

        public void GenerateBatchPdf(long importId, string outputFolder, int batchSize, Action<int, string> progress, int workerCount = 0)
        {
            GenerateBatchPdf(importId, outputFolder, batchSize, progress, null, 0, null, null, workerCount);
        }

        public void GenerateBatchPdf(
            long importId,
            string outputFolder,
            int batchSize,
            Action<int, string> progress,
            int startIndex,
            Action<int, string, IReadOnlyCollection<long>> onBatchCompleted,
            int workerCount = 0)
        {
            GenerateBatchPdf(importId, outputFolder, batchSize, progress, null, startIndex, onBatchCompleted, null, workerCount);
        }

        public void GenerateBatchPdf(
            long importId,
            string outputFolder,
            int batchSize,
            Action<int, string> progress,
            IReadOnlyList<BatchRange> overrideBatches,
            int startIndex,
            Action<int, string, IReadOnlyCollection<long>> onBatchCompleted,
            GenerationControl control = null,
            int workerCount = 0)
        {
            var runOutputFolder = RunOutputFolderHelper.ResolvePerImportSubfolder(outputFolder, importId, useProtean: false);
            outputFolder = runOutputFolder;
            LogHelper.LogInfo(BatchLogTag, $"GenerateBatchPdf started. ImportId={importId}, OutputFolder='{runOutputFolder}', BatchSize={batchSize}.");
            CrystalRuntimeHelper.EnsureRuntimeAvailable();
            LogHelper.LogInfo(BatchLogTag, "Crystal runtime pre-check passed.");
            control?.ThrowIfCanceled();
            OutputFolderHelper.PrepareCrystalTemp();
            Directory.CreateDirectory(runOutputFolder);
            var effectiveBatchSize = Math.Max(1, batchSize);
            var effectiveWorkerCount = Math.Max(1, workerCount > 0 ? workerCount : ParallelBatchWorkerCount);
            var totalRecords = GetTotalPranCount(importId);
            if (totalRecords <= 0)
            {
                LogHelper.LogWarning(BatchLogTag, $"No inland records resolved for ImportId={importId}.");
                return;
            }

            // Definitive sorting: ensure APY_Inland_SortIndex exists and matches eligible row count.
            // Rebuilding ~450k+ rows on every run is extremely expensive; skip when already fresh.
            progress?.Invoke(3, "Checking global sort index...");
            EnsureApyInlandSortIndexIfNeeded(importId, totalRecords, progress);
            control?.ThrowIfCanceled();

            var totalBatches = (int)Math.Ceiling(totalRecords / (double)effectiveBatchSize);
            if (totalBatches <= 0)
                return;

            LogHelper.LogInfo(
                BatchLogTag,
                $"GenerateBatchPdf prepared index-based batches. TotalRecords={totalRecords}, BatchCount={totalBatches}, BatchSize={effectiveBatchSize}.");

            if (startIndex < 0)
                startIndex = 0;
            if (startIndex >= totalBatches)
                return;

            progress?.Invoke(2, $"Starting export ({totalBatches} batches)...");
            var reportPath = CrystalReportPathHelper.Resolve("crAPY.rpt");

            var workItems = Enumerable.Range(startIndex, totalBatches - startIndex).ToList();
            var totalToProcess = workItems.Count;
            var completedCount = 0;
            var completedIndexes = new HashSet<int>();
            var contiguousNextIndex = startIndex;
            var completionSync = new object();

            // Reuse a loaded ReportDocument per worker thread to reduce Crystal load/parse overhead.
            // ReportDocument is NOT thread-safe; cache is per-thread.
            var createdReports = new ConcurrentBag<ReportDocument>();
            using var reportCache = new ThreadLocal<ReportDocument>(() =>
            {
                var rpt = new ReportDocument();
                rpt.Load(reportPath);
                rpt.PrintOptions.NoPrinter = true;
                rpt.ReportOptions.EnableSaveDataWithReport = false;
                rpt.ReportOptions.EnableUseDummyData = false;
                createdReports.Add(rpt);
                return rpt;
            });

            void ProcessBatch(int batchIndex)
            {
                control?.WaitIfPaused();
                control?.ThrowIfCanceled();
                var batchNumber = batchIndex + 1;
                var fromRow = (batchIndex * effectiveBatchSize) + 1;
                var toRow = Math.Min(totalRecords, fromRow + effectiveBatchSize - 1);
                var count = Math.Max(0, toRow - fromRow + 1);

                LogHelper.LogInfo(BatchLogTag, $"Starting inland batch {batchNumber}/{totalBatches}. FromRow={fromRow}, ToRow={toRow}, Count={count}.");
                var batchStartPercent = Math.Max(5, ((Math.Max(1, batchNumber) - 1) * 100) / Math.Max(1, totalBatches));
                // NOTE: Keep message format stable for ParallelBatchWorkerProgressVisualizer parsing.
                progress?.Invoke(batchStartPercent, $"Loading dataset for batch {batchNumber}/{totalBatches}...");

                // Definitive approach:
                // Fetch ONLY the required globally-sorted RowNo window from SQL.
                // This avoids huge PRAN min/max ranges and eliminates in-memory slicing.
                using var ds = BuildDatasetWindow(importId, fromRow, toRow, BatchLogTag);

                if (!ds.Tables.Contains("ReportQuery") || ds.Tables["ReportQuery"].Rows.Count == 0)
                {
                    throw new InvalidOperationException(
                        $"No ReportQuery rows for batch {batchNumber}/{totalBatches}. ImportId={importId}, StartRow={fromRow}, EndRow={toRow}, BatchSize={effectiveBatchSize}.");
                }

                var rpt = reportCache.Value;
                BindReportTables(rpt, ds, BatchLogTag);

                var fileName = BatchOutputFileNameHelper.BuildBatchPdfPath(outputFolder, importId, batchNumber, batchSize, useProtean: false);
                LogHelper.LogInfo(BatchLogTag, $"Exporting inland batch {batchNumber}/{totalBatches} to '{fileName}'.");
                rpt.ExportToDisk(ExportFormatType.PortableDocFormat, fileName);
                fileName = OutputFolderHelper.RoutePdfByPageCount(fileName);

                var completedNow = Interlocked.Increment(ref completedCount);
                int nextResumeIndex;
                lock (completionSync)
                {
                    completedIndexes.Add(batchIndex);
                    while (completedIndexes.Contains(contiguousNextIndex))
                        contiguousNextIndex++;
                    nextResumeIndex = contiguousNextIndex;
                }

                onBatchCompleted?.Invoke(nextResumeIndex, fileName, ExtractPransFromReportQuery(ds));
                var percent = 5 + ((completedNow * 95) / Math.Max(1, totalToProcess));
                progress?.Invoke(
                    Math.Min(100, percent),
                    $"Batch {batchNumber}/{totalBatches} completed ({completedNow}/{totalToProcess})");
                LogHelper.LogInfo(BatchLogTag, $"Completed inland batch {batchNumber}/{totalBatches}. File='{fileName}'.");
            }

            if (totalToProcess <= 1 || effectiveWorkerCount <= 1)
            {
                foreach (var idx in workItems)
                {
                    control?.ThrowIfCanceled();
                    ProcessBatch(idx);
                }
            }
            else
            {
                progress?.Invoke(8, $"Starting {effectiveWorkerCount} parallel workers...");
                var options = new ParallelOptions
                {
                    MaxDegreeOfParallelism = effectiveWorkerCount,
                    CancellationToken = control?.Token ?? CancellationToken.None
                };
                try
                {
                    Parallel.ForEach(workItems, options, ProcessBatch);
                }
                catch (AggregateException ex)
                {
                    var flattened = ex.Flatten();
                    var oce = flattened.InnerExceptions.OfType<OperationCanceledException>().FirstOrDefault();
                    if (oce != null)
                        throw oce;
                    var primary = flattened.InnerExceptions.FirstOrDefault() ?? ex;
                    throw primary;
                }
            }

            progress?.Invoke(100, $"All remaining batches completed ({totalToProcess}/{totalToProcess}).");
            LogHelper.LogInfo(
                BatchLogTag,
                $"GenerateBatchPdf finished for ImportId={importId}. Processed={totalToProcess}, Workers={effectiveWorkerCount}.");

            foreach (var rpt in createdReports)
            {
                try { rpt.Close(); } catch { }
                try { rpt.Dispose(); } catch { }
            }
        }

        private static void EnsureApyInlandSortIndexIfNeeded(
            long importId,
            int expectedEligibleRows,
            Action<int, string> progress)
        {
            if (expectedEligibleRows <= 0)
                return;

            try
            {
                var existing = TryGetApyInlandSortIndexRowCount(importId);
                if (existing.HasValue && existing.Value == expectedEligibleRows)
                {
                    LogHelper.LogInfo(
                        BatchLogTag,
                        $"Global sort index is up-to-date. ImportId={importId}, Rows={existing.Value}. Skipping rebuild.");
                    return;
                }

                progress?.Invoke(3, "Building global sort index (refresh)...");
                LogHelper.LogInfo(
                    BatchLogTag,
                    $"Global sort index refresh required. ImportId={importId}, ExpectedRows={expectedEligibleRows}, ExistingRows={(existing.HasValue ? existing.Value.ToString() : "null")}.");

                EnsureApyInlandSortIndex(importId);
            }
            catch (SqlException ex) when (IsMissingSortIndexObject(ex))
            {
                progress?.Invoke(3, "Building global sort index (initial)...");
                LogHelper.LogWarning(
                    BatchLogTag,
                    $"Sort index objects missing; building from scratch. ImportId={importId}. SqlError={ex.Number}, Message='{ex.Message}'.");
                EnsureApyInlandSortIndex(importId);
            }
        }

        private static bool IsMissingSortIndexObject(SqlException ex)
        {
            // 208: invalid object name
            return ex != null && ex.Number == 208;
        }

        private static long? TryGetApyInlandSortIndexRowCount(long importId)
        {
            using var cn = Db.Open();
            using var cmd = new SqlCommand(
                "SELECT COUNT_BIG(1) FROM dbo.APY_Inland_SortIndex WHERE ImportId = @ImportId;",
                cn)
            {
                CommandType = CommandType.Text,
                CommandTimeout = 1800
            };

            cmd.Parameters.Add("@ImportId", SqlDbType.BigInt).Value = importId;
            var value = cmd.ExecuteScalar();
            if (value == null || value == DBNull.Value)
                return null;

            return Convert.ToInt64(value);
        }

        private static void EnsureApyInlandSortIndex(long importId)
        {
            using var cn = Db.Open();
            using var cmd = new SqlCommand("dbo.usp_BuildApyInlandSortIndex", cn)
            {
                CommandType = CommandType.StoredProcedure,
                CommandTimeout = 1800
            };

            cmd.Parameters.Add("@ImportId", SqlDbType.BigInt).Value = importId;
            cmd.ExecuteNonQuery();
            LogHelper.LogInfo(BatchLogTag, $"Global sort index built/refreshed. ImportId={importId}.");
        }
        public List<ApyDatasetItem> LoadEligibleDatasets()
        {
            var list = new List<ApyDatasetItem>();

            using var cn = Db.Open();

            using var cmd = new SqlCommand(@"
        SELECT 
            ih.Id,
            ih.Description,
            ih.TimeStamp,
            ISNULL(pm.InlandFiles,0) AS FilesImported
        FROM ImportHistory ih
        LEFT JOIN
        (
            SELECT ImportId, COUNT(*) InlandFiles
            FROM PRAN_MASTER
            GROUP BY ImportId
        ) pm ON ih.Id = pm.ImportId
        ORDER BY ih.Id DESC", cn);

            using var rdr = cmd.ExecuteReader();

            while (rdr.Read())
            {
                list.Add(new ApyDatasetItem
                {
                    ImportId = rdr.GetInt64(0),
                    Description = rdr.GetString(1),
                    TimeStamp = rdr.GetDateTime(2),
                    FilesImported = rdr.GetInt32(3),
                    IsSelected = false
                });
            }

            return list;
        }





        private List<long> GetPranBatch(long importId, int startRow, int batchSize)
        {
            using var cn = Db.Open();
            return GetPranBatch(cn, importId, startRow, batchSize);
        }

        private List<long> GetPranBatch(SqlConnection cn, long importId, int startRow, int batchSize)
        {
            var list = new List<long>();
            LogHelper.LogInfo(BatchLogTag, $"Fetching inland PRAN batch. ImportId={importId}, StartRow={startRow}, BatchSize={batchSize}.");

            // IMPORTANT:
            // Do NOT rely on the database stored procedure here because it has historically drifted
            // from the eligibility + ordering rules used elsewhere (e.g., TRY_CAST join on APYQueryInLand).
            // A mismatch causes "0 rows" even for StartRow=1 while totalRecords>0, resulting in no PDFs.
            //
            // This query is the single source of truth for the "global" order:
            // ORDER BY Pincode, Id (numeric) and eligibility via APYQueryInLand.
            using var cmd = new SqlCommand(@"
;WITH Eligible AS
(
    SELECT
        TRY_CAST(p.Id AS bigint) AS Pran,
        ROW_NUMBER() OVER (ORDER BY p.Pincode, TRY_CAST(p.Id AS bigint)) AS RowNum
    FROM dbo.PRAN_MASTER p
    INNER JOIN dbo.APYQueryInLand q
        ON TRY_CAST(p.Id AS bigint) = TRY_CAST(q.Id AS bigint)
    WHERE p.ImportId = @ImportId
      AND TRY_CAST(p.Id AS bigint) IS NOT NULL
      AND TRY_CAST(q.Id AS bigint) IS NOT NULL
)
SELECT Pran
FROM Eligible
WHERE RowNum BETWEEN @StartRow AND (@StartRow + @BatchSize - 1)
ORDER BY RowNum;", cn);
            cmd.CommandType = CommandType.Text;
            cmd.CommandTimeout = 1800;

            cmd.Parameters.Add("@ImportId", SqlDbType.BigInt).Value = importId;
            cmd.Parameters.Add("@StartRow", SqlDbType.Int).Value = startRow;
            cmd.Parameters.Add("@BatchSize", SqlDbType.Int).Value = batchSize;

            using var rdr = cmd.ExecuteReader();

            while (rdr.Read())
                list.Add(rdr.GetInt64(0));

            LogHelper.LogInfo(BatchLogTag, $"Fetched {list.Count} PRAN values for inland batch request starting at row {startRow}.");
            return list;
        }

        public void GenerateRangeSinglePdf(
    long importId,
    int fromRow,
    int toRow,
    string outputFolder,
    Action<int, string> progress)
        {
            var runOutputFolder = RunOutputFolderHelper.ResolvePerImportSubfolder(outputFolder, importId, useProtean: false);
            outputFolder = runOutputFolder;
            LogHelper.LogInfo(RangeLogTag, $"GenerateRangeSinglePdf started. ImportId={importId}, FromRow={fromRow}, ToRow={toRow}, OutputFolder='{runOutputFolder}'.");
            CrystalRuntimeHelper.EnsureRuntimeAvailable();
            LogHelper.LogInfo(RangeLogTag, "Crystal runtime pre-check passed.");
            Directory.CreateDirectory(runOutputFolder);

            progress?.Invoke(10, "Fetching PRAN range...");
            var totalRecords = GetTotalPranCount(importId);
            if (totalRecords <= 0)
            {
                LogHelper.LogWarning(RangeLogTag, $"No inland records resolved for ImportId={importId}.");
                throw new Exception("No PRAN records found in selected range.");
            }

            EnsureApyInlandSortIndexIfNeeded(importId, totalRecords, progress);

            var requestedFromRow = Math.Max(1, fromRow);
            var requestedToRow = Math.Max(requestedFromRow, toRow);
            var effectiveFromRow = Math.Min(requestedFromRow, totalRecords);
            var effectiveToRow = Math.Min(requestedToRow, totalRecords);
            if (effectiveFromRow > effectiveToRow)
            {
                LogHelper.LogWarning(RangeLogTag, $"Invalid inland range after normalization. ImportId={importId}, RequestedFrom={fromRow}, RequestedTo={toRow}, TotalRecords={totalRecords}.");
                throw new Exception("No PRAN records found in selected range.");
            }

            var selectedCount = (effectiveToRow - effectiveFromRow) + 1;
            LogHelper.LogInfo(RangeLogTag, $"Resolved inland row window. RequestedFrom={fromRow}, RequestedTo={toRow}, EffectiveFrom={effectiveFromRow}, EffectiveTo={effectiveToRow}, Count={selectedCount}.");

            progress?.Invoke(30, $"Loading dataset ({selectedCount} records)...");

            // Keep range behavior identical to multi generation: same row window and same ordering.
            var ds = BuildDatasetWindow(importId, effectiveFromRow, effectiveToRow, RangeLogTag);

            progress?.Invoke(60, "Preparing Crystal report...");

            using var rpt = new ReportDocument();

            var reportPath = CrystalReportPathHelper.Resolve("crAPY.rpt");

            rpt.Load(reportPath);
            LogHelper.LogInfo(RangeLogTag, $"Crystal inland range report loaded from '{reportPath}'.");

            rpt.PrintOptions.NoPrinter = true;
            BindReportTables(rpt, ds, RangeLogTag);

            var fileName = Path.Combine(
                outputFolder,
                $"APY_RANGE_{effectiveFromRow}_{effectiveToRow}.pdf");

            progress?.Invoke(80, "Exporting PDF...");
            LogHelper.LogInfo(RangeLogTag, $"Exporting inland range PDF to '{fileName}'.");

            rpt.ExportToDisk(
                ExportFormatType.PortableDocFormat,
                fileName);

            rpt.Close();
            rpt.Dispose();
            ds.Dispose();

            progress?.Invoke(100, $"Completed: {fileName}");
            LogHelper.LogInfo(RangeLogTag, $"GenerateRangeSinglePdf finished. File='{fileName}'.");
        }

        private static void ApplyAbsoluteRowNumbers(SystemDataSet ds, int firstRowNumber, string logTag)
        {
            if (ds == null || firstRowNumber <= 0 || !ds.Tables.Contains("ReportQuery"))
                return;

            var reportTable = ds.Tables["ReportQuery"];
            if (reportTable.Rows.Count == 0)
                return;

            var rowNumberColumns = reportTable.Columns
                .Cast<DataColumn>()
                .Where(IsRowNumberColumn)
                .ToList();

            if (rowNumberColumns.Count == 0)
            {
                LogHelper.LogInfo(logTag, "ApplyAbsoluteRowNumbers skipped: no row-number column found in ReportQuery.");
                return;
            }

            for (var index = 0; index < reportTable.Rows.Count; index++)
            {
                var absoluteRowNumber = firstRowNumber + index;
                foreach (var column in rowNumberColumns)
                    reportTable.Rows[index][column] = ConvertRowNumberValue(absoluteRowNumber, column.DataType);
            }

            LogHelper.LogInfo(
                logTag,
                $"ApplyAbsoluteRowNumbers updated columns [{string.Join(", ", rowNumberColumns.Select(c => c.ColumnName))}] " +
                $"starting at row {firstRowNumber} for {reportTable.Rows.Count} records.");
        }

        private static bool IsRowNumberColumn(DataColumn column)
        {
            if (column == null || column.ReadOnly || column.AutoIncrement || !SupportsRowNumberType(column.DataType))
                return false;

            var normalized = NormalizeColumnName(column.ColumnName);
            return normalized == "ROWNUMBER" ||
                   normalized == "ROWNO" ||
                   normalized == "ROWNUM" ||
                   normalized == "ROW" ||
                   normalized == "SNO" ||
                   normalized == "SRNO" ||
                   normalized == "SLNO" ||
                   normalized == "SERIALNO" ||
                   normalized == "SERIALNUMBER" ||
                   normalized == "RN";
        }

        private static bool SupportsRowNumberType(Type dataType)
        {
            return dataType == typeof(string) ||
                   dataType == typeof(byte) ||
                   dataType == typeof(short) ||
                   dataType == typeof(int) ||
                   dataType == typeof(long) ||
                   dataType == typeof(float) ||
                   dataType == typeof(double) ||
                   dataType == typeof(decimal);
        }

        private static string NormalizeColumnName(string columnName)
        {
            if (string.IsNullOrWhiteSpace(columnName))
                return string.Empty;

            return new string(columnName
                .Where(char.IsLetterOrDigit)
                .Select(char.ToUpperInvariant)
                .ToArray());
        }

        private static object ConvertRowNumberValue(int rowNumber, Type dataType)
        {
            if (dataType == typeof(string))
                return rowNumber.ToString();
            if (dataType == typeof(byte))
                return (byte)Math.Max(byte.MinValue, Math.Min(byte.MaxValue, rowNumber));
            if (dataType == typeof(short))
                return (short)Math.Max(short.MinValue, Math.Min(short.MaxValue, rowNumber));
            if (dataType == typeof(int))
                return rowNumber;
            if (dataType == typeof(long))
                return (long)rowNumber;
            if (dataType == typeof(float))
                return (float)rowNumber;
            if (dataType == typeof(double))
                return (double)rowNumber;
            if (dataType == typeof(decimal))
                return (decimal)rowNumber;

            try
            {
                return Convert.ChangeType(rowNumber, dataType);
            }
            catch
            {
                return rowNumber.ToString();
            }
        }

        private static void EnsureQrImagePaths(SystemDataSet ds, string logTag)
        {
            if (ds == null || !ds.Tables.Contains("ReportQuery"))
            {
                LogHelper.LogWarning(logTag, "EnsureQrImagePaths skipped because ReportQuery table is missing.");
                return;
            }

            var reportTable = ds.Tables["ReportQuery"];
            var imageSourceColumn = FindColumn(
                reportTable,
                "ImagePath",
                "Image Path",
                "IMAGE_PATH",
                "IMAGEPATH",
                "QRImagePath",
                "QR_IMAGE_PATH",
                "QRCodePath",
                "QRCODEPATH",
                "QR Path");

            if (!reportTable.Columns.Contains("ImagePath"))
                reportTable.Columns.Add("ImagePath", typeof(string));

            if (imageSourceColumn == null)
            {
                LogHelper.LogWarning(logTag, "EnsureQrImagePaths could not find ImagePath source column in ReportQuery.");
                return;
            }

            if (!string.Equals(logTag, BatchLogTag, StringComparison.Ordinal))
                LogHelper.LogInfo(logTag, $"EnsureQrImagePaths source column resolved as '{imageSourceColumn}'.");
            var pranColumn = FindColumn(reportTable, "PRAN", "Id", "ID");
            var pinColumn = FindColumn(reportTable, "Pincode", "PINCODE", "Subscriber Correspondence PIN Code");
            var emptyCount = 0;
            var sampleLogged = 0;
            var isBatch = string.Equals(logTag, BatchLogTag, StringComparison.Ordinal);

            foreach (DataRow row in reportTable.Rows)
            {
                var sourceValue = row[imageSourceColumn];
                var resolvedPath = NormalizeImagePath(sourceValue);
                row["ImagePath"] = resolvedPath ?? string.Empty;

                if (string.IsNullOrWhiteSpace(resolvedPath))
                    emptyCount++;

                if (!isBatch && sampleLogged < 5)
                {
                    var pran = pranColumn == null ? string.Empty : (row[pranColumn]?.ToString() ?? string.Empty);
                    var pin = pinColumn == null ? string.Empty : (row[pinColumn]?.ToString() ?? string.Empty);
                    var raw = sourceValue?.ToString() ?? string.Empty;
                    LogHelper.LogInfo(
                        logTag,
                        $"ImagePath sample[{sampleLogged + 1}]: PRAN='{pran}', PIN='{pin}', Raw='{raw}', Resolved='{resolvedPath ?? string.Empty}'.");
                    sampleLogged++;
                }
            }

            if (!isBatch)
            {
                LogHelper.LogInfo(
                    logTag,
                    $"EnsureQrImagePaths applied ImagePath values only (no PRANPATH/pincode fallback). TotalRows={reportTable.Rows.Count}, EmptyImagePathRows={emptyCount}.");
            }
            else if (emptyCount > 0)
            {
                LogHelper.LogWarning(
                    logTag,
                    $"EnsureQrImagePaths: {emptyCount}/{reportTable.Rows.Count} rows have empty ImagePath after normalization.");
            }
        }

        private static IReadOnlyCollection<long> ExtractPransFromReportQuery(SystemDataSet ds)
        {
            if (ds == null || !ds.Tables.Contains("ReportQuery"))
                return Array.Empty<long>();

            var reportTable = ds.Tables["ReportQuery"];
            if (reportTable.Rows.Count == 0)
                return Array.Empty<long>();

            // Column naming differs across SPs; prefer common candidates.
            var pranColumn = FindColumn(reportTable, "PRAN", "Pran", "Id", "ID", "PRAN_NO", "PRANNO");
            if (pranColumn == null)
                return Array.Empty<long>();

            var list = new List<long>(reportTable.Rows.Count);
            foreach (DataRow row in reportTable.Rows)
            {
                var raw = row[pranColumn];
                if (raw == null || raw == DBNull.Value)
                    continue;

                if (raw is long l)
                {
                    if (l > 0) list.Add(l);
                    continue;
                }
                if (raw is int i)
                {
                    if (i > 0) list.Add(i);
                    continue;
                }

                var s = raw.ToString();
                if (string.IsNullOrWhiteSpace(s))
                    continue;

                if (long.TryParse(s.Trim(), out var parsed) && parsed > 0)
                    list.Add(parsed);
            }

            return list.Distinct().ToList();
        }

        private static string FindColumn(System.Data.DataTable table, params string[] candidates)
        {
            foreach (DataColumn column in table.Columns)
            {
                if (candidates.Any(candidate => string.Equals(column.ColumnName, candidate, StringComparison.OrdinalIgnoreCase)))
                    return column.ColumnName;
            }

            return null;
        }

        private static string GetQrFolder()
        {
            return QrImageHelper.QrFolder;
        }

        private static void EnsureQrCodes(IEnumerable<string> pincodes, string logTag)
        {
            var pendingPincodes = pincodes
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (pendingPincodes.Count == 0)
            {
                LogHelper.LogInfo(logTag, "EnsureQrCodes skipped because there were no pending pincodes.");
                return;
            }

            var qrDir = GetQrFolder();
            LogHelper.LogInfo(logTag, $"EnsureQrCodes started. PendingCount={pendingPincodes.Count}, Folder='{qrDir}'.");

            foreach (var pincode in pendingPincodes)
            {
                var imagePath = Path.Combine(qrDir, $"{pincode}.png");
                if (File.Exists(imagePath))
                    continue;

                QrImageHelper.SaveQrPng(pincode, imagePath);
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

            if (InlandImagePathCache.TryGetValue(path, out var cached))
                return cached ?? string.Empty;

            if (File.Exists(path))
            {
                InlandImagePathCache[path] = path;
                return path;
            }

            // QR PNGs only live in the EXE-root QR Codes folder; remap stale absolute paths
            // (from older runs / other machines) to that single canonical location.
            var fileName = Path.GetFileName(path);
            if (string.IsNullOrWhiteSpace(fileName))
            {
                InlandImagePathCache[path] = path;
                return path;
            }

            var canonical = Path.Combine(QrImageHelper.QrFolder, fileName);
            InlandImagePathCache[path] = canonical;
            return canonical;
        }

        private static void BindReportTables(ReportDocument rpt, SystemDataSet ds, string logTag)
        {
            CrystalPushModelBinder.BindReportTables(rpt, ds, TableAliases);
            if (!string.Equals(logTag, BatchLogTag, StringComparison.Ordinal))
                LogHelper.LogInfo(logTag, "Dataset pushed to Crystal report (push-model, no database logon).");
        }

        private static void LogDataSetTables(string tag, SystemDataSet ds)
        {
            foreach (System.Data.DataTable table in ds.Tables)
            {
                LogHelper.LogInfo(tag, $"Dataset table '{table.TableName}' rows={table.Rows.Count}.");
            }
        }




    }
}

