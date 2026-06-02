using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace NSDL_Protean_DNF.Infrastructure
{
    /// <summary>
    /// Emits/consumes a short calibration marker so multi-worker progress bars use correct denominators after some
    /// batches are skipped due to existing output (must align with <see cref="ParallelBatchWorkerProgressVisualizer"/> lane math).
    /// </summary>
    public static class Tier2LaneProgressSignals
    {
        private static readonly Regex LaneTotalsRegex = new Regex(
            @"\[Tier2LaneTotals\s+workers=(?<workers>\d+)\s+totalBatches=(?<tb>\d+)\s+modulo=(?<mod>[01])\s+counts=(?<counts>[0-9,\s]+)\]",
            RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        public static bool TryParseLaneTotalsMessage(
            string message,
            out int declaredTotalBatches,
            out int[] parsedTotals)
        {
            declaredTotalBatches = 0;
            parsedTotals = null;
            if (string.IsNullOrWhiteSpace(message))
                return false;

            var match = LaneTotalsRegex.Match(message);
            if (!match.Success)
                return false;

            if (!int.TryParse(match.Groups["workers"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var workers) ||
                workers <= 0)
                return false;

            if (!int.TryParse(match.Groups["tb"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var tb) || tb < 0)
                return false;

            declaredTotalBatches = tb;

            var parts = match.Groups["counts"].Value.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            parsedTotals = new int[workers];
            for (var i = 0; i < workers; i++)
            {
                if (i < parts.Length &&
                    int.TryParse(parts[i].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v))
                    parsedTotals[i] = Math.Max(0, v);
            }

            return true;
        }

        public static void EmitLaneTotalsTelemetry(
            Action<int, string> progress,
            int totalBatches,
            IReadOnlyList<int> executingBatchNumbers,
            int requestedWorkerCount,
            bool useModuloBatchLanesForUiTotals)
        {
            if (progress == null || executingBatchNumbers == null || executingBatchNumbers.Count == 0)
                return;

            var workerCount = Math.Max(1, requestedWorkerCount);
            var totals = new int[workerCount];
            foreach (var batchNumber in executingBatchNumbers.Where(n => n > 0))
            {
                var worker = ResolveWorkerLane(batchNumber, totalBatches, workerCount, useModuloBatchLanesForUiTotals);
                var ix = worker - 1;
                if (ix >= 0 && ix < totals.Length)
                    totals[ix]++;
            }

            var line =
                $"[Tier2LaneTotals workers={workerCount} totalBatches={Math.Max(0, totalBatches)} " +
                $"modulo={(useModuloBatchLanesForUiTotals ? 1 : 0)} counts={string.Join(",", totals)}] " +
                "Calibrating per-lane totals for Tier-2 batch export.";
            progress(8, line);
        }

        private static int ResolveWorkerLane(int batchNumber, int totalBatches, int workerCount, bool useModuloLanes)
        {
            workerCount = Math.Max(1, workerCount);
            if (batchNumber <= 0)
                return 1;

            if (useModuloLanes)
                return ((batchNumber - 1) % workerCount) + 1;

            if (totalBatches > 0 && workerCount > 0)
            {
                if (totalBatches <= workerCount)
                    return batchNumber <= totalBatches ? batchNumber : workerCount;

                for (var w = 1; w <= workerCount; w++)
                {
                    var lo = (w - 1) * totalBatches / workerCount + 1;
                    var hi = w * totalBatches / workerCount;
                    if (w == workerCount)
                        hi = totalBatches;
                    if (batchNumber >= lo && batchNumber <= hi)
                        return w;
                }
            }

            return ((batchNumber - 1) % workerCount) + 1;
        }
    }
}
