/*
State Tier-1 *scheme* satellite procedures: add @StartRow / @EndRow for the same global sort slice
as SP_T1_SCHEME_SUBSCRIBER_REPORT (mirrors SQL_Patch_State_T1_Satellite_Procs_RowWindow.sql for subscribers).

When BOTH @StartRow and @EndRow are NOT NULL, PRANs are restricted via dbo.State_GlobalSortIndex
(TierNo = 1, Category = SCHEME). CK_State_GlobalSortIndex_Category allows 'SCHEME' — see
StateGlobalSortIndexSchemaService.cs. Aligns with DNF: StateTier1SchemeCrystalService Fill(... StartRow, EndRow).

When either is NULL, behaviour matches the original @Pran / @StartPran / @EndPran filters (your existing body).

SP_TRANSACTION_QUERY_SCHEME: t.PRAN_TYPE is left as N'SUBSCRIBER' (same pattern as the subscriber
patch) because TXN_DTLS_PART often classifies T1 lines that way; the *eligible* scope is enforced
by GSI (Category=SCHEME) and vw_State_T1SchemeUniverse. If your existing base procedure used a
different PRAN_TYPE, change BOTH branches of that procedure to match it.

Deploy on: NSDLProteanSG (adjust USE if needed).
Requires: dbo.State_GlobalSortIndex for the import (build proc for T1 / SCHEME as per your deployment).
*/

USE [NSDLProteanSG];
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO

ALTER PROCEDURE [dbo].[SP_ACCT_MANAGEMENT_SCHEME]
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
            TRY_CAST(c.[PRAN] AS bigint) AS PRAN,
            TRY_CAST(c.[PRAN] AS bigint) AS Id,
            UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG]))) AS DATA_TIER,
            TRY_CONVERT(date, c.[CHANGE_DATE], 105) AS [Change Date],
            c.[CHANGE_TYPE_DES]
        FROM dbo.CHANGE_SUBSCRIBER_DTLS AS c
        INNER JOIN dbo.vw_State_T1SchemeUniverse AS u
            ON u.ImportId = c.ImportId
           AND u.PRAN = TRY_CAST(c.[PRAN] AS bigint)
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = c.ImportId
           AND gsi.PRAN = TRY_CAST(c.[PRAN] AS bigint)
           AND gsi.TierNo = 1
           AND gsi.Category = N'SCHEME'
        WHERE u.ImportId = @ImportId
          AND UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG]))) = N'T1'
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY TRY_CAST(c.[PRAN] AS bigint), TRY_CONVERT(date, c.[CHANGE_DATE], 105);
        RETURN;
    END;

    SELECT
        TRY_CAST(c.[PRAN] AS bigint) AS PRAN,
        TRY_CAST(c.[PRAN] AS bigint) AS Id,
        UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG]))) AS DATA_TIER,
        TRY_CONVERT(date, c.[CHANGE_DATE], 105) AS [Change Date],
        c.[CHANGE_TYPE_DES]
    FROM dbo.CHANGE_SUBSCRIBER_DTLS AS c
    INNER JOIN dbo.vw_State_T1SchemeUniverse AS u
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

ALTER PROCEDURE [dbo].[SP_CONTRIBUTION_QUERY_SCHEME]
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
        INNER JOIN dbo.vw_State_T1SchemeUniverse AS u
            ON u.ImportId = c.ImportId
           AND u.PRAN = TRY_CAST(c.[PRAN] AS bigint)
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = c.ImportId
           AND gsi.PRAN = TRY_CAST(c.[PRAN] AS bigint)
           AND gsi.TierNo = 1
           AND gsi.Category = N'SCHEME'
        WHERE u.ImportId = @ImportId
          AND UPPER(LTRIM(RTRIM(c.[TIER_TYPE]))) = N'T1'
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY TRY_CAST(c.[PRAN] AS bigint), TRY_CONVERT(date, c.[TRANS_DATE], 105);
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
    INNER JOIN dbo.vw_State_T1SchemeUniverse AS u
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

ALTER PROCEDURE [dbo].[SP_FIRST_SCHEME_SCHEME]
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
           AND gsi.PRAN = s.PRAN
           AND gsi.TierNo = 1
           AND gsi.Category = N'SCHEME'
        WHERE s.ImportId = @ImportId
          AND s.DATA_TIER = N'T1'
          AND s.ROW_NO = 1
          AND EXISTS
          (
              SELECT 1
              FROM dbo.vw_State_T1SchemeUniverse AS u
              WHERE u.ImportId = s.ImportId
                AND u.PRAN = s.PRAN
          )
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
          FROM dbo.vw_State_T1SchemeUniverse AS u
          WHERE u.ImportId = s.ImportId
            AND u.PRAN = s.PRAN
      )
      AND (@Pran IS NULL OR s.PRAN = @Pran)
      AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR s.PRAN <= @EndPran)
    ORDER BY s.PRAN;
END;
GO

ALTER PROCEDURE [dbo].[SP_SECOND_SCHEME_SCHEME]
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
           AND gsi.PRAN = s.PRAN
           AND gsi.TierNo = 1
           AND gsi.Category = N'SCHEME'
        WHERE s.ImportId = @ImportId
          AND s.DATA_TIER = N'T1'
          AND s.ROW_NO = 2
          AND EXISTS
          (
              SELECT 1
              FROM dbo.vw_State_T1SchemeUniverse AS u
              WHERE u.ImportId = s.ImportId
                AND u.PRAN = s.PRAN
          )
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
          FROM dbo.vw_State_T1SchemeUniverse AS u
          WHERE u.ImportId = s.ImportId
            AND u.PRAN = s.PRAN
      )
      AND (@Pran IS NULL OR s.PRAN = @Pran)
      AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR s.PRAN <= @EndPran)
    ORDER BY s.PRAN;
