/*
State Tier-1 global sort (SUBSCRIBER / NON_SUBSCRIBER / SCHEME) only.

Contains:
  - vw_State_SubscriberFlag + Tier-1 universe views
  - State_GlobalSortIndex populate helpers (usp_BuildStateT1*SortIndex)
  - Row-window count/batch (usp_GetStateT1*Count / Batch)
  - Main cover-sheet report procedures (SP_T1_*_REPORT) with [ROW]/RW from RowNo

Prerequisite: dbo.State_GlobalSortIndex table (see StateGlobalSortIndexSchemaService / SQL deploy).

Satellite Crystal procedures (SP_STATEMENT_DATE, SP_FIRST_SCHEME, *_NON, *_SCHEME, etc.) normally live in
environment-specific scripts. This file includes dbo.tvf_StateT1PransInRowWindow and a documented filter pattern
so those procs can honor the same global RowNo window as SP_T1_*_REPORT (TierNo = 1, matching Category).
The app passes @StartRow/@EndRow on batch fills once procs expose those parameters (see State Tier-1 Crystal services).
*/

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO

CREATE OR ALTER VIEW dbo.vw_State_SubscriberFlag
AS
SELECT DISTINCT
    s.ImportId,
    TRY_CAST(s.[PRAN] AS bigint) AS PRAN,
    UPPER(LTRIM(RTRIM(s.[TIER_TYPE_FLAG]))) AS DATA_TIER
FROM dbo.CHANGE_SUBSCRIBER_DTLS s
WHERE TRY_CAST(s.[PRAN] AS bigint) IS NOT NULL
  AND UPPER(LTRIM(RTRIM(ISNULL(s.[CHANGE_TYPE_DES], '')))) = 'INTER SECTOR SHIFTING';
GO

CREATE OR ALTER VIEW dbo.vw_State_T1SubscriberUniverse
AS
SELECT
    t1.ImportId,
    TRY_CAST(t1.PRAN AS bigint) AS PRAN,
    t1.TIER1_STATUS AS [Tier-1 Status],
    COALESCE(t2.TIER2_STATUS, t1.TIER2_STATUS) AS [Tier-2 Status],
    COALESCE(t2.TIER2_TAX_SAVER_STATUS, t1.TIER2_TAX_SAVER_STATUS) AS [Tier-2 Tax Saver Status],
    COALESCE(t1.UPS_STATUS, t2.UPS_STATUS) AS [UPS Status],
    t1.TIER1_VIRTUAL_ACCOUNT_STATUS AS [Tier-1 Virtual Account status],
    COALESCE(t2.TIER2_VIRTUAL_ACCOUNT_STATUS, t1.TIER2_VIRTUAL_ACCOUNT_STATUS) AS [Tier-2 Virtual Account status],
    COALESCE(t1.GENERATION_DATE, t2.GENERATION_DATE) AS [Generation Date],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.INVESTMENT_CHOICE)), ''), NULLIF(LTRIM(RTRIM(t2.INVESTMENT_CHOICE)), '')) AS [Investment Choice],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_FIRST_NAME)), ''), NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_FIRST_NAME)), '')) AS [Subscriber First Name],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_MIDDLE_NAME)), ''), NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_MIDDLE_NAME)), '')) AS [Subscriber Middle Name],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_LAST_NAME)), ''), NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_LAST_NAME)), '')) AS [Subscriber Last Name],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN1)), ''), NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN1)), '')) AS [Subscriber Correspondence Address Line 1],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN2)), ''), NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN2)), '')) AS [Subscriber Correspondence Address Line 2],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN3)), ''), NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN3)), '')) AS [Subscriber Correspondence Address Line 3],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.ROAD_STREET_NO)), ''), NULLIF(LTRIM(RTRIM(t2.ROAD_STREET_NO)), '')) AS [Road/Street No.],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.LANDMARK)), ''), NULLIF(LTRIM(RTRIM(t2.LANDMARK)), '')) AS [Landmark],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN4)), ''), NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN4)), '')) AS [Subscriber Correspondence Address Line 4],
    COALESCE(t1.SUBSCRIBER_CORR_PIN_CODE, t2.SUBSCRIBER_CORR_PIN_CODE) AS [Subscriber Correspondence PIN Code],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_STATE_CODE)), ''), NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_STATE_CODE)), '')) AS [Subscriber Correspondence State Code],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_COUNTRY_CODE)), ''), NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_COUNTRY_CODE)), '')) AS [Subscriber Correspondence Country Code],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.DDO_REG_NO)), ''), NULLIF(LTRIM(RTRIM(t2.DDO_REG_NO)), '')) AS [DDO Reg No],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.DDO_OFFICE_NAME)), ''), NULLIF(LTRIM(RTRIM(t2.DDO_OFFICE_NAME)), '')) AS [DDO Office Name],
    COALESCE(t1.PAO_REG_NO, t2.PAO_REG_NO) AS [PAO Reg. No],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.PAO_NAME)), ''), NULLIF(LTRIM(RTRIM(t2.PAO_NAME)), '')) AS [PAO Name],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.IFA_STATUS)), ''), NULLIF(LTRIM(RTRIM(t2.IFA_STATUS)), '')) AS [IFA Status],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.PAO_GOV_TYPE)), ''), NULLIF(LTRIM(RTRIM(t2.PAO_GOV_TYPE)), '')) AS [pao_gov_type],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.PAO_TYPE)), ''), NULLIF(LTRIM(RTRIM(t2.PAO_TYPE)), '')) AS [pao_type],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.LANGUAGE_FLAG)), ''), NULLIF(LTRIM(RTRIM(t2.LANGUAGE_FLAG)), '')) AS [Language Flag],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_HINDI_FIRST_NAME)), ''), NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_HINDI_FIRST_NAME)), '')) AS [Subscriber Hindi First Name],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_HINDI_MIDDLE_NAME)), ''), NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_HINDI_MIDDLE_NAME)), '')) AS [Subscriber Hindi Middle Name],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_HINDI_LAST_NAME)), ''), NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_HINDI_LAST_NAME)), '')) AS [Subscriber Hindi Last Name],
    COALESCE(t1.MOBILE_NUMBER, t2.MOBILE_NUMBER) AS [Subscriber Mobile Number],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.EMAIL_ID)), ''), NULLIF(LTRIM(RTRIM(t2.EMAIL_ID)), '')) AS [Subscriber e-mail ID],
    COALESCE(t1.DOB, t2.DOB) AS [DOB]
