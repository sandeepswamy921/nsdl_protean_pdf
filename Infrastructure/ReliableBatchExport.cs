using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace NSDL_Protean_DNF.Infrastructure
{
    /// <summary>
    /// Shared batch PDF export: load one batch, export PDF, repeat (with optional SQL prefetch).
    /// Used by State Tier-1 and Tier-2 for stable, steady export progress.
    /// </summary>
    internal static class ReliableBatchExport
    {
        internal const int SmallBatchPrefetchThreshold = 100;
        internal const int PrefetchEligibleBatchCount = 2;

        internal class PreparedBatch
        {
            public int Index { get; set; }
            public int BatchNumber { get; set; }
            public IReadOnlyCollection<long> SelectedPrans { get; set; }
            public global::System.Data.DataSet DataSet { get; set; }
        }

        internal static void Run(
            IReadOnlyList<(int Index, BatchRange Batch, IReadOnlyCollection<long> Prans)> workItems,
            int requestedWorkerCount,
            int effectiveBatchSize,
            int totalBatches,
            int startIndex,
            GenerationControl control,
            Action<int, string> progress,
            Action<int> onBatchCompleted,
            Action<string> logInfo,
            Func<(int Index, BatchRange Batch, IReadOnlyCollection<long> Prans), PreparedBatch> buildPrepared,
            Action<PreparedBatch, Action<int, int>> exportPrepared,
            IReadOnlyCollection<int> preCompletedBatchIndexes = null,
            Action onRunFinished = null,
            bool allowSqlPrefetch = true,
            bool compactMemoryAfterBatch = true)
        {
            if (workItems == null)
                throw new ArgumentNullException(nameof(workItems));
            if (buildPrepared == null)
                throw new ArgumentNullException(nameof(buildPrepared));
            if (exportPrepared == null)
                throw new ArgumentNullException(nameof(exportPrepared));

            var ordered = workItems.OrderBy(w => w.Index).ToList();
            if (ordered.Count == 0)
                return;

            var totalToProcess = ordered.Count;
            var usePrefetchSql =
                allowSqlPrefetch
                && requestedWorkerCount >= 2
                && effectiveBatchSize > 0
                && effectiveBatchSize <= SmallBatchPrefetchThreshold
                && totalToProcess >= PrefetchEligibleBatchCount;

            logInfo?.Invoke(
                $"Reliable batch export: batches={totalToProcess}, batchSize={effectiveBatchSize}, " +
                $"prefetchNextSql={usePrefetchSql}.");

            progress?.Invoke(
                8,
                usePrefetchSql
                    ? "Starting reliable export (load → PDF per batch, next batch SQL prefetched)..."
                    : "Starting reliable export (load → PDF per batch)...");

            var completedIndexes = new HashSet<int>();
            if (preCompletedBatchIndexes != null)
            {
                foreach (var idx in preCompletedBatchIndexes)
                    completedIndexes.Add(idx);
            }

            var contiguousNextIndex = Math.Max(0, startIndex);
            while (completedIndexes.Contains(contiguousNextIndex))
                contiguousNextIndex++;

            onBatchCompleted?.Invoke(contiguousNextIndex);
            var completionSync = new object();
            var completedCount = 0;

            void MarkBatchCompleted(int completedBatchIndex, int completedBatchNumber)
            {
                Interlocked.Increment(ref completedCount);
                int nextResumeIndex;
                lock (completionSync)
                {
                    completedIndexes.Add(completedBatchIndex);
                    while (completedIndexes.Contains(contiguousNextIndex))
                        contiguousNextIndex++;
                    nextResumeIndex = contiguousNextIndex;
                }

                onBatchCompleted?.Invoke(nextResumeIndex);
                var done = Volatile.Read(ref completedCount);
                var percent = 5 + ((done * 95) / Math.Max(1, totalToProcess));
                progress?.Invoke(
                    Math.Min(100, percent),
                    $"Batch {completedBatchNumber}/{totalBatches} completed ({done}/{totalToProcess})");
            }

            Task<PreparedBatch> prefetchTask = null;
            var token = control?.Token ?? CancellationToken.None;

            try
            {
                for (var i = 0; i < ordered.Count; i++)
                {
                    control?.WaitIfPaused();
                    control?.ThrowIfCanceled();

                    PreparedBatch prepared;
                    if (prefetchTask != null)
                    {
                        prepared = prefetchTask.GetAwaiter().GetResult();
                        prefetchTask = null;
                    }
                    else
                    {
                        prepared = buildPrepared(ordered[i]);
                    }

                    if (usePrefetchSql && i + 1 < ordered.Count)
                    {
                        var nextItem = ordered[i + 1];
                        prefetchTask = Task.Run(() => buildPrepared(nextItem), token);
                    }

                    try
                    {
                        exportPrepared(prepared, MarkBatchCompleted);
                    }
                    finally
                    {
                        if (compactMemoryAfterBatch)
                        {
                            BatchExportMemoryHelper.DisposePreparedDataSet(prepared.DataSet);
                            prepared.DataSet = null;
                            BatchExportMemoryHelper.TryReleaseAfterBatchExport();
                        }
                        else
                        {
                            prepared.DataSet?.Dispose();
                            prepared.DataSet = null;
                        }
                    }
                }
            }
            finally
            {
                onRunFinished?.Invoke();
            }

            progress?.Invoke(100, $"All remaining batches completed ({totalToProcess}/{totalToProcess}).");
            logInfo?.Invoke($"Reliable batch export finished. Processed={totalToProcess}.");
        }
    }
}
