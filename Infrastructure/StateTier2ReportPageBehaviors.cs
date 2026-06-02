using System;
using System.Threading.Tasks;
using System.Windows;

namespace NSDL_Protean_DNF.Infrastructure
{
    internal static class StateTier2ReportPageBehaviors
    {
        public static bool EnsureEligiblePransForImport(
            int eligibleCount,
            long importId,
            Tier2ExportReportType reportType,
            Window owner,
            Tier2ExportAudience audience = Tier2ExportAudience.State)
        {
            if (eligibleCount > 0)
                return true;

            StateReportExportPageSupport.ShowNoEligibleTier2Prans(
                owner,
                Tier2ExportMessages.NoEligiblePransForBatch(audience, reportType, importId));
            return false;
        }

        public static async Task<bool> EnsureEligiblePransForImportAsync(
            Func<long, int> countEligible,
            long importId,
            Tier2ExportReportType reportType,
            Window owner,
            Tier2ExportAudience audience = Tier2ExportAudience.State)
        {
            var count = await Task.Run(() => countEligible(importId)).ConfigureAwait(true);
            return EnsureEligiblePransForImport(count, importId, reportType, owner, audience);
        }
    }
}
