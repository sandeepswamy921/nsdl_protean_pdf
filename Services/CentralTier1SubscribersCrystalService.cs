using CrystalDecisions.CrystalReports.Engine;
using CrystalDecisions.Shared;
using Microsoft.Data.SqlClient;
using NSDL_Protean_DNF.Infrastructure;
using NSDL_Protean_DNF.Models;
using NSDL_Protean_DNF.ReportData;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;
using QRCoder;
using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Data;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace NSDL_Protean_DNF.Services
{
    using SystemDataSet = global::System.Data.DataSet;

    public class CentralTier1SubscribersCrystalService
    {
        private const string LogFileName = "CentralTier1SubscribersPage.txt";
        private const string LogTag = nameof(CentralTier1SubscribersCrystalService);
        private const int ParallelBatchWorkerCount = 6;
        private const bool EnableSchemeSuppressionFix = true;
        private static readonly string[] SchemeTableNames = { "FirstScheme", "SecondScheme", "ThirdScheme", "ForthScheme" };

        private static readonly ConcurrentDictionary<string, SqlParameter[]> ParameterCache =
            new ConcurrentDictionary<string, SqlParameter[]>(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<long, IReadOnlyList<long>> EligiblePransCache =
            new ConcurrentDictionary<long, IReadOnlyList<long>>();

        private SystemDataSet BuildDataset(long importId, long? pran)
        {
            LogInfo($"BuildDataset started. ImportId={importId}, Pran={pran?.ToString() ?? "(null)"}.");
            var ds = StateTier1SubscribersReportDataSetBuilder.CreateStructure();

            using var cn = Db.OpenProtean();

            Fill(ds, cn, "SP_T1_SUBSCRIBER_REPORT", "ReportQuery", importId, pran, null, null, required: true);
            Fill(ds, cn, "SP_STATEMENT_DATE", "StatementDate", importId, pran, null, null);
            Fill(ds, cn, "SP_FIRST_SCHEME", "FirstScheme", importId, pran, null, null);
            Fill(ds, cn, "SP_SECOND_SCHEME", "SecondScheme", importId, pran, null, null);
            Fill(ds, cn, "SP_THIRD_SCHEME", "ThirdScheme", importId, pran, null, null);
            Fill(ds, cn, "SP_FORTH_SCHEME", "ForthScheme", importId, pran, null, null);
            Fill(ds, cn, "SP_CONTRIBUTION_QUERY", "ContributionQuery", importId, pran, null, null);
            Fill(ds, cn, "SP_ACCT_MANAGEMENT", "AcctManagement", importId, pran, null, null);
            Fill(ds, cn, "SP_TRANSACTION_QUERY", "TransactionQuery", importId, pran, null, null);
            Fill(ds, cn, "SP_NOMINEE_QUERY", "NomineeQuery", importId, pran, null, null);
            Fill(ds, cn, "SP_SUMMARY_QUERY", "SummaryQuery", importId, pran, null, null);

            EnsureStatementDateLinkKeys(ds, pran);
            EnsureQrImagePaths(ds);
            ApplySchemeSuppressionFix(ds);
            LogInfo($"BuildDataset completed. ReportQueryRows={GetRowCount(ds, "ReportQuery")}.");

            return ds;
        }

        private SystemDataSet BuildDatasetRange(long importId, long startPran, long endPran)
        {
            LogInfo($"BuildDatasetRange started. ImportId={importId}, StartPran={startPran}, EndPran={endPran}.");
            var ds = StateTier1SubscribersReportDataSetBuilder.CreateStructure();

            using var cn = Db.OpenProtean();

            Fill(ds, cn, "SP_T1_SUBSCRIBER_REPORT", "ReportQuery", importId, null, startPran, endPran, required: true);
            Fill(ds, cn, "SP_STATEMENT_DATE", "StatementDate", importId, null, startPran, endPran);
            Fill(ds, cn, "SP_FIRST_SCHEME", "FirstScheme", importId, null, startPran, endPran);
            Fill(ds, cn, "SP_SECOND_SCHEME", "SecondScheme", importId, null, startPran, endPran);
            Fill(ds, cn, "SP_THIRD_SCHEME", "ThirdScheme", importId, null, startPran, endPran);
            Fill(ds, cn, "SP_FORTH_SCHEME", "ForthScheme", importId, null, startPran, endPran);
            Fill(ds, cn, "SP_CONTRIBUTION_QUERY", "ContributionQuery", importId, null, startPran, endPran);
            Fill(ds, cn, "SP_ACCT_MANAGEMENT", "AcctManagement", importId, null, startPran, endPran);
            Fill(ds, cn, "SP_TRANSACTION_QUERY", "TransactionQuery", importId, null, startPran, endPran);
            Fill(ds, cn, "SP_NOMINEE_QUERY", "NomineeQuery", importId, null, startPran, endPran);
            Fill(ds, cn, "SP_SUMMARY_QUERY", "SummaryQuery", importId, null, startPran, endPran);

            EnsureStatementDateLinkKeys(ds, null);
            EnsureQrImagePaths(ds);
            ApplySchemeSuppressionFix(ds);
            LogInfo($"BuildDatasetRange completed. ReportQueryRows={GetRowCount(ds, "ReportQuery")}.");

            return ds;
        }

        private SystemDataSet BuildDatasetForPrans(long importId, IReadOnlyCollection<long> selectedPrans)
        {
            var normalizedPrans = (selectedPrans ?? Array.Empty<long>())
                .Where(pran => pran > 0)
                .Distinct()
                .OrderBy(pran => pran)
                .ToList();

            if (normalizedPrans.Count == 0)
                throw new InvalidOperationException("No PRANs were provided for dataset loading.");

            var minPran = normalizedPrans[0];
            var maxPran = normalizedPrans[normalizedPrans.Count - 1];

            var shardRanges = BuildPranRangeShards(normalizedPrans);
            if (shardRanges.Count <= 1)
            {
                var raw = BuildDatasetRange(importId, minPran, maxPran);
                var sliced = PranBatchingHelper.SliceDatasetByPrans(raw, normalizedPrans);
                raw.Dispose();
                return sliced;
            }

            LogInfo(
                $"BuildDatasetForPrans using sharded range load. ImportId={importId}, Prans={normalizedPrans.Count}, " +
                $"Shards={shardRanges.Count}, MinPran={minPran}, MaxPran={maxPran}.");

            var shardWorkerCount = Math.Max(1, Math.Min(2, shardRanges.Count));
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

            var exact = PranBatchingHelper.SliceDatasetByPrans(merged, normalizedPrans);
            merged.Dispose();
            return exact;
        }

        private static List<(long StartPran, long EndPran)> BuildPranRangeShards(IReadOnlyList<long> sortedPrans)
        {
            var ranges = new List<(long StartPran, long EndPran)>();
            if (sortedPrans == null || sortedPrans.Count == 0)
                return ranges;

            const int maxPransPerShard = 500;

            var shardStartIndex = 0;
            var previousPran = sortedPrans[0];

            for (var index = 1; index < sortedPrans.Count; index++)
            {
                var currentPran = sortedPrans[index];
                var shardLength = (index - shardStartIndex) + 1;

                if (shardLength > maxPransPerShard)
                {
                    ranges.Add((sortedPrans[shardStartIndex], sortedPrans[index - 1]));
                    shardStartIndex = index;
                }

                previousPran = currentPran;
            }

            ranges.Add((sortedPrans[shardStartIndex], sortedPrans[sortedPrans.Count - 1]));
            return ranges;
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
            bool required = false)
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
                CommandTimeout = 1800
            };

            LogInfo(
                $"Fill started. Procedure='{resolvedProcedure}', Table='{table}', ImportId={importId}, " +
                $"Pran={pran?.ToString() ?? "(null)"}, StartPran={startPran?.ToString() ?? "(null)"}, EndPran={endPran?.ToString() ?? "(null)"}.");
            var inputParameterCount = PrepareStoredProcedureParameters(cmd, importId, pran, startPran, endPran);
            if (inputParameterCount == 0)
            {
                LogWarning(
                    $"Procedure '{resolvedProcedure}' exposes no input parameters. " +
                    "Executing without SQL-side filters and applying client-side filtering.");
            }

            LogInfo($"Resolved parameter snapshot for '{resolvedProcedure}': {DescribeParameters(cmd)}.");

            using var da = new SqlDataAdapter(cmd);
            CrystalSqlFill.FillDataSetTable(da, ds, table, procedure, resolvedProcedure, importId);
            NormalizeLegacyCrystalColumns(ds, table);

            if (string.Equals(table, "StatementDate", StringComparison.OrdinalIgnoreCase))
                EnsureStatementDateLinkKeys(ds, pran);

            if (string.Equals(table, "TransactionQuery", StringComparison.OrdinalIgnoreCase))
            {
                var dataTable = ds.Tables[table];
                EnsureTransactionQueryLinkKeys(dataTable, pran);
            }

            var removedRows = ApplyRequestedFilters(ds, table, importId, pran, startPran, endPran);
            if (inputParameterCount > 0 && removedRows > 0)
            {
                LogWarning(
                    $"Procedure '{resolvedProcedure}' returned rows outside requested filters for table '{table}'. " +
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
            rpt.Load(ResolveReportPath());
            LogInfo("Crystal report loaded for single PRAN export.");

            BindReportTables(rpt, ds);

            Directory.CreateDirectory(runOutputFolder);

            var fileName = Path.Combine(runOutputFolder, $"CENTRAL_T1_SUBSCRIBER_{pran}.pdf");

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
                throw new InvalidOperationException("No state tier-1 subscriber data found for this PRAN.");
            }

            using var rpt = new ReportDocument();
            rpt.Load(ResolveReportPath());
            LogInfo("Crystal report loaded for single PRAN export.");

            BindReportTables(rpt, ds);

            Directory.CreateDirectory(runOutputFolder);

            var fileName = Path.Combine(runOutputFolder, $"CENTRAL_T1_SUBSCRIBER_{pran}.pdf");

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
            using var ds = StateTier1SubscribersReportDataSetBuilder.CreateStructure();
            using var cn = Db.OpenProtean();

            Fill(ds, cn, "SP_T1_SUBSCRIBER_REPORT", "ReportQuery", importId, pran, null, null, required: true);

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
            int workerCount = 0)
        {
            GenerateBatchPdf(importId, outputFolder, batchSize, progress, control, null, 0, null, workerCount);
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
            int workerCount = 0)
        {
            var runOutputFolder = RunOutputFolderHelper.ResolvePerImportSubfolder(outputFolder, importId, useProtean: true);
            outputFolder = runOutputFolder;
            LogInfo($"GenerateBatchPdf started. ImportId={importId}, OutputFolder='{runOutputFolder}', BatchSize={batchSize}.");
            CrystalRuntimeHelper.EnsureRuntimeAvailable();
            LogInfo("Crystal runtime pre-check passed for batch export.");
            OutputFolderHelper.PrepareCrystalTemp();
            Directory.CreateDirectory(runOutputFolder);
            progress?.Invoke(2, "Initializing export pipeline...");
            LogInfo("Batch export initialization completed.");
            var reportPath = ResolveReportPath();
            var effectiveBatchSize = Math.Max(1, batchSize);
            var requestedWorkerCount = Math.Max(1, workerCount > 0 ? workerCount : ParallelBatchWorkerCount);
            var effectiveWorkerCount = requestedWorkerCount;
            progress?.Invoke(5, "Preparing PRAN batches (single eligible-PRAN list)...");
            var eligiblePrans = GetEligiblePrans(importId);
            if (eligiblePrans.Count == 0)
                throw new InvalidOperationException("No eligible records found for the selected batch.");
            var (batches, batchPranSets, totalRecords) =
                PranBatchingHelper.CreateBatchPlanFromOrderedPrans(eligiblePrans, effectiveBatchSize);
            if (batchPranSets.Count == 0)
                throw new InvalidOperationException("Unable to resolve post-query batches for the selected import.");
            LogInfo(
                $"Batch plan ready from eligible list. ImportId={importId}, EligibleCount={totalRecords}, BatchCount={batches.Count}.");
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
            var workItems = batches
                .Select((batch, index) => (Index: index, Batch: batch, Prans: batchPranSets[index]))
                .Where(item => item.Index >= startIndex)
                .ToList();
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
                rpt.PrintOptions.PaperOrientation = PaperOrientation.Portrait;
                rpt.ReportOptions.EnableSaveDataWithReport = false;
                rpt.ReportOptions.EnableUseDummyData = false;
                createdReports.Add(rpt);
                return rpt;
            });
            void ProcessBatch((int Index, BatchRange Batch, IReadOnlyCollection<long> Prans) item)
            {
                control?.WaitIfPaused();
                control?.ThrowIfCanceled();
                var batchNumber = item.Index + 1;
                var selectedPrans = item.Prans;
                if (selectedPrans == null || selectedPrans.Count == 0)
                {
                    var startRow = (item.Index * effectiveBatchSize) + 1;
                    selectedPrans = GetEligiblePranBatch(importId, startRow, effectiveBatchSize);
                    if (selectedPrans.Count == 0)
                        throw new InvalidOperationException($"Unable to resolve PRAN window for batch {batchNumber}.");
                }
                var batchStartPercent = Math.Max(5, ((Math.Max(1, batchNumber) - 1) * 100) / Math.Max(1, totalBatches));
                progress?.Invoke(batchStartPercent, $"Loading dataset for batch {batchNumber}/{totalBatches}...");
                LogInfo($"Batch export started. BatchNumber={batchNumber}, StartPran={item.Batch.StartPran}, EndPran={item.Batch.EndPran}.");
                using (var ds = BuildDatasetForPrans(importId, selectedPrans))
                {
                    control?.WaitIfPaused();
                    control?.ThrowIfCanceled();
                    var rpt = reportCache.Value;
                    BindReportTables(rpt, ds);
                    var fileName = BatchOutputFileNameHelper.BuildBatchPdfPath(outputFolder, importId, batchNumber, batchSize, useProtean: true, categoryToken: "SUBSCRIBER");
                    rpt.ExportToDisk(ExportFormatType.PortableDocFormat, fileName);
                    fileName = OutputFolderHelper.RoutePdfByPageCount(fileName);
                    CompletedPranArchiver.ArchiveCompletedPrans(importId, selectedPrans, useProtean: true, logTag: LogTag);
                    LogInfo($"Batch export completed. BatchNumber={batchNumber}, File='{fileName}'.");
                }
                var completedNow = Interlocked.Increment(ref completedCount);
                int nextResumeIndex;
                lock (completionSync)
                {
                    completedIndexes.Add(item.Index);
                    while (completedIndexes.Contains(contiguousNextIndex))
                        contiguousNextIndex++;
                    nextResumeIndex = contiguousNextIndex;
                }
                onBatchCompleted?.Invoke(nextResumeIndex);
                var percent = 5 + ((completedNow * 95) / Math.Max(1, totalToProcess));
                progress?.Invoke(Math.Min(100, percent), $"Batch {batchNumber}/{totalBatches} completed ({completedNow}/{totalToProcess})");
            }
            if (totalToProcess <= 1 || effectiveWorkerCount <= 1)
            {
                foreach (var item in workItems)
                    ProcessBatch(item);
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
                    var nonCancellation = flattened.InnerExceptions.FirstOrDefault(inner => !(inner is OperationCanceledException));
                    if (nonCancellation != null)
                        throw nonCancellation;
                    throw new OperationCanceledException(control?.Token ?? CancellationToken.None);
                }
            }
            progress?.Invoke(100, $"All remaining batches completed ({totalToProcess}/{totalToProcess}).");
            LogInfo(
                $"GenerateBatchPdf completed. ImportId={importId}, BatchCount={batches.Count}, " +
                $"Processed={totalToProcess}, Workers={effectiveWorkerCount}.");

            foreach (var rpt in createdReports)
            {
                try { rpt.Close(); } catch { }
                try { rpt.Dispose(); } catch { }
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

            var requestedCount = toRow - fromRow + 1;
            var prans = GetEligiblePransInRange(importId, fromRow, requestedCount);
            if (prans.Count == 0)
            {
                LogWarning($"GenerateRangeSinglePdf found no PRANs. ImportId={importId}, FromRow={fromRow}, ToRow={toRow}.");
                throw new InvalidOperationException("No eligible state tier-1 subscriber records found in the selected row range.");
            }

            var startPran = prans.First();
            var endPran = prans.Last();
            var resolvedCount = prans.Count;
            LogInfo($"GenerateRangeSinglePdf resolved PRAN range. Count={resolvedCount}, StartPran={startPran}, EndPran={endPran}.");

            progress?.Invoke(35, $"Loading dataset ({resolvedCount} records)...");
            using var ds = BuildDatasetForPrans(importId, prans);

            progress?.Invoke(65, "Preparing Crystal report...");

            using var rpt = new ReportDocument();
            rpt.Load(ResolveReportPath());
            BindReportTables(rpt, ds);

            var fileName = Path.Combine(runOutputFolder, $"CENTRAL_T1_SUBSCRIBER_RANGE_{fromRow}_{toRow}.pdf");

            progress?.Invoke(85, "Exporting PDF...");

            rpt.PrintOptions.NoPrinter = true;
            rpt.ExportToDisk(ExportFormatType.PortableDocFormat, fileName);
            rpt.Close();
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
                throw new InvalidOperationException("No eligible state tier-1 subscriber records found in the selected row range.");
            }

            var startPran = prans.First();
            var endPran = prans.Last();
            var resolvedCount = prans.Count;
            LogInfo($"GenerateRangeSinglePdf resolved PRAN range. Count={resolvedCount}, StartPran={startPran}, EndPran={endPran}.");

            control?.WaitIfPaused();
            control?.ThrowIfCanceled();

            progress?.Invoke(35, $"Loading dataset ({resolvedCount} records)...");
            OutputFolderHelper.PrepareCrystalTemp();
            using var ds = BuildDatasetForPrans(importId, prans);

            progress?.Invoke(65, "Preparing Crystal report...");

            using var rpt = new ReportDocument();
            rpt.Load(ResolveReportPath());
            BindReportTables(rpt, ds);

            var fileName = Path.Combine(runOutputFolder, $"CENTRAL_T1_SUBSCRIBER_RANGE_{fromRow}_{toRow}.pdf");

            progress?.Invoke(85, "Exporting PDF...");

            rpt.PrintOptions.NoPrinter = true;
            rpt.ExportToDisk(ExportFormatType.PortableDocFormat, fileName);
            rpt.Close();
            fileName = OutputFolderHelper.RoutePdfByPageCount(fileName);