FROM dbo.PRAN_MASTER t1
LEFT JOIN dbo.PRAN_MASTER t2
    ON t2.ImportId = t1.ImportId
   AND TRY_CAST(t2.PRAN AS bigint) = TRY_CAST(t1.PRAN AS bigint)
   AND NULLIF(LTRIM(RTRIM(ISNULL(t2.TIER2_STATUS, ''))), '') IS NOT NULL
LEFT JOIN dbo.ExcludedPRAN e
    ON e.Id = TRY_CAST(t1.PRAN AS bigint)
WHERE TRY_CAST(t1.PRAN AS bigint) IS NOT NULL
  AND NULLIF(LTRIM(RTRIM(ISNULL(t1.TIER1_STATUS, ''))), '') IS NOT NULL
  AND e.Id IS NULL;
GO

CREATE OR ALTER VIEW dbo.vw_State_T1NonSubscriberUniverse
AS
SELECT
    t1.ImportId,
    TRY_CAST(t1.PRAN AS bigint) AS PRAN,
    t1.TIER1_STATUS AS [Tier-1 Status],
    COALESCE(t2.TIER2_STATUS, t1.TIER2_STATUS) AS [Tier-2 Status],
    COALESCE(t2.TIER2_TAX_SAVER_STATUS, t1.TIER2_TAX_SAVER_STATUS) AS [Tier-2 Tax Saver Status],
    COALESCE(t1.UPS_STATUS, t2.UPS_STATUS) AS [UPS Status],
    t1.TIER1_VIRTUAL_ACCOUNT_STATUS AS [Tier-1 Virtual Account status],
    COALESCE(t2.TIER2_VIRTUAL_ACCOUNT_STATUS, t1.TIER2_VIRTUAL_ACCOUNT_STATUS) AS [Tier-2 Virtual Account status],
    COALESCE(t1.GENERATION_DATE, t2.GENERATION_DATE) AS [Generation Date],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.INVESTMENT_CHOICE)), ''), NULLIF(LTRIM(RTRIM(t2.INVESTMENT_CHOICE)), '')) AS [Investment Choice],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_FIRST_NAME)), ''), NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_FIRST_NAME)), '')) AS [Subscriber First Name],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_MIDDLE_NAME)), ''), NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_MIDDLE_NAME)), '')) AS [Subscriber Middle Name],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_LAST_NAME)), ''), NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_LAST_NAME)), '')) AS [Subscriber Last Name],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN1)), ''), NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN1)), '')) AS [Subscriber Correspondence Address Line 1],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN2)), ''), NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN2)), '')) AS [Subscriber Correspondence Address Line 2],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN3)), ''), NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN3)), '')) AS [Subscriber Correspondence Address Line 3],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.ROAD_STREET_NO)), ''), NULLIF(LTRIM(RTRIM(t2.ROAD_STREET_NO)), '')) AS [Road/Street No.],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.LANDMARK)), ''), NULLIF(LTRIM(RTRIM(t2.LANDMARK)), '')) AS [Landmark],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN4)), ''), NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN4)), '')) AS [Subscriber Correspondence Address Line 4],
    COALESCE(t1.SUBSCRIBER_CORR_PIN_CODE, t2.SUBSCRIBER_CORR_PIN_CODE) AS [Subscriber Correspondence PIN Code],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_STATE_CODE)), ''), NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_STATE_CODE)), '')) AS [Subscriber Correspondence State Code],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_COUNTRY_CODE)), ''), NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_COUNTRY_CODE)), '')) AS [Subscriber Correspondence Country Code],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.DDO_REG_NO)), ''), NULLIF(LTRIM(RTRIM(t2.DDO_REG_NO)), '')) AS [DDO Reg No],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.DDO_OFFICE_NAME)), ''), NULLIF(LTRIM(RTRIM(t2.DDO_OFFICE_NAME)), '')) AS [DDO Office Name],
    COALESCE(t1.PAO_REG_NO, t2.PAO_REG_NO) AS [PAO Reg. No],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.PAO_NAME)), ''), NULLIF(LTRIM(RTRIM(t2.PAO_NAME)), '')) AS [PAO Name],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.IFA_STATUS)), ''), NULLIF(LTRIM(RTRIM(t2.IFA_STATUS)), '')) AS [IFA Status],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.PAO_GOV_TYPE)), ''), NULLIF(LTRIM(RTRIM(t2.PAO_GOV_TYPE)), '')) AS [pao_gov_type],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.PAO_TYPE)), ''), NULLIF(LTRIM(RTRIM(t2.PAO_TYPE)), '')) AS [pao_type],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.LANGUAGE_FLAG)), ''), NULLIF(LTRIM(RTRIM(t2.LANGUAGE_FLAG)), '')) AS [Language Flag],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_HINDI_FIRST_NAME)), ''), NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_HINDI_FIRST_NAME)), '')) AS [Subscriber Hindi First Name],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_HINDI_MIDDLE_NAME)), ''), NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_HINDI_MIDDLE_NAME)), '')) AS [Subscriber Hindi Middle Name],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_HINDI_LAST_NAME)), ''), NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_HINDI_LAST_NAME)), '')) AS [Subscriber Hindi Last Name],
    COALESCE(t1.MOBILE_NUMBER, t2.MOBILE_NUMBER) AS [Subscriber Mobile Number],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.EMAIL_ID)), ''), NULLIF(LTRIM(RTRIM(t2.EMAIL_ID)), '')) AS [Subscriber e-mail ID],
    COALESCE(t1.DOB, t2.DOB) AS [DOB]
FROM dbo.PRAN_MASTER t1
LEFT JOIN dbo.PRAN_MASTER t2
    ON t2.ImportId = t1.ImportId
   AND TRY_CAST(t2.PRAN AS bigint) = TRY_CAST(t1.PRAN AS bigint)
   AND NULLIF(LTRIM(RTRIM(ISNULL(t2.TIER2_STATUS, ''))), '') IS NOT NULL
LEFT JOIN dbo.ExcludedPRAN e
    ON e.Id = TRY_CAST(t1.PRAN AS bigint)
WHERE TRY_CAST(t1.PRAN AS bigint) IS NOT NULL
  AND NULLIF(LTRIM(RTRIM(ISNULL(t1.TIER1_STATUS, ''))), '') IS NOT NULL
  AND e.Id IS NULL
  AND NOT EXISTS
  (
      SELECT 1
      FROM dbo.vw_State_SubscriberFlag sf
      WHERE sf.ImportId = t1.ImportId
        AND sf.PRAN = TRY_CAST(t1.PRAN AS bigint)
        AND sf.DATA_TIER = 'T1'
  );
GO

