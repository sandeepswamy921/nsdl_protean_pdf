/*
SQL_Patch_T1NonSub_Speed_07_NormalizedViews.sql

Tier-1 Non-Subscriber speed pack - Phase 2, step 1 of 4.

PREREQUISITES:
  - SQL_Patch_T1NonSub_Speed_01_ComputedColumns.sql (PRAN_BI + NORM_TIER_TYPE
    on UNIT_OPEN_BAL, LEGACY_UNIT_OPEN_BAL, TXN_DTLS_PART, LEGACY_TXN_DTLS_PART,
    TOTAL_TXN_DTLS_PART2, LEGACY_TOT_TXN_DTLS_PART2, NOM_DTLS,
    INVESTMENT_DETAILS_BLOCK2, LEGACY_INVST_DTLS_BLK2, SCHEME_PREF_DTLS).

Rewrites the three "Normalized" views that 6 of the 11 T1 Non-Subscriber
satellite SPs go through:

  vw_State_Transaction_Normalized     -> SP_STATEMENT_DATE_NON
  vw_State_Nominee_Normalized         -> SP_NOMINEE_QUERY_NON
  vw_State_SchemeSummary_Normalized   -> SP_FIRST/SECOND/THIRD/FORTH_SCHEME_NON

Mechanical edits per view (column list, NULL semantics and predicates preserved):

  TRY_CAST(x.[PRAN] AS bigint)            -> x.PRAN_BI
  TRY_CAST(x.[PRAN] AS bigint) IS NOT NULL-> x.PRAN_BI IS NOT NULL
  UPPER(LTRIM(RTRIM(x.[TIER_TYPE])))      -> x.NORM_TIER_TYPE

Defensive date wrappers are dropped where the column is already date-typed
(verified against script.sql):
  CAST(UNIT_OPEN_BAL.[FROM_DATE] AS DATE)             -> UNIT_OPEN_BAL.[FROM_DATE]
  TRY_CONVERT(date, REPLACE(LEGACY_UNIT_OPEN_BAL.[FROM_DATE], '-', ' '), 6) ->
                                                        LEGACY_UNIT_OPEN_BAL.[FROM_DATE]
  TRY_CONVERT(date, REPLACE(TXN_DTLS_PART.[TRANS_DATE], '-', ' '), 6) ->
                                                        TXN_DTLS_PART.[TRANS_DATE]
  TRY_CONVERT(date, REPLACE(LEGACY_TXN_DTLS_PART.[TRANS_DATE], '-', ' '), 6) ->
                                                        LEGACY_TXN_DTLS_PART.[TRANS_DATE]
  TRY_CONVERT(date, REPLACE(TOTAL_TXN_DTLS_PART2.[STATEMENT_DATE], '-', ' '), 6) ->
                                                        TOTAL_TXN_DTLS_PART2.[STATEMENT_DATE]
  TRY_CONVERT(date, REPLACE(LEGACY_TOT_TXN_DTLS_PART2.[STATEMENT_DATE], '-', ' '), 6) ->
                                                        LEGACY_TOT_TXN_DTLS_PART2.[STATEMENT_DATE]
  TRY_CONVERT(date, INVESTMENT_DETAILS_BLOCK2.[STATEMENT_TO_DATE])    ->
                                                        INVESTMENT_DETAILS_BLOCK2.[STATEMENT_TO_DATE]
  TRY_CONVERT(date, INVESTMENT_DETAILS_BLOCK2.[NAV_DATE], 105)        ->
                                                        INVESTMENT_DETAILS_BLOCK2.[NAV_DATE]
  TRY_CONVERT(date, LEGACY_INVST_DTLS_BLK2.[STATEMENT_TO_DATE])       ->
                                                        LEGACY_INVST_DTLS_BLK2.[STATEMENT_TO_DATE]
  TRY_CONVERT(date, LEGACY_INVST_DTLS_BLK2.[NAV_DATE], 105)           ->
                                                        LEGACY_INVST_DTLS_BLK2.[NAV_DATE]

The view contracts (column list, output types, deduplication logic) are
unchanged. The Patch 4 satellite SPs already join on the view's PRAN /
DATA_TIER columns, so behavior is identical from their side.

Safe to run multiple times - each view uses CREATE OR ALTER.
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
   vw_State_Transaction_Normalized
   ============================================================ */
CREATE OR ALTER VIEW dbo.vw_State_Transaction_Normalized
AS

