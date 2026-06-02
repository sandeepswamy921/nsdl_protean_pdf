/*
SQL_Patch_T1NonSub_Speed_11_Hotfix_SummaryNominee.sql

Hotfix for the regression where SP_SUMMARY_QUERY_NON and SP_NOMINEE_QUERY_NON
"stopped printing" after applying patches 1-5 (and possibly 7-10) of the
Tier-1 Non-Subscriber speed pack.

WHAT THIS PATCH DOES
--------------------
Re-applies SP_SUMMARY_QUERY_NON and SP_NOMINEE_QUERY_NON using the exact
"safe" semantics from script.sql (TRY_CAST + UPPER/LTRIM/RTRIM tier filter)
for the row-window branch, so they are GUARANTEED to behave identically to
the pre-Patch-4 / pre-Patch-9 definitions. The non-row-window branches are
also restored verbatim.

WHY THIS IS THE RIGHT FIX
-------------------------
- The Patch 4 / Patch 9 rewrites swapped the on-the-fly
    UPPER(LTRIM(RTRIM(b.[TIER_TYPE]))) = N'T1'
  filter for the PERSISTED computed column
    b.NORM_TIER_TYPE = N'T1'
  and the on-the-fly TRY_CAST(b.[PRAN] AS bigint) join for b.PRAN_BI.
  These are SUPPOSED to be semantically identical when patches 1, 2, 3 are
  applied in order. If for any reason (missing prerequisite, partial run,
  stale snapshot, mixed deployment) any of those NORM_* / PRAN_BI columns
  is not behaving correctly for a particular row, the row vanishes from
  the result set silently - which is exactly what "Summary Query and
  Nominee Query stopped printing" looks like.
- This hotfix returns to the original, on-the-fly normalization for these
  two SPs only. The other 9 satellite SPs (transactions, schemes,
  contributions, statement date, etc.) are left untouched - they keep all
  of the Patch 4 + Patch 9 acceleration.
- Performance impact is minimal: SP_SUMMARY_QUERY_NON does at most one row
  per (PRAN, T1) so the non-sargable expressions only run over a tiny
  result set. SP_NOMINEE_QUERY_NON reads through vw_State_Nominee_Normalized,
  which is still the rewritten (Patch 7) view if Phase 2 was applied.

PREREQUISITE
------------
None. Safe to run on top of any combination of patches 1-10.
Idempotent: uses CREATE OR ALTER, so re-running is harmless.
*/

SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;
SET QUOTED_IDENTIFIER ON;
GO

/* ============================================================
   1. SP_SUMMARY_QUERY_NON  (verbatim original semantics)
   ============================================================ */