CREATE OR ALTER VIEW dbo.vw_State_T1SchemeUniverse
AS
SELECT
    t1.ImportId,
    TRY_CAST(t1.PRAN AS bigint) AS PRAN,
    t1.TIER1_STATUS AS [Tier-1 Status],
    COALESCE(t2.TIER2_STATUS, t1.TIER2_STATUS) AS [Tier-2 Status],
    COALESCE(t2.TIER2_TAX_SAVER_STATUS, t1.TIER2_TAX_SAVER_STATUS) AS [Tier-2 Tax Saver Status],
    COALESCE(t1.UPS_STATUS, t2.UPS_STATUS) AS [UPS Status],
    t1.TIER1_VIRTUAL_ACCOUNT_STATUS AS [Tier-1 Virtual Account status],
    COALESCE(t2.TIER2_VIRTUAL_ACCOUNT_STATUS, t1.TIER2_VIRTUAL_ACCOUNT_STATUS) AS [Tier-2 Virtual Account status],
    COALESCE(t1.GENERATION_DATE, t2.GENERATION_DATE) AS [Generation Date],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.INVESTMENT_CHOICE)), ''), NULLIF(LTRIM(RTRIM(t2.INVESTMENT_CHOICE)), '')) AS [Investment Choice],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_FIRST_NAME)), ''), NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_FIRST_NAME)), '')) AS [Subscriber First Name],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_MIDDLE_NAME)), ''), NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_MIDDLE_NAME)), '')) AS [Subscriber Middle Name],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_LAST_NAME)), ''), NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_LAST_NAME)), '')) AS [Subscriber Last Name],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN1)), ''), NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN1)), '')) AS [Subscriber Correspondence Address Line 1],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN2)), ''), NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN2)), '')) AS [Subscriber Correspondence Address Line 2],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN3)), ''), NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN3)), '')) AS [Subscriber Correspondence Address Line 3],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.ROAD_STREET_NO)), ''), NULLIF(LTRIM(RTRIM(t2.ROAD_STREET_NO)), '')) AS [Road/Street No.],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.LANDMARK)), ''), NULLIF(LTRIM(RTRIM(t2.LANDMARK)), '')) AS [Landmark],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN4)), ''), NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN4)), '')) AS [Subscriber Correspondence Address Line 4],
    COALESCE(t1.SUBSCRIBER_CORR_PIN_CODE, t2.SUBSCRIBER_CORR_PIN_CODE) AS [Subscriber Correspondence PIN Code],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_STATE_CODE)), ''), NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_STATE_CODE)), '')) AS [Subscriber Correspondence State Code],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_COUNTRY_CODE)), ''), NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_COUNTRY_CODE)), '')) AS [Subscriber Correspondence Country Code],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.DDO_REG_NO)), ''), NULLIF(LTRIM(RTRIM(t2.DDO_REG_NO)), '')) AS [DDO Reg No],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.DDO_OFFICE_NAME)), ''), NULLIF(LTRIM(RTRIM(t2.DDO_OFFICE_NAME)), '')) AS [DDO Office Name],
    COALESCE(t1.PAO_REG_NO, t2.PAO_REG_NO) AS [PAO Reg. No],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.PAO_NAME)), ''), NULLIF(LTRIM(RTRIM(t2.PAO_NAME)), '')) AS [PAO Name],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.IFA_STATUS)), ''), NULLIF(LTRIM(RTRIM(t2.IFA_STATUS)), '')) AS [IFA Status],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.PAO_GOV_TYPE)), ''), NULLIF(LTRIM(RTRIM(t2.PAO_GOV_TYPE)), '')) AS [pao_gov_type],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.PAO_TYPE)), ''), NULLIF(LTRIM(RTRIM(t2.PAO_TYPE)), '')) AS [pao_type],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.LANGUAGE_FLAG)), ''), NULLIF(LTRIM(RTRIM(t2.LANGUAGE_FLAG)), '')) AS [Language Flag],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_HINDI_FIRST_NAME)), ''), NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_HINDI_FIRST_NAME)), '')) AS [Subscriber Hindi First Name],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_HINDI_MIDDLE_NAME)), ''), NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_HINDI_MIDDLE_NAME)), '')) AS [Subscriber Hindi Middle Name],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_HINDI_LAST_NAME)), ''), NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_HINDI_LAST_NAME)), '')) AS [Subscriber Hindi Last Name],
    COALESCE(t1.MOBILE_NUMBER, t2.MOBILE_NUMBER) AS [Subscriber Mobile Number],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.EMAIL_ID)), ''), NULLIF(LTRIM(RTRIM(t2.EMAIL_ID)), '')) AS [Subscriber e-mail ID],
    COALESCE(t1.DOB, t2.DOB) AS [DOB]
FROM dbo.PRAN_MASTER t1
LEFT JOIN dbo.PRAN_MASTER t2
    ON t2.ImportId = t1.ImportId
   AND TRY_CAST(t2.PRAN AS bigint) = TRY_CAST(t1.PRAN AS bigint)
   AND NULLIF(LTRIM(RTRIM(ISNULL(t2.TIER2_STATUS, ''))), '') IS NOT NULL
LEFT JOIN dbo.ExcludedPRAN e
    ON e.Id = TRY_CAST(t1.PRAN AS bigint)
WHERE TRY_CAST(t1.PRAN AS bigint) IS NOT NULL
  AND NULLIF(LTRIM(RTRIM(ISNULL(t1.TIER1_STATUS, ''))), '') IS NOT NULL
  AND e.Id IS NULL
  AND EXISTS
  (
      SELECT 1
      FROM dbo.vw_State_SubscriberFlag sf
      WHERE sf.ImportId = t1.ImportId
        AND sf.PRAN = TRY_CAST(t1.PRAN AS bigint)
        AND sf.DATA_TIER = 'T1'
  );
GO

IF OBJECT_ID(N'dbo.usp_BuildStateT1SubscriberSortIndex', N'P') IS NULL
    EXEC(N'CREATE PROCEDURE dbo.usp_BuildStateT1SubscriberSortIndex @ImportId bigint AS BEGIN SET NOCOUNT ON; END');
GO

CREATE OR ALTER PROCEDURE dbo.usp_BuildStateT1SubscriberSortIndex
    @ImportId bigint
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF @ImportId <= 0
        THROW 50001, 'ImportId must be greater than zero.', 1;

    BEGIN TRAN;
    DELETE FROM dbo.State_GlobalSortIndex
    WHERE ImportId = @ImportId AND TierNo = 1 AND Category = 'SUBSCRIBER';

    INSERT INTO dbo.State_GlobalSortIndex
        (ImportId, TierNo, Category, RowNo, PRAN, RW, SID, CreatedAtUtc, RefreshedAtUtc)
    SELECT
        @ImportId,
        1,
        'SUBSCRIBER',
        ROW_NUMBER() OVER (ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(20)), u.PRAN),
        u.PRAN,
        ROW_NUMBER() OVER (ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(20)), u.PRAN),
        NULL,
        SYSUTCDATETIME(),
        SYSUTCDATETIME()
    FROM dbo.vw_State_T1SubscriberUniverse u
    WHERE u.ImportId = @ImportId;

    COMMIT;