-- UNIT_OPEN_BAL
SELECT
    u.ImportId,
    u.PRAN_BI AS PRAN,
    u.NORM_TIER_TYPE AS DATA_TIER,
    0 AS TXN_STAGE,
    u.[FROM_DATE] AS TXN_DATE,
    u.[Narration] AS TXN_PARTICULARS,
    CAST(NULL AS decimal(22, 2)) AS TXN_AMOUNT,
    CAST(NULL AS decimal(18, 4)) AS TXN_NAV,
    TRY_CAST(u.[SCHEME_UNITS_1] AS decimal(20, 4)) AS TXN_UNITS,
    u.[SCHEME_NAME_1] AS SCHEME_NAME,
    CAST(NULL AS decimal(22, 2)) AS WITHDRAWAL_DEDUCTION_UNITS,
    CAST(NULL AS decimal(22, 2)) AS CLOSING_BALANCE,
    'UNIT_OPEN_BAL' AS TXN_SOURCE
FROM dbo.UNIT_OPEN_BAL u
WHERE u.PRAN_BI IS NOT NULL

UNION ALL

-- LEGACY_UNIT_OPEN_BAL
SELECT
    u.ImportId,
    u.PRAN_BI,
    u.NORM_TIER_TYPE,
    0,
    u.[FROM_DATE],
    u.[Narration],
    CAST(NULL AS decimal(22, 2)),
    CAST(NULL AS decimal(18, 4)),
    TRY_CAST(u.[SCHEME_UNITS] AS decimal(20, 4)),
    u.[SCHEME_NAME],
    CAST(NULL AS decimal(22, 2)),
    CAST(NULL AS decimal(22, 2)),
    'LEGACY_UNIT_OPEN_BAL'
FROM dbo.LEGACY_UNIT_OPEN_BAL u
WHERE u.PRAN_BI IS NOT NULL

UNION ALL

-- TXN_DTLS_PART
SELECT
    t.ImportId,
    t.PRAN_BI,
    t.NORM_TIER_TYPE,
    1,
    t.[TRANS_DATE],
    t.[Particulars],
    TRY_CAST(t.[SCHEME_AMOUNT_1] AS decimal(22, 2)),
    TRY_CAST(t.[SCHEME_NAV_1] AS decimal(18, 4)),
    TRY_CAST(t.[SCHEME_UNITS_1] AS decimal(20, 4)),
    t.[SCHEME_NAME_1],
    TRY_CAST(t.[WITHDRAWAL_DEDUCTION_UNITS] AS decimal(22, 2)),
    CAST(NULL AS decimal(22, 2)),
    'TXN_DTLS_PART'
FROM dbo.TXN_DTLS_PART t
WHERE t.PRAN_BI IS NOT NULL

UNION ALL

-- LEGACY_TXN_DTLS_PART
SELECT
    t.ImportId,
    t.PRAN_BI,
    t.NORM_TIER_TYPE,
    1,
    t.[TRANS_DATE],
    t.[Particulars],
    TRY_CAST(t.[SCHEME_AMOUNT_1] AS decimal(22, 2)),
    TRY_CAST(t.[SCHEME_NAV_1] AS decimal(18, 4)),
    TRY_CAST(t.[SCHEME_UNITS_1] AS decimal(20, 4)),
    t.[SCHEME_NAME_1],
    TRY_CAST(t.[WITHDRAWAL_DEDUCTION_UNITS] AS decimal(22, 2)),
    CAST(NULL AS decimal(22, 2)),
    'LEGACY_TXN_DTLS_PART'
FROM dbo.LEGACY_TXN_DTLS_PART t
WHERE t.PRAN_BI IS NOT NULL

UNION ALL

-- TOTAL_TXN_DTLS_PART2
SELECT
    t.ImportId,
    t.PRAN_BI,
    t.NORM_TIER_TYPE,
    2,
    t.[STATEMENT_DATE],
    t.[CLOSING_BALANCE],
    TRY_CAST(t.[SCHEME_AMOUNT_1] AS decimal(22, 2)),
    CAST(NULL AS decimal(18, 4)),
    TRY_CAST(t.[SCHEME_UNITS_1] AS decimal(20, 4)),
    t.[SCHEME_NAME_1],
    CAST(NULL AS decimal(22, 2)),
    TRY_CAST(t.[CLOSING_BALANCE] AS decimal(22, 2)),
    'TOTAL_TXN_DTLS_PART2'