CompletedPranArchiver.ArchiveCompletedPrans(importId, prans, useProtean: true, logTag: LogTag);

            control?.ThrowIfCanceled();

            progress?.Invoke(100, $"Completed: {fileName}");
            LogInfo($"GenerateRangeSinglePdf completed. File='{fileName}'.");
        }

        private static string CreateRangeTempFolder(string outputFolder, int fromRow, int toRow)
        {
            var tempFolder = Path.Combine(
                outputFolder,
                $"_tmp_CENTRAL_T1_RANGE_{fromRow}_{toRow}_{DateTime.Now:yyyyMMddHHmmssfff}");
            Directory.CreateDirectory(tempFolder);
            return tempFolder;
        }

        private static string CreateBatchTempFolder(string outputFolder, long importId, int batchNumber)
        {
            var tempFolder = Path.Combine(
                outputFolder,
                $"_tmp_CENTRAL_T1_BATCH_{importId}_{batchNumber}_{DateTime.Now:yyyyMMddHHmmssfff}");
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
            var batches = new List<BatchRange>();
            var eligiblePrans = GetEligiblePrans(importId);
            var totalRecords = eligiblePrans.Count;

            for (var index = 0; index < eligiblePrans.Count; index += batchSize)
            {
                var pranList = eligiblePrans.Skip(index).Take(batchSize).ToList();
                if (pranList.Count == 0)
                    continue;

                batches.Add(new BatchRange
                {
                    StartPran = pranList.First(),
                    EndPran = pranList.Last()
                });
            }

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

        private static void BindReportTables(ReportDocument rpt, SystemDataSet ds)
        {
            rpt.SetDataSource(ds);
            rpt.Refresh();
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

        private static string ResolveReportPath() =>
            CrystalReportPathHelper.Resolve("crCGS.rpt");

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
            var resolvedProcedure = ResolveProcedureName(cn, "usp_HasStateT1SubscriberPran", required: false);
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
            using var cn = Db.OpenProtean();
            var resolvedCountProcedure = ResolveProcedureName(cn, "usp_GetStateT1SubscriberCount", required: false);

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
            var resolvedCountProcedure = ResolveProcedureName(cn, "usp_GetStateT1SubscriberCount", required: false);
            var resolvedBatchProcedure = ResolveProcedureName(cn, "usp_GetStateT1SubscriberBatch", required: false);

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
            var list = new List<long>();

            using var cn = Db.OpenProtean();
            resolvedProcedure ??= ResolveProcedureName(cn, "usp_GetStateT1SubscriberBatch", required: true);

            using var cmd = new SqlCommand(resolvedProcedure, cn);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.Add("@ImportId", SqlDbType.BigInt).Value = importId;
            cmd.Parameters.Add("@StartRow", SqlDbType.Int).Value = startRow;
            cmd.Parameters.Add("@BatchSize", SqlDbType.Int).Value = batchSize;
            cmd.CommandTimeout = 1800;

            using var rdr = cmd.ExecuteReader();
            while (rdr.Read())
            {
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

            using var cn = Db.OpenProtean();
            var resolvedCountProcedure = ResolveProcedureName(cn, "usp_GetStateT1SubscriberCount", required: false);
            var resolvedBatchProcedure = ResolveProcedureName(cn, "usp_GetStateT1SubscriberBatch", required: false);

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
                        $"StartRow={startRow}, BatchSize={batchSize}. Falling back to direct batching.");
                    batches.Clear();
                    totalRecords = GetTier1PranCount(importId);
                    return false;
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
            var resolvedProcedure = ResolveProcedureName(cn, "usp_FindStateT1SubscriberImportByPran", required: false);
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

            Fill(ds, cn, "SP_T1_SUBSCRIBER_REPORT", "ReportQuery", importId, pran, null, null, required: false);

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
SELECT DISTINCT TRY_CAST(PRAN AS bigint) AS PRAN
FROM dbo.PRAN_MASTER
WHERE ImportId = @ImportId
  AND TRY_CAST(PRAN AS bigint) IS NOT NULL
  AND NULLIF(LTRIM(RTRIM(ISNULL(TIER1_STATUS, ''))), '') IS NOT NULL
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
            var list = new List<long>();

            using var cn = Db.OpenProtean();
            using var cmd = new SqlCommand(@"
SELECT DISTINCT TRY_CAST(PRAN AS bigint) AS PRAN
FROM dbo.PRAN_MASTER
WHERE ImportId = @ImportId
  AND TRY_CAST(PRAN AS bigint) IS NOT NULL
  AND NULLIF(LTRIM(RTRIM(ISNULL(TIER1_STATUS, ''))), '') IS NOT NULL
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
            using var cn = Db.OpenProtean();
            using var cmd = new SqlCommand(@"
SELECT COUNT(DISTINCT TRY_CAST(PRAN AS bigint))
FROM dbo.PRAN_MASTER
WHERE ImportId = @ImportId
  AND TRY_CAST(PRAN AS bigint) IS NOT NULL
  AND NULLIF(LTRIM(RTRIM(ISNULL(TIER1_STATUS, ''))), '') IS NOT NULL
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
            long? endPran)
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
                    return candidate;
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
            LogHelper.LogInfoToFile(LogFileName, LogTag, message);
        }

        private static void LogWarning(string message)
        {
            LogHelper.LogWarningToFile(LogFileName, LogTag, message);
        }

    }
}







