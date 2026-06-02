/*
  RESTORE SP_T2_* report procedures (required by State/Central Tier 2 PDF generation)

  The C# services still execute:
    SP_T2_NON_SUBSCRIBER_REPORT  -> ReportQuery
    SP_T2_SUBSCRIBER_REPORT      -> ReportQuery
    SP_T2_SCHEME_REPORT          -> ReportQuery

  SQL_Patch_PRAN_MASTER_TierType.sql does NOT create or drop these procedures.

  If you see "stored procedure doesn't exist", run the patches below on your Protean DB
  (change USE database name if needed).
*/
SET NOCOUNT ON;
GO

PRINT N'Run SQL_Patch_SP_T2_NON_SUBSCRIBER_REPORT_RowWindow.sql (CREATE OR ALTER).';
PRINT N'Run SQL_Patch_SP_T2_SUBSCRIBER_REPORT_RowWindow.sql (CREATE OR ALTER).';
PRINT N'Run SQL_Patch_SP_T2_SCHEME_REPORT_RowWindow.sql (CREATE OR ALTER).';
PRINT N'See SQL_Patch_T2_Report_TierOffice_DeployOrder.sql for full ordered checklist.';
GO