FROM dbo.TOTAL_TXN_DTLS_PART2 t
WHERE t.PRAN_BI IS NOT NULL

UNION ALL

-- LEGACY_TOT_TXN_DTLS_PART2
SELECT
    t.ImportId,
    t.PRAN_BI,
    t.NORM_TIER_TYPE,
    2,
    t.[STATEMENT_DATE],
    t.[CLOSING_BALANCE],
    TRY_CAST(t.[SCHEME_AMOUNT_1] AS decimal(22, 2)),
    CAST(NULL AS decimal(18, 4)),
    TRY_CAST(t.[SCHEME_UNITS_1] AS decimal(20, 4)),
    t.[SCHEME_NAME_1],
    CAST(NULL AS decimal(22, 2)),
    TRY_CAST(t.[CLOSING_BALANCE] AS decimal(22, 2)),
    'LEGACY_TOT_TXN_DTLS_PART2'
FROM dbo.LEGACY_TOT_TXN_DTLS_PART2 t
WHERE t.PRAN_BI IS NOT NULL;
GO

/* ============================================================
   vw_State_Nominee_Normalized
   ============================================================ */
CREATE OR ALTER VIEW dbo.vw_State_Nominee_Normalized
AS
SELECT
    n.ImportId,
    n.PRAN_BI AS PRAN,
    n.NORM_TIER_TYPE AS DATA_TIER,
    1 AS NOMINEE_ROW,
    n.[NOMINEE_NAME_1] AS NOMINEE_NAME,
    TRY_CAST(n.[PERCENTAGE_1] AS decimal(9, 2)) AS NOMINEE_PERCENTAGE
FROM dbo.NOM_DTLS n
WHERE n.PRAN_BI IS NOT NULL
  AND NULLIF(LTRIM(RTRIM(ISNULL(n.[NOMINEE_NAME_1], ''))), '') IS NOT NULL

UNION ALL

SELECT
    n.ImportId,
    n.PRAN_BI,
    n.NORM_TIER_TYPE,
    2,
    n.[NOMINEE_NAME_2],
    TRY_CAST(n.[PERCENTAGE_2] AS decimal(9, 2))
FROM dbo.NOM_DTLS n
WHERE n.PRAN_BI IS NOT NULL
  AND NULLIF(LTRIM(RTRIM(ISNULL(n.[NOMINEE_NAME_2], ''))), '') IS NOT NULL

UNION ALL

SELECT
    n.ImportId,
    n.PRAN_BI,
    n.NORM_TIER_TYPE,
    3,
    n.[NOMINEE_NAME_3],
    TRY_CAST(n.[PERCENTAGE_3] AS decimal(9, 2))
FROM dbo.NOM_DTLS n
WHERE n.PRAN_BI IS NOT NULL
  AND NULLIF(LTRIM(RTRIM(ISNULL(n.[NOMINEE_NAME_3], ''))), '') IS NOT NULL;
GO

/* ============================================================
   vw_State_SchemeSummary_Normalized
   ============================================================ */
CREATE OR ALTER VIEW dbo.vw_State_SchemeSummary_Normalized
AS

WITH CurrentScheme AS
(
    SELECT
        d.ImportId,
        d.PRAN_BI AS PRAN,
        d.NORM_TIER_TYPE AS DATA_TIER,
        d.[STATEMENT_TO_DATE] AS STATEMENT_TO_DATE,
        LTRIM(RTRIM(d.[PFM_SCHEME])) AS SCHEME_NAME,
        TRY_CAST(d.[TOTAL_CONTRIBUTION] AS decimal(22, 2)) AS TOTAL_CONTRIBUTION,
        TRY_CAST(d.[TOTAL_UNITS] AS decimal(20, 4)) AS TOTAL_UNITS,
        TRY_CAST(d.[LATEST_NAV] AS decimal(18, 4)) AS LATEST_NAV,
        d.[NAV_DATE] AS NAV_DATE,
        TRY_CAST(d.[VALUE_AT_NAV] AS decimal(22, 2)) AS VALUE_AT_NAV,
        TRY_CAST(d.[UNREALIZED_GAIN_LOSS] AS decimal(22, 2)) AS UNREALIZED_GAIN_LOSS,
        'CURRENT' AS SCHEME_SOURCE
    FROM dbo.INVESTMENT_DETAILS_BLOCK2 d
    WHERE d.PRAN_BI IS NOT NULL
),

