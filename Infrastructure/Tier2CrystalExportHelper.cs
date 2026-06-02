using System;

namespace NSDL_Protean_DNF.Infrastructure
{
    /// <summary>
    /// Shared Crystal PDF parallelism caps for Tier-2 batch export (aligned with Tier-1 non-subscriber tuning).
    /// </summary>
    public static class Tier2CrystalExportHelper
    {
        private const int SmallPdfBatchMemoryRiskRowThreshold = 100;
        private const int MediumPdfBatchMemoryRiskRowThreshold = 250;
        private const int LargePdfBatchMemoryRiskRowThreshold = 500;
        private const int DefaultAbsoluteMaxCrystalPdfExporters = 24;
        private const int EnvCrystalExporterHardCeiling = 48;

        private static readonly Lazy<int> AbsoluteMaxCrystalPdfExportersLazy =
            new Lazy<int>(ResolveAbsoluteMaxCrystalPdfExporters);

        /// <summary>
        /// Upper bound for parallel Tier-2 Crystal PDF exporters.
        /// Optional override: environment variable <c>NSDL_TIER2_MAX_CRYSTAL_EXPORTERS</c> (1–48).
        /// </summary>
        internal static int AbsoluteMaxCrystalPdfExporters => AbsoluteMaxCrystalPdfExportersLazy.Value;

        private static int LargePdfBatchMaxParallelCrystalExporters =>
            Math.Min(4, AbsoluteMaxCrystalPdfExporters);

        private static int MediumPdfBatchMaxParallelCrystalExporters =>
            Math.Min(3, AbsoluteMaxCrystalPdfExporters);

        private static int SmallPdfBatchMaxParallelCrystalExporters =>
            Math.Min(2, AbsoluteMaxCrystalPdfExporters);

        private static int ResolveAbsoluteMaxCrystalPdfExporters()
        {
            try
            {
                var s = Environment.GetEnvironmentVariable("NSDL_TIER2_MAX_CRYSTAL_EXPORTERS");
                if (!string.IsNullOrWhiteSpace(s) &&
                    int.TryParse(s.Trim(), out var v) &&
                    v >= 1)
                    return Math.Min(EnvCrystalExporterHardCeiling, v);
            }
            catch
            {
                // ignored; fall back to default
            }

            return DefaultAbsoluteMaxCrystalPdfExporters;
        }

        public static int ResolveParallelPdfExporterCap(int requestedUiWorkerCount, int effectiveBatchSize = 0)
        {
            var requested = Math.Max(1, requestedUiWorkerCount);
            var logical = Math.Max(1, Environment.ProcessorCount);
            var absMax = AbsoluteMaxCrystalPdfExporters;

            if (effectiveBatchSize >= LargePdfBatchMemoryRiskRowThreshold)
            {
                return Math.Min(LargePdfBatchMaxParallelCrystalExporters, requested);
            }

            if (effectiveBatchSize >= MediumPdfBatchMemoryRiskRowThreshold)
            {
                return Math.Min(MediumPdfBatchMaxParallelCrystalExporters, requested);
            }

            if (effectiveBatchSize > 0 && effectiveBatchSize <= SmallPdfBatchMemoryRiskRowThreshold)
            {
                return Math.Min(SmallPdfBatchMaxParallelCrystalExporters, requested);
            }

            var smallBatch = effectiveBatchSize > 0 && effectiveBatchSize <= MediumPdfBatchMemoryRiskRowThreshold;
            var cpuNumerator = smallBatch ? 4 : 3;
            var fromCpu = Math.Max(4, (logical * cpuNumerator + 3) / 4);
            const int softCap = 24;
            var cap = smallBatch ? Math.Min(absMax, softCap) : Math.Min(absMax, softCap + 6);
            var boosted = Math.Max(requested, Math.Min(cap, fromCpu));
            return Math.Min(absMax, boosted);
        }
    }
}
