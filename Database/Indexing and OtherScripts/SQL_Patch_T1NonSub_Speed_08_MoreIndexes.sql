/*
SQL_Patch_T1NonSub_Speed_08_MoreIndexes.sql

Tier-1 Non-Subscriber speed pack - Phase 2, step 2 of 4.

PREREQUISITE: SQL_Patch_T1NonSub_Speed_01_ComputedColumns.sql.

Creates 6 covering nonclustered indexes that the Patch 7 rewritten normalized
views (and the Patch 9 snapshot refresh queries) need in order to seek instead
of scan:

  1. IX_INVESTMENT_DETAILS_BLOCK2_StateT1Non_v2
     - covers CurrentScheme CTE in vw_State_SchemeSummary_Normalized.
  2. IX_SCHEME_PREF_DTLS_StateT1Non_v2
     - covers PrefDedup CTE in vw_State_SchemeSummary_Normalized.
  3. IX_LEGACY_INVST_DTLS_BLK2_StateT1Non_v2
     - covers LegacyScheme CTE (no NORM_TIER_TYPE - legacy emits both T1 and
       T2 via CROSS APPLY).
  4. IX_LEGACY_UNIT_OPEN_BAL_StateT1Non_v2
     - covers LEGACY_UNIT_OPEN_BAL UNION ALL member in
       vw_State_Transaction_Normalized.
  5. IX_LEGACY_TXN_DTLS_PART_StateT1Non_v2
     - covers LEGACY_TXN_DTLS_PART UNION ALL member.
  6. IX_LEGACY_TOT_TXN_DTLS_PART2_StateT1Non_v2
     - covers LEGACY_TOT_TXN_DTLS_PART2 UNION ALL member.

All indexes use PAGE compression + FILLFACTOR = 100 to match the Patch 2 v2
indexes. All CREATE INDEXes are gated on sys.indexes so re-running is safe.

These complement the existing v2 indexes from Patch 2 - they are not
replacements; SQL Server picks whichever covers each query best.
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

/* ------------------------------------------------------------------
   1. INVESTMENT_DETAILS_BLOCK2 - CurrentScheme CTE in
   vw_State_SchemeSummary_Normalized.
   ------------------------------------------------------------------ */

IF OBJECT_ID(N'dbo.INVESTMENT_DETAILS_BLOCK2', N'U') IS NOT NULL
AND COL_LENGTH(N'dbo.INVESTMENT_DETAILS_BLOCK2', N'PRAN_BI') IS NOT NULL
AND COL_LENGTH(N'dbo.INVESTMENT_DETAILS_BLOCK2', N'NORM_TIER_TYPE') IS NOT NULL
AND NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.INVESTMENT_DETAILS_BLOCK2')
      AND name = N'IX_INVESTMENT_DETAILS_BLOCK2_StateT1Non_v2'
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_INVESTMENT_DETAILS_BLOCK2_StateT1Non_v2
    ON dbo.INVESTMENT_DETAILS_BLOCK2 (ImportId, NORM_TIER_TYPE, PRAN_BI)
    INCLUDE
    (
        STATEMENT_TO_DATE,
        PFM_SCHEME,
        TOTAL_CONTRIBUTION,
        TOTAL_UNITS,
        LATEST_NAV,
        NAV_DATE,
        VALUE_AT_NAV,
        UNREALIZED_GAIN_LOSS
    )
    WITH (DATA_COMPRESSION = PAGE, FILLFACTOR = 100);
END;
GO

/* ------------------------------------------------------------------
   2. SCHEME_PREF_DTLS - PrefDedup CTE in
   vw_State_SchemeSummary_Normalized.
   ------------------------------------------------------------------ */

IF OBJECT_ID(N'dbo.SCHEME_PREF_DTLS', N'U') IS NOT NULL
AND COL_LENGTH(N'dbo.SCHEME_PREF_DTLS', N'PRAN_BI') IS NOT NULL
AND COL_LENGTH(N'dbo.SCHEME_PREF_DTLS', N'NORM_TIER_TYPE') IS NOT NULL
AND NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.SCHEME_PREF_DTLS')
      AND name = N'IX_SCHEME_PREF_DTLS_StateT1Non_v2'
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_SCHEME_PREF_DTLS_StateT1Non_v2
    ON dbo.SCHEME_PREF_DTLS (ImportId, NORM_TIER_TYPE, PRAN_BI)
    INCLUDE
    (
        SCHEME_NAME,
        SCHEME_PERCENTAGE,
        SCHEME_NO
    )
    WITH (DATA_COMPRESSION = PAGE, FILLFACTOR = 100);
END;
GO

/* ------------------------------------------------------------------
   3. LEGACY_INVST_DTLS_BLK2 - LegacyScheme CTE in
   vw_State_SchemeSummary_Normalized.

   No NORM_TIER_TYPE in the key: the LegacyScheme CTE uses
   CROSS APPLY (VALUES ('T1'),('T2')) so every row emits both tiers
   regardless of the source's TIER_TYPE.
   ------------------------------------------------------------------ */

