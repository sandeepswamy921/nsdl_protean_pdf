/*
================================================================================
  TRANSACTION QUERY — V5 DEPLOY (see SQL_Patch_TRANSACTION_QUERY_V5_Deploy_ALL.sql)

  Run ALL THREE in SSMS (F5 each file in full):

    SQL_Patch_SP_T1_TRANSACTION_QUERY_TId_ST_Fast_BalanceFilter.sql
    SQL_Patch_SP_T1_TRANSACTION_QUERY_NON_TId_ST_Fast_BalanceFilter.sql
    SQL_Patch_SP_T1_TRANSACTION_QUERY_SCHEME_TId_ST_Fast_BalanceFilter.sql

  Tier-2: SQL_Patch_SP_T2_TRANSACTION_QUERY_LinkKeys.sql
  Verify: SQL_Diag_TransactionQuery_TableSplit.sql
================================================================================
*/
USE [NSDLProteanSG];
GO
IF OBJECT_ID(N'dbo.fn_TransactionQueryPfmKey', N'FN') IS NULL
BEGIN
    RAISERROR('Run SQL_Patch_SP_T1_TRANSACTION_QUERY_SCHEME_TId_ST_Fast_BalanceFilter.sql (or SUB/NON) in full — it creates dbo.fn_TransactionQueryPfmKey.', 16, 1);
END
ELSE
    PRINT 'OK: dbo.fn_TransactionQueryPfmKey exists. Re-run SCHEME/SUB/NON patch if export still fails.';
GO
