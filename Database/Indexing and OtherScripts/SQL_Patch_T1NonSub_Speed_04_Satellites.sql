/*
SQL_Patch_T1NonSub_Speed_04_Satellites.sql

Tier-1 Non-Subscriber speed pack, step 4 of 5.

PREREQUISITES (in order):
  - SQL_Patch_T1NonSub_Speed_01_ComputedColumns.sql
  - SQL_Patch_T1NonSub_Speed_02_Indexes.sql
  - SQL_Patch_T1NonSub_Speed_03_Views.sql

Rewrites the row-window (IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL)
branch of every Tier-1 Non-Subscriber satellite SP so that each per-batch
call becomes a single covering-index range scan keyed on the new v2 indexes
instead of a hash join + full-table scan with TRY_CAST on both sides.

Procs updated:
  1.  SP_ACCT_MANAGEMENT_NON         (CHANGE_SUBSCRIBER_DTLS)
  2.  SP_CONTRIBUTION_QUERY_NON      (INV_REDEM_DTLS)
  3.  SP_SUMMARY_QUERY_NON           (INVESTMENT_DETAILS_BLOCK1 + TOTAL_INV_DTLS_BLOCK2)
  4.  SP_TRANSACTION_QUERY_NON       (UNIT_OPEN_BAL + TXN_DTLS_PART + TOTAL_TXN_DTLS_PART2)
  5.  SP_NOMINEE_QUERY_NON           (uses vw_State_Nominee_Normalized)
  6.  SP_STATEMENT_DATE_NON          (uses vw_State_Transaction_Normalized)
  7.  SP_FIRST_SCHEME_NON            (uses vw_State_SchemeSummary_Normalized)
  8.  SP_SECOND_SCHEME_NON           (uses vw_State_SchemeSummary_Normalized)
  9.  SP_THIRD_SCHEME_NON            (uses vw_State_SchemeSummary_Normalized)
  10. SP_FORTH_SCHEME_NON            (uses vw_State_SchemeSummary_Normalized)
  11. SP_T1_NON_SUBSCRIBER_REPORT    (row-window branch; Patch 5 replaces this
                                      again to read from the snapshot table)

Mechanical changes per proc, row-window branch only:
  - TRY_CAST(x.PRAN AS bigint) -> x.PRAN_BI            (joins + projections)
  - gsi.PRAN = TRY_CAST(...)   -> gsi.PRAN = x.PRAN_BI (sargable seek)
  - UPPER(LTRIM(RTRIM(x.[TIER_TYPE_FLAG]))) = N'T1' -> x.NORM_TIER_FLAG = N'T1'
  - UPPER(LTRIM(RTRIM(x.[TIER_TYPE]))) = N'T1'      -> x.NORM_TIER_TYPE = N'T1'
  - TRY_CONVERT(date, x.[CHANGE_DATE], 105) -> x.CHANGE_DATE  (already date)
  - TRY_CONVERT(date, x.[TRANS_DATE], 105)  -> x.TRANS_DATE   (already date)
  - ORDER BY ... TRY_CAST(...) -> ORDER BY x.PRAN_BI, x.<DateCol>

The non-row-window branches (single PRAN / PRAN range) are preserved
verbatim from the current production definitions.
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
   1. SP_ACCT_MANAGEMENT_NON
   ============================================================ */
CREATE OR ALTER PROCEDURE dbo.SP_ACCT_MANAGEMENT_NON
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
            c.PRAN_BI AS PRAN,
            c.PRAN_BI AS Id,
            c.NORM_TIER_FLAG AS DATA_TIER,
            c.CHANGE_DATE AS [Change Date],
            c.CHANGE_TYPE_DES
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
        ORDER BY c.PRAN_BI, c.CHANGE_DATE;
        RETURN;
    END;

    SELECT
        TRY_CAST(c.[PRAN] AS bigint) AS PRAN,
        TRY_CAST(c.[PRAN] AS bigint) AS Id,
        UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG]))) AS DATA_TIER,
        TRY_CONVERT(date, c.[CHANGE_DATE], 105) AS [Change Date],
        c.[CHANGE_TYPE_DES]
    FROM dbo.CHANGE_SUBSCRIBER_DTLS AS c
    INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
        ON u.ImportId = c.ImportId
       AND u.PRAN = TRY_CAST(c.[PRAN] AS bigint)
    WHERE u.ImportId = @ImportId
      AND UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG]))) = N'T1'
      AND (@Pran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) = @Pran)
      AND (@StartPran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) >= @StartPran)
      AND (@EndPran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) <= @EndPran)
    ORDER BY TRY_CAST(c.[PRAN] AS bigint), TRY_CONVERT(date, c.[CHANGE_DATE], 105);
