/*
SQL_Patch_T1NonSub_Speed_10_Verify.sql

Tier-1 Non-Subscriber speed pack - Phase 2 verification script.

Run this after the Phase 2 patches (07..09) have been applied. It is
read-only - no schema changes - and reports:

  A. Whether every Phase 2 object (3 rewritten views, 6 new v2 indexes,
     3 snapshot tables, 3 refresh procs, 6 rewritten SPs) was actually
     created.
  B. Row count parity between each new satellite snapshot and its source
     view for a chosen @ImportId (must be equal after the refresh procs
     run).
  C. Per-SP parity SELECTs: snapshot path vs. view path for the 6 SPs
     (FIRST/SECOND/THIRD/FORTH_SCHEME_NON, NOMINEE_QUERY_NON,
     STATEMENT_DATE_NON). Both paths should return the same row count
     for a given row window.
  D. Optional execution plan hints.

Set @ImportId at the top before running. @StartRow / @EndRow default to
the first 250 PRANs (one batch); change if your batch size differs.

This script complements SQL_Patch_T1NonSub_Speed_06_Verify.sql (which
covers Phase 1).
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
PRINT 'Section A. Phase 2 object presence check';
PRINT '================================================================';

/* A1. The 3 rewritten normalized views (Patch 7). */
SELECT
    'View (Patch 7 rewrite)' AS ObjectType,
    QUOTENAME(SCHEMA_NAME(v.schema_id)) + N'.' + QUOTENAME(v.name) AS ObjectName,
    v.modify_date AS LastModified
FROM sys.views v
WHERE v.name IN
(
    N'vw_State_Transaction_Normalized',
    N'vw_State_Nominee_Normalized',
    N'vw_State_SchemeSummary_Normalized'
)
ORDER BY v.name;

/* A2. The 6 new v2 covering indexes (Patch 8). */
SELECT
    'Phase 2 v2 index' AS ObjectType,
    QUOTENAME(SCHEMA_NAME(t.schema_id)) + N'.' + QUOTENAME(t.name) AS TableName,
    i.name AS IndexName
FROM sys.indexes i
JOIN sys.tables t ON t.object_id = i.object_id
WHERE i.name IN
(
    N'IX_INVESTMENT_DETAILS_BLOCK2_StateT1Non_v2',
    N'IX_SCHEME_PREF_DTLS_StateT1Non_v2',
    N'IX_LEGACY_INVST_DTLS_BLK2_StateT1Non_v2',
    N'IX_LEGACY_UNIT_OPEN_BAL_StateT1Non_v2',
    N'IX_LEGACY_TXN_DTLS_PART_StateT1Non_v2',
    N'IX_LEGACY_TOT_TXN_DTLS_PART2_StateT1Non_v2'
)
ORDER BY t.name, i.name;

/* A3. The 3 satellite snapshot tables (Patch 9). */
SELECT
    'Snapshot table' AS ObjectType,
    QUOTENAME(SCHEMA_NAME(t.schema_id)) + N'.' + QUOTENAME(t.name) AS ObjectName,
    t.create_date,
    t.modify_date
FROM sys.tables t
WHERE t.name IN
(
    N'State_T1NonSub_SchemeSnapshot',
    N'State_T1NonSub_NomineeSnapshot',
    N'State_T1NonSub_StatementFySnapshot'
)
ORDER BY t.name;

/* A4. Phase 2 procedures (3 refresh procs + 6 rewritten SPs). */
SELECT
    'Procedure' AS ObjectType,
    QUOTENAME(SCHEMA_NAME(p.schema_id)) + N'.' + QUOTENAME(p.name) AS ObjectName,
    p.modify_date AS LastModified
