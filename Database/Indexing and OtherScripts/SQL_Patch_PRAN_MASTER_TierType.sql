/*
  PRAN_MASTER tier profiles (T1 + T2 rows per PRAN)
  Run on Protean DB after backup. Safe to re-run (idempotent schema steps).

  Import: place PRAN_MASTER.del under a Tier 1 / Tier 2 folder (or TIER1/TIER2 in path).
  TIER_TYPE is NOT in the .del file — app sets it from folder path at MERGE time.
  STG_PRAN_MASTER must NOT have TIER_TYPE (34 file columns only).
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

/* ======================== 1) Schema ======================== */
IF COL_LENGTH('dbo.PRAN_MASTER', 'TIER_TYPE') IS NULL
    ALTER TABLE dbo.PRAN_MASTER ADD TIER_TYPE varchar(2) NULL;
GO

/* Staging must match PRAN_MASTER.del (no TIER_TYPE column). */
IF COL_LENGTH('dbo.STG_PRAN_MASTER', 'TIER_TYPE') IS NOT NULL
    ALTER TABLE dbo.STG_PRAN_MASTER DROP COLUMN TIER_TYPE;
GO

IF COL_LENGTH('dbo.PRAN_MASTER', 'NORM_TIER_TYPE') IS NULL
BEGIN
    ALTER TABLE dbo.PRAN_MASTER
    ADD NORM_TIER_TYPE AS (CONVERT(varchar(8), UPPER(LTRIM(RTRIM(TIER_TYPE))))) PERSISTED;
END
GO

/* Legacy single-row imports → T1 profile (re-import T2 folder to add T2 row). */
UPDATE dbo.PRAN_MASTER
SET TIER_TYPE = N'T1'
WHERE NULLIF(LTRIM(RTRIM(ISNULL(TIER_TYPE, N''))), N'') IS NULL;
GO

IF EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.PRAN_MASTER')
      AND name = N'IX_PRAN_MASTER_ImportId_PRAN')
AND NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.PRAN_MASTER')
      AND name = N'UX_PRAN_MASTER_Import_Pran_Tier')
BEGIN
    /* Drop broad unique if it blocks two tier rows per PRAN */
    DROP INDEX IX_PRAN_MASTER_ImportId_PRAN ON dbo.PRAN_MASTER;
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.PRAN_MASTER')
      AND name = N'UX_PRAN_MASTER_Import_Pran_Tier')
BEGIN
    /* Filter on TIER_TYPE (base column); NORM_TIER_TYPE is computed and cannot be in the filter. */
    CREATE UNIQUE NONCLUSTERED INDEX UX_PRAN_MASTER_Import_Pran_Tier
        ON dbo.PRAN_MASTER (ImportId, PRAN_BI, TIER_TYPE)
        WHERE TIER_TYPE IN ('T1', 'T2');
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.PRAN_MASTER') AND name = N'IX_PRAN_MASTER_ImportId_PRAN')
BEGIN
    CREATE NONCLUSTERED INDEX IX_PRAN_MASTER_ImportId_PRAN
        ON dbo.PRAN_MASTER (ImportId, PRAN);
END
GO

