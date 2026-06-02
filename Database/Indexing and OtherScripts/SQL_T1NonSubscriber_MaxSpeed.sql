/*
Tier-1 Non-Subscriber max-speed bootstrap.

Run this on the Protean database used by State generation, normally NSDLProteanSG.
Then also run:
  1) SQL_State_Report_Objects.sql
  2) SQL_Patch_State_T1_NonSubscriber_Satellite_Procs_RowWindow.sql

Why:
  - StateTier1NonSubscribersCrystalService now starts batches by RowNo windows.
  - These indexes keep the RowNo batch lookup and the heavy satellite procs from scanning large tables.
  - The verification section confirms whether all Crystal procs expose @StartRow/@EndRow.
*/

USE [NSDLProteanSG];
GO

SET NOCOUNT ON;
GO

IF OBJECT_ID(N'dbo.State_GlobalSortIndex', N'U') IS NOT NULL
AND NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.State_GlobalSortIndex')
      AND name = N'IX_State_GlobalSortIndex_T1Non_RowWindow'
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_State_GlobalSortIndex_T1Non_RowWindow
    ON dbo.State_GlobalSortIndex (ImportId, TierNo, Category, RowNo)
    INCLUDE (PRAN, RW, SID);
END;
GO

IF OBJECT_ID(N'dbo.State_GlobalSortIndex', N'U') IS NOT NULL
AND NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.State_GlobalSortIndex')
      AND name = N'IX_State_GlobalSortIndex_T1Non_PranLookup'
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_State_GlobalSortIndex_T1Non_PranLookup
    ON dbo.State_GlobalSortIndex (ImportId, TierNo, Category, PRAN)
    INCLUDE (RowNo, RW, SID);
END;
GO

IF OBJECT_ID(N'dbo.PRAN_MASTER', N'U') IS NOT NULL
AND COL_LENGTH(N'dbo.PRAN_MASTER', N'ImportId') IS NOT NULL
AND COL_LENGTH(N'dbo.PRAN_MASTER', N'PRAN') IS NOT NULL
AND COL_LENGTH(N'dbo.PRAN_MASTER', N'TIER1_STATUS') IS NOT NULL
AND NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.PRAN_MASTER')
      AND name = N'IX_PRAN_MASTER_StateT1Non_ImportPran'
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_PRAN_MASTER_StateT1Non_ImportPran
    ON dbo.PRAN_MASTER (ImportId, PRAN)
    INCLUDE (TIER1_STATUS);
END;
GO

IF OBJECT_ID(N'dbo.TXN_DTLS_PART', N'U') IS NOT NULL
AND COL_LENGTH(N'dbo.TXN_DTLS_PART', N'ImportId') IS NOT NULL
AND COL_LENGTH(N'dbo.TXN_DTLS_PART', N'TIER_TYPE') IS NOT NULL
AND COL_LENGTH(N'dbo.TXN_DTLS_PART', N'PRAN_TYPE') IS NOT NULL
AND COL_LENGTH(N'dbo.TXN_DTLS_PART', N'PRAN') IS NOT NULL
AND COL_LENGTH(N'dbo.TXN_DTLS_PART', N'TRANS_DATE') IS NOT NULL
AND NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.TXN_DTLS_PART')
      AND name = N'IX_TXN_DTLS_PART_StateT1Non_Window'
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_TXN_DTLS_PART_StateT1Non_Window
    ON dbo.TXN_DTLS_PART (ImportId, TIER_TYPE, PRAN_TYPE, PRAN, TRANS_DATE);
END;
GO

IF OBJECT_ID(N'dbo.INV_REDEM_DTLS', N'U') IS NOT NULL
AND COL_LENGTH(N'dbo.INV_REDEM_DTLS', N'ImportId') IS NOT NULL
AND COL_LENGTH(N'dbo.INV_REDEM_DTLS', N'TIER_TYPE') IS NOT NULL
AND COL_LENGTH(N'dbo.INV_REDEM_DTLS', N'PRAN') IS NOT NULL
AND COL_LENGTH(N'dbo.INV_REDEM_DTLS', N'TRANS_DATE') IS NOT NULL
AND NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.INV_REDEM_DTLS')
      AND name = N'IX_INV_REDEM_DTLS_StateT1Non_Window'
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_INV_REDEM_DTLS_StateT1Non_Window
    ON dbo.INV_REDEM_DTLS (ImportId, TIER_TYPE, PRAN, TRANS_DATE);
