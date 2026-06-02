/*
SQL_Patch_T1NonSub_Universe_NAME_Align.sql  (v2 — compile-safe)

Problem:
  Tier-1 Non-Subscriber snapshot refresh references columns that are not on
  vw_State_T1NonSubscriberUniverse (NAME-only view vs Speed-Pack split names).

  A prior version of this patch used IF/ELSE in the refresh proc; SQL Server
  still validates BOTH branches at CREATE PROCEDURE time → Msg 207 for NAME
  and for Subscriber First/Middle/Last.

Fix (run entire script in SSMS on NSDLProteanSG):
  1. Universe view exposes BOTH split name columns AND concatenated NAME.
  2. Snapshot refresh + report SP use only split columns (Speed Pack 5 shape).
  3. Report output column is still NAME (built with CONCAT_WS).

Safe to re-run.
*/

SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* -------------------------------------------------------------------------
   1. Universe view — split names (snapshot) + NAME (reports / Crystal)
-------------------------------------------------------------------------- */
CREATE OR ALTER VIEW dbo.vw_State_T1NonSubscriberUniverse
AS
SELECT
    t1.ImportId,
    CAST(t1.[SUBSCRIBER_CORR_PIN_CODE] AS VARCHAR(20))
        + CAST(t1.PRAN_BI AS VARCHAR(20))
        + 'T1' AS SID,

    'QR Codes\'
    + CAST(
        COALESCE(t1.SUBSCRIBER_CORR_PIN_CODE,
                 t2.SUBSCRIBER_CORR_PIN_CODE,
                 '')
      AS NVARCHAR(10)
    )
    + '.png' AS ImagePath,

    t1.PRAN_BI AS PRAN,
    t1.PRAN_BI AS Id,
    t1.PRAN_BI AS PRAN_BI,
    pc.PRAN_TYPE AS [PRAN Classification],

    t1.TIER1_STATUS AS [Tier-1 Status],
    COALESCE(t2.TIER2_STATUS, t1.TIER2_STATUS) AS [Tier-2 Status],
    COALESCE(t2.TIER2_TAX_SAVER_STATUS, t1.TIER2_TAX_SAVER_STATUS) AS [Tier-2 Tax Saver Status],
    COALESCE(t1.UPS_STATUS, t2.UPS_STATUS) AS [UPS Status],

    t1.TIER1_VIRTUAL_ACCOUNT_STATUS AS [Tier-1 Virtual Account status],
    COALESCE(t2.TIER2_VIRTUAL_ACCOUNT_STATUS, t1.TIER2_VIRTUAL_ACCOUNT_STATUS) AS [Tier-2 Virtual Account status],

    COALESCE(t1.GENERATION_DATE, t2.GENERATION_DATE) AS [Generation Date],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.INVESTMENT_CHOICE)), ''),
             NULLIF(LTRIM(RTRIM(t2.INVESTMENT_CHOICE)), '')) AS [Investment Choice],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_FIRST_NAME)), ''),
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_FIRST_NAME)), '')) AS [Subscriber First Name],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_MIDDLE_NAME)), ''),
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_MIDDLE_NAME)), '')) AS [Subscriber Middle Name],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_LAST_NAME)), ''),
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_LAST_NAME)), '')) AS [Subscriber Last Name],

    LTRIM(RTRIM(
        CONCAT(
            COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_FIRST_NAME)), ''),
                     NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_FIRST_NAME)), ''), ''),
            CASE
                WHEN COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_MIDDLE_NAME)), ''),
                              NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_MIDDLE_NAME)), '')) IS NOT NULL
                THEN ' ' + COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_MIDDLE_NAME)), ''),
                                    NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_MIDDLE_NAME)), ''))
                ELSE ''
            END,
            CASE
                WHEN COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_LAST_NAME)), ''),
                              NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_LAST_NAME)), '')) IS NOT NULL
                THEN ' ' + COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_LAST_NAME)), ''),
                                    NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_LAST_NAME)), ''))
                ELSE ''
            END
        )
    )) AS NAME,

    CONCAT_WS(CHAR(13) + CHAR(10),
        NULLIF(COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN1)), ''),
                        NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN1)), '')), ''),
        NULLIF(COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN2)), ''),
                        NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN2)), '')), ''),
        NULLIF(COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN3)), ''),
                        NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN3)), '')), ''),
        NULLIF(CONCAT_WS(', ',
            COALESCE(NULLIF(LTRIM(RTRIM(t1.ROAD_STREET_NO)), ''),
                     NULLIF(LTRIM(RTRIM(t2.ROAD_STREET_NO)), '')),
            COALESCE(NULLIF(LTRIM(RTRIM(t1.LANDMARK)), ''),
                     NULLIF(LTRIM(RTRIM(t2.LANDMARK)), ''))), ''),
        NULLIF(CONCAT_WS(', ',
            COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN4)), ''),
                     NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN4)), '')),
            COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_STATE_CODE)), ''),
                     NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_STATE_CODE)), ''))), ''),
        NULLIF(CONCAT_WS(' - ',
            COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_COUNTRY_CODE)), ''),
                     NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_COUNTRY_CODE)), '')),
            COALESCE(t1.SUBSCRIBER_CORR_PIN_CODE, t2.SUBSCRIBER_CORR_PIN_CODE)), '')
    ) AS Address,

    COALESCE(t1.SUBSCRIBER_CORR_PIN_CODE, t2.SUBSCRIBER_CORR_PIN_CODE) AS [Subscriber Correspondence PIN Code],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.DDO_REG_NO)), ''),
             NULLIF(LTRIM(RTRIM(t2.DDO_REG_NO)), '')) AS [DDO Reg No],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.DDO_OFFICE_NAME)), ''),
             NULLIF(LTRIM(RTRIM(t2.DDO_OFFICE_NAME)), '')) AS [DDO Office Name],
    COALESCE(t1.PAO_REG_NO, t2.PAO_REG_NO) AS [PAO Reg. No],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.PAO_NAME)), ''),
             NULLIF(LTRIM(RTRIM(t2.PAO_NAME)), '')) AS [PAO Name],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.IFA_STATUS)), ''),
             NULLIF(LTRIM(RTRIM(t2.IFA_STATUS)), '')) AS [IFA Status],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.PAO_GOV_TYPE)), ''),
             NULLIF(LTRIM(RTRIM(t2.PAO_GOV_TYPE)), '')) AS [pao_gov_type],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.PAO_TYPE)), ''),
             NULLIF(LTRIM(RTRIM(t2.PAO_TYPE)), '')) AS [pao_type],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.LANGUAGE_FLAG)), ''),
             NULLIF(LTRIM(RTRIM(t2.LANGUAGE_FLAG)), '')) AS [Language Flag],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_HINDI_FIRST_NAME)), ''),
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_HINDI_FIRST_NAME)), '')) AS [Subscriber Hindi First Name],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_HINDI_MIDDLE_NAME)), ''),
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_HINDI_MIDDLE_NAME)), '')) AS [Subscriber Hindi Middle Name],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_HINDI_LAST_NAME)), ''),
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_HINDI_LAST_NAME)), '')) AS [Subscriber Hindi Last Name],
    COALESCE(t1.MOBILE_NUMBER, t2.MOBILE_NUMBER) AS [Subscriber Mobile Number],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.EMAIL_ID)), ''),
             NULLIF(LTRIM(RTRIM(t2.EMAIL_ID)), '')) AS [Subscriber e-mail ID],
    COALESCE(t1.DOB, t2.DOB) AS [DOB]

