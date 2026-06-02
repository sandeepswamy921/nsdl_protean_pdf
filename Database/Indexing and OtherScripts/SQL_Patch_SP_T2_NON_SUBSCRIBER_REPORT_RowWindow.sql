/*
Deploy / patch dbo.SP_T2_NON_SUBSCRIBER_REPORT (Crystal ReportQuery).
The app still calls this name — nothing was removed from C#.

Use CREATE OR ALTER so this works when the procedure is missing on the DB.
If you only ran SQL_Patch_PRAN_MASTER_TierType.sql, that patch does NOT touch this SP.

Patch NSDLProteanSG SP_T2_NON_SUBSCRIBER_REPORT for correct PKG/RW (global sort).

Your row-window block (@StartRow / @EndRow) is already correct when it joins
dbo.State_GlobalSortIndex (TierNo = 2, Category = NON_SUBSCRIBER).

The PRAN-range / single-PRAN fallback still used ROW_NUMBER() OVER (ORDER BY PRAN),
which is NOT pincode+PRAN global order. That makes ReportQuery.ROW and RW wrong when
the app falls back to @StartPran/@EndPran (or before sort index is populated).

Requires:
  - dbo.vw_State_PranMaster_TierOfficePivot (SQL_Patch_PRAN_MASTER_TierType.sql)
  - dbo.usp_BuildStateT2NonSubscriberSortIndex (run once per import via app or manually)
  - dbo.State_GlobalSortIndex rows for ImportId, TierNo = 2, Category = NON_SUBSCRIBER

  Tier office: Crystal T1/T2 sections must use T1_* / T2_* from pivot — not COALESCE
  from vw_State_T2NonSubscriberUniverse (that view prefers the T2 PRAN_MASTER row).
*/

USE [NSDLProteanSG];
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO

CREATE OR ALTER PROCEDURE [dbo].[SP_T2_NON_SUBSCRIBER_REPORT]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    /* Batch path: global sort slice (same PRAN set as usp_GetStateT2NonSubscriberBatch). */
    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        ;WITH BaseData AS
        (
            SELECT
                u.*,
                s.RowNo AS RN,
                p.T1_DDO_REG_NO,
                p.T1_DDO_OFFICE_NAME,
                p.T1_PAO_REG_NO,
                p.T1_PAO_NAME,
                p.T1_GENERATION_DATE,
                p.T1_INVESTMENT_CHOICE,
                p.T1_IFA_STATUS,
                p.T1_PAO_GOV_TYPE,
                p.T1_PAO_TYPE,
                p.T2_DDO_REG_NO,
                p.T2_DDO_OFFICE_NAME,
                p.T2_PAO_REG_NO,
                p.T2_PAO_NAME,
                p.T2_GENERATION_DATE,
                p.T2_INVESTMENT_CHOICE,
                p.T2_IFA_STATUS,
                p.T2_PAO_GOV_TYPE,
                p.T2_PAO_TYPE
            FROM dbo.vw_State_T2NonSubscriberUniverse AS u
            INNER JOIN dbo.State_GlobalSortIndex AS s
                ON s.ImportId = u.ImportId
               AND s.PRAN = u.PRAN
            LEFT JOIN dbo.vw_State_PranMaster_TierOfficePivot AS p
                ON p.ImportId = u.ImportId
               AND p.PRAN = u.PRAN
            WHERE s.ImportId = @ImportId
              AND s.TierNo = 2
              AND s.Category = N'NON_SUBSCRIBER'
              AND s.RowNo BETWEEN @StartRow AND @EndRow
        )
        SELECT *
        FROM
        (
            SELECT
                CONCAT(
                    CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                    CAST(u.PRAN AS nvarchar(20)),
                    'T1'
                ) AS SId,
                CONCAT(
                    CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                    CAST(u.PRAN AS nvarchar(20)),
                    'T1'
                ) AS SId_STR,

                CONCAT(
                    CAST(u.RN AS nvarchar(20)),
                    ' / ',
                    ISNULL(u.T1_DDO_REG_NO, ''),
                    ' / ',
                    ISNULL(CAST(u.T1_PAO_REG_NO AS nvarchar(20)), '')
                ) AS RW,

                u.ImagePath,
                CAST('' AS nvarchar(260)) AS PRANPATH,

                u.RN AS [ROW],

                u.ImportId,
                u.PRAN,
                u.PRAN AS Id,

                u.[Tier-1 Status] AS ACTIVE,
                u.[Tier-2 Status] AS ACTIVE1,
                u.[Tier-2 Tax Saver Status] AS T2TSS,

                u.T1_GENERATION_DATE AS PRANDATE,
                u.T1_INVESTMENT_CHOICE AS SCHEMESETUP,

                CONCAT_WS(' ',
                    NULLIF(LTRIM(RTRIM(u.[Subscriber First Name])), ''),
                    NULLIF(LTRIM(RTRIM(u.[Subscriber Middle Name])), ''),
                    NULLIF(LTRIM(RTRIM(u.[Subscriber Last Name])), '')
                ) AS NAME,

                u.[Address],

                u.T1_DDO_REG_NO AS DDO_REG_NO,
                u.T1_DDO_OFFICE_NAME AS DDONAME,

                u.T1_PAO_REG_NO AS PAO_REG_NO,
                u.T1_PAO_NAME AS PAONAME,

                u.T1_IFA_STATUS AS F23,
                u.T1_PAO_GOV_TYPE AS F24,
                u.T1_PAO_TYPE AS F25,

                u.[Language Flag] AS F26,
                u.[Subscriber Hindi First Name] AS F27,
                u.[Subscriber Hindi Middle Name] AS F28,
                u.[Subscriber Hindi Last Name] AS F29,

                u.[Subscriber Mobile Number] AS MOBILE,
                u.[Subscriber e-mail ID] AS EMAIL,
                u.[DOB],

                u.[Tier-1 Virtual Account status] AS T1VAS,
                u.[Tier-2 Virtual Account status] AS T2VAS,

                'T1' AS T,
                'T1' AS T_STR

            FROM BaseData u

            UNION ALL

            SELECT
                CONCAT(
                    CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                    CAST(u.PRAN AS nvarchar(20)),
                    'T2'
                ) AS SId,
                CONCAT(
                    CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                    CAST(u.PRAN AS nvarchar(20)),
                    'T2'
                ) AS SId_STR,

                CONCAT(
                    CAST(u.RN AS nvarchar(20)),
                    ' / ',
                    ISNULL(u.T2_DDO_REG_NO, ''),
                    ' / ',
                    ISNULL(CAST(u.T2_PAO_REG_NO AS nvarchar(20)), '')
                ) AS RW,

                u.ImagePath,
                CAST('' AS nvarchar(260)) AS PRANPATH,

                u.RN AS [ROW],

                u.ImportId,
                u.PRAN,
                u.PRAN AS Id,

                NULL AS ACTIVE,
                u.[Tier-2 Status] AS ACTIVE1,
                u.[Tier-2 Tax Saver Status] AS T2TSS,

                u.T2_GENERATION_DATE AS PRANDATE,
                u.T2_INVESTMENT_CHOICE AS SCHEMESETUP,

                CONCAT_WS(' ',
                    NULLIF(LTRIM(RTRIM(u.[Subscriber First Name])), ''),
                    NULLIF(LTRIM(RTRIM(u.[Subscriber Middle Name])), ''),
                    NULLIF(LTRIM(RTRIM(u.[Subscriber Last Name])), '')
                ) AS NAME,

                u.[Address],

                u.T2_DDO_REG_NO AS DDO_REG_NO,
                u.T2_DDO_OFFICE_NAME AS DDONAME,

                u.T2_PAO_REG_NO AS PAO_REG_NO,
                u.T2_PAO_NAME AS PAONAME,

                u.T2_IFA_STATUS AS F23,
                u.T2_PAO_GOV_TYPE AS F24,
                u.T2_PAO_TYPE AS F25,

                u.[Language Flag] AS F26,
                u.[Subscriber Hindi First Name] AS F27,
                u.[Subscriber Hindi Middle Name] AS F28,
                u.[Subscriber Hindi Last Name] AS F29,

                u.[Subscriber Mobile Number] AS MOBILE,
                u.[Subscriber e-mail ID] AS EMAIL,
                u.[DOB],

                u.[Tier-1 Virtual Account status] AS T1VAS,
                u.[Tier-2 Virtual Account status] AS T2VAS,

                'T2' AS T,
                'T2' AS T_STR

            FROM BaseData u
        ) AS FinalData
        ORDER BY
            FinalData.[ROW],
            FinalData.PRAN,
            CASE WHEN FinalData.T = 'T1' THEN 1 ELSE 2 END;

        RETURN;
    END;

    /* PRAN / range path: use global RowNo when index exists (pincode, then PRAN). */
    ;WITH BaseData AS
    (
        SELECT
            u.*,
            COALESCE(
                s.RowNo,
                ROW_NUMBER() OVER (
                    ORDER BY
                        CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                        u.PRAN
                )
            ) AS RN,
            p.T1_DDO_REG_NO,
            p.T1_DDO_OFFICE_NAME,
            p.T1_PAO_REG_NO,
            p.T1_PAO_NAME,
            p.T1_GENERATION_DATE,
            p.T1_INVESTMENT_CHOICE,
            p.T1_IFA_STATUS,
            p.T1_PAO_GOV_TYPE,
            p.T1_PAO_TYPE,
            p.T2_DDO_REG_NO,
            p.T2_DDO_OFFICE_NAME,
            p.T2_PAO_REG_NO,
            p.T2_PAO_NAME,
            p.T2_GENERATION_DATE,
            p.T2_INVESTMENT_CHOICE,
            p.T2_IFA_STATUS,
            p.T2_PAO_GOV_TYPE,
            p.T2_PAO_TYPE
        FROM dbo.vw_State_T2NonSubscriberUniverse u
        LEFT JOIN dbo.State_GlobalSortIndex s
            ON s.ImportId = u.ImportId
           AND s.PRAN = u.PRAN
           AND s.TierNo = 2
           AND s.Category = N'NON_SUBSCRIBER'
        LEFT JOIN dbo.vw_State_PranMaster_TierOfficePivot AS p
            ON p.ImportId = u.ImportId
           AND p.PRAN = u.PRAN
        WHERE u.ImportId = @ImportId
          AND (@Pran IS NULL OR u.PRAN = @Pran)
          AND (@StartPran IS NULL OR u.PRAN >= @StartPran)
          AND (@EndPran IS NULL OR u.PRAN <= @EndPran)
    )
    SELECT *
    FROM
    (
        SELECT
            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(u.PRAN AS nvarchar(20)),
                'T1'
            ) AS SId,
            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(u.PRAN AS nvarchar(20)),
                'T1'
            ) AS SId_STR,

            CONCAT(
                CAST(u.RN AS nvarchar(20)),
                ' / ',
                ISNULL(u.T1_DDO_REG_NO, ''),
                ' / ',
                ISNULL(CAST(u.T1_PAO_REG_NO AS nvarchar(20)), '')
            ) AS RW,

            u.ImagePath,
            CAST('' AS nvarchar(260)) AS PRANPATH,

            u.RN AS [ROW],

            u.ImportId,
            u.PRAN,
            u.PRAN AS Id,

            u.[Tier-1 Status] AS ACTIVE,
            u.[Tier-2 Status] AS ACTIVE1,
            u.[Tier-2 Tax Saver Status] AS T2TSS,

            u.T1_GENERATION_DATE AS PRANDATE,
            u.T1_INVESTMENT_CHOICE AS SCHEMESETUP,

            CONCAT_WS(' ',
                NULLIF(LTRIM(RTRIM(u.[Subscriber First Name])), ''),
                NULLIF(LTRIM(RTRIM(u.[Subscriber Middle Name])), ''),
                NULLIF(LTRIM(RTRIM(u.[Subscriber Last Name])), '')
            ) AS NAME,

            u.[Address],

            u.T1_DDO_REG_NO AS DDO_REG_NO,
            u.T1_DDO_OFFICE_NAME AS DDONAME,

            u.T1_PAO_REG_NO AS PAO_REG_NO,
            u.T1_PAO_NAME AS PAONAME,

            u.T1_IFA_STATUS AS F23,
            u.T1_PAO_GOV_TYPE AS F24,
            u.T1_PAO_TYPE AS F25,

            u.[Language Flag] AS F26,
            u.[Subscriber Hindi First Name] AS F27,
            u.[Subscriber Hindi Middle Name] AS F28,
            u.[Subscriber Hindi Last Name] AS F29,

            u.[Subscriber Mobile Number] AS MOBILE,
            u.[Subscriber e-mail ID] AS EMAIL,
            u.[DOB],

            u.[Tier-1 Virtual Account status] AS T1VAS,
            u.[Tier-2 Virtual Account status] AS T2VAS,

            'T1' AS T,
            'T1' AS T_STR

        FROM BaseData u

        UNION ALL

        SELECT
            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(u.PRAN AS nvarchar(20)),
                'T2'
            ) AS SId,
            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(u.PRAN AS nvarchar(20)),
                'T2'
            ) AS SId_STR,

            CONCAT(
                CAST(u.RN AS nvarchar(20)),
                ' / ',
                ISNULL(u.T2_DDO_REG_NO, ''),
                ' / ',
                ISNULL(CAST(u.T2_PAO_REG_NO AS nvarchar(20)), '')
            ) AS RW,

            u.ImagePath,
            CAST('' AS nvarchar(260)) AS PRANPATH,

            u.RN AS [ROW],

            u.ImportId,
            u.PRAN,
            u.PRAN AS Id,

            NULL AS ACTIVE,
            u.[Tier-2 Status] AS ACTIVE1,
            u.[Tier-2 Tax Saver Status] AS T2TSS,

            u.T2_GENERATION_DATE AS PRANDATE,
            u.T2_INVESTMENT_CHOICE AS SCHEMESETUP,

            CONCAT_WS(' ',
                NULLIF(LTRIM(RTRIM(u.[Subscriber First Name])), ''),
                NULLIF(LTRIM(RTRIM(u.[Subscriber Middle Name])), ''),
                NULLIF(LTRIM(RTRIM(u.[Subscriber Last Name])), '')
            ) AS NAME,

            u.[Address],

            u.T2_DDO_REG_NO AS DDO_REG_NO,
            u.T2_DDO_OFFICE_NAME AS DDONAME,

            u.T2_PAO_REG_NO AS PAO_REG_NO,
            u.T2_PAO_NAME AS PAONAME,

            u.T2_IFA_STATUS AS F23,
            u.T2_PAO_GOV_TYPE AS F24,
            u.T2_PAO_TYPE AS F25,

            u.[Language Flag] AS F26,
            u.[Subscriber Hindi First Name] AS F27,
            u.[Subscriber Hindi Middle Name] AS F28,
            u.[Subscriber Hindi Last Name] AS F29,

            u.[Subscriber Mobile Number] AS MOBILE,
            u.[Subscriber e-mail ID] AS EMAIL,
            u.[DOB],

            NULL AS T1VAS,
            u.[Tier-2 Virtual Account status] AS T2VAS,

            'T2' AS T,
            'T2' AS T_STR

        FROM BaseData u
    ) AS FinalData
    ORDER BY
        FinalData.[ROW],
        FinalData.PRAN,
        CASE WHEN FinalData.T = 'T1' THEN 1 ELSE 2 END;
END;
GO
