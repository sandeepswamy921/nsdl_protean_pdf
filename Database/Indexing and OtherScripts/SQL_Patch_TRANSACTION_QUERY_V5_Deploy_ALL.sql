/*
================================================================================
SQL_Patch_TRANSACTION_QUERY_V5_Deploy_ALL.sql
Database: NSDLProteanSG

V5 fixes your HDFC + AXIS case (PRAN 111004601512):
  • Table order = first UNIT_OPEN_BAL / TXN row in import (SrcRowId), NOT alphabetical PFM
    (V4 put AXIS before HDFC because "AXIS" < "HDFC" — tables were swapped)
  • AXIS schemes without "NPS TRUST A/C" prefix still resolve to PFM key
  • TableKeysExploded registers every PFM from Scheme / Scheme1 / Scheme2
  • CENTRAL / STATE never merge with private PFMs
  • S = TableSeq (decimal); TId = PRAN + T1 + TableSeq (T1) or PRAN + T + TableSeq (T2)
  • App uses crSGSS when distinct S/TId table indexes exist (post BalanceFilter)

Run each file below IN FULL (F5):

  1) SQL_Patch_SP_T1_TRANSACTION_QUERY_TId_ST_Fast_BalanceFilter.sql
  2) SQL_Patch_SP_T1_TRANSACTION_QUERY_NON_TId_ST_Fast_BalanceFilter.sql
  3) SQL_Patch_SP_T1_TRANSACTION_QUERY_SCHEME_TId_ST_Fast_BalanceFilter.sql
  4) SQL_Patch_SP_T2_TRANSACTION_QUERY_LinkKeys.sql  (Tier-2 Subscriber / NON / Scheme)

Rebuild the app after SQL deploy (StateCrystalCentralReportDetectionHelper + crystal export hooks).

Verify: SQL_Diag_TransactionQuery_TableSplit.sql (@ImportId, @Pran = 111004601512)

Expected after patch:
  Opening HDFC row  → S=1, TId=111004601512T11
  Opening AXIS row  → hidden on table 2 by balance rule (or S=2 if only zero OB)
  HDFC txn          → S=1
  AXIS txn + CB     → S=2
================================================================================
*/
USE [NSDLProteanSG];
GO
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

CREATE OR ALTER FUNCTION dbo.fn_TransactionQueryPfmKey(@SchemeName nvarchar(500))
RETURNS nvarchar(300)
WITH RETURNS NULL ON NULL INPUT
AS
BEGIN
    DECLARE @s nvarchar(500) = UPPER(LTRIM(RTRIM(ISNULL(@SchemeName, N''))));
    IF @s = N'' RETURN N'';
    DECLARE @ac int = NULLIF(CHARINDEX(N' A/C ', @s), 0);
    IF @s LIKE N'NPS TRUST%' AND @ac > 0
        SET @s = LTRIM(SUBSTRING(@s, @ac + 5, 500));
    DECLARE @sch int = NULLIF(CHARINDEX(N' SCHEME ', @s), 0);
    IF @sch > 0 SET @s = LEFT(@s, @sch - 1);
    RETURN NULLIF(LTRIM(RTRIM(@s)), N'');
END;
GO

PRINT 'OK: fn_TransactionQueryPfmKey (V5). Now run scripts 1–3 from the header.';
GO
