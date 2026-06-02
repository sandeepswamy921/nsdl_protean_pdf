/*
SQL_Patch_T1NonSub_Speed_02_Indexes.sql

Tier-1 Non-Subscriber speed pack, step 2 of 5.

PREREQUISITE: SQL_Patch_T1NonSub_Speed_01_ComputedColumns.sql must run
first so the PRAN_BI / NORM_* persisted computed columns exist.

Creates covering nonclustered indexes keyed on
(ImportId, NORM_TIER_*, PRAN_BI [, DateCol]) so the rewritten satellite
SPs in Patch 4 + the rewritten views in Patch 3 can do a single seekable
range scan per per-batch call instead of a full table hash join.

The existing IX_*_StateT1Non_* indexes from SQL_T1NonSubscriber_MaxSpeed.sql
and SQL_State_Performance_Indexes.sql are left in place; SQL Server simply
picks the more selective v2 indexes for the new sargable predicates.

Also adds the missing unique indexes on ExcludedPRAN (the table is only
keyed on SrNo today, so the per-PRAN LEFT JOIN in the universe view scans).

Safe to run multiple times - each CREATE INDEX is gated on sys.indexes.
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
   1. TXN_DTLS_PART - hot path for SP_TRANSACTION_QUERY_NON.
   Covering on every column projected in the row-window branch.
   ------------------------------------------------------------------ */

IF OBJECT_ID(N'dbo.TXN_DTLS_PART', N'U') IS NOT NULL
AND COL_LENGTH(N'dbo.TXN_DTLS_PART', N'PRAN_BI') IS NOT NULL
AND COL_LENGTH(N'dbo.TXN_DTLS_PART', N'NORM_TIER_TYPE') IS NOT NULL
AND NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.TXN_DTLS_PART')
      AND name = N'IX_TXN_DTLS_PART_StateT1Non_v2'
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_TXN_DTLS_PART_StateT1Non_v2
    ON dbo.TXN_DTLS_PART (ImportId, NORM_TIER_TYPE, PRAN_BI, TRANS_DATE)
    INCLUDE
    (
        PARTICULARS, WITHDRAWAL_DEDUCTION_UNITS,
        SCHEME_NAME_1, SCHEME_AMOUNT_1, SCHEME_NAV_1, SCHEME_UNITS_1,
        SCHEME_NAME_2, SCHEME_AMOUNT_2, SCHEME_NAV_2, SCHEME_UNITS_2,
        SCHEME_NAME_3, SCHEME_AMOUNT_3, SCHEME_NAV_3, SCHEME_UNITS_3
    )
    WITH (DATA_COMPRESSION = PAGE, FILLFACTOR = 100);
END;
GO

/* ------------------------------------------------------------------
   2. TOTAL_TXN_DTLS_PART2 - closing balance rows in SP_TRANSACTION_QUERY_NON.
   ------------------------------------------------------------------ */

IF OBJECT_ID(N'dbo.TOTAL_TXN_DTLS_PART2', N'U') IS NOT NULL
AND COL_LENGTH(N'dbo.TOTAL_TXN_DTLS_PART2', N'PRAN_BI') IS NOT NULL
AND COL_LENGTH(N'dbo.TOTAL_TXN_DTLS_PART2', N'NORM_TIER_TYPE') IS NOT NULL
AND NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.TOTAL_TXN_DTLS_PART2')
      AND name = N'IX_TOTAL_TXN_DTLS_PART2_StateT1Non_v2'
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_TOTAL_TXN_DTLS_PART2_StateT1Non_v2
    ON dbo.TOTAL_TXN_DTLS_PART2 (ImportId, NORM_TIER_TYPE, PRAN_BI, STATEMENT_DATE)
    INCLUDE
    (
        CLOSING_BALANCE,
        SCHEME_NAME_1, SCHEME_UNITS_1, SCHEME_AMOUNT_1,
        SCHEME_NAME_2, SCHEME_UNITS_2, SCHEME_AMOUNT_2,
        SCHEME_NAME_3, SCHEME_UNITS_3, SCHEME_AMOUNT_3
    )
    WITH (DATA_COMPRESSION = PAGE, FILLFACTOR = 100);
END;
GO

