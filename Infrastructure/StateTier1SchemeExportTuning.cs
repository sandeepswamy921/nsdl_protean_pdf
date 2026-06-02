using System;
using System.Data;

namespace NSDL_Protean_DNF.Infrastructure
{
    /// <summary>
    /// Balanced Tier-1 Scheme batch export: faster than always reloading Crystal, lighter than the
    /// Non-Subscriber fast pipeline (no parallel SQL stampede, no multi-exporter overload).
    /// </summary>
    internal static class StateTier1SchemeExportTuning
    {
        /// <summary>Above this PDF batch size, use conservative (fresh report, full refresh) export.</summary>
        public const int BatchSizeSoftLimit = 300;

        /// <summary>Above this ReportQuery row count in a loaded DataSet, disable Crystal report reuse.</summary>
        public const int ReportQueryRowsSoftLimit = 400;

        /// <summary>Above this TransactionQuery row count, disable Crystal report reuse.</summary>
        public const int TransactionQueryRowsSoftLimit = 2000;

        /// <summary>Max prepared-batch queue when under soft limits (still capped by global Crystal=1).</summary>
        public const int MaxPreparedQueueDepthBalanced = 2;

        public const int MaxPreparedQueueDepthConservative = 1;

        public static bool IsConservativeExport(global::System.Data.DataSet dataSet, int effectiveBatchSize)
        {
            if (dataSet == null)
                return true;

            if (CrystalCentralTemplateMemoryHelper.IsHighMemoryCentralTemplate(dataSet))
                return true;

            if (effectiveBatchSize >= BatchSizeSoftLimit)
                return true;

            var reportRows = GetTableRowCount(dataSet, "ReportQuery");
            var transactionRows = GetTableRowCount(dataSet, "TransactionQuery");
            return reportRows > ReportQueryRowsSoftLimit || transactionRows > TransactionQueryRowsSoftLimit;
        }

        /// <summary>
        /// crSGS batches under soft limits may reuse the loaded ReportDocument on the STA exporter thread.
        /// crSGSS always returns false.
        /// </summary>
        public static bool AllowCrystalReportReuse(global::System.Data.DataSet dataSet, int effectiveBatchSize) =>
            !IsConservativeExport(dataSet, effectiveBatchSize);

        /// <summary>
        /// Skip <see cref="CrystalDecisions.CrystalReports.Engine.ReportDocument.Refresh"/> only when reusing
        /// a state-template report that is still within soft limits (saves bind time, lower risk than Non-Sub fast path).
        /// </summary>
        public static bool AllowSkipRefreshOnRebind(
            global::System.Data.DataSet dataSet,
            int effectiveBatchSize,
            bool reusingLoadedReport) =>
            reusingLoadedReport && AllowCrystalReportReuse(dataSet, effectiveBatchSize);

        public static int ClampPreparedQueueDepth(int requestedCapacity, int effectiveBatchSize, Action<string> logInfo = null)
        {
            var cap = effectiveBatchSize >= BatchSizeSoftLimit
                ? MaxPreparedQueueDepthConservative
                : MaxPreparedQueueDepthBalanced;

            var clamped = Math.Max(1, Math.Min(requestedCapacity, cap));
            if (clamped < requestedCapacity)
            {
                logInfo?.Invoke(
                    $"Scheme balanced export: prepared-batch queue {requestedCapacity} → {clamped} " +
                    $"(BatchSize={effectiveBatchSize}, softLimit={BatchSizeSoftLimit}).");
            }

            return clamped;
        }

        private static int GetTableRowCount(global::System.Data.DataSet dataSet, string tableName)
        {
            if (dataSet == null || !dataSet.Tables.Contains(tableName))
                return 0;

            var table = dataSet.Tables[tableName];
            if (table == null)
                return 0;

            var count = 0;
            foreach (DataRow row in table.Rows)
            {
                if (row.RowState != DataRowState.Deleted)
                    count++;
            }

            return count;
        }
    }
}
