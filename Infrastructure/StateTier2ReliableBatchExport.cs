using System;

namespace NSDL_Protean_DNF.Infrastructure
{
    /// <summary>
    /// Tier-2 alias for <see cref="ReliableBatchExport"/> (backward compatibility).
    /// </summary>
    internal static class StateTier2ReliableBatchExport
    {
        internal const int SmallBatchPrefetchThreshold = ReliableBatchExport.SmallBatchPrefetchThreshold;
        internal const int PrefetchEligibleBatchCount = ReliableBatchExport.PrefetchEligibleBatchCount;

        internal sealed class PreparedBatch : ReliableBatchExport.PreparedBatch
        {
        }

        internal static void Run(
            System.Collections.Generic.IReadOnlyList<(int Index, BatchRange Batch, System.Collections.Generic.IReadOnlyCollection<long> Prans)> workItems,
            int requestedWorkerCount,
            int effectiveBatchSize,
            int totalBatches,
            int startIndex,
            GenerationControl control,
            Action<int, string> progress,
            Action<int> onBatchCompleted,
            Action<string> logInfo,
            Func<(int Index, BatchRange Batch, System.Collections.Generic.IReadOnlyCollection<long> Prans), PreparedBatch> buildPrepared,
            Action<PreparedBatch, Action<int, int>> exportPrepared,
            System.Collections.Generic.IReadOnlyCollection<int> preCompletedBatchIndexes = null)
        {
            ReliableBatchExport.Run(
                workItems,
                requestedWorkerCount,
                effectiveBatchSize,
                totalBatches,
                startIndex,
                control,
                progress,
                onBatchCompleted,
                logInfo,
                buildPrepared,
                (prepared, markCompleted) => exportPrepared((PreparedBatch)prepared, markCompleted),
                preCompletedBatchIndexes,
                onRunFinished: StateTier2BatchSortSession.Reset);
        }
    }
}