/* ------------------------------------------------------------------
   3. UNIT_OPEN_BAL - opening balance rows in SP_TRANSACTION_QUERY_NON.
   ------------------------------------------------------------------ */

IF OBJECT_ID(N'dbo.UNIT_OPEN_BAL', N'U') IS NOT NULL
AND COL_LENGTH(N'dbo.UNIT_OPEN_BAL', N'PRAN_BI') IS NOT NULL
AND COL_LENGTH(N'dbo.UNIT_OPEN_BAL', N'NORM_TIER_TYPE') IS NOT NULL
AND NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.UNIT_OPEN_BAL')
      AND name = N'IX_UNIT_OPEN_BAL_StateT1Non_v2'
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_UNIT_OPEN_BAL_StateT1Non_v2
    ON dbo.UNIT_OPEN_BAL (ImportId, NORM_TIER_TYPE, PRAN_BI, FROM_DATE)
    INCLUDE
    (
        NARRATION,
        SCHEME_NAME_1, SCHEME_UNITS_1,
        SCHEME_NAME_2, SCHEME_UNITS_2,
        SCHEME_NAME_3, SCHEME_UNITS_3
    )
    WITH (DATA_COMPRESSION = PAGE, FILLFACTOR = 100);
END;
GO

/* ------------------------------------------------------------------
   4. INV_REDEM_DTLS - SP_CONTRIBUTION_QUERY_NON.
   ------------------------------------------------------------------ */

IF OBJECT_ID(N'dbo.INV_REDEM_DTLS', N'U') IS NOT NULL
AND COL_LENGTH(N'dbo.INV_REDEM_DTLS', N'PRAN_BI') IS NOT NULL
AND COL_LENGTH(N'dbo.INV_REDEM_DTLS', N'NORM_TIER_TYPE') IS NOT NULL
AND NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.INV_REDEM_DTLS')
      AND name = N'IX_INV_REDEM_DTLS_StateT1Non_v2'
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_INV_REDEM_DTLS_StateT1Non_v2
    ON dbo.INV_REDEM_DTLS (ImportId, NORM_TIER_TYPE, PRAN_BI, TRANS_DATE)
    INCLUDE
    (
        PARTICULARS,
        EMPLOYEE_CONTRIBUTION,
        EMPLOYER_CONTRIBUTION,
        TOTAL_AMOUNT,
        UPLOADED_PROCESSED_BY
    )
    WITH (DATA_COMPRESSION = PAGE, FILLFACTOR = 100);
END;
GO

/* ------------------------------------------------------------------
   5. CHANGE_SUBSCRIBER_DTLS - SP_ACCT_MANAGEMENT_NON +
   vw_PRAN_CLASSIFICATION (correlated EXISTS on NORM_CHANGE_TYPE).
   ------------------------------------------------------------------ */

IF OBJECT_ID(N'dbo.CHANGE_SUBSCRIBER_DTLS', N'U') IS NOT NULL
AND COL_LENGTH(N'dbo.CHANGE_SUBSCRIBER_DTLS', N'PRAN_BI') IS NOT NULL
AND COL_LENGTH(N'dbo.CHANGE_SUBSCRIBER_DTLS', N'NORM_TIER_FLAG') IS NOT NULL
AND COL_LENGTH(N'dbo.CHANGE_SUBSCRIBER_DTLS', N'NORM_CHANGE_TYPE') IS NOT NULL
AND NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.CHANGE_SUBSCRIBER_DTLS')
      AND name = N'IX_CHANGE_SUBSCRIBER_DTLS_StateT1Non_v2'
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_CHANGE_SUBSCRIBER_DTLS_StateT1Non_v2
    ON dbo.CHANGE_SUBSCRIBER_DTLS (ImportId, NORM_TIER_FLAG, PRAN_BI, CHANGE_DATE)
    INCLUDE (NORM_CHANGE_TYPE, CHANGE_TYPE_DES)
    WITH (DATA_COMPRESSION = PAGE, FILLFACTOR = 100);
END;
GO