IF OBJECT_ID(N'dbo.LEGACY_INVST_DTLS_BLK2', N'U') IS NOT NULL
AND COL_LENGTH(N'dbo.LEGACY_INVST_DTLS_BLK2', N'PRAN_BI') IS NOT NULL
AND NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.LEGACY_INVST_DTLS_BLK2')
      AND name = N'IX_LEGACY_INVST_DTLS_BLK2_StateT1Non_v2'
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_LEGACY_INVST_DTLS_BLK2_StateT1Non_v2
    ON dbo.LEGACY_INVST_DTLS_BLK2 (ImportId, PRAN_BI)
    INCLUDE
    (
        STATEMENT_TO_DATE,
        PFM_SCHEME,
        TOTAL_CONTRIBUTION,
        TOTAL_UNITS,
        LATEST_NAV,
        NAV_DATE,
        VALUE_AT_NAV,
        UNREALIZED_GAIN_LOSS
    )
    WITH (DATA_COMPRESSION = PAGE, FILLFACTOR = 100);
END;
GO

/* ------------------------------------------------------------------
   4. LEGACY_UNIT_OPEN_BAL - legacy opening-balance branch of
   vw_State_Transaction_Normalized.
   ------------------------------------------------------------------ */

IF OBJECT_ID(N'dbo.LEGACY_UNIT_OPEN_BAL', N'U') IS NOT NULL
AND COL_LENGTH(N'dbo.LEGACY_UNIT_OPEN_BAL', N'PRAN_BI') IS NOT NULL
AND COL_LENGTH(N'dbo.LEGACY_UNIT_OPEN_BAL', N'NORM_TIER_TYPE') IS NOT NULL
AND NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.LEGACY_UNIT_OPEN_BAL')
      AND name = N'IX_LEGACY_UNIT_OPEN_BAL_StateT1Non_v2'
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_LEGACY_UNIT_OPEN_BAL_StateT1Non_v2
    ON dbo.LEGACY_UNIT_OPEN_BAL (ImportId, NORM_TIER_TYPE, PRAN_BI, FROM_DATE)
    INCLUDE
    (
        NARRATION,
        SCHEME_NAME,
        SCHEME_UNITS
    )
    WITH (DATA_COMPRESSION = PAGE, FILLFACTOR = 100);
END;
GO

/* ------------------------------------------------------------------
   5. LEGACY_TXN_DTLS_PART - legacy transaction branch of
   vw_State_Transaction_Normalized.
   ------------------------------------------------------------------ */

IF OBJECT_ID(N'dbo.LEGACY_TXN_DTLS_PART', N'U') IS NOT NULL
AND COL_LENGTH(N'dbo.LEGACY_TXN_DTLS_PART', N'PRAN_BI') IS NOT NULL
AND COL_LENGTH(N'dbo.LEGACY_TXN_DTLS_PART', N'NORM_TIER_TYPE') IS NOT NULL
AND NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.LEGACY_TXN_DTLS_PART')
      AND name = N'IX_LEGACY_TXN_DTLS_PART_StateT1Non_v2'
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_LEGACY_TXN_DTLS_PART_StateT1Non_v2
    ON dbo.LEGACY_TXN_DTLS_PART (ImportId, NORM_TIER_TYPE, PRAN_BI, TRANS_DATE)
    INCLUDE
    (
        PARTICULARS,
        WITHDRAWAL_DEDUCTION_UNITS,
        SCHEME_NAME_1,
        SCHEME_AMOUNT_1,
        SCHEME_NAV_1,
        SCHEME_UNITS_1
    )
    WITH (DATA_COMPRESSION = PAGE, FILLFACTOR = 100);
END;
GO

/* ------------------------------------------------------------------
   6. LEGACY_TOT_TXN_DTLS_PART2 - legacy closing-balance branch of
   vw_State_Transaction_Normalized.
   ------------------------------------------------------------------ */

IF OBJECT_ID(N'dbo.LEGACY_TOT_TXN_DTLS_PART2', N'U') IS NOT NULL
AND COL_LENGTH(N'dbo.LEGACY_TOT_TXN_DTLS_PART2', N'PRAN_BI') IS NOT NULL
AND COL_LENGTH(N'dbo.LEGACY_TOT_TXN_DTLS_PART2', N'NORM_TIER_TYPE') IS NOT NULL
AND NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.LEGACY_TOT_TXN_DTLS_PART2')
      AND name = N'IX_LEGACY_TOT_TXN_DTLS_PART2_StateT1Non_v2'
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_LEGACY_TOT_TXN_DTLS_PART2_StateT1Non_v2
    ON dbo.LEGACY_TOT_TXN_DTLS_PART2 (ImportId, NORM_TIER_TYPE, PRAN_BI, STATEMENT_DATE)
    INCLUDE
    (
        CLOSING_BALANCE,
        SCHEME_NAME_1,
        SCHEME_UNITS_1,
        SCHEME_AMOUNT_1
    )
    WITH (DATA_COMPRESSION = PAGE, FILLFACTOR = 100);
END;
GO

PRINT 'Patch 8 complete: 6 IX_*_StateT1Non_v2 covering indexes created (or already present).';
GO