END;
GO

IF OBJECT_ID(N'dbo.usp_BuildStateT1NonSubscriberSortIndex', N'P') IS NULL
    EXEC(N'CREATE PROCEDURE dbo.usp_BuildStateT1NonSubscriberSortIndex @ImportId bigint AS BEGIN SET NOCOUNT ON; END');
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
    WHERE u.ImportId = @ImportId;

    COMMIT;
END;
GO

IF OBJECT_ID(N'dbo.usp_BuildStateT1SchemeSortIndex', N'P') IS NULL
    EXEC(N'CREATE PROCEDURE dbo.usp_BuildStateT1SchemeSortIndex @ImportId bigint AS BEGIN SET NOCOUNT ON; END');
GO

CREATE OR ALTER PROCEDURE dbo.usp_BuildStateT1SchemeSortIndex
    @ImportId bigint
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF @ImportId <= 0
        THROW 50001, 'ImportId must be greater than zero.', 1;

    BEGIN TRAN;
    DELETE FROM dbo.State_GlobalSortIndex
    WHERE ImportId = @ImportId AND TierNo = 1 AND Category = 'SCHEME';

    INSERT INTO dbo.State_GlobalSortIndex
        (ImportId, TierNo, Category, RowNo, PRAN, RW, SID, CreatedAtUtc, RefreshedAtUtc)
    SELECT
        @ImportId,
        1,
        'SCHEME',
        ROW_NUMBER() OVER (ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(20)), u.PRAN),
        u.PRAN,
        ROW_NUMBER() OVER (ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(20)), u.PRAN),
        NULL,
        SYSUTCDATETIME(),
        SYSUTCDATETIME()
    FROM dbo.vw_State_T1SchemeUniverse u
    WHERE u.ImportId = @ImportId;

    COMMIT;
END;
GO

IF OBJECT_ID(N'dbo.usp_GetStateT1SubscriberCount', N'P') IS NULL
    EXEC(N'CREATE PROCEDURE dbo.usp_GetStateT1SubscriberCount @ImportId bigint AS BEGIN SET NOCOUNT ON; END');
GO

CREATE OR ALTER PROCEDURE dbo.usp_GetStateT1SubscriberCount
    @ImportId bigint
AS
BEGIN
    SET NOCOUNT ON;

    SELECT CAST(COUNT_BIG(1) AS INT) AS TotalRows
    FROM dbo.State_GlobalSortIndex s
    WHERE s.ImportId = @ImportId
      AND s.TierNo = 1
      AND s.Category = 'SUBSCRIBER';
END;
GO

IF OBJECT_ID(N'dbo.usp_GetStateT1SubscriberBatch', N'P') IS NULL
    EXEC(N'CREATE PROCEDURE dbo.usp_GetStateT1SubscriberBatch @ImportId bigint, @StartRow int, @BatchSize int AS BEGIN SET NOCOUNT ON; END');
GO

CREATE OR ALTER PROCEDURE dbo.usp_GetStateT1SubscriberBatch
    @ImportId bigint,
    @StartRow int,
    @BatchSize int
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow < 1 SET @StartRow = 1;
    IF @BatchSize < 1 SET @BatchSize = 1;

    DECLARE @EndRow int = @StartRow + @BatchSize - 1;

    SELECT s.PRAN
    FROM dbo.State_GlobalSortIndex s
    WHERE s.ImportId = @ImportId
      AND s.TierNo = 1
      AND s.Category = 'SUBSCRIBER'
      AND s.RowNo BETWEEN @StartRow AND @EndRow
    ORDER BY s.RowNo;
END;
GO

IF OBJECT_ID(N'dbo.usp_HasStateT1SubscriberPran', N'P') IS NULL
    EXEC(N'CREATE PROCEDURE dbo.usp_HasStateT1SubscriberPran @ImportId bigint, @Pran bigint AS BEGIN SET NOCOUNT ON; END');
GO

CREATE OR ALTER PROCEDURE dbo.usp_HasStateT1SubscriberPran
    @ImportId bigint,
    @Pran bigint
AS
BEGIN
    SET NOCOUNT ON;

    SELECT TOP (1) 1
    FROM dbo.vw_State_T1SubscriberUniverse u
    WHERE u.ImportId = @ImportId
      AND u.PRAN = @Pran;
END;
GO

IF OBJECT_ID(N'dbo.usp_FindStateT1SubscriberImportByPran', N'P') IS NULL
    EXEC(N'CREATE PROCEDURE dbo.usp_FindStateT1SubscriberImportByPran @Pran bigint AS BEGIN SET NOCOUNT ON; END');
GO

CREATE OR ALTER PROCEDURE dbo.usp_FindStateT1SubscriberImportByPran
    @Pran bigint
AS
BEGIN
    SET NOCOUNT ON;

    SELECT TOP (1) u.ImportId
    FROM dbo.vw_State_T1SubscriberUniverse u
    WHERE u.PRAN = @Pran
    ORDER BY u.ImportId DESC;
END;
GO

IF OBJECT_ID(N'dbo.SP_T1_SUBSCRIBER_REPORT', N'P') IS NULL
    EXEC(N'CREATE PROCEDURE dbo.SP_T1_SUBSCRIBER_REPORT AS BEGIN SET NOCOUNT ON; END');
GO

