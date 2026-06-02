/*
  Fix row-window (@StartRow/@EndRow) blocks where SId omitted tier suffix but SId_STR included it.
  Crystal subIIISummary links ReportQuery.SId_STR = SummaryQuery.SId_STR and T_STR; mismatched SId
  breaks scheme subreports that still link on SId.

  Deploy on Protean DB — re-run ALTER for:
    SP_SUMMARY_QUERYT2_NON   (pagination SELECT)
    SP_SUMMARY_QUERYT2_SCHEME (pagination SELECT)

  Change pagination AS SId from:
    CONCAT(..., CAST(s.Id AS nvarchar(20)))
  to:
    CONCAT(..., CAST(s.Id AS nvarchar(20)), s.DATA_TIER)

  Full definitions are in script.sql (May 2026).
*/
PRINT 'Apply SP_SUMMARY_QUERYT2_NON and SP_SUMMARY_QUERYT2_SCHEME pagination SId fix from script.sql.';
GO
