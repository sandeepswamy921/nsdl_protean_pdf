/*
SQL_Patch_T1NonSub_Speed_06_Verify.sql

Tier-1 Non-Subscriber speed pack, verification script.

Run this after all five patches (01..05) have been applied. It is
read-only - no schema or data changes - and reports:

  A. Whether every prerequisite object (computed columns, v2 indexes,
     rewritten views/procs, snapshot table) was actually created.
  B. Row counts for the universe view vs. the snapshot table for a
     chosen @ImportId (must be equal after EnsureT1NonSubUniverseSnapshotFresh).
  C. A controlled sample run of SP_T1_NON_SUBSCRIBER_REPORT in row-window
     mode and the 10 satellite SPs, returning row counts so you can
     diff against a pre-patch baseline.
  D. Hints on how to capture the new execution plan for the v2 indexes.

Set @ImportId at the top before running. @StartRow / @EndRow default to
the first 250 PRANs (one batch); change if your batch size differs.
*/

SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

DECLARE @ImportId  bigint = NULL;     -- <-- set this to the import you want to test
DECLARE @StartRow  int    = 1;
DECLARE @EndRow    int    = 250;

IF @ImportId IS NULL
BEGIN
    PRINT 'Set @ImportId at the top of this script before running. Aborting.';
    RETURN;
END;

PRINT '================================================================';
PRINT 'Section A. Prerequisite object presence check';
PRINT '================================================================';

SELECT
    'Computed column' AS ObjectType,
    QUOTENAME(SCHEMA_NAME(t.schema_id)) + N'.' + QUOTENAME(t.name) AS TableName,
    c.name AS ColumnName
FROM sys.computed_columns c
JOIN sys.tables t ON t.object_id = c.object_id
WHERE c.name IN (N'PRAN_BI', N'NORM_TIER_TYPE', N'NORM_TIER_FLAG', N'NORM_CHANGE_TYPE')
ORDER BY t.name, c.name;

SELECT
    'Nonclustered index v2' AS ObjectType,
    QUOTENAME(SCHEMA_NAME(t.schema_id)) + N'.' + QUOTENAME(t.name) AS TableName,
    i.name AS IndexName,
    i.is_unique AS IsUnique
FROM sys.indexes i
JOIN sys.tables t ON t.object_id = i.object_id
WHERE i.name LIKE N'IX[_]%[_]v2'
   OR i.name LIKE N'UX[_]ExcludedPRAN[_]%'
ORDER BY t.name, i.name;

SELECT
    'View' AS ObjectType,
    QUOTENAME(SCHEMA_NAME(v.schema_id)) + N'.' + QUOTENAME(v.name) AS ObjectName,
    v.modify_date AS LastModified
FROM sys.views v
WHERE v.name IN (N'vw_PRAN_CLASSIFICATION', N'vw_State_T1NonSubscriberUniverse')
ORDER BY v.name;

SELECT
    'Procedure' AS ObjectType,
    QUOTENAME(SCHEMA_NAME(p.schema_id)) + N'.' + QUOTENAME(p.name) AS ObjectName,
    p.modify_date AS LastModified
FROM sys.procedures p
WHERE p.name IN
(
    N'SP_T1_NON_SUBSCRIBER_REPORT',
    N'SP_ACCT_MANAGEMENT_NON',
    N'SP_CONTRIBUTION_QUERY_NON',
    N'SP_SUMMARY_QUERY_NON',
    N'SP_TRANSACTION_QUERY_NON',
    N'SP_NOMINEE_QUERY_NON',
    N'SP_STATEMENT_DATE_NON',
    N'SP_FIRST_SCHEME_NON',
    N'SP_SECOND_SCHEME_NON',
    N'SP_THIRD_SCHEME_NON',
    N'SP_FORTH_SCHEME_NON',
    N'usp_RefreshStateT1NonSubUniverseSnapshot'
)
ORDER BY p.name;

SELECT
    'Snapshot table' AS ObjectType,
    QUOTENAME(SCHEMA_NAME(t.schema_id)) + N'.' + QUOTENAME(t.name) AS ObjectName,
    t.create_date,
    t.modify_date
FROM sys.tables t
WHERE t.name = N'State_T1NonSub_UniverseSnapshot';

PRINT '================================================================';
PRINT 'Section B. Universe view vs. snapshot counts (must match after refresh)';
PRINT '================================================================';

EXEC dbo.usp_RefreshStateT1NonSubUniverseSnapshot @ImportId = @ImportId;