FROM sys.procedures p
WHERE p.name IN
(
    N'usp_RefreshStateT1NonSubSchemeSnapshot',
    N'usp_RefreshStateT1NonSubNomineeSnapshot',
    N'usp_RefreshStateT1NonSubStatementFySnapshot',
    N'SP_FIRST_SCHEME_NON',
    N'SP_SECOND_SCHEME_NON',
    N'SP_THIRD_SCHEME_NON',
    N'SP_FORTH_SCHEME_NON',
    N'SP_NOMINEE_QUERY_NON',
    N'SP_STATEMENT_DATE_NON'
)
ORDER BY p.name;

PRINT '================================================================';
PRINT 'Section B. Snapshot vs. view row count parity';
PRINT '  Must match exactly after the refresh procs run.';
PRINT '================================================================';

EXEC dbo.usp_RefreshStateT1NonSubSchemeSnapshot       @ImportId = @ImportId;
EXEC dbo.usp_RefreshStateT1NonSubNomineeSnapshot      @ImportId = @ImportId;
EXEC dbo.usp_RefreshStateT1NonSubStatementFySnapshot  @ImportId = @ImportId;

/* B1. Scheme snapshot vs vw_State_SchemeSummary_Normalized (T1 only). */
SELECT
    'SchemeSnapshot' AS Snapshot,
    @ImportId        AS ImportId,
    (
        SELECT COUNT_BIG(1)
        FROM dbo.vw_State_SchemeSummary_Normalized
        WHERE ImportId = @ImportId AND DATA_TIER = N'T1'
    ) AS ViewRows,
    (
        SELECT COUNT_BIG(1)
        FROM dbo.State_T1NonSub_SchemeSnapshot
        WHERE ImportId = @ImportId
    ) AS SnapshotRows;

/* B2. Nominee snapshot vs vw_State_Nominee_Normalized (T1 only). */
SELECT
    'NomineeSnapshot' AS Snapshot,
    @ImportId         AS ImportId,
    (
        SELECT COUNT_BIG(1)
        FROM dbo.vw_State_Nominee_Normalized
        WHERE ImportId = @ImportId AND DATA_TIER = N'T1'
    ) AS ViewRows,
    (
        SELECT COUNT_BIG(1)
        FROM dbo.State_T1NonSub_NomineeSnapshot
        WHERE ImportId = @ImportId
    ) AS SnapshotRows;

/* B3. Statement-FY snapshot vs aggregated vw_State_Transaction_Normalized (T1 only). */
SELECT
    'StatementFySnapshot' AS Snapshot,
    @ImportId             AS ImportId,
    (
        SELECT COUNT_BIG(1)
        FROM
        (
            SELECT t.PRAN
            FROM dbo.vw_State_Transaction_Normalized AS t
            WHERE t.ImportId = @ImportId
              AND t.DATA_TIER = N'T1'
            GROUP BY t.PRAN
        ) g
    ) AS ViewRows,
    (
        SELECT COUNT_BIG(1)
        FROM dbo.State_T1NonSub_StatementFySnapshot
        WHERE ImportId = @ImportId
    ) AS SnapshotRows;

PRINT '================================================================';
PRINT 'Section C. Per-SP row-window parity: snapshot path vs view path';
PRINT '  Both columns must match for the chosen row window.';
PRINT '================================================================';

/* C1. SP_FIRST_SCHEME_NON  (ROW_NO = 1) */
SELECT
    'SP_FIRST_SCHEME_NON' AS SP,
    (
        SELECT COUNT_BIG(1)
        FROM dbo.State_T1NonSub_SchemeSnapshot AS s
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN     = s.PRAN_BI
           AND gsi.TierNo   = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
        WHERE s.ImportId = @ImportId
          AND s.ROW_NO = 1
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
    ) AS SnapshotPath_Rows,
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
    ) AS ViewPath_Rows;

/* C2. SP_SECOND_SCHEME_NON  (ROW_NO = 2) */
SELECT
    'SP_SECOND_SCHEME_NON' AS SP,
    (
        SELECT COUNT_BIG(1)
        FROM dbo.State_T1NonSub_SchemeSnapshot AS s
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN     = s.PRAN_BI
           AND gsi.TierNo   = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
        WHERE s.ImportId = @ImportId
          AND s.ROW_NO = 2
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
    ) AS SnapshotPath_Rows,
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
    ) AS ViewPath_Rows;

