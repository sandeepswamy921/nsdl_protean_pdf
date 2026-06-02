/*
  Tier-2 State Crystal — align SId with tier-qualified SId_STR (PIN + PRAN + T1/T2).

  Crystal subIIISummary links:
    ReportQuery.T_STR     -> SummaryQuery.T_STR
    ReportQuery.SId_STR   -> SummaryQuery.SId_STR
  Group header: SummaryQuery.SId_STR

  If SId (without tier) differs from ReportQuery.SId_STR, or T_STR does not match exactly,
  the subreport filter returns zero rows and INVESTMENT SUMMARY / DETAILS stay blank.

  Affected procedures (all normal + @StartRow/@EndRow blocks):
    SP_SUMMARY_QUERYT2, SP_SUMMARY_QUERYT2_NON, SP_SUMMARY_QUERYT2_SCHEME
    SP_FIRST_SCHEMET2*, SP_SECOND_SCHEMET2*, SP_THIRD_SCHEMET2*, SP_FORTH_SCHEMET2*
    (SUBSCRIBER / _NON / _SCHEME suffixes)

  This repo’s script.sql already contains the fix. Deploy by re-running the ALTER sections
  from script.sql, or apply the same change on your database:

  Summary (6 places — pagination + normal per proc):
    AS SId  = CONCAT(..., CAST(s.Id AS nvarchar(20)), s.DATA_TIER)
    (was: CONCAT without s.DATA_TIER)

  Scheme (24 places — pagination + normal per First/Second/Third/Forth x 3 categories):
    AS SId  = CONCAT(..., CAST(s.PRAN AS nvarchar(20)), s.DATA_TIER)
    (was: CONCAT without s.DATA_TIER)

  App: Tier2CrystalReportLinkHarmonizer.Finalize also sets SId = SId_STR and copies
  ReportQuery T_STR / SId_STR onto satellites before export.

  Verify after deploy:
    EXEC SP_SUMMARY_QUERYT2 @ImportId=..., @Pran=...
    EXEC SP_T2_SUBSCRIBER_REPORT @ImportId=..., @Pran=...
    -- Same PRAN/tier: SId_STR and T_STR must match between result sets.

  Export log (look for Tier2CrystalReportLinkHarmonizer):
    Crystal subIIISummary link check: ... link-key matches=N, misses=0
*/

PRINT 'Deploy SId tier suffix from script.sql (SP_SUMMARY_QUERYT2* and SP_*_SCHEMET2*).';
GO