END;
GO

/* ============================================================
   2. SP_CONTRIBUTION_QUERY_NON
   ============================================================ */
CREATE OR ALTER PROCEDURE dbo.SP_CONTRIBUTION_QUERY_NON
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
            c.PRAN_BI AS PRAN,
            c.PRAN_BI AS Id,
            c.NORM_TIER_TYPE AS DATA_TIER,
            c.TRANS_DATE AS [Date],
            c.PARTICULARS,
            CAST(c.EMPLOYEE_CONTRIBUTION AS decimal(22, 2)) AS [Employee Contribution (in Rs.)],
            CAST(c.EMPLOYER_CONTRIBUTION AS decimal(22, 2)) AS [Employer's Contribution (in Rs.)],
            CAST(c.TOTAL_AMOUNT          AS decimal(22, 2)) AS [Total (in Rs.)],
            c.UPLOADED_PROCESSED_BY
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
        ORDER BY c.PRAN_BI, c.TRANS_DATE;
        RETURN;
    END;

    SELECT
        TRY_CAST(c.[PRAN] AS bigint) AS PRAN,
        TRY_CAST(c.[PRAN] AS bigint) AS Id,
        UPPER(LTRIM(RTRIM(c.[TIER_TYPE]))) AS DATA_TIER,
        TRY_CONVERT(date, c.[TRANS_DATE], 105) AS [Date],
        c.[Particulars],
        TRY_CAST(c.[EMPLOYEE_CONTRIBUTION] AS decimal(22, 2)) AS [Employee Contribution (in Rs.)],
        TRY_CAST(c.[EMPLOYER_CONTRIBUTION] AS decimal(22, 2)) AS [Employer's Contribution (in Rs.)],
        TRY_CAST(c.[TOTAL_AMOUNT] AS decimal(22, 2)) AS [Total (in Rs.)],
        c.[UPLOADED_PROCESSED_BY]
    FROM dbo.INV_REDEM_DTLS AS c
    INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
        ON u.ImportId = c.ImportId
       AND u.PRAN = TRY_CAST(c.[PRAN] AS bigint)
    WHERE u.ImportId = @ImportId
      AND UPPER(LTRIM(RTRIM(c.[TIER_TYPE]))) = N'T1'
      AND (@Pran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) = @Pran)
      AND (@StartPran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) >= @StartPran)
      AND (@EndPran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) <= @EndPran)
    ORDER BY TRY_CAST(c.[PRAN] AS bigint), TRY_CONVERT(date, c.[TRANS_DATE], 105);
END;
GO

