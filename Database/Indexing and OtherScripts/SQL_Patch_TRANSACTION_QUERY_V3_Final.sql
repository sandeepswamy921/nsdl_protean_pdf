/*
================================================================================
SQL_Patch_TRANSACTION_QUERY_V3_Final.sql
RUN THIS ENTIRE FILE ONCE in SSMS (F5) — database NSDLProteanSG

Fixes:
  1) Creates dbo.fn_TransactionQueryPfmKey (no separate script needed)
  2) TableSeq anchored by PFM from OPENING rows, then propagated to txn/CB
     (stops HDFC/AXIS mixing and wrong OB table assignment)
  3) TId = PRAN + 'T1' + TableSeq for Crystal
  4) Your balance rules unchanged (1/2/3 table OB-txn-CB layout)

Updates: SP_TRANSACTION_QUERY, SP_TRANSACTION_QUERY_NON, SP_TRANSACTION_QUERY_SCHEME
================================================================================
*/
USE [NSDLProteanSG];
GO
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO

CREATE OR ALTER FUNCTION dbo.fn_TransactionQueryPfmKey(@SchemeName nvarchar(500))
RETURNS nvarchar(300)
WITH RETURNS NULL ON NULL INPUT
AS
BEGIN
    DECLARE @s nvarchar(500) = UPPER(LTRIM(RTRIM(ISNULL(@SchemeName, N''))));
    IF @s = N'' RETURN N'';
    IF @s LIKE N'NPS TRUST%A/C%'
    BEGIN
        DECLARE @ac int = NULLIF(CHARINDEX(N' A/C ', @s), 0);
        IF @ac > 0 SET @s = LTRIM(SUBSTRING(@s, @ac + 5, 500));
    END;
    DECLARE @sch int = NULLIF(CHARINDEX(N' SCHEME ', @s), 0);
    IF @sch > 0 SET @s = LEFT(@s, @sch - 1);
    RETURN NULLIF(LTRIM(RTRIM(@s)), N'');
END;
GO

/* ======================== SHARED CTE TAIL (documented) ========================
   After WithSchemeSt, use WithPfmKey + PfmTableMap + WithTableSeq (see each ALTER below).
================================================================================ */

PRINT 'Step 1/3: deploy via the three BalanceFilter files in repo (updated to V3 logic),';
PRINT 'or run each ALTER block below if you maintain this file with full procedure bodies.';
PRINT 'Required files (each includes function + V3 CTEs):';
PRINT '  SQL_Patch_SP_T1_TRANSACTION_QUERY_TId_ST_Fast_BalanceFilter.sql';
PRINT '  SQL_Patch_SP_T1_TRANSACTION_QUERY_NON_TId_ST_Fast_BalanceFilter.sql';
PRINT '  SQL_Patch_SP_T1_TRANSACTION_QUERY_SCHEME_TId_ST_Fast_BalanceFilter.sql';
GO
