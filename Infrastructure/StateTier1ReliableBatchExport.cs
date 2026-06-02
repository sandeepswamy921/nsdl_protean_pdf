using System;

namespace NSDL_Protean_DNF.Infrastructure
{
    /// <summary>
    /// State Tier-1 batch export: strict sequential load → PDF (no parallel SQL prefetch).
    /// </summary>
    internal static class StateTier1ReliableBatchExport
    {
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
            System.Collections.Generic.IReadOnlyCollection<int> preCompletedBatchIndexes = null,
            Action onRunFinished = null)
        {
            logInfo?.Invoke(
                "State Tier-1: sequential reliable export (one batch SQL + one PDF at a time, fresh Crystal report per PDF).");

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
                onRunFinished,
                allowSqlPrefetch: !StateTier1ExportConcurrencyLimits.DisableReliableExportSqlPrefetch,
                compactMemoryAfterBatch: false);
        }
    }
}