FROM dbo.PRAN_MASTER t1
LEFT JOIN dbo.PRAN_MASTER t2
    ON t2.ImportId = t1.ImportId
   AND t2.PRAN_BI  = t1.PRAN_BI
   AND t2.NORM_TIER_TYPE = N'T2'
LEFT JOIN dbo.vw_PRAN_CLASSIFICATION pc
    ON pc.ImportId = t1.ImportId
   AND pc.PRAN_BI  = t1.PRAN_BI
LEFT JOIN dbo.ExcludedPRAN e
    ON e.Id = t1.PRAN_BI
WHERE t1.PRAN_BI IS NOT NULL
  AND t1.NORM_TIER_TYPE = N'T1'
  AND NULLIF(LTRIM(RTRIM(ISNULL(t1.TIER1_STATUS, ''))), '') IS NOT NULL
  AND e.Id IS NULL
  AND pc.PRAN_TYPE = 'NON_SUBSCRIBER';
GO

/* -------------------------------------------------------------------------
   2. Snapshot refresh — single code path (split names only; no IF/ELSE)
-------------------------------------------------------------------------- */
CREATE OR ALTER PROCEDURE dbo.usp_RefreshStateT1NonSubUniverseSnapshot
    @ImportId bigint
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @ImportId IS NULL OR @ImportId <= 0
        RETURN;

    DECLARE @existing bigint =
    (
        SELECT COUNT_BIG(1)
        FROM dbo.State_T1NonSub_UniverseSnapshot
        WHERE ImportId = @ImportId
    );

    DECLARE @expected bigint =
    (
        SELECT COUNT_BIG(1)
        FROM dbo.vw_State_T1NonSubscriberUniverse
        WHERE ImportId = @ImportId
          AND SID IS NOT NULL
    );

    IF @existing = @expected
        RETURN;

    BEGIN TRAN;

        DELETE FROM dbo.State_T1NonSub_UniverseSnapshot
        WHERE ImportId = @ImportId;

        INSERT INTO dbo.State_T1NonSub_UniverseSnapshot
        (
            ImportId,
            PRAN_BI,
            SID,
            ImagePath,
            [PRAN Classification],
            [Tier-1 Status],
            [Tier-2 Status],
            [Tier-2 Tax Saver Status],
            [UPS Status],
            [Tier-1 Virtual Account status],
            [Tier-2 Virtual Account status],
            [Generation Date],
            [Investment Choice],
            [Subscriber First Name],
            [Subscriber Middle Name],
            [Subscriber Last Name],
            [Address],
            [Subscriber Correspondence PIN Code],
            [DDO Reg No],
            [DDO Office Name],
            [PAO Reg. No],
            [PAO Name],
            [IFA Status],
            [pao_gov_type],
            [pao_type],
            [Language Flag],
            [Subscriber Hindi First Name],
            [Subscriber Hindi Middle Name],
            [Subscriber Hindi Last Name],
            [Subscriber Mobile Number],
            [Subscriber e-mail ID],
            [DOB]
        )
        SELECT
            u.ImportId,
            u.PRAN_BI,
            CAST(u.SID AS varchar(64)),
            u.ImagePath,
            CAST(u.[PRAN Classification]            AS varchar(32)),
            CAST(u.[Tier-1 Status]                  AS varchar(64)),
            CAST(u.[Tier-2 Status]                  AS varchar(64)),
            CAST(u.[Tier-2 Tax Saver Status]        AS varchar(64)),
            CAST(u.[UPS Status]                     AS varchar(64)),
            CAST(u.[Tier-1 Virtual Account status]  AS varchar(64)),
            CAST(u.[Tier-2 Virtual Account status]  AS varchar(64)),
            u.[Generation Date],
            CAST(u.[Investment Choice] AS varchar(200)),
            CAST(u.[Subscriber First Name]  AS varchar(100)),
            CAST(u.[Subscriber Middle Name] AS varchar(100)),
            CAST(u.[Subscriber Last Name]   AS varchar(100)),
            CAST(u.[Address] AS varchar(max)),
            u.[Subscriber Correspondence PIN Code],
            CAST(u.[DDO Reg No]      AS varchar(20)),
            CAST(u.[DDO Office Name] AS varchar(200)),
            u.[PAO Reg. No],
            CAST(u.[PAO Name]       AS varchar(200)),
            CAST(u.[IFA Status]     AS varchar(10)),
            CAST(u.[pao_gov_type]   AS varchar(10)),
            CAST(u.[pao_type]       AS varchar(10)),
            CAST(u.[Language Flag]  AS varchar(10)),
            CAST(u.[Subscriber Hindi First Name]  AS varchar(200)),
            CAST(u.[Subscriber Hindi Middle Name] AS varchar(200)),
            CAST(u.[Subscriber Hindi Last Name]   AS varchar(200)),
            u.[Subscriber Mobile Number],
            CAST(u.[Subscriber e-mail ID] AS varchar(200)),
            u.[DOB]
        FROM dbo.vw_State_T1NonSubscriberUniverse u
        WHERE u.ImportId = @ImportId
          AND u.SID IS NOT NULL;

    COMMIT;