END;
GO

IF OBJECT_ID(N'dbo.CHANGE_SUBSCRIBER_DTLS', N'U') IS NOT NULL
AND COL_LENGTH(N'dbo.CHANGE_SUBSCRIBER_DTLS', N'ImportId') IS NOT NULL
AND COL_LENGTH(N'dbo.CHANGE_SUBSCRIBER_DTLS', N'TIER_TYPE_FLAG') IS NOT NULL
AND COL_LENGTH(N'dbo.CHANGE_SUBSCRIBER_DTLS', N'PRAN') IS NOT NULL
AND COL_LENGTH(N'dbo.CHANGE_SUBSCRIBER_DTLS', N'CHANGE_DATE') IS NOT NULL
AND NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.CHANGE_SUBSCRIBER_DTLS')
      AND name = N'IX_CHANGE_SUBSCRIBER_DTLS_StateT1Non_Window'
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_CHANGE_SUBSCRIBER_DTLS_StateT1Non_Window
    ON dbo.CHANGE_SUBSCRIBER_DTLS (ImportId, TIER_TYPE_FLAG, PRAN, CHANGE_DATE);
END;
GO

IF OBJECT_ID(N'dbo.INVESTMENT_DETAILS_BLOCK1', N'U') IS NOT NULL
AND COL_LENGTH(N'dbo.INVESTMENT_DETAILS_BLOCK1', N'ImportId') IS NOT NULL
AND COL_LENGTH(N'dbo.INVESTMENT_DETAILS_BLOCK1', N'TIER_TYPE') IS NOT NULL
AND COL_LENGTH(N'dbo.INVESTMENT_DETAILS_BLOCK1', N'PRAN') IS NOT NULL
AND NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.INVESTMENT_DETAILS_BLOCK1')
      AND name = N'IX_INVESTMENT_DETAILS_BLOCK1_StateT1Non'
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_INVESTMENT_DETAILS_BLOCK1_StateT1Non
    ON dbo.INVESTMENT_DETAILS_BLOCK1 (ImportId, TIER_TYPE, PRAN);
END;
GO

IF OBJECT_ID(N'dbo.TOTAL_INV_DTLS_BLOCK2', N'U') IS NOT NULL
AND COL_LENGTH(N'dbo.TOTAL_INV_DTLS_BLOCK2', N'ImportId') IS NOT NULL
AND COL_LENGTH(N'dbo.TOTAL_INV_DTLS_BLOCK2', N'TIER_TYPE') IS NOT NULL
AND COL_LENGTH(N'dbo.TOTAL_INV_DTLS_BLOCK2', N'PRAN') IS NOT NULL
AND NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.TOTAL_INV_DTLS_BLOCK2')
      AND name = N'IX_TOTAL_INV_DTLS_BLOCK2_StateT1Non'
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_TOTAL_INV_DTLS_BLOCK2_StateT1Non
    ON dbo.TOTAL_INV_DTLS_BLOCK2 (ImportId, TIER_TYPE, PRAN);
END;
GO

SELECT
    p.name AS ProcedureName,
    CASE
        WHEN EXISTS
        (
            SELECT 1
            FROM sys.parameters
            WHERE object_id = p.object_id
              AND name = N'@StartRow'
        )
        AND EXISTS
        (
            SELECT 1
            FROM sys.parameters
            WHERE object_id = p.object_id
              AND name = N'@EndRow'
        )
        THEN 'OK'
        ELSE 'MISSING @StartRow/@EndRow'
    END AS RowWindowStatus
FROM sys.procedures AS p
WHERE p.name IN
(
    N'SP_T1_NON_SUBSCRIBER_REPORT',
    N'SP_STATEMENT_DATE_NON',
    N'SP_FIRST_SCHEME_NON',
    N'SP_SECOND_SCHEME_NON',
    N'SP_THIRD_SCHEME_NON',
    N'SP_FORTH_SCHEME_NON',
    N'SP_CONTRIBUTION_QUERY_NON',
    N'SP_ACCT_MANAGEMENT_NON',
    N'SP_TRANSACTION_QUERY_NON',
    N'SP_NOMINEE_QUERY_NON',
    N'SP_SUMMARY_QUERY_NON'
)
ORDER BY p.name;
GO
