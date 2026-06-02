using System;
using System.Data;
using System.Runtime;

namespace NSDL_Protean_DNF.Infrastructure
{
    /// <summary>
    /// Central-scheme Crystal template (crSGSS, State Tier 1) retains very large native heaps.
    /// Memory-safe disposal and report reload apply only to batches that use crSGSS;
    /// state-template batches (crSGS) keep the normal parallel pipeline. Tier 2 now follows the same
    /// template selection model (crT2SGS vs crT2SSGS) via TransactionQuery detection.
    /// </summary>
    internal static class CrystalCentralTemplateMemoryHelper
    {
        public const int MaxParallelCrystalExporters = 1;
        public const int MaxPreparedDatasetQueueSlots = 1;
        public const int MaxSqlDatasetBuilders = 1;

        [ThreadStatic]
        private static int _strictMemoryScopeDepth;

        public static bool IsHighMemoryCentralTemplate(global::System.Data.DataSet dataSet) =>
            dataSet != null && StateTier1CrystalReportPathHelper.UsesCentralSchemeReport(dataSet);

        /// <summary>True while loading/exporting a central-template batch under memory-safe rules.</summary>
        public static bool IsStrictMemoryModeActive => _strictMemoryScopeDepth > 0;

        public static StrictCentralMemoryScope EnterStrictMemoryScope() => new StrictCentralMemoryScope();

        public static void ApplyStrictPipelineLimits(
            ref int crystalExportWorkers,
            ref int queueCapacity,
            ref int sqlWorkers)
        {
            crystalExportWorkers = ClampParallelCrystalExporters(crystalExportWorkers);
            queueCapacity = ClampPreparedDatasetQueueCapacity(queueCapacity);
            sqlWorkers = Math.Max(1, Math.Min(sqlWorkers, MaxSqlDatasetBuilders));
        }

        public static int ClampParallelCrystalExporters(int requestedCap) =>
            Math.Max(1, Math.Min(requestedCap, MaxParallelCrystalExporters));

        public static int ClampPreparedDatasetQueueCapacity(int requestedCapacity) =>
            Math.Max(1, Math.Min(requestedCapacity, MaxPreparedDatasetQueueSlots));

        public static int ClampSqlParallelism(int requestedParallelism) =>
            IsStrictMemoryModeActive
                ? 1
                : Math.Max(1, requestedParallelism);

        public static void DisposeExportDataSet(global::System.Data.DataSet dataSet)
        {
            if (dataSet == null)
                return;

            try
            {
                foreach (DataTable table in dataSet.Tables)
                    table?.Clear();
            }
            catch
            {
            }

            try
            {
                dataSet.Dispose();
            }
            catch
            {
            }
        }

        /// <summary>
        /// Faster post-export cleanup for crSGSS only (avoids full LOH compaction).
        /// </summary>
        public static void TryReleaseProcessMemoryAfterCentralExport()
        {
            GC.Collect(1, GCCollectionMode.Optimized, false);
            GC.WaitForPendingFinalizers();
            GC.Collect(1, GCCollectionMode.Optimized, false);
        }

        public static void TryReleaseProcessMemory()
        {
            try
            {
                GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
            }
            catch
            {
            }

            GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, true, true);
            GC.WaitForPendingFinalizers();
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, true, true);
        }

        internal sealed class StrictCentralMemoryScope : IDisposable
        {
            private bool _disposed;

            public StrictCentralMemoryScope()
            {
                _strictMemoryScopeDepth++;
            }

            public void Dispose()
            {
                if (_disposed)
                    return;

                _disposed = true;
                if (_strictMemoryScopeDepth > 0)
                    _strictMemoryScopeDepth--;
            }
        }
    }
}