END;
GO

/* -------------------------------------------------------------------------
   3. Report SP — NAME via CONCAT_WS (snapshot + view); no u.[NAME] on snapshot
-------------------------------------------------------------------------- */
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
        IF EXISTS
        (
            SELECT 1
            FROM dbo.State_T1NonSub_UniverseSnapshot
            WHERE ImportId = @ImportId
        )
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
                u.PRAN_BI AS PRAN,
                u.PRAN_BI AS Id,
                u.[Tier-1 Status] AS ACTIVE,
                u.[Tier-2 Status] AS ACTIVE1,
                u.[Tier-2 Tax Saver Status] AS T2TSS,
                u.[Generation Date] AS PRANDATE,
                u.[Investment Choice] AS SCHEMESETUP,
                NULLIF(LTRIM(RTRIM(CONCAT_WS(N' ',
                    NULLIF(LTRIM(RTRIM(u.[Subscriber First Name])), N''),
                    NULLIF(LTRIM(RTRIM(u.[Subscriber Middle Name])), N''),
                    NULLIF(LTRIM(RTRIM(u.[Subscriber Last Name])), N'')))), N'') AS NAME,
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
            INNER JOIN dbo.State_T1NonSub_UniverseSnapshot AS u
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
            u.[NAME],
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
        u.[NAME],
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