CREATE OR ALTER PROCEDURE dbo.SP_SUMMARY_QUERY_NON
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        ;WITH SummaryRows AS
        (
            SELECT
                b.ImportId,
                TRY_CAST(b.[PRAN] AS bigint) AS PRAN,
                TRY_CAST(b.[PRAN] AS bigint) AS Id,
                UPPER(LTRIM(RTRIM(b.[TIER_TYPE]))) AS DATA_TIER,
                TRY_CONVERT(date, b.[STATEMENT_TO_DATE]) AS [Statement To Date],
                TRY_CAST(b.[TOTAL_CONTRIBUTION] AS decimal(22, 2)) AS [Total Contribution (Rs.)],
                TRY_CAST(b.[CURRENT_VALUATION]  AS decimal(22, 2)) AS [Current Valuation (Rs.)],
                TRY_CAST(b.[GAIN_LOSS]          AS decimal(22, 2)) AS [Gain/Loss (Rs.)],
                TRY_CONVERT(decimal(18, 6), REPLACE(t.[RETURN_ON_INVESTMENT_XIRR], ',', '')) AS [Return on investment (XIRR)]
            FROM dbo.INVESTMENT_DETAILS_BLOCK1 AS b
            LEFT JOIN dbo.TOTAL_INV_DTLS_BLOCK2 AS t
                ON t.ImportId = b.ImportId
               AND TRY_CAST(t.[PRAN] AS bigint) = TRY_CAST(b.[PRAN] AS bigint)
               AND UPPER(LTRIM(RTRIM(t.[TIER_TYPE]))) = UPPER(LTRIM(RTRIM(b.[TIER_TYPE])))
            WHERE TRY_CAST(b.[PRAN] AS bigint) IS NOT NULL
        )
        SELECT
            s.PRAN,
            s.Id,
            s.DATA_TIER,
            s.[Statement To Date],
            s.[Total Contribution (Rs.)],
            s.[Current Valuation (Rs.)],
            s.[Gain/Loss (Rs.)],
            s.[Return on investment (XIRR)]
        FROM SummaryRows AS s
        INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
            ON u.ImportId = s.ImportId
           AND u.PRAN = s.PRAN
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN = s.PRAN
           AND gsi.TierNo = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
        WHERE u.ImportId = @ImportId
          AND s.DATA_TIER = N'T1'
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY s.PRAN;
        RETURN;
    END;

    /* Non-row-window branch: single PRAN or PRAN range. */
    ;WITH SummaryRows AS
    (
        SELECT
            b.ImportId,
            TRY_CAST(b.[PRAN] AS bigint) AS PRAN,
            TRY_CAST(b.[PRAN] AS bigint) AS Id,
            UPPER(LTRIM(RTRIM(b.[TIER_TYPE]))) AS DATA_TIER,
            TRY_CONVERT(date, b.[STATEMENT_TO_DATE]) AS [Statement To Date],
            TRY_CAST(b.[TOTAL_CONTRIBUTION] AS decimal(22, 2)) AS [Total Contribution (Rs.)],
            TRY_CAST(b.[CURRENT_VALUATION]  AS decimal(22, 2)) AS [Current Valuation (Rs.)],
            TRY_CAST(b.[GAIN_LOSS]          AS decimal(22, 2)) AS [Gain/Loss (Rs.)],
            TRY_CONVERT(decimal(18, 6), REPLACE(t.[RETURN_ON_INVESTMENT_XIRR], ',', '')) AS [Return on investment (XIRR)]
        FROM dbo.INVESTMENT_DETAILS_BLOCK1 AS b
        LEFT JOIN dbo.TOTAL_INV_DTLS_BLOCK2 AS t
            ON t.ImportId = b.ImportId
           AND TRY_CAST(t.[PRAN] AS bigint) = TRY_CAST(b.[PRAN] AS bigint)
           AND UPPER(LTRIM(RTRIM(t.[TIER_TYPE]))) = UPPER(LTRIM(RTRIM(b.[TIER_TYPE])))
        WHERE TRY_CAST(b.[PRAN] AS bigint) IS NOT NULL
    )
    SELECT
        s.PRAN,
        s.Id,
        s.DATA_TIER,
        s.[Statement To Date],
        s.[Total Contribution (Rs.)],
        s.[Current Valuation (Rs.)],
        s.[Gain/Loss (Rs.)],
        s.[Return on investment (XIRR)]
    FROM SummaryRows AS s
    INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
        ON u.ImportId = s.ImportId
       AND u.PRAN = s.PRAN
    WHERE u.ImportId = @ImportId
      AND s.DATA_TIER = N'T1'
      AND (@Pran IS NULL OR s.PRAN = @Pran)
      AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR s.PRAN <= @EndPran)
    ORDER BY s.PRAN;
END;
GO