/* ======================== 2) Tier office pivot (reports) ======================== */
CREATE OR ALTER VIEW dbo.vw_State_PranMaster_TierOfficePivot
AS
SELECT
    pm.ImportId,
    pm.PRAN_BI AS PRAN,
    MAX(CASE WHEN pm.NORM_TIER_TYPE = N'T1' THEN pm.GENERATION_DATE END)         AS T1_GENERATION_DATE,
    MAX(CASE WHEN pm.NORM_TIER_TYPE = N'T2' THEN pm.GENERATION_DATE END)         AS T2_GENERATION_DATE,
    MAX(CASE WHEN pm.NORM_TIER_TYPE = N'T1' THEN pm.INVESTMENT_CHOICE END)       AS T1_INVESTMENT_CHOICE,
    MAX(CASE WHEN pm.NORM_TIER_TYPE = N'T2' THEN pm.INVESTMENT_CHOICE END)       AS T2_INVESTMENT_CHOICE,
    MAX(CASE WHEN pm.NORM_TIER_TYPE = N'T1' THEN pm.DDO_REG_NO END)             AS T1_DDO_REG_NO,
    MAX(CASE WHEN pm.NORM_TIER_TYPE = N'T2' THEN pm.DDO_REG_NO END)             AS T2_DDO_REG_NO,
    MAX(CASE WHEN pm.NORM_TIER_TYPE = N'T1' THEN pm.DDO_OFFICE_NAME END)         AS T1_DDO_OFFICE_NAME,
    MAX(CASE WHEN pm.NORM_TIER_TYPE = N'T2' THEN pm.DDO_OFFICE_NAME END)         AS T2_DDO_OFFICE_NAME,
    MAX(CASE WHEN pm.NORM_TIER_TYPE = N'T1' THEN pm.PAO_REG_NO END)              AS T1_PAO_REG_NO,
    MAX(CASE WHEN pm.NORM_TIER_TYPE = N'T2' THEN pm.PAO_REG_NO END)              AS T2_PAO_REG_NO,
    MAX(CASE WHEN pm.NORM_TIER_TYPE = N'T1' THEN pm.PAO_NAME END)                AS T1_PAO_NAME,
    MAX(CASE WHEN pm.NORM_TIER_TYPE = N'T2' THEN pm.PAO_NAME END)                AS T2_PAO_NAME,
    MAX(CASE WHEN pm.NORM_TIER_TYPE = N'T1' THEN pm.IFA_STATUS END)               AS T1_IFA_STATUS,
    MAX(CASE WHEN pm.NORM_TIER_TYPE = N'T2' THEN pm.IFA_STATUS END)              AS T2_IFA_STATUS,
    MAX(CASE WHEN pm.NORM_TIER_TYPE = N'T1' THEN pm.PAO_GOV_TYPE END)            AS T1_PAO_GOV_TYPE,
    MAX(CASE WHEN pm.NORM_TIER_TYPE = N'T2' THEN pm.PAO_GOV_TYPE END)           AS T2_PAO_GOV_TYPE,
    MAX(CASE WHEN pm.NORM_TIER_TYPE = N'T1' THEN pm.PAO_TYPE END)                AS T1_PAO_TYPE,
    MAX(CASE WHEN pm.NORM_TIER_TYPE = N'T2' THEN pm.PAO_TYPE END)                AS T2_PAO_TYPE,
    MAX(CASE WHEN pm.NORM_TIER_TYPE = N'T1' THEN pm.TIER1_VIRTUAL_ACCOUNT_STATUS END) AS T1_TIER1_VIRTUAL_ACCOUNT_STATUS,
    MAX(CASE WHEN pm.NORM_TIER_TYPE = N'T2' THEN pm.TIER2_VIRTUAL_ACCOUNT_STATUS END) AS T2_TIER2_VIRTUAL_ACCOUNT_STATUS
FROM dbo.PRAN_MASTER pm
WHERE pm.PRAN_BI IS NOT NULL
GROUP BY pm.ImportId, pm.PRAN_BI;
GO

/* ======================== 3) Classification (one row per PRAN) ======================== */
CREATE OR ALTER VIEW dbo.vw_PRAN_CLASSIFICATION
AS
SELECT
    k.ImportId,
    k.PRAN_BI AS PRAN,
    k.PRAN_BI,
    CASE
        WHEN EXISTS (
            SELECT 1 FROM dbo.CHANGE_SUBSCRIBER_DTLS cs
            WHERE cs.ImportId = k.ImportId AND cs.PRAN_BI = k.PRAN_BI
              AND cs.NORM_CHANGE_TYPE = N'SUBSCRIBER SHIFT')
        THEN N'SUBSCRIBER'
        WHEN EXISTS (
            SELECT 1 FROM dbo.CHANGE_SUBSCRIBER_DTLS cs
            WHERE cs.ImportId = k.ImportId AND cs.PRAN_BI = k.PRAN_BI
              AND cs.NORM_CHANGE_TYPE = N'CHANGE IN SCHEME PREFERENCE')
        THEN N'SCHEME'
        ELSE N'NON_SUBSCRIBER'
    END AS PRAN_TYPE
FROM (
    SELECT DISTINCT ImportId, PRAN_BI
    FROM dbo.PRAN_MASTER
    WHERE PRAN_BI IS NOT NULL
) k
WHERE NOT (
    EXISTS (
        SELECT 1 FROM dbo.PRAN_MASTER t1
        WHERE t1.ImportId = k.ImportId AND t1.PRAN_BI = k.PRAN_BI
          AND t1.NORM_TIER_TYPE = N'T1'
          AND UPPER(LTRIM(RTRIM(ISNULL(t1.TIER1_STATUS, N'')))) = N'ACTIVE')
    AND EXISTS (
        SELECT 1 FROM dbo.PRAN_MASTER t2
        WHERE t2.ImportId = k.ImportId AND t2.PRAN_BI = k.PRAN_BI
          AND t2.NORM_TIER_TYPE = N'T2'
          AND UPPER(LTRIM(RTRIM(ISNULL(t2.TIER2_STATUS, N'')))) = N'ACTIVE')
);
GO