/* C3. SP_THIRD_SCHEME_NON  (ROW_NO = 3) */
SELECT
    'SP_THIRD_SCHEME_NON' AS SP,
    (
        SELECT COUNT_BIG(1)
        FROM dbo.State_T1NonSub_SchemeSnapshot AS s
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN     = s.PRAN_BI
           AND gsi.TierNo   = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
        WHERE s.ImportId = @ImportId
          AND s.ROW_NO = 3
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
    ) AS SnapshotPath_Rows,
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
    ) AS ViewPath_Rows;

/* C4. SP_FORTH_SCHEME_NON  (ROW_NO = 4) */
SELECT
    'SP_FORTH_SCHEME_NON' AS SP,
    (
        SELECT COUNT_BIG(1)
        FROM dbo.State_T1NonSub_SchemeSnapshot AS s
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN     = s.PRAN_BI
           AND gsi.TierNo   = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
        WHERE s.ImportId = @ImportId
          AND s.ROW_NO = 4
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
    ) AS SnapshotPath_Rows,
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
    ) AS ViewPath_Rows;

/* C5. SP_NOMINEE_QUERY_NON */
SELECT
    'SP_NOMINEE_QUERY_NON' AS SP,
    (
        SELECT COUNT_BIG(1)
        FROM dbo.State_T1NonSub_NomineeSnapshot AS n
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = n.ImportId
           AND gsi.PRAN     = n.PRAN_BI
           AND gsi.TierNo   = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
        WHERE n.ImportId = @ImportId
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
    ) AS SnapshotPath_Rows,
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
    ) AS ViewPath_Rows;

/* C6. SP_STATEMENT_DATE_NON */
SELECT
    'SP_STATEMENT_DATE_NON' AS SP,
    (
        SELECT COUNT_BIG(1)
        FROM dbo.State_T1NonSub_StatementFySnapshot AS f
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = f.ImportId
           AND gsi.PRAN     = f.PRAN_BI
           AND gsi.TierNo   = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
        WHERE f.ImportId = @ImportId
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
    ) AS SnapshotPath_Rows,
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
    ) AS ViewPath_Rows;

PRINT '================================================================';
PRINT 'Section D. Execution plan hints';
PRINT '================================================================';
PRINT 'To confirm the 6 SPs use the new snapshot path, run:';
PRINT '';
PRINT '    SET STATISTICS IO ON;';
PRINT '    SET STATISTICS TIME ON;';
PRINT '    EXEC dbo.SP_FIRST_SCHEME_NON  @ImportId=' + CAST(@ImportId AS varchar(20))
    + ', @StartRow=1, @EndRow=250;';
PRINT '    EXEC dbo.SP_NOMINEE_QUERY_NON @ImportId=' + CAST(@ImportId AS varchar(20))
    + ', @StartRow=1, @EndRow=250;';
PRINT '    EXEC dbo.SP_STATEMENT_DATE_NON @ImportId=' + CAST(@ImportId AS varchar(20))
    + ', @StartRow=1, @EndRow=250;';
PRINT '';
PRINT 'With Actual Execution Plan on (Ctrl+M), look for:';
PRINT '  - Index Seek on PK_State_T1NonSub_SchemeSnapshot or';
PRINT '    IX_State_T1NonSub_SchemeSnapshot_RowNo for the scheme SPs.';
PRINT '  - Index Seek on PK_State_T1NonSub_NomineeSnapshot for the nominee SP.';
PRINT '  - Index Seek on PK_State_T1NonSub_StatementFySnapshot for the FY SP.';
PRINT '  - No reference to vw_State_*_Normalized in the snapshot path.';
GO
