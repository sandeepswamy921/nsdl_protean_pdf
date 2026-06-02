using System;

namespace NSDL_Protean_DNF.Infrastructure
{
    public enum Tier2ExportAudience
    {
        State,
        Central
    }

    public enum Tier2ExportReportType
    {
        Subscriber,
        NonSubscriber,
        Scheme
    }

    public static class Tier2ExportMessages
    {
        public static string NoEligiblePransForBatch(
            Tier2ExportAudience audience,
            Tier2ExportReportType reportType,
            long importId)
        {
            var scope = audience == Tier2ExportAudience.State ? "State" : "Central";
            return
                $"No Tier-2 {ReportLabel(reportType)} records were found for {scope} in import #{importId} " +
                "(after refreshing the export sort index). Verify this import has active Tier-2 data for this report type.";
        }

        public static string NoEligiblePransInRowRange(
            Tier2ExportAudience audience,
            Tier2ExportReportType reportType,
            int fromRow,
            int toRow)
        {
            var scope = audience == Tier2ExportAudience.State ? "state" : "central";
            return
                $"No eligible PRANs found for {scope} Tier-2 {ReportLabel(reportType)} " +
                $"in row range {fromRow}–{toRow}.";
        }

        public static string NoEligiblePransForSinglePran(
            Tier2ExportAudience audience,
            Tier2ExportReportType reportType,
            long pran)
        {
            var scope = audience == Tier2ExportAudience.State ? "state" : "central";
            return
                $"PRAN {pran} was not found among eligible {scope} Tier-2 {ReportLabel(reportType)} records.";
        }

        private static string ReportLabel(Tier2ExportReportType reportType)
        {
            return reportType switch
            {
                Tier2ExportReportType.Subscriber => "subscriber",
                Tier2ExportReportType.NonSubscriber => "non-subscriber",
                Tier2ExportReportType.Scheme => "scheme",
                _ => "report"
            };
        }
    }
}
