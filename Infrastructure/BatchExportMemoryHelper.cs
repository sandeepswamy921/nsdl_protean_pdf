using System;
using System.Data;
using System.Runtime;
using System.Threading;

namespace NSDL_Protean_DNF.Infrastructure
{
    using SystemDataSet = global::System.Data.DataSet;

    /// <summary>
    /// Post-batch memory hygiene for Tier-1 and Tier-2 PDF export runs.
    /// </summary>
    internal static class BatchExportMemoryHelper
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