/* ============================================================
   3. SP_SUMMARY_QUERY_NON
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
                b.PRAN_BI AS PRAN,
                b.PRAN_BI AS Id,
                b.NORM_TIER_TYPE AS DATA_TIER,
                b.STATEMENT_TO_DATE AS [Statement To Date],
                CAST(b.TOTAL_CONTRIBUTION AS decimal(22, 2)) AS [Total Contribution (Rs.)],
                CAST(b.CURRENT_VALUATION  AS decimal(22, 2)) AS [Current Valuation (Rs.)],
                CAST(b.GAIN_LOSS          AS decimal(22, 2)) AS [Gain/Loss (Rs.)],
                TRY_CONVERT(decimal(18, 6), REPLACE(t.[RETURN_ON_INVESTMENT_XIRR], ',', '')) AS [Return on investment (XIRR)]
            FROM dbo.INVESTMENT_DETAILS_BLOCK1 AS b
            LEFT JOIN dbo.TOTAL_INV_DTLS_BLOCK2 AS t
                ON t.ImportId       = b.ImportId
               AND t.PRAN_BI        = b.PRAN_BI
               AND t.NORM_TIER_TYPE = b.NORM_TIER_TYPE
            WHERE b.ImportId = @ImportId
              AND b.NORM_TIER_TYPE = N'T1'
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
           AND u.PRAN_BI  = s.PRAN
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN     = s.PRAN
           AND gsi.TierNo   = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
        WHERE u.ImportId = @ImportId
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY s.PRAN;
        RETURN;
    END;

    ;WITH SummaryRows AS
    (
        SELECT
            b.ImportId,
            TRY_CAST(b.[PRAN] AS bigint) AS PRAN,
            TRY_CAST(b.[PRAN] AS bigint) AS Id,
            UPPER(LTRIM(RTRIM(b.[TIER_TYPE]))) AS DATA_TIER,
            TRY_CONVERT(date, b.[STATEMENT_TO_DATE]) AS [Statement To Date],
            TRY_CAST(b.[TOTAL_CONTRIBUTION] AS decimal(22, 2)) AS [Total Contribution (Rs.)],
            TRY_CAST(b.[CURRENT_VALUATION] AS decimal(22, 2)) AS [Current Valuation (Rs.)],
            TRY_CAST(b.[GAIN_LOSS] AS decimal(22, 2)) AS [Gain/Loss (Rs.)],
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
   4. SP_TRANSACTION_QUERY_NON
   ============================================================ */
