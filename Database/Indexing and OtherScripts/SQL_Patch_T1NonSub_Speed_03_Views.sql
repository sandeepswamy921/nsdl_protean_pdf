/*
SQL_Patch_T1NonSub_Speed_03_Views.sql

Tier-1 Non-Subscriber speed pack, step 3 of 5.

PREREQUISITES:
  - SQL_Patch_T1NonSub_Speed_01_ComputedColumns.sql (PRAN_BI, NORM_*)
  - SQL_Patch_T1NonSub_Speed_02_Indexes.sql        (covering v2 indexes)

Rewrites the two views that today force every per-batch satellite call to
re-evaluate a full universe:

  - vw_PRAN_CLASSIFICATION
      Today: two correlated EXISTS subqueries with TRY_CAST = TRY_CAST and
             UPPER(LTRIM(RTRIM(CHANGE_TYPE_DES))) string manipulation on
             every row of PRAN_MASTER.
      After: EXISTS predicates seek IX_CHANGE_SUBSCRIBER_DTLS_PranClass_v2
             via (ImportId, PRAN_BI, NORM_CHANGE_TYPE).

  - vw_State_T1NonSubscriberUniverse
      Today: self-joins PRAN_MASTER via TRY_CAST = TRY_CAST and joins
             ExcludedPRAN on TRY_CAST(...) = e.Id with no index.
      After: joins on PRAN_BI = PRAN_BI; ExcludedPRAN seek on UX_ExcludedPRAN_Id.
             Also exposes PRAN_BI as a passthrough column for downstream SPs.

Behavior preserved: SELECT lists, NULL semantics and predicates are identical
to the originals; only the join keys / WHERE expressions change.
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
   vw_PRAN_CLASSIFICATION
   ============================================================ */
CREATE OR ALTER VIEW dbo.vw_PRAN_CLASSIFICATION
AS
SELECT
    pm.ImportId,
    pm.PRAN_BI AS PRAN,
    pm.PRAN_BI,

    CASE
        WHEN EXISTS
        (
            SELECT 1
            FROM dbo.CHANGE_SUBSCRIBER_DTLS cs
            WHERE cs.ImportId = pm.ImportId
              AND cs.PRAN_BI  = pm.PRAN_BI
              AND cs.NORM_CHANGE_TYPE = N'SUBSCRIBER SHIFT'
        )
        THEN 'SUBSCRIBER'

        WHEN EXISTS
        (
            SELECT 1
            FROM dbo.CHANGE_SUBSCRIBER_DTLS cs
            WHERE cs.ImportId = pm.ImportId
              AND cs.PRAN_BI  = pm.PRAN_BI
              AND cs.NORM_CHANGE_TYPE = N'CHANGE IN SCHEME PREFERENCE'
        )
        THEN 'SCHEME'

        ELSE 'NON_SUBSCRIBER'
    END AS PRAN_TYPE

FROM dbo.PRAN_MASTER pm
WHERE pm.PRAN_BI IS NOT NULL
  AND NOT
  (
      UPPER(LTRIM(RTRIM(ISNULL(pm.TIER1_STATUS, '')))) = 'ACTIVE'
      AND
      UPPER(LTRIM(RTRIM(ISNULL(pm.TIER2_STATUS, '')))) = 'ACTIVE'
  );
GO

/* ============================================================
   vw_State_T1NonSubscriberUniverse
   ============================================================ */