END;
GO

ALTER PROCEDURE [dbo].[SP_THIRD_SCHEME_SCHEME]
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
           AND gsi.PRAN = s.PRAN
           AND gsi.TierNo = 1
           AND gsi.Category = N'SCHEME'
        WHERE s.ImportId = @ImportId
          AND s.DATA_TIER = N'T1'
          AND s.ROW_NO = 3
          AND EXISTS
          (
              SELECT 1
              FROM dbo.vw_State_T1SchemeUniverse AS u
              WHERE u.ImportId = s.ImportId
                AND u.PRAN = s.PRAN
          )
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
          FROM dbo.vw_State_T1SchemeUniverse AS u
          WHERE u.ImportId = s.ImportId
            AND u.PRAN = s.PRAN
      )
      AND (@Pran IS NULL OR s.PRAN = @Pran)
      AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR s.PRAN <= @EndPran)
    ORDER BY s.PRAN;
END;
GO

ALTER PROCEDURE [dbo].[SP_FORTH_SCHEME_SCHEME]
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
           AND gsi.PRAN = s.PRAN
           AND gsi.TierNo = 1
           AND gsi.Category = N'SCHEME'
        WHERE s.ImportId = @ImportId
          AND s.DATA_TIER = N'T1'
          AND s.ROW_NO = 4
          AND EXISTS
          (
              SELECT 1
              FROM dbo.vw_State_T1SchemeUniverse AS u
              WHERE u.ImportId = s.ImportId
                AND u.PRAN = s.PRAN
          )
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
          FROM dbo.vw_State_T1SchemeUniverse AS u
          WHERE u.ImportId = s.ImportId
            AND u.PRAN = s.PRAN
      )
      AND (@Pran IS NULL OR s.PRAN = @Pran)
      AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR s.PRAN <= @EndPran)
    ORDER BY s.PRAN;
END;
GO

ALTER PROCEDURE [dbo].[SP_NOMINEE_QUERY_SCHEME]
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
        INNER JOIN dbo.vw_State_T1SchemeUniverse AS u
            ON u.ImportId = n.ImportId
           AND u.PRAN = n.PRAN
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = n.ImportId
           AND gsi.PRAN = n.PRAN
           AND gsi.TierNo = 1
           AND gsi.Category = N'SCHEME'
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
    INNER JOIN dbo.vw_State_T1SchemeUniverse AS u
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

ALTER PROCEDURE [dbo].[SP_STATEMENT_DATE_SCHEME]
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
        INNER JOIN dbo.vw_State_T1SchemeUniverse AS u
            ON u.ImportId = t.ImportId
           AND u.PRAN = t.PRAN
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = t.ImportId
           AND gsi.PRAN = t.PRAN
           AND gsi.TierNo = 1
           AND gsi.Category = N'SCHEME'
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
    INNER JOIN dbo.vw_State_T1SchemeUniverse AS u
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

ALTER PROCEDURE [dbo].[SP_SUMMARY_QUERY_SCHEME]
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
        WITH SummaryRows AS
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
        INNER JOIN dbo.vw_State_T1SchemeUniverse AS u
            ON u.ImportId = s.ImportId
           AND u.PRAN = s.PRAN
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN = s.PRAN
           AND gsi.TierNo = 1
           AND gsi.Category = N'SCHEME'
        WHERE u.ImportId = @ImportId
          AND s.DATA_TIER = N'T1'
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY s.PRAN;
        RETURN;
    END;

    WITH SummaryRows AS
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
    INNER JOIN dbo.vw_State_T1SchemeUniverse AS u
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

ALTER PROCEDURE [dbo].[SP_TRANSACTION_QUERY_SCHEME]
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
        FROM dbo.TXN_DTLS_PART AS t
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = t.ImportId
           AND gsi.PRAN = TRY_CAST(t.PRAN AS bigint)
           AND gsi.TierNo = 1
           AND gsi.Category = N'SCHEME'
        LEFT JOIN dbo.vw_PRAN_CLASSIFICATION AS pc
            ON pc.ImportId = t.ImportId
           AND pc.PRAN = TRY_CAST(t.PRAN AS bigint)
        WHERE t.ImportId = @ImportId
          AND t.TIER_TYPE = N'T1'
          AND t.PRAN_TYPE = N'SUBSCRIBER'
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY
            t.PRAN,
            t.TRANS_DATE,
            t.Id;
        RETURN;
    END;

    SELECT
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
    FROM dbo.TXN_DTLS_PART AS t
    LEFT JOIN dbo.vw_PRAN_CLASSIFICATION AS pc
        ON pc.ImportId = t.ImportId
       AND pc.PRAN = TRY_CAST(t.PRAN AS bigint)
    WHERE t.ImportId = @ImportId
      AND t.TIER_TYPE = N'T1'
      AND (@Pran IS NULL OR t.PRAN = @Pran)
      AND (@StartPran IS NULL OR t.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR t.PRAN <= @EndPran)
      AND t.PRAN_TYPE = N'SUBSCRIBER'
    ORDER BY
        t.PRAN,
        t.TRANS_DATE,
        t.Id;
END;
GO