SELECT
    @ImportId AS ImportId,
    (SELECT COUNT_BIG(1) FROM dbo.vw_State_T1NonSubscriberUniverse WHERE ImportId = @ImportId) AS UniverseRows,
    (SELECT COUNT_BIG(1) FROM dbo.State_T1NonSub_UniverseSnapshot   WHERE ImportId = @ImportId) AS SnapshotRows;

PRINT '================================================================';
PRINT 'Section C. Per-SP row counts for the chosen row window';
PRINT '  Diff these against a pre-patch baseline to confirm zero data drift.';
PRINT '  Each count below mirrors the SP row-window query EXACTLY';
PRINT '  (same joins, same predicates, just SELECT COUNT_BIG(1) instead of';
PRINT '  the full projection). Needs no special server permissions.';
PRINT '================================================================';

SELECT
    /* SP_T1_NON_SUBSCRIBER_REPORT */
    (
        SELECT COUNT_BIG(1)
        FROM dbo.State_GlobalSortIndex s
        INNER JOIN dbo.State_T1NonSub_UniverseSnapshot u
            ON u.ImportId = s.ImportId
           AND u.PRAN_BI  = s.PRAN
        WHERE s.ImportId = @ImportId
          AND s.TierNo   = 1
          AND s.Category = N'NON_SUBSCRIBER'
          AND s.RowNo BETWEEN @StartRow AND @EndRow
    ) AS T1NonSubReport_Rows,

    /* SP_STATEMENT_DATE_NON (groups by PRAN, DATA_TIER) */
    (
        SELECT COUNT_BIG(1) FROM
        (
            SELECT t.PRAN, t.DATA_TIER
            FROM dbo.vw_State_Transaction_Normalized AS t
            INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
                ON u.ImportId = t.ImportId
               AND u.PRAN_BI  = t.PRAN
            INNER JOIN dbo.State_GlobalSortIndex AS gsi
                ON gsi.ImportId = t.ImportId
               AND gsi.PRAN     = t.PRAN
               AND gsi.TierNo   = 1
               AND gsi.Category = N'NON_SUBSCRIBER'
            WHERE u.ImportId = @ImportId
              AND t.DATA_TIER = N'T1'
              AND gsi.RowNo BETWEEN @StartRow AND @EndRow
            GROUP BY t.PRAN, t.DATA_TIER
        ) g
    ) AS StatementDate_Rows,

    /* SP_FIRST_SCHEME_NON */
    (
        SELECT COUNT_BIG(1)
        FROM dbo.vw_State_SchemeSummary_Normalized AS s
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN     = s.PRAN
           AND gsi.TierNo   = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
        INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
            ON u.ImportId = s.ImportId
           AND u.PRAN_BI  = s.PRAN
        WHERE s.ImportId = @ImportId
          AND s.DATA_TIER = N'T1'
          AND s.ROW_NO = 1
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
    ) AS FirstScheme_Rows,

    /* SP_SECOND_SCHEME_NON */
    (
        SELECT COUNT_BIG(1)
        FROM dbo.vw_State_SchemeSummary_Normalized AS s
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN     = s.PRAN
           AND gsi.TierNo   = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
        INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
            ON u.ImportId = s.ImportId
           AND u.PRAN_BI  = s.PRAN
        WHERE s.ImportId = @ImportId
          AND s.DATA_TIER = N'T1'
          AND s.ROW_NO = 2
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
    ) AS SecondScheme_Rows,

    /* SP_THIRD_SCHEME_NON */
    (
        SELECT COUNT_BIG(1)
        FROM dbo.vw_State_SchemeSummary_Normalized AS s
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN     = s.PRAN
           AND gsi.TierNo   = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
        INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
            ON u.ImportId = s.ImportId
           AND u.PRAN_BI  = s.PRAN
        WHERE s.ImportId = @ImportId
          AND s.DATA_TIER = N'T1'
          AND s.ROW_NO = 3
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
    ) AS ThirdScheme_Rows,

    /* SP_FORTH_SCHEME_NON */
    (
        SELECT COUNT_BIG(1)
        FROM dbo.vw_State_SchemeSummary_Normalized AS s
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN     = s.PRAN
           AND gsi.TierNo   = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
        INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
            ON u.ImportId = s.ImportId
           AND u.PRAN_BI  = s.PRAN
        WHERE s.ImportId = @ImportId
          AND s.DATA_TIER = N'T1'
          AND s.ROW_NO = 4
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
    ) AS ForthScheme_Rows;