CREATE OR ALTER PROCEDURE dbo.SP_T1_SUBSCRIBER_REPORT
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
            CONCAT(CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), CAST(u.PRAN AS nvarchar(20))) AS SID,
            CONCAT(
                CAST(s.RowNo AS nvarchar(20)),
                ' / ',
                ISNULL(u.[DDO Reg No], ''),
                ' / ',
                ISNULL(CAST(u.[PAO Reg. No] AS nvarchar(20)), '')
            ) AS RW,
            CAST('' AS nvarchar(260)) AS ImagePath,
            CAST('' AS nvarchar(260)) AS PRANPATH,
            s.RowNo AS [ROW],
            u.ImportId,
            u.PRAN,
            u.PRAN AS ID,
            u.[Tier-1 Status] AS ACTIVE,
            u.[Tier-2 Status] AS ACTIVE1,
            u.[Tier-2 Tax Saver Status] AS T2TSS,
            u.[Generation Date] AS PRANDATE,
            u.[Investment Choice] AS SCHEMESETUP,
            u.[Subscriber First Name] AS NAME,
            u.[Subscriber Middle Name] AS NAME1,
            u.[Subscriber Last Name] AS NAME2,
            u.[Subscriber Correspondence Address Line 1] AS ADDRESS,
            u.[Subscriber Correspondence Address Line 2] AS ADDRESS1,
            u.[Subscriber Correspondence Address Line 3] AS ADDRESS2,
            u.[Road/Street No.] AS F12,
            u.[Landmark] AS F14,
            u.[Subscriber Correspondence Address Line 4] AS AREA,
            u.[Subscriber Correspondence PIN Code] AS PINCODE,
            u.[Subscriber Correspondence State Code] AS STATE,
            u.[Subscriber Correspondence Country Code] AS COUNTRY,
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
        FROM dbo.State_GlobalSortIndex s
        INNER JOIN dbo.vw_State_T1SubscriberUniverse u
            ON u.ImportId = s.ImportId
           AND u.PRAN = s.PRAN
        WHERE s.ImportId = @ImportId
          AND s.TierNo = 1
          AND s.Category = 'SUBSCRIBER'
          AND s.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY s.RowNo;
        RETURN;
    END;

    IF EXISTS
    (
        SELECT 1
        FROM dbo.State_GlobalSortIndex s0
        WHERE s0.ImportId = @ImportId
          AND s0.TierNo = 1
          AND s0.Category = 'SUBSCRIBER'
    )
    BEGIN
        SELECT
            CONCAT(CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), CAST(u.PRAN AS nvarchar(20))) AS SID,
            CONCAT(
                CAST(s.RowNo AS nvarchar(20)),
                ' / ',
                ISNULL(u.[DDO Reg No], ''),
                ' / ',
                ISNULL(CAST(u.[PAO Reg. No] AS nvarchar(20)), '')
            ) AS RW,
            CAST('' AS nvarchar(260)) AS ImagePath,
            CAST('' AS nvarchar(260)) AS PRANPATH,
            s.RowNo AS [ROW],
            u.ImportId,
            u.PRAN,
            u.PRAN AS ID,
            u.[Tier-1 Status] AS ACTIVE,
            u.[Tier-2 Status] AS ACTIVE1,
            u.[Tier-2 Tax Saver Status] AS T2TSS,
            u.[Generation Date] AS PRANDATE,
            u.[Investment Choice] AS SCHEMESETUP,
            u.[Subscriber First Name] AS NAME,
            u.[Subscriber Middle Name] AS NAME1,
            u.[Subscriber Last Name] AS NAME2,
            u.[Subscriber Correspondence Address Line 1] AS ADDRESS,
            u.[Subscriber Correspondence Address Line 2] AS ADDRESS1,
            u.[Subscriber Correspondence Address Line 3] AS ADDRESS2,
            u.[Road/Street No.] AS F12,
            u.[Landmark] AS F14,
            u.[Subscriber Correspondence Address Line 4] AS AREA,
            u.[Subscriber Correspondence PIN Code] AS PINCODE,
            u.[Subscriber Correspondence State Code] AS STATE,
            u.[Subscriber Correspondence Country Code] AS COUNTRY,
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
        FROM dbo.vw_State_T1SubscriberUniverse u
        INNER JOIN dbo.State_GlobalSortIndex s
            ON s.ImportId = u.ImportId
           AND s.PRAN = u.PRAN
           AND s.TierNo = 1
           AND s.Category = 'SUBSCRIBER'
        WHERE u.ImportId = @ImportId
          AND (@Pran IS NULL OR u.PRAN = @Pran)
          AND (@StartPran IS NULL OR u.PRAN >= @StartPran)
          AND (@EndPran IS NULL OR u.PRAN <= @EndPran)
        ORDER BY s.RowNo;
        RETURN;
    END;

    SELECT
        CONCAT(CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), CAST(u.PRAN AS nvarchar(20))) AS SID,
        CONCAT(
            ROW_NUMBER() OVER (ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), u.PRAN),
            ' / ',
            ISNULL(u.[DDO Reg No], ''),
            ' / ',
            ISNULL(CAST(u.[PAO Reg. No] AS nvarchar(20)), '')
        ) AS RW,
        CAST('' AS nvarchar(260)) AS ImagePath,
        CAST('' AS nvarchar(260)) AS PRANPATH,
        ROW_NUMBER() OVER (ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), u.PRAN) AS [ROW],
        u.ImportId,
        u.PRAN,
        u.PRAN AS ID,
        u.[Tier-1 Status] AS ACTIVE,
        u.[Tier-2 Status] AS ACTIVE1,
        u.[Tier-2 Tax Saver Status] AS T2TSS,
        u.[Generation Date] AS PRANDATE,
        u.[Investment Choice] AS SCHEMESETUP,
        u.[Subscriber First Name] AS NAME,
        u.[Subscriber Middle Name] AS NAME1,
        u.[Subscriber Last Name] AS NAME2,
        u.[Subscriber Correspondence Address Line 1] AS ADDRESS,
        u.[Subscriber Correspondence Address Line 2] AS ADDRESS1,
        u.[Subscriber Correspondence Address Line 3] AS ADDRESS2,
        u.[Road/Street No.] AS F12,
        u.[Landmark] AS F14,
        u.[Subscriber Correspondence Address Line 4] AS AREA,
        u.[Subscriber Correspondence PIN Code] AS PINCODE,
        u.[Subscriber Correspondence State Code] AS STATE,
        u.[Subscriber Correspondence Country Code] AS COUNTRY,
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
    FROM dbo.vw_State_T1SubscriberUniverse u
    WHERE u.ImportId = @ImportId
      AND (@Pran IS NULL OR u.PRAN = @Pran)
      AND (@StartPran IS NULL OR u.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR u.PRAN <= @EndPran)
    ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), u.PRAN;
END;
GO

IF OBJECT_ID(N'dbo.usp_GetStateT1NonSubscriberCount', N'P') IS NULL
    EXEC(N'CREATE PROCEDURE dbo.usp_GetStateT1NonSubscriberCount @ImportId bigint AS BEGIN SET NOCOUNT ON; END');
GO

CREATE OR ALTER PROCEDURE dbo.usp_GetStateT1NonSubscriberCount
    @ImportId bigint
AS
BEGIN
    SET NOCOUNT ON;

    SELECT CAST(COUNT_BIG(1) AS INT) AS TotalRows
    FROM dbo.State_GlobalSortIndex s
    WHERE s.ImportId = @ImportId
      AND s.TierNo = 1
      AND s.Category = 'NON_SUBSCRIBER';
