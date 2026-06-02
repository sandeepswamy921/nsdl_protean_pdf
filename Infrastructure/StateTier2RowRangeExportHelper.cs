using CrystalDecisions.CrystalReports.Engine;
using NSDL_Protean_DNF.Services;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime;

namespace NSDL_Protean_DNF.Infrastructure
{
    using SystemDataSet = global::System.Data.DataSet;

    /// <summary>
    /// Chunked, pipelined Tier-2 row-range export (aligned with State Tier-1 multi-batch / row-range style).
    /// </summary>
    internal static class StateTier2RowRangeExportHelper
    {
        internal sealed class Request
        {
            public long ImportId { get; set; }
            public string OutputFolder { get; set; }
            public string CategoryToken { get; set; }
            public string ExportContextLabel { get; set; }
            public int FromRow { get; set; }
            public int ToRow { get; set; }
            public int ChunkSize { get; set; }
            public int StartChunkIndex { get; set; }
            public int WorkerCount { get; set; }
            public int MaxCrystalPdfExporters { get; set; }
            public GenerationControl Control { get; set; }
            public Action<int, string> Progress { get; set; }
            public Action<int> OnChunkCompleted { get; set; }
            public Action<string> LogInfo { get; set; }
            public Action<string> LogWarning { get; set; }
            public Func<long, int, int, IReadOnlyCollection<long>> GetPransInRange { get; set; }
            public Func<long, IReadOnlyCollection<long>, int?, int?, SystemDataSet> BuildDataset { get; set; }
            public Action<SystemDataSet, long, int, int> EnsureReportQuery { get; set; }
            public Func<SystemDataSet, string> ResolveReportPath { get; set; }
            public Action<ReportDocument, SystemDataSet> BindReport { get; set; }
            public Action<long, IReadOnlyCollection<long>> ArchivePrans { get; set; }
        }