CREATE OR ALTER PROCEDURE dbo.usp_BuildStateT1NonSubscriberSortIndex
    @ImportId bigint
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF @ImportId <= 0
        THROW 50001, 'ImportId must be greater than zero.', 1;

    BEGIN TRAN;
    DELETE FROM dbo.State_GlobalSortIndex
    WHERE ImportId = @ImportId AND TierNo = 1 AND Category = 'NON_SUBSCRIBER';

    INSERT INTO dbo.State_GlobalSortIndex
        (ImportId, TierNo, Category, RowNo, PRAN, RW, SID, CreatedAtUtc, RefreshedAtUtc)
    SELECT
        @ImportId,
        1,
        'NON_SUBSCRIBER',
        ROW_NUMBER() OVER (ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(20)), u.PRAN),
        u.PRAN,
        ROW_NUMBER() OVER (ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(20)), u.PRAN),
        NULL,
        SYSUTCDATETIME(),
        SYSUTCDATETIME()
    FROM dbo.vw_State_T1NonSubscriberUniverse u
    WHERE u.ImportId = @ImportId
      AND u.SID IS NOT NULL;

    COMMIT;
END;
GO

PRINT 'SQL_Patch_T1NonSub_Universe_NAME_Align v2 complete (view + snapshot + SP).';
PRINT 'Next: EXEC dbo.usp_RefreshStateT1NonSubUniverseSnapshot @ImportId = <your ImportId>;';
GO