END;
GO

IF OBJECT_ID(N'dbo.usp_GetStateT1NonSubscriberBatch', N'P') IS NULL
    EXEC(N'CREATE PROCEDURE dbo.usp_GetStateT1NonSubscriberBatch @ImportId bigint, @StartRow int, @BatchSize int AS BEGIN SET NOCOUNT ON; END');
GO

CREATE OR ALTER PROCEDURE dbo.usp_GetStateT1NonSubscriberBatch
    @ImportId bigint,
    @StartRow int,
    @BatchSize int
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow < 1 SET @StartRow = 1;
    IF @BatchSize < 1 SET @BatchSize = 1;

    DECLARE @EndRow int = @StartRow + @BatchSize - 1;

    SELECT s.PRAN
    FROM dbo.State_GlobalSortIndex s
    WHERE s.ImportId = @ImportId
      AND s.TierNo = 1
      AND s.Category = 'NON_SUBSCRIBER'
      AND s.RowNo BETWEEN @StartRow AND @EndRow
    ORDER BY s.RowNo;
END;
GO

IF OBJECT_ID(N'dbo.usp_GetStateT1SchemeCount', N'P') IS NULL
    EXEC(N'CREATE PROCEDURE dbo.usp_GetStateT1SchemeCount @ImportId bigint AS BEGIN SET NOCOUNT ON; END');
GO

CREATE OR ALTER PROCEDURE dbo.usp_GetStateT1SchemeCount
    @ImportId bigint
AS
BEGIN
    SET NOCOUNT ON;

    SELECT CAST(COUNT_BIG(1) AS INT) AS TotalRows
    FROM dbo.State_GlobalSortIndex s
    WHERE s.ImportId = @ImportId
      AND s.TierNo = 1
      AND s.Category = 'SCHEME';
END;
GO

IF OBJECT_ID(N'dbo.usp_GetStateT1SchemeBatch', N'P') IS NULL
    EXEC(N'CREATE PROCEDURE dbo.usp_GetStateT1SchemeBatch @ImportId bigint, @StartRow int, @BatchSize int AS BEGIN SET NOCOUNT ON; END');
GO

CREATE OR ALTER PROCEDURE dbo.usp_GetStateT1SchemeBatch
    @ImportId bigint,
    @StartRow int,
    @BatchSize int
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow < 1 SET @StartRow = 1;
    IF @BatchSize < 1 SET @BatchSize = 1;

    DECLARE @EndRow int = @StartRow + @BatchSize - 1;

    SELECT s.PRAN
    FROM dbo.State_GlobalSortIndex s
    WHERE s.ImportId = @ImportId
      AND s.TierNo = 1
      AND s.Category = 'SCHEME'
      AND s.RowNo BETWEEN @StartRow AND @EndRow
    ORDER BY s.RowNo;
END;
GO

IF OBJECT_ID(N'dbo.SP_T1_NON_SUBSCRIBER_REPORT', N'P') IS NULL
    EXEC(N'CREATE PROCEDURE dbo.SP_T1_NON_SUBSCRIBER_REPORT AS BEGIN SET NOCOUNT ON; END');
GO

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
            CONCAT(CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), CAST(u.PRAN AS nvarchar(20))) AS SID,
            CONCAT(
                CAST(s.RowNo AS nvarchar(20)),
                ' / ',
                ISNULL(u.[DDO Reg No], ''),
                ' / ',
                ISNULL(CAST(u.[PAO Reg. No] AS nvarchar(20)), '')
            ) AS RW,
            CAST('' AS nvarchar(260)) AS ImagePath,
            CAST('' AS nvarchar(260)) AS PRANPATH,
            s.RowNo AS [ROW],
            u.ImportId,
            u.PRAN,
            u.PRAN AS ID,
            u.[Tier-1 Status] AS ACTIVE,
            u.[Tier-2 Status] AS ACTIVE1,
            u.[Tier-2 Tax Saver Status] AS T2TSS,
            u.[Generation Date] AS PRANDATE,
            u.[Investment Choice] AS SCHEMESETUP,
            u.[Subscriber First Name] AS NAME,
            u.[Subscriber Middle Name] AS NAME1,
            u.[Subscriber Last Name] AS NAME2,
            u.[Subscriber Correspondence Address Line 1] AS ADDRESS,
            u.[Subscriber Correspondence Address Line 2] AS ADDRESS1,
            u.[Subscriber Correspondence Address Line 3] AS ADDRESS2,
            u.[Road/Street No.] AS F12,
            u.[Landmark] AS F14,
            u.[Subscriber Correspondence Address Line 4] AS AREA,
            u.[Subscriber Correspondence PIN Code] AS PINCODE,
            u.[Subscriber Correspondence State Code] AS STATE,
            u.[Subscriber Correspondence Country Code] AS COUNTRY,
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
        FROM dbo.State_GlobalSortIndex s
        INNER JOIN dbo.vw_State_T1NonSubscriberUniverse u
            ON u.ImportId = s.ImportId
           AND u.PRAN = s.PRAN
        WHERE s.ImportId = @ImportId
          AND s.TierNo = 1
          AND s.Category = 'NON_SUBSCRIBER'
          AND s.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY s.RowNo;
        RETURN;
    END;

    IF EXISTS
    (
        SELECT 1
        FROM dbo.State_GlobalSortIndex s0
        WHERE s0.ImportId = @ImportId
          AND s0.TierNo = 1
          AND s0.Category = 'NON_SUBSCRIBER'
    )
    BEGIN
        SELECT
            CONCAT(CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), CAST(u.PRAN AS nvarchar(20))) AS SID,
            CONCAT(
                CAST(s.RowNo AS nvarchar(20)),
                ' / ',
                ISNULL(u.[DDO Reg No], ''),
                ' / ',
                ISNULL(CAST(u.[PAO Reg. No] AS nvarchar(20)), '')
            ) AS RW,
            CAST('' AS nvarchar(260)) AS ImagePath,
            CAST('' AS nvarchar(260)) AS PRANPATH,
            s.RowNo AS [ROW],
            u.ImportId,
            u.PRAN,
            u.PRAN AS ID,
            u.[Tier-1 Status] AS ACTIVE,
            u.[Tier-2 Status] AS ACTIVE1,
            u.[Tier-2 Tax Saver Status] AS T2TSS,
            u.[Generation Date] AS PRANDATE,
            u.[Investment Choice] AS SCHEMESETUP,
            u.[Subscriber First Name] AS NAME,
            u.[Subscriber Middle Name] AS NAME1,
            u.[Subscriber Last Name] AS NAME2,
            u.[Subscriber Correspondence Address Line 1] AS ADDRESS,
            u.[Subscriber Correspondence Address Line 2] AS ADDRESS1,
            u.[Subscriber Correspondence Address Line 3] AS ADDRESS2,
            u.[Road/Street No.] AS F12,
            u.[Landmark] AS F14,
            u.[Subscriber Correspondence Address Line 4] AS AREA,
            u.[Subscriber Correspondence PIN Code] AS PINCODE,
            u.[Subscriber Correspondence State Code] AS STATE,
            u.[Subscriber Correspondence Country Code] AS COUNTRY,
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
        FROM dbo.vw_State_T1NonSubscriberUniverse u
        INNER JOIN dbo.State_GlobalSortIndex s
            ON s.ImportId = u.ImportId
           AND s.PRAN = u.PRAN
           AND s.TierNo = 1
           AND s.Category = 'NON_SUBSCRIBER'
        WHERE u.ImportId = @ImportId
          AND (@Pran IS NULL OR u.PRAN = @Pran)
          AND (@StartPran IS NULL OR u.PRAN >= @StartPran)
          AND (@EndPran IS NULL OR u.PRAN <= @EndPran)
        ORDER BY s.RowNo;
        RETURN;
    END;

    SELECT
        CONCAT(CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), CAST(u.PRAN AS nvarchar(20))) AS SID,
        CONCAT(
            ROW_NUMBER() OVER (ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), u.PRAN),
            ' / ',
            ISNULL(u.[DDO Reg No], ''),
            ' / ',
            ISNULL(CAST(u.[PAO Reg. No] AS nvarchar(20)), '')
        ) AS RW,
        CAST('' AS nvarchar(260)) AS ImagePath,
        CAST('' AS nvarchar(260)) AS PRANPATH,
        ROW_NUMBER() OVER (ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), u.PRAN) AS [ROW],
        u.ImportId,
        u.PRAN,
        u.PRAN AS ID,
        u.[Tier-1 Status] AS ACTIVE,
        u.[Tier-2 Status] AS ACTIVE1,
        u.[Tier-2 Tax Saver Status] AS T2TSS,
        u.[Generation Date] AS PRANDATE,
        u.[Investment Choice] AS SCHEMESETUP,
        u.[Subscriber First Name] AS NAME,
        u.[Subscriber Middle Name] AS NAME1,
        u.[Subscriber Last Name] AS NAME2,
        u.[Subscriber Correspondence Address Line 1] AS ADDRESS,
        u.[Subscriber Correspondence Address Line 2] AS ADDRESS1,
        u.[Subscriber Correspondence Address Line 3] AS ADDRESS2,
        u.[Road/Street No.] AS F12,
        u.[Landmark] AS F14,
        u.[Subscriber Correspondence Address Line 4] AS AREA,
        u.[Subscriber Correspondence PIN Code] AS PINCODE,
        u.[Subscriber Correspondence State Code] AS STATE,
        u.[Subscriber Correspondence Country Code] AS COUNTRY,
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
    FROM dbo.vw_State_T1NonSubscriberUniverse u
    WHERE u.ImportId = @ImportId
      AND (@Pran IS NULL OR u.PRAN = @Pran)
      AND (@StartPran IS NULL OR u.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR u.PRAN <= @EndPran)
    ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), u.PRAN;