        internal static void Run(Request request)
        {
            if (request == null)
                throw new ArgumentNullException(nameof(request));

            if (request.FromRow <= 0 || request.ToRow < request.FromRow)
                throw new ArgumentOutOfRangeException(nameof(request.FromRow), "Invalid row range.");

            var outputFolder = RunOutputFolderHelper.ResolvePerImportSubfolder(
                request.OutputFolder,
                request.ImportId,
                useProtean: true);
            Directory.CreateDirectory(outputFolder);

            var effectiveChunkSize = Math.Max(1, request.ChunkSize);
            if (effectiveChunkSize > 250)
            {
                request.LogWarning?.Invoke(
                    "Range chunk size > 250 may cause Crystal memory pressure or abrupt process exit on Tier-2. " +
                    "Prefer 50–100 PRANs per PDF for stable runs.");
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
                }

                request.Progress?.Invoke(2, "Preparing row-range chunks (parallel SQL + Crystal pipeline)...");
                request.LogInfo?.Invoke(
                    $"Tier-2 row range: ImportId={request.ImportId}, Rows={request.FromRow}-{request.ToRow}, " +
                    $"ChunkSize={effectiveChunkSize}, StartChunk={request.StartChunkIndex}.");

                CrystalRuntimeHelper.EnsureRuntimeAvailable();
                OutputFolderHelper.PrepareCrystalTemp();

                var chunks = new List<(int Index, int From, int To)>();
                var idx = 0;
                for (var start = request.FromRow; start <= request.ToRow; start += effectiveChunkSize)
                {
                    var end = Math.Min(start + effectiveChunkSize - 1, request.ToRow);
                    chunks.Add((idx, start, end));
                    idx++;
                }

                var totalChunks = chunks.Count;
                var candidateItems = chunks.Where(c => c.Index >= request.StartChunkIndex).ToList();
                var completedIndexes = new HashSet<int>();
                var workChunks = new List<(int Index, int From, int To)>();
                foreach (var item in candidateItems)
                {
                    if (Tier2RangeExistingOutputHelper.TryFindExisting(
                            outputFolder,
                            request.ImportId,
                            item.From,
                            item.To,
                            request.CategoryToken,
                            out var existingFile))
                    {
                        completedIndexes.Add(item.Index);
                        request.LogInfo?.Invoke(
                            $"Range chunk skipped (already exported). Chunk={item.Index + 1}/{totalChunks}, " +
                            $"Rows={item.From}-{item.To}, File='{existingFile}'.");
                        continue;
                    }

                    workChunks.Add(item);
                }

                var totalToProcess = workChunks.Count;
                if (completedIndexes.Count > 0)
                {
                    request.Progress?.Invoke(
                        8,
                        $"Found {completedIndexes.Count} already exported chunk(s). Processing remaining {totalToProcess}.");
                }

                if (totalToProcess == 0)
                {
                    var resumePointer = request.StartChunkIndex;
                    while (resumePointer < totalChunks && completedIndexes.Contains(resumePointer))
                        resumePointer++;

                    request.OnChunkCompleted?.Invoke(Math.Min(resumePointer, totalChunks));
                    request.Progress?.Invoke(100, "All row-range chunks are already exported.");
                    return;
                }

                var requestedWorkerCount = Math.Max(1, request.WorkerCount > 0 ? request.WorkerCount : 3);
                var chunkMap = workChunks.ToDictionary(c => c.Index, c => c);
                var pipelineItems = workChunks
                    .Select(c => (Index: c.Index, Batch: new BatchRange { StartPran = 0, EndPran = 0 }, Prans: (IReadOnlyCollection<long>)Array.Empty<long>()))
                    .ToList();

                StateTier2ReliableBatchExport.PreparedBatch BuildPreparedBatch(
                    (int Index, BatchRange Batch, IReadOnlyCollection<long> Prans) item)
                {
                    request.Control?.WaitIfPaused();
                    request.Control?.ThrowIfCanceled();

                    if (!chunkMap.TryGetValue(item.Index, out var chunk))
                        throw new InvalidOperationException($"Missing row-range chunk metadata for index {item.Index}.");

                    var chunkNumber = item.Index + 1;
                    var rowCount = chunk.To - chunk.From + 1;
                    request.Progress?.Invoke(
                        Math.Max(5, ((chunkNumber - 1) * 100) / Math.Max(1, totalChunks)),
                        $"Loading dataset for chunk {chunkNumber}/{totalChunks} (rows {chunk.From}-{chunk.To})...");

                    var prans = request.GetPransInRange(request.ImportId, chunk.From, rowCount);
                    if (prans == null || prans.Count == 0)
                    {
                        throw new InvalidOperationException(
                            $"No eligible PRANs for row range chunk {chunkNumber} (rows {chunk.From}-{chunk.To}).");
                    }

                    var loadSw = Stopwatch.StartNew();
                    var ds = request.BuildDataset(request.ImportId, prans, chunk.From, chunk.To);
                    request.EnsureReportQuery?.Invoke(ds, request.ImportId, chunk.From, chunk.To);
                    loadSw.Stop();
                    request.LogInfo?.Invoke(
                        $"Row-range SQL load completed. Chunk={chunkNumber}, Rows={chunk.From}-{chunk.To}, " +
                        $"Prans={prans.Count}, ReportQueryRows={ds.Tables["ReportQuery"]?.Rows.Count ?? 0}, " +
                        $"ElapsedMs={loadSw.ElapsedMilliseconds}.");

                    return new StateTier2ReliableBatchExport.PreparedBatch
                    {
                        Index = item.Index,
                        BatchNumber = chunkNumber,
                        SelectedPrans = prans,
                        DataSet = ds
                    };
                }

                void ExportPreparedBatch(
                    StateTier2ReliableBatchExport.PreparedBatch prepared,
                    Action<int, int> markCompleted)
                {
                    request.Control?.WaitIfPaused();
                    request.Control?.ThrowIfCanceled();

                    if (!chunkMap.TryGetValue(prepared.Index, out var chunk))
                        throw new InvalidOperationException($"Missing row-range chunk metadata for index {prepared.Index}.");

                    var chunkNumber = prepared.BatchNumber;
                    request.Progress?.Invoke(
                        Math.Min(95, Math.Max(6, ((chunkNumber - 1) * 100) / Math.Max(1, totalChunks) + 1)),
                        $"Chunk {chunkNumber}/{totalChunks}: exporting PDF (rows {chunk.From}-{chunk.To})...");

                    var reportPath = request.ResolveReportPath(prepared.DataSet);
                    var stem = BatchOutputFileNameHelper.BuildFileStem(
                        request.ImportId,
                        useProtean: true,
                        categoryToken: request.CategoryToken);
                    var fileName = Path.Combine(outputFolder, $"{stem}_RANGE_{chunk.From}_{chunk.To}.pdf");
                    fileName = CrystalStaPdfExportHelper.ExportRangeReportToPdf(
                        reportPath,
                        prepared.DataSet,
                        fileName,
                        $"{request.ExportContextLabel} rows {chunk.From}-{chunk.To}",
                        request.BindReport);
                    fileName = OutputFolderHelper.RoutePdfByPageCount(fileName);
                    request.ArchivePrans?.Invoke(request.ImportId, prepared.SelectedPrans);
                    request.LogInfo?.Invoke(
                        $"Row-range chunk export completed. Chunk={chunkNumber}, Rows={chunk.From}-{chunk.To}, File='{fileName}'.");
                    markCompleted(prepared.Index, chunkNumber);
                }

                StateTier2ReliableBatchExport.Run(
                    pipelineItems,
                    requestedWorkerCount,
                    effectiveChunkSize,
                    totalChunks,
                    request.StartChunkIndex,
                    request.Control,
                    request.Progress,
                    request.OnChunkCompleted,
                    request.LogInfo,
                    BuildPreparedBatch,
                    ExportPreparedBatch,
                    completedIndexes);

                request.Progress?.Invoke(100, $"Row range export completed ({totalChunks} chunk(s)).");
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
    }
}
