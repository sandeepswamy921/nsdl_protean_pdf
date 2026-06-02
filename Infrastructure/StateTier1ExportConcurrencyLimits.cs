using System;

namespace NSDL_Protean_DNF.Infrastructure
{
    /// <summary>
    /// Caps State Tier-1 batch export parallelism. Multiple concurrent Crystal <c>ExportToDisk</c> calls
    /// in one process often terminate the app with no .NET exception dialog.
    /// </summary>
    internal static class StateTier1ExportConcurrencyLimits
    {
        internal const int MaxParallelCrystalExporters = 1;
        internal const int MaxConcurrentSqlDatasetBuilds = 1;
        internal const int MaxPreparedBatchQueueDepth = 1;

        /// <summary>Load → export → next batch only (no parallel SQL prefetch).</summary>
        internal const bool DisableReliableExportSqlPrefetch = true;

        /// <summary>Reusing <see cref="CrystalDecisions.CrystalReports.Engine.ReportDocument"/> across batches often AV-crashes the process.</summary>
        internal const bool ForceFreshCrystalReportPerBatch = true;

        internal static int ClampCrystalExporters(int crystalExporters, Action<string> logInfo = null)
        {
            var value = Math.Max(1, crystalExporters);
            if (value <= MaxParallelCrystalExporters)
                return value;

            logInfo?.Invoke(
                $"Stability: limiting Crystal PDF exporters {value} → {MaxParallelCrystalExporters} " +
                "(parallel Crystal export can close the process without a warning).");
            return MaxParallelCrystalExporters;
        }

        internal static int ClampSqlWorkers(int sqlWorkers, Action<string> logInfo = null)
        {
            var value = Math.Max(1, sqlWorkers);
            if (value <= MaxConcurrentSqlDatasetBuilds)
                return value;

            logInfo?.Invoke(
                $"Stability: limiting concurrent SQL dataset builds {value} → {MaxConcurrentSqlDatasetBuilds}.");
            return MaxConcurrentSqlDatasetBuilds;
        }

        internal static int ClampQueueDepth(int queueCapacity) =>
            Math.Max(1, Math.Min(queueCapacity, MaxPreparedBatchQueueDepth));
    }
}
