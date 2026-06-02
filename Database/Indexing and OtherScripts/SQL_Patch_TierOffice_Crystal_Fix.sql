/*
  Fix: Tier 1 Crystal block showing Tier 2 DDO/PAO (e.g. eNPS on T1 section)

  Root cause in NSDLProteanSG universe views:
    COALESCE(t1.DDO, t2.DDO) on vw_State_T2NonSubscriberUniverse anchors t1=T2,
    so [DDO Reg No] was the T2 office for BOTH Crystal T1 and T2 rows.

  Run on Protean DB (order):
    1) SQL_Patch_PRAN_MASTER_TierType.sql  (pivot view + two PRAN_MASTER rows per PRAN)
    2) This file is optional if you deploy views from updated NSDLProteanSG.sql
    3) SQL_Patch_SP_T2_NON_SUBSCRIBER_REPORT_RowWindow.sql
    4) SQL_Patch_SP_T2_SUBSCRIBER_REPORT_RowWindow.sql
    5) SQL_Patch_SP_T2_SCHEME_REPORT_RowWindow.sql
    (or run SQL_Patch_T2_Report_TierOffice_DeployOrder.sql for the checklist)

  Verify data:
    SELECT PRAN, TIER_TYPE, DDO_REG_NO, PAO_NAME
    FROM dbo.PRAN_MASTER
    WHERE ImportId = @ImportId AND PRAN = @TestPran;
    -- Expect two rows: T1 = treasury, T2 = eNPS (example)
*/
SET NOCOUNT ON;
PRINT N'Deploy SQL_Patch_SP_T2_NON_SUBSCRIBER_REPORT_RowWindow.sql (uses vw_State_PranMaster_TierOfficePivot).';
PRINT N'Redeploy vw_State_T2/T1 *Universe from NSDLProteanSG.sql if views still use COALESCE office columns only.';
GO