CREATE OR ALTER VIEW dbo.vw_State_T1NonSubscriberUniverse
AS
SELECT
    t1.ImportId,
    CAST(t1.[SUBSCRIBER_CORR_PIN_CODE] AS VARCHAR(20))
        + CAST(t1.PRAN_BI AS VARCHAR(20))
        + 'T1' AS SID,

    -- Image Path
    'QR Codes\'
    + CAST(
        COALESCE(t1.SUBSCRIBER_CORR_PIN_CODE,
                 t2.SUBSCRIBER_CORR_PIN_CODE,
                 '')
      AS NVARCHAR(10)
    )
    + '.png' AS ImagePath,

    -- PRAN + Classification
    t1.PRAN_BI AS PRAN,
    t1.PRAN_BI AS Id,
    t1.PRAN_BI AS PRAN_BI,
    pc.PRAN_TYPE AS [PRAN Classification],

    -- Status Fields
    t1.TIER1_STATUS AS [Tier-1 Status],
    COALESCE(t2.TIER2_STATUS, t1.TIER2_STATUS) AS [Tier-2 Status],
    COALESCE(t2.TIER2_TAX_SAVER_STATUS, t1.TIER2_TAX_SAVER_STATUS) AS [Tier-2 Tax Saver Status],
    COALESCE(t1.UPS_STATUS, t2.UPS_STATUS) AS [UPS Status],

    -- Virtual Accounts
    t1.TIER1_VIRTUAL_ACCOUNT_STATUS AS [Tier-1 Virtual Account status],
    COALESCE(t2.TIER2_VIRTUAL_ACCOUNT_STATUS, t1.TIER2_VIRTUAL_ACCOUNT_STATUS) AS [Tier-2 Virtual Account status],

    -- Dates & Choice
    COALESCE(t1.GENERATION_DATE, t2.GENERATION_DATE) AS [Generation Date],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.INVESTMENT_CHOICE)), ''),
             NULLIF(LTRIM(RTRIM(t2.INVESTMENT_CHOICE)), '')) AS [Investment Choice],

    -- Name
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_FIRST_NAME)), ''),
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_FIRST_NAME)), '')) AS [Subscriber First Name],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_MIDDLE_NAME)), ''),
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_MIDDLE_NAME)), '')) AS [Subscriber Middle Name],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_LAST_NAME)), ''),
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_LAST_NAME)), '')) AS [Subscriber Last Name],

    CONCAT_WS(CHAR(13) + CHAR(10),

        -- Line 1
        NULLIF(
            COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN1)), ''),
                     NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN1)), '')),
        ''),

        -- Line 2
        NULLIF(
            COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN2)), ''),
                     NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN2)), '')),
        ''),

        -- Line 3
        NULLIF(
            COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN3)), ''),
                     NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN3)), '')),
        ''),

        -- Road + Landmark
        NULLIF(
            CONCAT_WS(', ',
                COALESCE(NULLIF(LTRIM(RTRIM(t1.ROAD_STREET_NO)), ''),
                         NULLIF(LTRIM(RTRIM(t2.ROAD_STREET_NO)), '')),
                COALESCE(NULLIF(LTRIM(RTRIM(t1.LANDMARK)), ''),
                         NULLIF(LTRIM(RTRIM(t2.LANDMARK)), ''))
            ),
        ''),

        -- City + State
        NULLIF(
            CONCAT_WS(', ',
                COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN4)), ''),
                         NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN4)), '')),
                COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_STATE_CODE)), ''),
                         NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_STATE_CODE)), ''))
            ),
        ''),

        -- PIN + Country
        NULLIF(
            CONCAT_WS(' - ',
                COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_COUNTRY_CODE)), ''),
                         NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_COUNTRY_CODE)), '')),
                COALESCE(t1.SUBSCRIBER_CORR_PIN_CODE,
                         t2.SUBSCRIBER_CORR_PIN_CODE)
            ),
        '')

    ) AS Address,

    -- Contact & Office Details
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

    -- Language & Hindi
    COALESCE(NULLIF(LTRIM(RTRIM(t1.LANGUAGE_FLAG)), ''),
             NULLIF(LTRIM(RTRIM(t2.LANGUAGE_FLAG)), '')) AS [Language Flag],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_HINDI_FIRST_NAME)), ''),
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_HINDI_FIRST_NAME)), '')) AS [Subscriber Hindi First Name],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_HINDI_MIDDLE_NAME)), ''),
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_HINDI_MIDDLE_NAME)), '')) AS [Subscriber Hindi Middle Name],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_HINDI_LAST_NAME)), ''),
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_HINDI_LAST_NAME)), '')) AS [Subscriber Hindi Last Name],

    -- Contact
    COALESCE(t1.MOBILE_NUMBER, t2.MOBILE_NUMBER) AS [Subscriber Mobile Number],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.EMAIL_ID)), ''),
             NULLIF(LTRIM(RTRIM(t2.EMAIL_ID)), '')) AS [Subscriber e-mail ID],

    COALESCE(t1.DOB, t2.DOB) AS [DOB]

FROM dbo.PRAN_MASTER t1

LEFT JOIN dbo.PRAN_MASTER t2
    ON t2.ImportId = t1.ImportId
   AND t2.PRAN_BI  = t1.PRAN_BI
   AND NULLIF(LTRIM(RTRIM(ISNULL(t2.TIER2_STATUS, ''))), '') IS NOT NULL

LEFT JOIN dbo.vw_PRAN_CLASSIFICATION pc
    ON pc.ImportId = t1.ImportId
   AND pc.PRAN_BI  = t1.PRAN_BI

LEFT JOIN dbo.ExcludedPRAN e
    ON e.Id = t1.PRAN_BI

WHERE t1.PRAN_BI IS NOT NULL
  AND NULLIF(LTRIM(RTRIM(ISNULL(t1.TIER1_STATUS, ''))), '') IS NOT NULL
  AND e.Id IS NULL
  AND pc.PRAN_TYPE = 'NON_SUBSCRIBER';
GO

PRINT 'Patch 3 complete: vw_PRAN_CLASSIFICATION + vw_State_T1NonSubscriberUniverse rewritten on PRAN_BI / NORM_CHANGE_TYPE.';
GO