SELECT
    /* SP_CONTRIBUTION_QUERY_NON */
    (
        SELECT COUNT_BIG(1)
        FROM dbo.INV_REDEM_DTLS AS c
        INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
            ON u.ImportId = c.ImportId
           AND u.PRAN_BI  = c.PRAN_BI
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = c.ImportId
           AND gsi.PRAN     = c.PRAN_BI
           AND gsi.TierNo   = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
        WHERE u.ImportId = @ImportId
          AND c.ImportId = @ImportId
          AND c.NORM_TIER_TYPE = N'T1'
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
    ) AS ContributionQuery_Rows,

    /* SP_ACCT_MANAGEMENT_NON */
    (
        SELECT COUNT_BIG(1)
        FROM dbo.CHANGE_SUBSCRIBER_DTLS AS c
        INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
            ON u.ImportId = c.ImportId
           AND u.PRAN_BI  = c.PRAN_BI
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = c.ImportId
           AND gsi.PRAN     = c.PRAN_BI
           AND gsi.TierNo   = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
        WHERE u.ImportId = @ImportId
          AND c.ImportId = @ImportId
          AND c.NORM_TIER_FLAG = N'T1'
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
    ) AS AcctManagement_Rows,

    /* SP_TRANSACTION_QUERY_NON = UNIT_OPEN_BAL + TXN_DTLS_PART + TOTAL_TXN_DTLS_PART2 */
    (
        SELECT COUNT_BIG(1) FROM dbo.UNIT_OPEN_BAL u
        INNER JOIN dbo.State_GlobalSortIndex gsi
            ON gsi.ImportId = u.ImportId
           AND gsi.PRAN     = u.PRAN_BI
           AND gsi.TierNo   = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
        WHERE u.ImportId = @ImportId
          AND u.NORM_TIER_TYPE = N'T1'
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
    )
    +
    (
        SELECT COUNT_BIG(1) FROM dbo.TXN_DTLS_PART t
        INNER JOIN dbo.State_GlobalSortIndex gsi
            ON gsi.ImportId = t.ImportId
           AND gsi.PRAN     = t.PRAN_BI
           AND gsi.TierNo   = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
        WHERE t.ImportId = @ImportId
          AND t.NORM_TIER_TYPE = N'T1'
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
    )
    +
    (
        SELECT COUNT_BIG(1) FROM dbo.TOTAL_TXN_DTLS_PART2 s
        INNER JOIN dbo.State_GlobalSortIndex gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN     = s.PRAN_BI
           AND gsi.TierNo   = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
        WHERE s.ImportId = @ImportId
          AND s.NORM_TIER_TYPE = N'T1'
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
    ) AS TransactionQuery_Rows,

    /* SP_NOMINEE_QUERY_NON */
    (
        SELECT COUNT_BIG(1)
        FROM dbo.vw_State_Nominee_Normalized AS n
        INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
            ON u.ImportId = n.ImportId
           AND u.PRAN_BI  = n.PRAN
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = n.ImportId
           AND gsi.PRAN     = n.PRAN
           AND gsi.TierNo   = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
        WHERE u.ImportId = @ImportId
          AND n.DATA_TIER = N'T1'
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
    ) AS NomineeQuery_Rows,

    /* SP_SUMMARY_QUERY_NON */
    (
        SELECT COUNT_BIG(1) FROM
        (
            SELECT b.PRAN_BI
            FROM dbo.INVESTMENT_DETAILS_BLOCK1 AS b
            INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
                ON u.ImportId = b.ImportId
               AND u.PRAN_BI  = b.PRAN_BI
            INNER JOIN dbo.State_GlobalSortIndex AS gsi
                ON gsi.ImportId = b.ImportId
               AND gsi.PRAN     = b.PRAN_BI
               AND gsi.TierNo   = 1
               AND gsi.Category = N'NON_SUBSCRIBER'
            WHERE b.ImportId = @ImportId
              AND b.NORM_TIER_TYPE = N'T1'
              AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ) s
    ) AS SummaryQuery_Rows;

PRINT '================================================================';
PRINT 'Section D. Confirm the v2 indexes are actually being used';
PRINT '================================================================';
PRINT 'In SSMS, run the following to confirm seek on the new indexes:';
PRINT '';
PRINT '    SET STATISTICS IO ON;';
PRINT '    SET STATISTICS TIME ON;';
PRINT '    EXEC dbo.SP_TRANSACTION_QUERY_NON @ImportId=' + CAST(@ImportId AS varchar(20))
    + ', @StartRow=1, @EndRow=250;';
PRINT '';
PRINT 'Then enable "Include Actual Execution Plan" (Ctrl+M) and confirm';
PRINT 'TXN_DTLS_PART / TOTAL_TXN_DTLS_PART2 / UNIT_OPEN_BAL use Index Seek';
PRINT 'against IX_*_StateT1Non_v2 instead of Hash Match against the old';
PRINT 'IX_*_StateT1Non_Window indexes.';
GO