LegacyScheme AS
(
    SELECT
        d.ImportId,
        d.PRAN_BI AS PRAN,
        v.DATA_TIER,
        d.[STATEMENT_TO_DATE] AS STATEMENT_TO_DATE,
        LTRIM(RTRIM(d.[PFM_SCHEME])) AS SCHEME_NAME,
        TRY_CAST(d.[TOTAL_CONTRIBUTION] AS decimal(22, 2)) AS TOTAL_CONTRIBUTION,
        TRY_CAST(d.[TOTAL_UNITS] AS decimal(20, 4)) AS TOTAL_UNITS,
        TRY_CAST(d.[LATEST_NAV] AS decimal(18, 4)) AS LATEST_NAV,
        d.[NAV_DATE] AS NAV_DATE,
        TRY_CAST(d.[VALUE_AT_NAV] AS decimal(22, 2)) AS VALUE_AT_NAV,
        TRY_CAST(d.[UNREALIZED_GAIN_LOSS] AS decimal(22, 2)) AS UNREALIZED_GAIN_LOSS,
        'LEGACY' AS SCHEME_SOURCE
    FROM dbo.LEGACY_INVST_DTLS_BLK2 d
    CROSS APPLY (VALUES ('T1'), ('T2')) v(DATA_TIER)
    WHERE d.PRAN_BI IS NOT NULL
),

Combined AS
(
    SELECT * FROM CurrentScheme
    UNION ALL
    SELECT * FROM LegacyScheme
),

PrefDedup AS
(
    SELECT *
    FROM
    (
        SELECT
            p.ImportId,
            p.PRAN_BI AS PRAN,
            p.NORM_TIER_TYPE AS DATA_TIER,
            LTRIM(RTRIM(p.[SCHEME_NAME])) AS SCHEME_NAME,
            TRY_CAST(p.[SCHEME_PERCENTAGE] AS decimal(20, 4)) AS SCHEME_PERCENTAGE,
            p.[SCHEME_NO],
            ROW_NUMBER() OVER
            (
                PARTITION BY
                    p.ImportId,
                    p.PRAN_BI,
                    p.NORM_TIER_TYPE,
                    LTRIM(RTRIM(p.[SCHEME_NAME]))
                ORDER BY (SELECT 1)
            ) AS rn
        FROM dbo.SCHEME_PREF_DTLS p
    ) x
    WHERE rn = 1
),

SchemeCount AS
(
    SELECT
        ImportId,
        PRAN,
        DATA_TIER,
        COUNT(DISTINCT SCHEME_NAME) AS SCHEME_COUNT
    FROM Combined
    GROUP BY ImportId, PRAN, DATA_TIER
),

FinalData AS
(
    SELECT
        c.ImportId,
        c.PRAN,
        c.DATA_TIER,
        c.STATEMENT_TO_DATE,
        c.SCHEME_NAME,
        c.TOTAL_CONTRIBUTION,
        c.TOTAL_UNITS,
        c.LATEST_NAV,
        c.NAV_DATE,
        c.VALUE_AT_NAV,
        c.UNREALIZED_GAIN_LOSS,

        p.SCHEME_PERCENTAGE AS ALLOCATION,
        p.SCHEME_NO,

        sc.SCHEME_COUNT,
        c.SCHEME_SOURCE,

        ISNULL(
            TRY_CAST(REPLACE(p.SCHEME_NO, 'Scheme', '') AS int),
            999
        ) AS ROW_NO

    FROM Combined c

    LEFT JOIN PrefDedup p
        ON p.ImportId = c.ImportId
       AND p.PRAN = c.PRAN
       AND p.DATA_TIER = c.DATA_TIER
       AND p.SCHEME_NAME = c.SCHEME_NAME

    LEFT JOIN SchemeCount sc
        ON sc.ImportId = c.ImportId
       AND sc.PRAN = c.PRAN
       AND sc.DATA_TIER = c.DATA_TIER
)

SELECT *
FROM
(
    SELECT *,
           ROW_NUMBER() OVER
           (
               PARTITION BY ImportId, PRAN, DATA_TIER, SCHEME_NAME
               ORDER BY ROW_NO
           ) AS rn
    FROM FinalData
) t
WHERE rn = 1;
GO

PRINT 'Patch 7 complete: 3 normalized views (Transaction, Nominee, SchemeSummary) rewritten on PRAN_BI / NORM_TIER_TYPE.';
GO