CREATE OR ALTER PROCEDURE dbo.SP_TRANSACTION_QUERY_NON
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
        SELECT *
        FROM
        (
            -- 1. UNIT_OPEN_BAL (opening balance)
            SELECT
                1 AS SourceOrder,
                CAST(NULL AS VARCHAR(10)) AS S,
                u.PRAN_BI AS Id,
                u.FROM_DATE AS OBDate,
                'Opening Balance (Units till date)' AS OBHeading,
                u.SCHEME_NAME_1 AS Scheme,
                NULL AS Amount,
                NULL AS NAV,
                u.SCHEME_UNITS_1 AS Units,
                u.SCHEME_NAME_2 AS Scheme1,
                NULL AS Amount1,
                NULL AS NAV1,
                u.SCHEME_UNITS_2 AS Units1,
                u.SCHEME_NAME_3 AS Scheme2,
                NULL AS Amount2,
                NULL AS NAV2,
                u.SCHEME_UNITS_3 AS Units2,
                NULL AS DeductionUnits
            FROM dbo.UNIT_OPEN_BAL u
            INNER JOIN dbo.State_GlobalSortIndex gsi
                ON gsi.ImportId = u.ImportId
               AND gsi.PRAN     = u.PRAN_BI
               AND gsi.TierNo   = 1
               AND gsi.Category = N'NON_SUBSCRIBER'
            WHERE u.ImportId = @ImportId
              AND u.NORM_TIER_TYPE = N'T1'
              AND gsi.RowNo BETWEEN @StartRow AND @EndRow

            UNION ALL

            -- 2. TXN_DTLS_PART (transactions)
            SELECT
                2 AS SourceOrder,
                CAST(NULL AS VARCHAR(10)) AS S,
                t.PRAN_BI AS Id,
                t.TRANS_DATE AS OBDate,
                t.PARTICULARS AS OBHeading,
                t.SCHEME_NAME_1 AS Scheme,
                t.SCHEME_AMOUNT_1 AS Amount,
                t.SCHEME_NAV_1 AS NAV,
                t.SCHEME_UNITS_1 AS Units,
                t.SCHEME_NAME_2 AS Scheme1,
                t.SCHEME_AMOUNT_2 AS Amount1,
                t.SCHEME_NAV_2 AS NAV1,
                t.SCHEME_UNITS_2 AS Units1,
                t.SCHEME_NAME_3 AS Scheme2,
                t.SCHEME_AMOUNT_3 AS Amount2,
                t.SCHEME_NAV_3 AS NAV2,
                t.SCHEME_UNITS_3 AS Units2,
                t.WITHDRAWAL_DEDUCTION_UNITS AS DeductionUnits
            FROM dbo.TXN_DTLS_PART t
            INNER JOIN dbo.State_GlobalSortIndex gsi
                ON gsi.ImportId = t.ImportId
               AND gsi.PRAN     = t.PRAN_BI
               AND gsi.TierNo   = 1
               AND gsi.Category = N'NON_SUBSCRIBER'
            WHERE t.ImportId = @ImportId
              AND t.NORM_TIER_TYPE = N'T1'
              AND gsi.RowNo BETWEEN @StartRow AND @EndRow

            UNION ALL

            -- 3. TOTAL_TXN_DTLS_PART2 (closing balance)
            SELECT
                3 AS SourceOrder,
                CAST(NULL AS VARCHAR(10)) AS S,
                s.PRAN_BI AS Id,
                s.STATEMENT_DATE AS OBDate,
                'Closing Balance' AS OBHeading,
                s.SCHEME_NAME_1 AS Scheme,
                NULL AS Amount,
                NULL AS NAV,
                s.SCHEME_UNITS_1 AS Units,
                s.SCHEME_NAME_2 AS Scheme1,
                NULL AS Amount1,
                NULL AS NAV1,
                s.SCHEME_UNITS_2 AS Units1,
                s.SCHEME_NAME_3 AS Scheme2,
                NULL AS Amount2,
                NULL AS NAV2,
                s.SCHEME_UNITS_3 AS Units2,
                NULL AS DeductionUnits
            FROM dbo.TOTAL_TXN_DTLS_PART2 s
            INNER JOIN dbo.State_GlobalSortIndex gsi
                ON gsi.ImportId = s.ImportId
               AND gsi.PRAN     = s.PRAN_BI
               AND gsi.TierNo   = 1
               AND gsi.Category = N'NON_SUBSCRIBER'
            WHERE s.ImportId = @ImportId
              AND s.NORM_TIER_TYPE = N'T1'
              AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ) X
        ORDER BY Id, SourceOrder, OBDate;

        RETURN;
    END;

    /* Non-window branch - kept verbatim from production. */
    SELECT *
    FROM
    (
        SELECT
            1 AS SourceOrder,
            CAST(NULL AS VARCHAR(10)) AS S,
            u.PRAN AS Id,
            u.FROM_DATE AS OBDate,
            u.NARRATION AS OBHeading,
            u.SCHEME_NAME_1 AS Scheme,
            NULL AS Amount,
            NULL AS NAV,
            u.SCHEME_UNITS_1 AS Units,
            u.SCHEME_NAME_2 AS Scheme1,
            NULL AS Amount1,
            NULL AS NAV1,
            u.SCHEME_UNITS_2 AS Units1,
            u.SCHEME_NAME_3 AS Scheme2,
            NULL AS Amount2,
            NULL AS NAV2,
            u.SCHEME_UNITS_3 AS Units2,
            NULL AS DeductionUnits
        FROM dbo.UNIT_OPEN_BAL u
        WHERE u.ImportId = @ImportId
          AND u.TIER_TYPE = 'T1'

        UNION ALL

        SELECT
            2 AS SourceOrder,
            CAST(NULL AS VARCHAR(10)) AS S,
            t.PRAN AS Id,
            t.TRANS_DATE AS OBDate,
            t.PARTICULARS AS OBHeading,
            t.SCHEME_NAME_1 AS Scheme,
            t.SCHEME_AMOUNT_1 AS Amount,
            t.SCHEME_NAV_1 AS NAV,
            t.SCHEME_UNITS_1 AS Units,
            t.SCHEME_NAME_2 AS Scheme1,
            t.SCHEME_AMOUNT_2 AS Amount1,
            t.SCHEME_NAV_2 AS NAV1,
            t.SCHEME_UNITS_2 AS Units1,
            t.SCHEME_NAME_3 AS Scheme2,
            t.SCHEME_AMOUNT_3 AS Amount2,
            t.SCHEME_NAV_3 AS NAV2,
            t.SCHEME_UNITS_3 AS Units2,
            t.WITHDRAWAL_DEDUCTION_UNITS AS DeductionUnits
        FROM dbo.TXN_DTLS_PART t
        WHERE t.ImportId = @ImportId
          AND t.TIER_TYPE = N'T1'

        UNION ALL

        SELECT
            3 AS SourceOrder,
            CAST(NULL AS VARCHAR(10)) AS S,
            s.PRAN AS Id,
            s.STATEMENT_DATE AS OBDate,
            'Closing Balance' AS OBHeading,
            s.SCHEME_NAME_1 AS Scheme,
            NULL AS Amount,
            NULL AS NAV,
            s.SCHEME_UNITS_1 AS Units,
            s.SCHEME_NAME_2 AS Scheme1,
            NULL AS Amount1,
            NULL AS NAV1,
            s.SCHEME_UNITS_2 AS Units1,
            s.SCHEME_NAME_3 AS Scheme2,
            NULL AS Amount2,
            NULL AS NAV2,
            s.SCHEME_UNITS_3 AS Units2,
            NULL AS DeductionUnits
        FROM dbo.TOTAL_TXN_DTLS_PART2 s
        WHERE s.ImportId = @ImportId
          AND s.TIER_TYPE = 'T1'
    ) X
    WHERE (@Pran IS NULL OR X.Id = @Pran)
      AND (@StartPran IS NULL OR X.Id >= @StartPran)
      AND (@EndPran IS NULL OR X.Id <= @EndPran)
    ORDER BY Id, SourceOrder, OBDate;