CREATE OR ALTER VIEW dbo.vw_PRAN_CLASSIFICATION_T2
AS
SELECT
    m.ImportId,
    TRY_CAST(m.PRAN AS bigint) AS PRAN,
    UPPER(LTRIM(RTRIM(ISNULL(p1.TIER1_STATUS, m.TIER1_STATUS)))) AS T1_STATUS,
    UPPER(LTRIM(RTRIM(ISNULL(m.TIER2_STATUS, N'')))) AS T2_STATUS,
    CASE WHEN UPPER(LTRIM(RTRIM(ISNULL(p1.TIER1_STATUS, m.TIER1_STATUS)))) = N'ACTIVE' THEN 1 ELSE 0 END AS HasT1,
    CASE
        WHEN EXISTS (
            SELECT 1 FROM dbo.CHANGE_SUBSCRIBER_DTLS cs
            WHERE TRY_CAST(cs.PRAN AS bigint) = TRY_CAST(m.PRAN AS bigint)
              AND cs.ImportId = m.ImportId
              AND UPPER(LTRIM(RTRIM(cs.CHANGE_TYPE_DES))) IN (N'SUBSCRIBER SHIFT', N'SUBSCRIBER SHIFTING', N'INTER SECTOR SHIFTING'))
        THEN N'SUBSCRIBER'
        WHEN EXISTS (
            SELECT 1 FROM dbo.CHANGE_SUBSCRIBER_DTLS cs
            WHERE TRY_CAST(cs.PRAN AS bigint) = TRY_CAST(m.PRAN AS bigint)
              AND cs.ImportId = m.ImportId
              AND cs.NORM_CHANGE_TYPE = N'CHANGE IN SCHEME PREFERENCE')
        THEN N'SCHEME'
        ELSE N'NON_SUBSCRIBER'
    END AS PRAN_TYPE
FROM dbo.PRAN_MASTER m
LEFT JOIN dbo.PRAN_MASTER p1
    ON p1.ImportId = m.ImportId
   AND p1.PRAN_BI = m.PRAN_BI
   AND p1.NORM_TIER_TYPE = N'T1'
WHERE TRY_CAST(m.PRAN AS bigint) IS NOT NULL
  AND m.NORM_TIER_TYPE = N'T2'
  AND UPPER(LTRIM(RTRIM(ISNULL(m.TIER2_STATUS, N'')))) = N'ACTIVE';
GO

/* ======================== 4) Universe functions ======================== */
CREATE OR ALTER FUNCTION dbo.ufn_StateT1SubscriberUniverse (@ImportId bigint)
RETURNS TABLE
AS
RETURN
WITH T1Master AS (
    SELECT ImportId, TRY_CAST(PRAN AS bigint) AS PRAN
    FROM dbo.PRAN_MASTER
    WHERE ImportId = @ImportId AND TRY_CAST(PRAN AS bigint) IS NOT NULL
      AND NORM_TIER_TYPE = N'T1'
      AND NULLIF(LTRIM(RTRIM(ISNULL(TIER1_STATUS, N''))), N'') IS NOT NULL
),
T2Master AS (
    SELECT DISTINCT ImportId, TRY_CAST(PRAN AS bigint) AS PRAN
    FROM dbo.PRAN_MASTER
    WHERE ImportId = @ImportId AND TRY_CAST(PRAN AS bigint) IS NOT NULL
      AND NORM_TIER_TYPE = N'T2'
      AND NULLIF(LTRIM(RTRIM(ISNULL(TIER2_STATUS, N''))), N'') IS NOT NULL
),
ShiftedSubscriber AS (
    SELECT DISTINCT ImportId, TRY_CAST(PRAN AS bigint) AS PRAN
    FROM dbo.CHANGE_SUBSCRIBER_DTLS
    WHERE ImportId = @ImportId AND TRY_CAST(PRAN AS bigint) IS NOT NULL
      AND UPPER(LTRIM(RTRIM(ISNULL(TIER_TYPE_FLAG, N'')))) = N'T1'
      AND UPPER(LTRIM(RTRIM(ISNULL(CHANGE_TYPE_DES, N'')))) IN
          (N'INTER SECTOR SHIFTING', N'SUBSCRIBER SHIFTING', N'SUBSCRIBER SHIFT')
),
PositiveXirr AS (
    SELECT DISTINCT ImportId, TRY_CAST(PRAN AS bigint) AS PRAN
    FROM dbo.TOTAL_INV_DTLS_BLOCK2
    WHERE ImportId = @ImportId AND TRY_CAST(PRAN AS bigint) IS NOT NULL
      AND UPPER(LTRIM(RTRIM(ISNULL(TIER_TYPE, N'')))) = N'T1'
      AND TRY_CONVERT(decimal(18, 6), REPLACE(RETURN_ON_INVESTMENT_XIRR, ',', '')) > 0
    UNION
    SELECT DISTINCT ImportId, TRY_CAST(PRAN AS bigint) AS PRAN
    FROM dbo.LEGACY_TOT_INST_DTLS_BLK2
    WHERE ImportId = @ImportId AND TRY_CAST(PRAN AS bigint) IS NOT NULL
      AND TRY_CONVERT(decimal(18, 6), REPLACE(RETURN_ON_INVESTMENT_XIRR, ',', '')) > 0
)
SELECT m.ImportId, m.PRAN, ROW_NUMBER() OVER (ORDER BY m.PRAN) AS RowNo
FROM T1Master m
INNER JOIN ShiftedSubscriber s ON s.ImportId = m.ImportId AND s.PRAN = m.PRAN
INNER JOIN PositiveXirr x ON x.ImportId = m.ImportId AND x.PRAN = m.PRAN
LEFT JOIN T2Master t2 ON t2.ImportId = m.ImportId AND t2.PRAN = m.PRAN
LEFT JOIN dbo.ExcludedPRAN e ON e.Id = m.PRAN
WHERE e.Id IS NULL AND t2.PRAN IS NULL;
GO

