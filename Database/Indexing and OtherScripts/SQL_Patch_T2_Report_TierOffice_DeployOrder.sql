/*
  Tier 2 State PDF reports — deploy order (after PRAN_MASTER import works)

  Prerequisites (once per database):
    1) SQL_Patch_PRAN_MASTER_TierType_Hotfix_Staging.sql   (if STG had TIER_TYPE)
    2) SQL_Patch_PRAN_MASTER_TierType.sql                  (TIER_TYPE rows + pivot view + index)
    3) SQL_Patch_PRAN_MASTER_TierType_Hotfix_Index.sql     (only if index creation failed earlier)

  Import:
    Select parent folder (e.g. 118_17) — app recurses TIER1/TIER2 and stamps tier from path.

  Report procedures (run all three — same tier-office fix as NON_SUBSCRIBER):
    4) SQL_Patch_SP_T2_NON_SUBSCRIBER_REPORT_RowWindow.sql
    5) SQL_Patch_SP_T2_SUBSCRIBER_REPORT_RowWindow.sql
    6) SQL_Patch_SP_T2_SCHEME_REPORT_RowWindow.sql

  Change USE [NSDLProteanSG] at top of each SP patch if your database name differs.

  Rebuild global sort indexes per import after re-import (app usually does this).

  Verify pivot for a test PRAN:
    SELECT * FROM dbo.vw_State_PranMaster_TierOfficePivot
    WHERE ImportId = @ImportId AND PRAN = @TestPran;
*/
SET NOCOUNT ON;
PRINT N'Deploy steps listed in script header — execute patches 4–6 on your Protean database.';
GO
