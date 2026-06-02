/*
================================================================================
SQL_Patch_TRANSACTION_QUERY_V4_Deploy_ALL.sql
Database: NSDLProteanSG — run in SSMS (F5) after pulling latest repo patches.

V4 fixes (table split + balances):
  • dbo.fn_TransactionQueryPfmKey — normalizes scheme text to PFM name
  • TableGroupKey: CENTRAL / STATE never merge with each other or with private PFMs
  • Private (GovSuffix 3): separate table per PFM (HDFC vs AXIS, etc.)
  • TableSeq from opening rows first; txn/CB join same TableGroupKey
  • Closing balance (SourceOrder=3) maps to last table when key is ambiguous
  • Balance layout unchanged:
      1 table  = OB + txn + CB
      2 tables = T1 OB+txn; T2 txn+CB (no OB on last table)
      3 tables = T1 OB+txn; T2 txn only; T3 txn+CB

DEPLOY — execute each file below IN FULL (each file creates the function + alters SP):

  1) SQL_Patch_SP_T1_TRANSACTION_QUERY_TId_ST_Fast_BalanceFilter.sql
     → SP_TRANSACTION_QUERY (Tier-1 Subscriber)

  2) SQL_Patch_SP_T1_TRANSACTION_QUERY_NON_TId_ST_Fast_BalanceFilter.sql
     → SP_TRANSACTION_QUERY_NON (Tier-1 Non-Subscriber)

  3) SQL_Patch_SP_T1_TRANSACTION_QUERY_SCHEME_TId_ST_Fast_BalanceFilter.sql
     → SP_TRANSACTION_QUERY_SCHEME (Tier-1 Scheme PDF)

Optional subscriber dedupe variant:
  4) SQL_Patch_SP_T1_TRANSACTION_QUERY_TId_ST_Fast_BalanceFilter_DedupeZeroDup.sql

Tier-2 (if you use Tier-2 transaction export):
  5) SQL_Patch_SP_T2_TRANSACTION_QUERY_LinkKeys.sql

VERIFY:
  SQL_Diag_TransactionQuery_TableSplit.sql
  (set @ImportId and @Pran at top, then F5)

Expected for PRAN with HDFC + AXIS (no STATE/CENTRAL in name):
  S=1 TId=...T11  → HDFC OB + HDFC txn
  S=2 TId=...T12  → AXIS txn + AXIS CB (AXIS OB hidden by design on last table)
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

IF OBJECT_ID(N'dbo.fn_TransactionQueryPfmKey', N'FN') IS NULL
    RAISERROR('fn_TransactionQueryPfmKey create failed.', 16, 1);
ELSE
    PRINT 'OK: dbo.fn_TransactionQueryPfmKey — now run scripts 1–3 (and 5 for Tier-2) from the header list.';
GO