END;
GO

/* ============================================================
   5. SP_NOMINEE_QUERY_NON
   ============================================================ */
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
           AND u.PRAN_BI  = n.PRAN
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = n.ImportId
           AND gsi.PRAN     = n.PRAN
           AND gsi.TierNo   = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
        WHERE u.ImportId = @ImportId
          AND n.DATA_TIER = N'T1'
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY n.PRAN, n.NOMINEE_ROW;
        RETURN;
    END;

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
   6. SP_STATEMENT_DATE_NON
   ============================================================ */
CREATE OR ALTER PROCEDURE dbo.SP_STATEMENT_DATE_NON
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
            t.PRAN,
            t.DATA_TIER,
            MIN(t.TXN_DATE) AS FYStart,
            DATEADD(DAY, -1, DATEADD(YEAR, 1, MAX(t.TXN_DATE))) AS FYEnd,
            DATEADD(YEAR, 1, MIN(t.TXN_DATE)) AS SDate,
            GETDATE() AS GDate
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
        ORDER BY t.PRAN;
        RETURN;
    END;

    SELECT
        t.PRAN,
        t.DATA_TIER,
        MIN(t.TXN_DATE) AS FYStart,
        DATEADD(DAY, -1, DATEADD(YEAR, 1, MAX(t.TXN_DATE))) AS FYEnd,
        DATEADD(YEAR, 1, MIN(t.TXN_DATE)) AS SDate,
        GETDATE() AS GDate
    FROM dbo.vw_State_Transaction_Normalized AS t
    INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
        ON u.ImportId = t.ImportId
       AND u.PRAN = t.PRAN
    WHERE u.ImportId = @ImportId
      AND t.DATA_TIER = N'T1'
      AND (@Pran IS NULL OR t.PRAN = @Pran)
      AND (@StartPran IS NULL OR t.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR t.PRAN <= @EndPran)
    GROUP BY t.PRAN, t.DATA_TIER
    ORDER BY t.PRAN;
END;
GO

/* ============================================================
   7. SP_FIRST_SCHEME_NON
   ============================================================ */
CREATE OR ALTER PROCEDURE dbo.SP_FIRST_SCHEME_NON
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
        SELECT s.*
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
        ORDER BY s.PRAN;
        RETURN;
    END;

    SELECT *
    FROM dbo.vw_State_SchemeSummary_Normalized AS s
    WHERE s.ImportId = @ImportId
      AND s.DATA_TIER = N'T1'
      AND s.ROW_NO = 1
      AND EXISTS
      (
          SELECT 1
          FROM dbo.vw_State_T1NonSubscriberUniverse AS u
          WHERE u.ImportId = s.ImportId
            AND u.PRAN = s.PRAN
      )
      AND (@Pran IS NULL OR s.PRAN = @Pran)
      AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR s.PRAN <= @EndPran)
    ORDER BY s.PRAN;