END;
GO

IF OBJECT_ID(N'dbo.SP_T1_SCHEME_SUBSCRIBER_REPORT', N'P') IS NULL
    EXEC(N'CREATE PROCEDURE dbo.SP_T1_SCHEME_SUBSCRIBER_REPORT AS BEGIN SET NOCOUNT ON; END');
GO

CREATE OR ALTER PROCEDURE dbo.SP_T1_SCHEME_SUBSCRIBER_REPORT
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
            CONCAT(CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), CAST(u.PRAN AS nvarchar(20))) AS SID,
            CONCAT(
                CAST(s.RowNo AS nvarchar(20)),
                ' / ',
                ISNULL(u.[DDO Reg No], ''),
                ' / ',
                ISNULL(CAST(u.[PAO Reg. No] AS nvarchar(20)), '')
            ) AS RW,
            CAST('' AS nvarchar(260)) AS ImagePath,
            CAST('' AS nvarchar(260)) AS PRANPATH,
            s.RowNo AS [ROW],
            u.ImportId,
            u.PRAN,
            u.PRAN AS ID,
            u.[Tier-1 Status] AS ACTIVE,
            u.[Tier-2 Status] AS ACTIVE1,
            u.[Tier-2 Tax Saver Status] AS T2TSS,
            u.[Generation Date] AS PRANDATE,
            u.[Investment Choice] AS SCHEMESETUP,
            u.[Subscriber First Name] AS NAME,
            u.[Subscriber Middle Name] AS NAME1,
            u.[Subscriber Last Name] AS NAME2,
            u.[Subscriber Correspondence Address Line 1] AS ADDRESS,
            u.[Subscriber Correspondence Address Line 2] AS ADDRESS1,
            u.[Subscriber Correspondence Address Line 3] AS ADDRESS2,
            u.[Road/Street No.] AS F12,
            u.[Landmark] AS F14,
            u.[Subscriber Correspondence Address Line 4] AS AREA,
            u.[Subscriber Correspondence PIN Code] AS PINCODE,
            u.[Subscriber Correspondence State Code] AS STATE,
            u.[Subscriber Correspondence Country Code] AS COUNTRY,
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
        FROM dbo.State_GlobalSortIndex s
        INNER JOIN dbo.vw_State_T1SchemeUniverse u
            ON u.ImportId = s.ImportId
           AND u.PRAN = s.PRAN
        WHERE s.ImportId = @ImportId
          AND s.TierNo = 1
          AND s.Category = 'SCHEME'
          AND s.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY s.RowNo;
        RETURN;
    END;

    IF EXISTS
    (
        SELECT 1
        FROM dbo.State_GlobalSortIndex s0
        WHERE s0.ImportId = @ImportId
          AND s0.TierNo = 1
          AND s0.Category = 'SCHEME'
    )
    BEGIN
        SELECT
            CONCAT(CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), CAST(u.PRAN AS nvarchar(20))) AS SID,
            CONCAT(
                CAST(s.RowNo AS nvarchar(20)),
                ' / ',
                ISNULL(u.[DDO Reg No], ''),
                ' / ',
                ISNULL(CAST(u.[PAO Reg. No] AS nvarchar(20)), '')
            ) AS RW,
            CAST('' AS nvarchar(260)) AS ImagePath,
            CAST('' AS nvarchar(260)) AS PRANPATH,
            s.RowNo AS [ROW],
            u.ImportId,
            u.PRAN,
            u.PRAN AS ID,
            u.[Tier-1 Status] AS ACTIVE,
            u.[Tier-2 Status] AS ACTIVE1,
            u.[Tier-2 Tax Saver Status] AS T2TSS,
            u.[Generation Date] AS PRANDATE,
            u.[Investment Choice] AS SCHEMESETUP,
            u.[Subscriber First Name] AS NAME,
            u.[Subscriber Middle Name] AS NAME1,
            u.[Subscriber Last Name] AS NAME2,
            u.[Subscriber Correspondence Address Line 1] AS ADDRESS,
            u.[Subscriber Correspondence Address Line 2] AS ADDRESS1,
            u.[Subscriber Correspondence Address Line 3] AS ADDRESS2,
            u.[Road/Street No.] AS F12,
            u.[Landmark] AS F14,
            u.[Subscriber Correspondence Address Line 4] AS AREA,
            u.[Subscriber Correspondence PIN Code] AS PINCODE,
            u.[Subscriber Correspondence State Code] AS STATE,
            u.[Subscriber Correspondence Country Code] AS COUNTRY,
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
        FROM dbo.vw_State_T1SchemeUniverse u
        INNER JOIN dbo.State_GlobalSortIndex s
            ON s.ImportId = u.ImportId
           AND s.PRAN = u.PRAN
           AND s.TierNo = 1
           AND s.Category = 'SCHEME'
        WHERE u.ImportId = @ImportId
          AND (@Pran IS NULL OR u.PRAN = @Pran)
          AND (@StartPran IS NULL OR u.PRAN >= @StartPran)
          AND (@EndPran IS NULL OR u.PRAN <= @EndPran)
        ORDER BY s.RowNo;
        RETURN;
    END;

    SELECT
        CONCAT(CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), CAST(u.PRAN AS nvarchar(20))) AS SID,
        CONCAT(
            ROW_NUMBER() OVER (ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), u.PRAN),
            ' / ',
            ISNULL(u.[DDO Reg No], ''),
            ' / ',
            ISNULL(CAST(u.[PAO Reg. No] AS nvarchar(20)), '')
        ) AS RW,
        CAST('' AS nvarchar(260)) AS ImagePath,
        CAST('' AS nvarchar(260)) AS PRANPATH,
        ROW_NUMBER() OVER (ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), u.PRAN) AS [ROW],
        u.ImportId,
        u.PRAN,
        u.PRAN AS ID,
        u.[Tier-1 Status] AS ACTIVE,
        u.[Tier-2 Status] AS ACTIVE1,
        u.[Tier-2 Tax Saver Status] AS T2TSS,
        u.[Generation Date] AS PRANDATE,
        u.[Investment Choice] AS SCHEMESETUP,
        u.[Subscriber First Name] AS NAME,
        u.[Subscriber Middle Name] AS NAME1,
        u.[Subscriber Last Name] AS NAME2,
        u.[Subscriber Correspondence Address Line 1] AS ADDRESS,
        u.[Subscriber Correspondence Address Line 2] AS ADDRESS1,
        u.[Subscriber Correspondence Address Line 3] AS ADDRESS2,
        u.[Road/Street No.] AS F12,
        u.[Landmark] AS F14,
        u.[Subscriber Correspondence Address Line 4] AS AREA,
        u.[Subscriber Correspondence PIN Code] AS PINCODE,
        u.[Subscriber Correspondence State Code] AS STATE,
        u.[Subscriber Correspondence Country Code] AS COUNTRY,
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
    FROM dbo.vw_State_T1SchemeUniverse u
    WHERE u.ImportId = @ImportId
      AND (@Pran IS NULL OR u.PRAN = @Pran)
      AND (@StartPran IS NULL OR u.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR u.PRAN <= @EndPran)
    ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), u.PRAN;