IF OBJECT_ID(N'dbo.CHANGE_SUBSCRIBER_DTLS', N'U') IS NOT NULL
AND COL_LENGTH(N'dbo.CHANGE_SUBSCRIBER_DTLS', N'PRAN_BI') IS NOT NULL
AND COL_LENGTH(N'dbo.CHANGE_SUBSCRIBER_DTLS', N'NORM_CHANGE_TYPE') IS NOT NULL
AND NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.CHANGE_SUBSCRIBER_DTLS')
      AND name = N'IX_CHANGE_SUBSCRIBER_DTLS_PranClass_v2'
)
BEGIN
    /* vw_PRAN_CLASSIFICATION does two correlated EXISTS keyed by
       (ImportId, PRAN_BI, NORM_CHANGE_TYPE). This makes them seek hits. */
    CREATE NONCLUSTERED INDEX IX_CHANGE_SUBSCRIBER_DTLS_PranClass_v2
    ON dbo.CHANGE_SUBSCRIBER_DTLS (ImportId, PRAN_BI, NORM_CHANGE_TYPE)
    WITH (DATA_COMPRESSION = PAGE, FILLFACTOR = 100);
END;
GO

/* ------------------------------------------------------------------
   6. INVESTMENT_DETAILS_BLOCK1 + TOTAL_INV_DTLS_BLOCK2 -
   SP_SUMMARY_QUERY_NON.
   ------------------------------------------------------------------ */

IF OBJECT_ID(N'dbo.INVESTMENT_DETAILS_BLOCK1', N'U') IS NOT NULL
AND COL_LENGTH(N'dbo.INVESTMENT_DETAILS_BLOCK1', N'PRAN_BI') IS NOT NULL
AND COL_LENGTH(N'dbo.INVESTMENT_DETAILS_BLOCK1', N'NORM_TIER_TYPE') IS NOT NULL
AND NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.INVESTMENT_DETAILS_BLOCK1')
      AND name = N'IX_INVESTMENT_DETAILS_BLOCK1_StateT1Non_v2'
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_INVESTMENT_DETAILS_BLOCK1_StateT1Non_v2
    ON dbo.INVESTMENT_DETAILS_BLOCK1 (ImportId, NORM_TIER_TYPE, PRAN_BI)
    INCLUDE
    (
        STATEMENT_TO_DATE,
        TOTAL_CONTRIBUTION,
        CURRENT_VALUATION,
        GAIN_LOSS
    )
    WITH (DATA_COMPRESSION = PAGE, FILLFACTOR = 100);
END;
GO

IF OBJECT_ID(N'dbo.TOTAL_INV_DTLS_BLOCK2', N'U') IS NOT NULL
AND COL_LENGTH(N'dbo.TOTAL_INV_DTLS_BLOCK2', N'PRAN_BI') IS NOT NULL
AND COL_LENGTH(N'dbo.TOTAL_INV_DTLS_BLOCK2', N'NORM_TIER_TYPE') IS NOT NULL
AND NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.TOTAL_INV_DTLS_BLOCK2')
      AND name = N'IX_TOTAL_INV_DTLS_BLOCK2_StateT1Non_v2'
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_TOTAL_INV_DTLS_BLOCK2_StateT1Non_v2
    ON dbo.TOTAL_INV_DTLS_BLOCK2 (ImportId, NORM_TIER_TYPE, PRAN_BI)
    INCLUDE (RETURN_ON_INVESTMENT_XIRR)
    WITH (DATA_COMPRESSION = PAGE, FILLFACTOR = 100);
END;
GO

/* ------------------------------------------------------------------
   7. NOM_DTLS - SP_NOMINEE_QUERY_NON via vw_State_Nominee_Normalized.
   ------------------------------------------------------------------ */

IF OBJECT_ID(N'dbo.NOM_DTLS', N'U') IS NOT NULL
AND COL_LENGTH(N'dbo.NOM_DTLS', N'PRAN_BI') IS NOT NULL
AND COL_LENGTH(N'dbo.NOM_DTLS', N'NORM_TIER_TYPE') IS NOT NULL
AND NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.NOM_DTLS')
      AND name = N'IX_NOM_DTLS_StateT1Non_v2'
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_NOM_DTLS_StateT1Non_v2
    ON dbo.NOM_DTLS (ImportId, NORM_TIER_TYPE, PRAN_BI)
    INCLUDE
    (
        NOMINEE_NAME_1, PERCENTAGE_1,
        NOMINEE_NAME_2, PERCENTAGE_2,
        NOMINEE_NAME_3, PERCENTAGE_3
    )
    WITH (DATA_COMPRESSION = PAGE, FILLFACTOR = 100);
