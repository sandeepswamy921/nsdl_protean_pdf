/*
  DEPLOY (fixes "Cannot find dbo.fn_TransactionQueryPfmKey"):

  Execute in SSMS on NSDLProteanSG (F5 each file, or all three):

    1. SQL_Patch_SP_T1_TRANSACTION_QUERY_TId_ST_Fast_BalanceFilter.sql
    2. SQL_Patch_SP_T1_TRANSACTION_QUERY_NON_TId_ST_Fast_BalanceFilter.sql
    3. SQL_Patch_SP_T1_TRANSACTION_QUERY_SCHEME_TId_ST_Fast_BalanceFilter.sql

  Each file now CREATEs dbo.fn_TransactionQueryPfmKey before ALTER PROCEDURE.

  Then retry Tier-1 Scheme PDF export.
*/
PRINT 'Open and run the three BalanceFilter .sql files listed in this header.';
GO