END;
GO

/*
=============================================================================
Tier-1 satellite report procedures: same global row window as SP_T1_*_REPORT
=============================================================================

Batch PDF loads call the main report with @StartRow / @EndRow (RowNo slice on State_GlobalSortIndex).
Satellite procs must use the same slice so SQL does not scan a wide @StartPran..@EndPran band that only
approximates the batch in pincode+PRAN sort order.

1) Add optional parameters to each satellite proc (same names as the main report):

    @StartRow int = NULL,
    @EndRow  int = NULL

2) When BOTH @StartRow and @EndRow are NOT NULL, restrict rows by Tier-1 global sort membership only
   (ignore @StartPran / @EndPran / @Pran for that path). When either row parameter is NULL, keep your
   existing single-PRAN or PRAN-range logic.

3) Category must match the report line:
   - Subscriber satellites:  Category = 'SUBSCRIBER'
   - Non-subscriber satellites: Category = 'NON_SUBSCRIBER'
   - Scheme satellites:       Category = 'SCHEME'

Example WHERE fragment (replace T.PRAN / T.ImportId with your driving table/alias; set Category literal):

    WHERE T.ImportId = @ImportId
      AND (
            (@StartRow IS NOT NULL AND @EndRow IS NOT NULL
             AND EXISTS (
                 SELECT 1
                 FROM dbo.State_GlobalSortIndex AS gsi
                 WHERE gsi.ImportId = @ImportId
                   AND gsi.TierNo = 1
                   AND gsi.Category = 'SUBSCRIBER'  -- or NON_SUBSCRIBER / SCHEME
                   AND gsi.PRAN = T.PRAN
                   AND gsi.RowNo BETWEEN @StartRow AND @EndRow))
            OR
            (NOT (@StartRow IS NOT NULL AND @EndRow IS NOT NULL)
             AND (@Pran IS NULL OR T.PRAN = @Pran)
             AND (@StartPran IS NULL OR T.PRAN >= @StartPran)
             AND (@EndPran IS NULL OR T.PRAN <= @EndPran))
          )

Alternatively JOIN or CROSS APPLY to dbo.tvf_StateT1PransInRowWindow when the row window is active.
*/

CREATE OR ALTER FUNCTION dbo.tvf_StateT1PransInRowWindow (
    @ImportId bigint,
    @TierNo tinyint,
    @Category varchar(20),
    @StartRow int,
    @EndRow int
)
RETURNS TABLE
AS
RETURN
(
    SELECT s.PRAN
    FROM dbo.State_GlobalSortIndex AS s
    WHERE s.ImportId = @ImportId
      AND s.TierNo = @TierNo
      AND s.Category = @Category
      AND s.RowNo BETWEEN @StartRow AND @EndRow
);
GO
