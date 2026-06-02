using System;
using System.Data;
using System.Runtime;
using System.Threading;

namespace NSDL_Protean_DNF.Infrastructure
{
    using SystemDataSet = global::System.Data.DataSet;

    /// <summary>
    /// Tier-2 batch export memory hygiene — T2 DataSets are large (many SP tables per batch).
    /// </summary>
    internal static class Tier2BatchExportMemoryHelper
    {
        private static int _exportCompletionCounter;

        internal static void DisposePreparedDataSet(SystemDataSet dataSet)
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

        /// <summary>Lightweight GC every few batches to keep Crystal/native heaps stable on 500–1000 PRAN runs.</summary>
        internal static void TryReleaseAfterBatchExport()
        {
            var completed = Interlocked.Increment(ref _exportCompletionCounter);
            if (completed % 3 != 0)
                return;

            try
            {
                GC.Collect(1, GCCollectionMode.Optimized, false);
                GC.WaitForPendingFinalizers();
            }
            catch
            {
            }
        }

        internal static void EnterSustainedLowLatencyScope(out GCLatencyMode previousMode)
        {
            previousMode = GCSettings.LatencyMode;
            try
            {
                GCSettings.LatencyMode = GCLatencyMode.SustainedLowLatency;
            }
            catch
            {
            }
        }

        internal static void RestoreGcLatencyMode(GCLatencyMode previousMode)
        {
            try
            {
                GCSettings.LatencyMode = previousMode;
            }
            catch
            {
            }
        }
    }
}