/* ============================================================
   2. SP_NOMINEE_QUERY_NON  (verbatim original semantics)
   ============================================================
   Bypasses any Patch 9 satellite-snapshot fast path so a stale or
   half-populated dbo.State_T1NonSub_NomineeSnapshot can never hide
   nominees for the active import. The view (Patch 7 if applied, or
   the original) is the single source of truth, exactly as it was
   before any of the speed patches ran.
*/
CREATE OR ALTER PROCEDURE dbo.SP_NOMINEE_QUERY_NON
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT
            n.NOMINEE_ROW,
            n.PRAN,
            n.PRAN AS Id,
            n.DATA_TIER,
            n.NOMINEE_NAME,
            n.NOMINEE_PERCENTAGE
        FROM dbo.vw_State_Nominee_Normalized AS n
        INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
            ON u.ImportId = n.ImportId
           AND u.PRAN = n.PRAN
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = n.ImportId
           AND gsi.PRAN = n.PRAN
           AND gsi.TierNo = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
        WHERE u.ImportId = @ImportId
          AND n.DATA_TIER = N'T1'
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY n.PRAN, n.NOMINEE_ROW;
        RETURN;
    END;

    /* Non-row-window branch: single PRAN or PRAN range. */
    SELECT
        n.NOMINEE_ROW,
        n.PRAN,
        n.PRAN AS Id,
        n.DATA_TIER,
        n.NOMINEE_NAME,
        n.NOMINEE_PERCENTAGE
    FROM dbo.vw_State_Nominee_Normalized AS n
    INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
        ON u.ImportId = n.ImportId
       AND u.PRAN = n.PRAN
    WHERE u.ImportId = @ImportId
      AND n.DATA_TIER = N'T1'
      AND (@Pran IS NULL OR n.PRAN = @Pran)
      AND (@StartPran IS NULL OR n.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR n.PRAN <= @EndPran)
    ORDER BY n.PRAN, n.NOMINEE_ROW;
END;
GO

/* ============================================================
   3. Diagnostic output
   ------------------------------------------------------------
   Quick sanity checks - replace @SampleImportId / @SampleStart /
   @SampleEnd with the import and row window you are testing.
*/
PRINT 'Patch 11 hotfix complete: SP_SUMMARY_QUERY_NON + SP_NOMINEE_QUERY_NON restored to safe (script.sql) semantics. Re-run a small batch to confirm Investment Summary and Nominee Name sections print.';
PRINT '';
PRINT 'OPTIONAL: paste the block below into SSMS, set @SampleImportId / @SampleStart / @SampleEnd to a known-good row window, and inspect the row counts to confirm the fix.';
PRINT '';
PRINT '----------------------------------------------------------';
PRINT 'DECLARE @SampleImportId bigint = <YourImportId>;';
PRINT 'DECLARE @SampleStart    int    = 1;';
PRINT 'DECLARE @SampleEnd      int    = 50;';
PRINT '';
PRINT '/* Row counts the SPs should now produce. */';
PRINT 'EXEC dbo.SP_SUMMARY_QUERY_NON @ImportId = @SampleImportId, @StartRow = @SampleStart, @EndRow = @SampleEnd;';
PRINT 'EXEC dbo.SP_NOMINEE_QUERY_NON @ImportId = @SampleImportId, @StartRow = @SampleStart, @EndRow = @SampleEnd;';
PRINT '';
PRINT '/* Underlying universe / sort-index counts for the same row window. */';
PRINT 'SELECT COUNT(*) AS [Universe T1 NonSub rows]';
PRINT '  FROM dbo.vw_State_T1NonSubscriberUniverse u';
PRINT ' WHERE u.ImportId = @SampleImportId;';
PRINT '';
PRINT 'SELECT COUNT(*) AS [GSI rows in window]';
PRINT '  FROM dbo.State_GlobalSortIndex g';
PRINT ' WHERE g.ImportId = @SampleImportId';
PRINT '   AND g.TierNo = 1';
PRINT '   AND g.Category = N''NON_SUBSCRIBER''';
PRINT '   AND g.RowNo BETWEEN @SampleStart AND @SampleEnd;';
PRINT '----------------------------------------------------------';
GO