END;
GO

/* ============================================================
   8. SP_SECOND_SCHEME_NON
   ============================================================ */
CREATE OR ALTER PROCEDURE dbo.SP_SECOND_SCHEME_NON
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
        SELECT s.*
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
        ORDER BY s.PRAN;
        RETURN;
    END;

    SELECT *
    FROM dbo.vw_State_SchemeSummary_Normalized AS s
    WHERE s.ImportId = @ImportId
      AND s.DATA_TIER = N'T1'
      AND s.ROW_NO = 2
      AND EXISTS
      (
          SELECT 1
          FROM dbo.vw_State_T1NonSubscriberUniverse AS u
          WHERE u.ImportId = s.ImportId
            AND u.PRAN = s.PRAN
      )
      AND (@Pran IS NULL OR s.PRAN = @Pran)
      AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR s.PRAN <= @EndPran)
    ORDER BY s.PRAN;
END;
GO

/* ============================================================
   9. SP_THIRD_SCHEME_NON
   ============================================================ */
CREATE OR ALTER PROCEDURE dbo.SP_THIRD_SCHEME_NON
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
        SELECT s.*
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
        ORDER BY s.PRAN;
        RETURN;
    END;

    SELECT *
    FROM dbo.vw_State_SchemeSummary_Normalized AS s
    WHERE s.ImportId = @ImportId
      AND s.DATA_TIER = N'T1'
      AND s.ROW_NO = 3
      AND EXISTS
      (
          SELECT 1
          FROM dbo.vw_State_T1NonSubscriberUniverse AS u
          WHERE u.ImportId = s.ImportId
            AND u.PRAN = s.PRAN
      )
      AND (@Pran IS NULL OR s.PRAN = @Pran)
      AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR s.PRAN <= @EndPran)
    ORDER BY s.PRAN;
END;
GO

/* ============================================================
   10. SP_FORTH_SCHEME_NON
   ============================================================ */
CREATE OR ALTER PROCEDURE dbo.SP_FORTH_SCHEME_NON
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
        SELECT s.*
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
        ORDER BY s.PRAN;
        RETURN;
    END;

    SELECT *
    FROM dbo.vw_State_SchemeSummary_Normalized AS s
    WHERE s.ImportId = @ImportId
      AND s.DATA_TIER = N'T1'
      AND s.ROW_NO = 4
      AND EXISTS
      (
          SELECT 1
          FROM dbo.vw_State_T1NonSubscriberUniverse AS u
          WHERE u.ImportId = s.ImportId
            AND u.PRAN = s.PRAN
      )
      AND (@Pran IS NULL OR s.PRAN = @Pran)
      AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR s.PRAN <= @EndPran)
    ORDER BY s.PRAN;
END;
GO

/* ============================================================
   11. SP_T1_NON_SUBSCRIBER_REPORT (row-window branch)
   NOTE: Patch 5 supersedes this row-window branch with one that reads from
   dbo.State_T1NonSub_UniverseSnapshot. Until Patch 5 is applied, this
   version reads from vw_State_T1NonSubscriberUniverse (which itself was
   rewritten in Patch 3 to use PRAN_BI joins).
   ============================================================ */