END;
GO

/* ------------------------------------------------------------------
   8. PRAN_MASTER - the heart of vw_State_T1NonSubscriberUniverse.
   The self-join (t1 + t2) and the LEFT JOIN ExcludedPRAN both key on
   (ImportId, PRAN_BI). We CANNOT INCLUDE the varchar(max) status columns
   in a nonclustered index, but the (ImportId, PRAN_BI) seek is enough -
   SQL Server does a small key-lookup back to the clustered index for the
   wide columns once per PRAN, which is dramatically less work than the
   full-table hash join produced by TRY_CAST = TRY_CAST today.
   ------------------------------------------------------------------ */

IF OBJECT_ID(N'dbo.PRAN_MASTER', N'U') IS NOT NULL
AND COL_LENGTH(N'dbo.PRAN_MASTER', N'PRAN_BI') IS NOT NULL
AND NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.PRAN_MASTER')
      AND name = N'IX_PRAN_MASTER_StateT1Non_v2'
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_PRAN_MASTER_StateT1Non_v2
    ON dbo.PRAN_MASTER (ImportId, PRAN_BI)
    INCLUDE
    (
        SUBSCRIBER_CORR_PIN_CODE,
        SUBSCRIBER_FIRST_NAME,
        SUBSCRIBER_MIDDLE_NAME,
        SUBSCRIBER_LAST_NAME,
        SUBSCRIBER_CORR_ADDR_LN1,
        SUBSCRIBER_CORR_ADDR_LN2,
        SUBSCRIBER_CORR_ADDR_LN3,
        SUBSCRIBER_CORR_ADDR_LN4,
        SUBSCRIBER_CORR_STATE_CODE,
        SUBSCRIBER_CORR_COUNTRY_CODE,
        ROAD_STREET_NO,
        LANDMARK,
        DDO_REG_NO,
        DDO_OFFICE_NAME,
        PAO_REG_NO,
        PAO_NAME,
        IFA_STATUS,
        PAO_GOV_TYPE,
        PAO_TYPE,
        LANGUAGE_FLAG,
        SUBSCRIBER_HINDI_FIRST_NAME,
        SUBSCRIBER_HINDI_MIDDLE_NAME,
        SUBSCRIBER_HINDI_LAST_NAME,
        MOBILE_NUMBER,
        EMAIL_ID,
        DOB,
        GENERATION_DATE,
        INVESTMENT_CHOICE
    )
    WITH (DATA_COMPRESSION = PAGE, FILLFACTOR = 100);
END;
GO

/* ------------------------------------------------------------------
   9. ExcludedPRAN - LEFT JOIN target in the universe view + the
   ufn_IsPranExcluded function. Currently keyed only on SrNo, so every
   universe evaluation scans the full table for every PRAN. Add unique
   indexes on Id and PRAN.
   ------------------------------------------------------------------ */

IF OBJECT_ID(N'dbo.ExcludedPRAN', N'U') IS NOT NULL
AND COL_LENGTH(N'dbo.ExcludedPRAN', N'Id') IS NOT NULL
AND NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.ExcludedPRAN')
      AND name = N'UX_ExcludedPRAN_Id'
)
BEGIN
    CREATE UNIQUE NONCLUSTERED INDEX UX_ExcludedPRAN_Id
    ON dbo.ExcludedPRAN (Id)
    WHERE Id IS NOT NULL;
END;
GO

IF OBJECT_ID(N'dbo.ExcludedPRAN', N'U') IS NOT NULL
AND COL_LENGTH(N'dbo.ExcludedPRAN', N'PRAN') IS NOT NULL
AND NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.ExcludedPRAN')
      AND name = N'UX_ExcludedPRAN_PRAN'
)
BEGIN
    /* PRAN is NOT NULL so this can be a plain unique index. */
    CREATE UNIQUE NONCLUSTERED INDEX UX_ExcludedPRAN_PRAN
    ON dbo.ExcludedPRAN (PRAN);
END;
GO

PRINT 'Patch 2 complete: T1 Non-Subscriber covering indexes (v2) + ExcludedPRAN unique indexes created.';
GO
