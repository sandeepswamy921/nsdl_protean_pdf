/*
Tier-1 Non-Subscriber wrapper stored procedure.

Goal:
  - Replace 11 round-trips (11 stored procs) with 1 call that returns 11 resultsets.
  - Keep the resultset shapes compatible with the existing Crystal DataSet tables:
      ReportQuery, StatementDate, FirstScheme, SecondScheme, ThirdScheme, ForthScheme,
      ContributionQuery, AcctManagement, TransactionQuery, NomineeQuery, SummaryQuery
  - Supports the same parameters (@ImportId, @Pran, @StartPran, @EndPran, @StartRow, @EndRow).

Usage:
  - Deploy to NSDLProteanSG (Protean DB).
  - C# will call this proc once per batch and load all 11 resultsets into the existing DataSet.
*/

USE [NSDLProteanSG];
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO

CREATE OR ALTER PROCEDURE [dbo].[usp_T1_NON_SUBSCRIBER_ALL]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    -------------------------------------------------------------------------
    -- 1) ReportQuery (SP_T1_NON_SUBSCRIBER_REPORT)
    -------------------------------------------------------------------------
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
           AND u.PRAN = s.PRAN
        WHERE s.ImportId = @ImportId
          AND s.TierNo = 1
          AND s.Category = N'NON_SUBSCRIBER'
          AND s.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY s.RowNo;
    END
    ELSE
    BEGIN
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
    END

    -------------------------------------------------------------------------
    -- 2) StatementDate (SP_STATEMENT_DATE_NON)
    -------------------------------------------------------------------------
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
           AND u.PRAN = t.PRAN
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = t.ImportId
           AND gsi.PRAN = t.PRAN
           AND gsi.TierNo = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
        WHERE u.ImportId = @ImportId
          AND t.DATA_TIER = N'T1'
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        GROUP BY t.PRAN, t.DATA_TIER
        ORDER BY t.PRAN;
    END
    ELSE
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
           AND u.PRAN = t.PRAN
        WHERE u.ImportId = @ImportId
          AND t.DATA_TIER = N'T1'
          AND (@Pran IS NULL OR t.PRAN = @Pran)
          AND (@StartPran IS NULL OR t.PRAN >= @StartPran)
          AND (@EndPran IS NULL OR t.PRAN <= @EndPran)
        GROUP BY t.PRAN, t.DATA_TIER
        ORDER BY t.PRAN;
    END

    -------------------------------------------------------------------------
    -- 3) FirstScheme (SP_FIRST_SCHEME_NON)
    -------------------------------------------------------------------------
    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT s.*
        FROM dbo.vw_State_SchemeSummary_Normalized AS s
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN = s.PRAN
           AND gsi.TierNo = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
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
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY s.PRAN;
    END
    ELSE
    BEGIN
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
    END

    -------------------------------------------------------------------------
    -- 4) SecondScheme (SP_SECOND_SCHEME_NON)
    -------------------------------------------------------------------------
    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT s.*
        FROM dbo.vw_State_SchemeSummary_Normalized AS s
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN = s.PRAN
           AND gsi.TierNo = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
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
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY s.PRAN;
    END
    ELSE
    BEGIN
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
    END

    -------------------------------------------------------------------------
    -- 5) ThirdScheme (SP_THIRD_SCHEME_NON)
    -------------------------------------------------------------------------
    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT s.*
        FROM dbo.vw_State_SchemeSummary_Normalized AS s
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN = s.PRAN
           AND gsi.TierNo = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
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
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY s.PRAN;
    END
    ELSE
    BEGIN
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
    END

    -------------------------------------------------------------------------
    -- 6) ForthScheme (SP_FORTH_SCHEME_NON)
    -------------------------------------------------------------------------
    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT s.*
        FROM dbo.vw_State_SchemeSummary_Normalized AS s
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN = s.PRAN
           AND gsi.TierNo = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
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
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY s.PRAN;
    END
    ELSE
    BEGIN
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
    END

    -------------------------------------------------------------------------
    -- 7) ContributionQuery (SP_CONTRIBUTION_QUERY_NON)
    -------------------------------------------------------------------------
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
        INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
            ON u.ImportId = c.ImportId
           AND u.PRAN = TRY_CAST(c.[PRAN] AS bigint)
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = c.ImportId
           AND gsi.PRAN = TRY_CAST(c.[PRAN] AS bigint)
           AND gsi.TierNo = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
        WHERE u.ImportId = @ImportId
          AND UPPER(LTRIM(RTRIM(c.[TIER_TYPE]))) = N'T1'
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY TRY_CAST(c.[PRAN] AS bigint), TRY_CONVERT(date, c.[TRANS_DATE], 105);
    END
    ELSE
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
        INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
            ON u.ImportId = c.ImportId
           AND u.PRAN = TRY_CAST(c.[PRAN] AS bigint)
        WHERE u.ImportId = @ImportId
          AND UPPER(LTRIM(RTRIM(c.[TIER_TYPE]))) = N'T1'
          AND (@Pran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) = @Pran)
          AND (@StartPran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) >= @StartPran)
          AND (@EndPran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) <= @EndPran)
        ORDER BY TRY_CAST(c.[PRAN] AS bigint), TRY_CONVERT(date, c.[TRANS_DATE], 105);
    END

    -------------------------------------------------------------------------
    -- 8) AcctManagement (SP_ACCT_MANAGEMENT_NON)
    -------------------------------------------------------------------------
    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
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
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = c.ImportId
           AND gsi.PRAN = TRY_CAST(c.[PRAN] AS bigint)
           AND gsi.TierNo = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
        WHERE u.ImportId = @ImportId
          AND UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG]))) = N'T1'
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY TRY_CAST(c.[PRAN] AS bigint), TRY_CONVERT(date, c.[CHANGE_DATE], 105);
    END
    ELSE
    BEGIN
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
    END

    -------------------------------------------------------------------------
    -- 9) TransactionQuery (SP_TRANSACTION_QUERY_NON)
    -------------------------------------------------------------------------
    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT *
        FROM (
            SELECT
                1 AS SourceOrder,
                CAST(NULL AS VARCHAR(10)) AS S,
                u.PRAN AS Id,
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
               AND gsi.PRAN = u.PRAN
               AND gsi.TierNo = 1
               AND gsi.Category = N'NON_SUBSCRIBER'
            WHERE u.ImportId = @ImportId
              AND u.TIER_TYPE = 'T1'
              AND gsi.RowNo BETWEEN @StartRow AND @EndRow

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
            INNER JOIN dbo.State_GlobalSortIndex gsi
                ON gsi.ImportId = t.ImportId
               AND gsi.PRAN = TRY_CAST(t.PRAN AS bigint)
               AND gsi.TierNo = 1
               AND gsi.Category = N'NON_SUBSCRIBER'
            WHERE t.ImportId = @ImportId
              AND t.TIER_TYPE = N'T1'
              AND gsi.RowNo BETWEEN @StartRow AND @EndRow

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
            INNER JOIN dbo.State_GlobalSortIndex gsi
                ON gsi.ImportId = s.ImportId
               AND gsi.PRAN = s.PRAN
               AND gsi.TierNo = 1
               AND gsi.Category = N'NON_SUBSCRIBER'
            WHERE s.ImportId = @ImportId
              AND s.TIER_TYPE = 'T1'
              AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ) X
        ORDER BY Id, SourceOrder, OBDate;
    END
    ELSE
    BEGIN
        SELECT *
        FROM (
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
              AND (@Pran IS NULL OR t.PRAN = @Pran)
              AND (@StartPran IS NULL OR t.PRAN >= @StartPran)
              AND (@EndPran IS NULL OR t.PRAN <= @EndPran)

            UNION ALL

            SELECT
                3 AS SourceOrder,
                CAST(NULL AS VARCHAR(10)) AS S,
                s.PRAN AS Id,
                s.STATEMENT_DATE AS OBDate,
                'Closing Balance' AS OBHeading,
                s.SCHEME_NAME_1 AS Scheme,
                s.SCHEME_AMOUNT_1 AS Amount,
                NULL AS NAV,
                s.SCHEME_UNITS_1 AS Units,
                s.SCHEME_NAME_2 AS Scheme1,
                s.SCHEME_AMOUNT_2 AS Amount1,
                NULL AS NAV1,
                s.SCHEME_UNITS_2 AS Units1,
                s.SCHEME_NAME_3 AS Scheme2,
                s.SCHEME_AMOUNT_3 AS Amount2,
                NULL AS NAV2,
                s.SCHEME_UNITS_3 AS Units2,
                NULL AS DeductionUnits
            FROM dbo.TOTAL_TXN_DTLS_PART2 s
            WHERE s.ImportId = @ImportId
              AND s.TIER_TYPE = 'T1'
              AND (@Pran IS NULL OR s.PRAN = @Pran)
              AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
              AND (@EndPran IS NULL OR s.PRAN <= @EndPran)
        ) X
        ORDER BY Id, SourceOrder, OBDate;
    END

    -------------------------------------------------------------------------
    -- 10) NomineeQuery (SP_NOMINEE_QUERY_NON)
    -------------------------------------------------------------------------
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
    END
    ELSE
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
        WHERE u.ImportId = @ImportId
          AND n.DATA_TIER = N'T1'
          AND (@Pran IS NULL OR n.PRAN = @Pran)
          AND (@StartPran IS NULL OR n.PRAN >= @StartPran)
          AND (@EndPran IS NULL OR n.PRAN <= @EndPran)
        ORDER BY n.PRAN, n.NOMINEE_ROW;
    END

    -------------------------------------------------------------------------
    -- 11) SummaryQuery (SP_SUMMARY_QUERY_NON)
    -------------------------------------------------------------------------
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
    END
    ELSE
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
        INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
            ON u.ImportId = s.ImportId
           AND u.PRAN = s.PRAN
        WHERE u.ImportId = @ImportId
          AND s.DATA_TIER = N'T1'
          AND (@Pran IS NULL OR s.PRAN = @Pran)
          AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
          AND (@EndPran IS NULL OR s.PRAN <= @EndPran)
        ORDER BY s.PRAN;
    END
END;
GO