CREATE OR ALTER PROCEDURE dbo.SP_T1_NON_SUBSCRIBER_REPORT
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
            u.SID,
            CONCAT(
                CAST(s.RowNo AS nvarchar(20)),
                ' / ',
                ISNULL(u.[DDO Reg No], ''),
                ' / ',
                ISNULL(CAST(u.[PAO Reg. No] AS nvarchar(20)), '')
            ) AS RW,
            u.[ImagePath] AS ImagePath,
            CAST('' AS nvarchar(260)) AS PRANPATH,
            s.RowNo AS [ROW],
            u.ImportId,
            u.PRAN,
            u.PRAN AS Id,
            u.[Tier-1 Status] AS ACTIVE,
            u.[Tier-2 Status] AS ACTIVE1,
            u.[Tier-2 Tax Saver Status] AS T2TSS,
            u.[Generation Date] AS PRANDATE,
            u.[Investment Choice] AS SCHEMESETUP,
            CONCAT_WS(' ',
                NULLIF(LTRIM(RTRIM(u.[Subscriber First Name])), ''),
                NULLIF(LTRIM(RTRIM(u.[Subscriber Middle Name])), ''),
                NULLIF(LTRIM(RTRIM(u.[Subscriber Last Name])), '')
            ) AS NAME,
            u.[Address],
            u.[DDO Reg No] AS DDO_REG_NO,
            u.[DDO Office Name] AS DDONAME,
            u.[PAO Reg. No] AS PAO_REG_NO,
            u.[PAO Name] AS PAONAME,
            u.[IFA Status] AS F23,
            u.[pao_gov_type] AS F24,
            u.[pao_type] AS F25,
            u.[Language Flag] AS F26,
            u.[Subscriber Hindi First Name] AS F27,
            u.[Subscriber Hindi Middle Name] AS F28,
            u.[Subscriber Hindi Last Name] AS F29,
            u.[Subscriber Mobile Number] AS MOBILE,
            u.[Subscriber e-mail ID] AS EMAIL,
            u.[DOB] AS DOB,
            u.[Tier-1 Virtual Account status] AS T1VAS,
            u.[Tier-2 Virtual Account status] AS T2VAS,
            u.[UPS Status] AS T
        FROM dbo.State_GlobalSortIndex AS s
        INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
            ON u.ImportId = s.ImportId
           AND u.PRAN_BI  = s.PRAN
        WHERE s.ImportId = @ImportId
          AND s.TierNo = 1
          AND s.Category = N'NON_SUBSCRIBER'
          AND s.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY s.RowNo;
        RETURN;
    END;

    SELECT
        u.SID,
        CONCAT(
            ROW_NUMBER() OVER (ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), u.PRAN),
            ' / ',
            ISNULL(u.[DDO Reg No], ''),
            ' / ',
            ISNULL(CAST(u.[PAO Reg. No] AS nvarchar(20)), '')
        ) AS RW,
        u.[ImagePath] AS ImagePath,
        CAST('' AS nvarchar(260)) AS PRANPATH,
        ROW_NUMBER() OVER (ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), u.PRAN) AS [ROW],
        u.ImportId,
        u.PRAN,
        u.PRAN AS Id,
        u.[Tier-1 Status] AS ACTIVE,
        u.[Tier-2 Status] AS ACTIVE1,
        u.[Tier-2 Tax Saver Status] AS T2TSS,
        u.[Generation Date] AS PRANDATE,
        u.[Investment Choice] AS SCHEMESETUP,
        u.[Subscriber First Name] AS NAME,
        u.[Subscriber Middle Name] AS NAME1,
        u.[Subscriber Last Name] AS NAME2,
        u.[Address],
        u.[DDO Reg No] AS DDO_REG_NO,
        u.[DDO Office Name] AS DDONAME,
        u.[PAO Reg. No] AS PAO_REG_NO,
        u.[PAO Name] AS PAONAME,
        u.[IFA Status] AS F23,
        u.[pao_gov_type] AS F24,
        u.[pao_type] AS F25,
        u.[Language Flag] AS F26,
        u.[Subscriber Hindi First Name] AS F27,
        u.[Subscriber Hindi Middle Name] AS F28,
        u.[Subscriber Hindi Last Name] AS F29,
        u.[Subscriber Mobile Number] AS MOBILE,
        u.[Subscriber e-mail ID] AS EMAIL,
        u.[DOB] AS DOB,
        u.[Tier-1 Virtual Account status] AS T1VAS,
        u.[Tier-2 Virtual Account status] AS T2VAS,
        u.[UPS Status] AS T
    FROM dbo.vw_State_T1NonSubscriberUniverse AS u
    WHERE u.ImportId = @ImportId
      AND (@Pran IS NULL OR u.PRAN = @Pran)
      AND (@StartPran IS NULL OR u.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR u.PRAN <= @EndPran)
    ORDER BY u.SID;
END;
GO

PRINT 'Patch 4 complete: 11 Tier-1 Non-Subscriber satellite SP row-window branches rewritten to use PRAN_BI + NORM_*.';
GO
