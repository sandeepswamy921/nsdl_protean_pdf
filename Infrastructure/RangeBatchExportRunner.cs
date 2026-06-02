using System;

namespace NSDL_Protean_DNF.Infrastructure
{
    public static class RangeBatchExportRunner
    {
        public static void Run(
            int fromRow,
            int toRow,
            int batchSize,
            Action<int, int, Action<int, string>> exportChunk,
            Action<int, string> progress,
            GenerationControl control = null)
        {
            if (fromRow <= 0)
                throw new ArgumentOutOfRangeException(nameof(fromRow));
            if (toRow < fromRow)
                throw new ArgumentOutOfRangeException(nameof(toRow));
            if (exportChunk == null)
                throw new ArgumentNullException(nameof(exportChunk));

            // Always send the full selected range to SQL first.
            // Any internal batching/worker fan-out must happen after this fetch path.
            control?.WaitIfPaused();
            control?.ThrowIfCanceled();
            progress?.Invoke(1, $"Loading full range rows {fromRow}-{toRow}...");

            exportChunk(
                fromRow,
                toRow,
                (chunkPercent, message) =>
                {
                    control?.WaitIfPaused();
                    control?.ThrowIfCanceled();
                    var overallPercent = Math.Max(1, Math.Min(99, chunkPercent));
                    progress?.Invoke(overallPercent, message ?? $"Processing rows {fromRow}-{toRow}...");
                });

            control?.ThrowIfCanceled();
            progress?.Invoke(100, $"Range export completed for rows {fromRow}-{toRow}.");
        }
    }
}