CREATE OR ALTER FUNCTION dbo.ufn_StateT2SubscriberUniverse (@ImportId bigint)
RETURNS TABLE
AS
RETURN
WITH T1Master AS (
    SELECT ImportId, TRY_CAST(PRAN AS bigint) AS PRAN
    FROM dbo.PRAN_MASTER
    WHERE ImportId = @ImportId AND TRY_CAST(PRAN AS bigint) IS NOT NULL
      AND NORM_TIER_TYPE = N'T1'
      AND NULLIF(LTRIM(RTRIM(ISNULL(TIER1_STATUS, N''))), N'') IS NOT NULL
),
T2Master AS (
    SELECT DISTINCT ImportId, TRY_CAST(PRAN AS bigint) AS PRAN
    FROM dbo.PRAN_MASTER
    WHERE ImportId = @ImportId AND TRY_CAST(PRAN AS bigint) IS NOT NULL
      AND NORM_TIER_TYPE = N'T2'
      AND NULLIF(LTRIM(RTRIM(ISNULL(TIER2_STATUS, N''))), N'') IS NOT NULL
),
ShiftedSubscriber AS (
    SELECT DISTINCT ImportId, TRY_CAST(PRAN AS bigint) AS PRAN
    FROM dbo.CHANGE_SUBSCRIBER_DTLS
    WHERE ImportId = @ImportId AND TRY_CAST(PRAN AS bigint) IS NOT NULL
      AND UPPER(LTRIM(RTRIM(ISNULL(TIER_TYPE_FLAG, N'')))) = N'T2'
      AND UPPER(LTRIM(RTRIM(ISNULL(CHANGE_TYPE_DES, N'')))) IN
          (N'INTER SECTOR SHIFTING', N'SUBSCRIBER SHIFTING', N'SUBSCRIBER SHIFT')
),
PositiveXirr AS (
    SELECT DISTINCT ImportId, TRY_CAST(PRAN AS bigint) AS PRAN
    FROM dbo.TOTAL_INV_DTLS_BLOCK2
    WHERE ImportId = @ImportId AND TRY_CAST(PRAN AS bigint) IS NOT NULL
      AND UPPER(LTRIM(RTRIM(ISNULL(TIER_TYPE, N'')))) = N'T2'
      AND TRY_CONVERT(decimal(18, 6), REPLACE(RETURN_ON_INVESTMENT_XIRR, ',', '')) > 0
    UNION
    SELECT DISTINCT ImportId, TRY_CAST(PRAN AS bigint) AS PRAN
    FROM dbo.LEGACY_TOT_INST_DTLS_BLK2
    WHERE ImportId = @ImportId AND TRY_CAST(PRAN AS bigint) IS NOT NULL
      AND TRY_CONVERT(decimal(18, 6), REPLACE(RETURN_ON_INVESTMENT_XIRR, ',', '')) > 0
)
SELECT m.ImportId, m.PRAN, ROW_NUMBER() OVER (ORDER BY m.PRAN) AS RowNo
FROM T2Master m
INNER JOIN ShiftedSubscriber s ON s.ImportId = m.ImportId AND s.PRAN = m.PRAN
INNER JOIN PositiveXirr x ON x.ImportId = m.ImportId AND x.PRAN = m.PRAN
LEFT JOIN T1Master t1 ON t1.ImportId = m.ImportId AND t1.PRAN = m.PRAN
LEFT JOIN dbo.ExcludedPRAN e ON e.Id = m.PRAN
WHERE e.Id IS NULL AND t1.PRAN IS NULL;
GO

PRINT N'PRAN_MASTER tier patch: schema + pivot + classification + universe functions applied.';
PRINT N'After this patch, run SQL_Patch_SP_T2_NON_SUBSCRIBER_REPORT_RowWindow.sql so Crystal T1/T2 blocks use T1_* / T2_* office columns.';
PRINT N'Universe view tier-office columns are in NSDLProteanSG.sql — redeploy on existing DBs if not using full script refresh.';
GO
