/*
  Manual diagnostic — SSMS, against your Protean SG database.

  If SELECT from dbo.vw_State_T1NonSubscriberUniverse fails with:
    Msg 8114 — Error converting data type varchar to numeric
  the view is hitting BAD SOURCE DATA (text in a column later treated as numeric),
  not “Excel export”. Do NOT rely on SELECT * from that view until data is fixed.

  This script avoids the full universe view and matches Patch 3 membership using
  PRAN_MASTER + vw_PRAN_CLASSIFICATION + ExcludedPRAN.

  Set @ImportId, then execute all sections.
*/

DECLARE @ImportId BIGINT = 0; /* <-- set this */

IF @ImportId <= 0
BEGIN
    RAISERROR('Set @ImportId to your ImportId.', 16, 1);
    RETURN;
END;

/* -------------------------------------------------------------------------
   Section 1 — Tier-1 NON_SUBSCRIBER universe rows (same filters as Patch 3 view),
   missing Tier-1 correspondence PIN ⇒ SID expression becomes NULL ⇒ snapshot INSERT fails.
-------------------------------------------------------------------------- */
PRINT '--- Section 1: NON_SUBSCRIBER (Patch 3 rules), Tier-1 corr PIN NULL ---';

SELECT
    t1.ImportId,
    t1.PRAN_BI,
    t1.PRAN,
    t1.SUBSCRIBER_CORR_PIN_CODE AS T1_SUBSCRIBER_CORR_PIN_CODE,
    t1.TIER1_STATUS,
    pc.PRAN_TYPE
FROM dbo.PRAN_MASTER AS t1
LEFT JOIN dbo.ExcludedPRAN AS e
    ON e.Id = t1.PRAN_BI
INNER JOIN dbo.vw_PRAN_CLASSIFICATION AS pc
    ON pc.ImportId = t1.ImportId
   AND pc.PRAN_BI = t1.PRAN_BI
   AND pc.PRAN_TYPE = N'NON_SUBSCRIBER'
WHERE t1.ImportId = @ImportId
  AND t1.PRAN_BI IS NOT NULL
  AND NULLIF(LTRIM(RTRIM(ISNULL(t1.TIER1_STATUS, ''))), '') IS NOT NULL
  AND e.Id IS NULL
  AND t1.SUBSCRIBER_CORR_PIN_CODE IS NULL;

/* -------------------------------------------------------------------------
   Section 2 — Tier-1 PIN present as text but not a clean numeric (can break CAST
   chains elsewhere). Uses TRY_CONVERT so it never throws.
-------------------------------------------------------------------------- */
PRINT '--- Section 2: Same universe; Tier-1 PIN non-empty but not convertible to BIGINT ---';

SELECT
    t1.ImportId,
    t1.PRAN_BI,
    t1.PRAN,
    t1.SUBSCRIBER_CORR_PIN_CODE AS T1_SUBSCRIBER_CORR_PIN_CODE,
    t1.TIER1_STATUS,
    pc.PRAN_TYPE
FROM dbo.PRAN_MASTER AS t1
LEFT JOIN dbo.ExcludedPRAN AS e
    ON e.Id = t1.PRAN_BI
INNER JOIN dbo.vw_PRAN_CLASSIFICATION AS pc
    ON pc.ImportId = t1.ImportId
   AND pc.PRAN_BI = t1.PRAN_BI
   AND pc.PRAN_TYPE = N'NON_SUBSCRIBER'
WHERE t1.ImportId = @ImportId
  AND t1.PRAN_BI IS NOT NULL
  AND NULLIF(LTRIM(RTRIM(ISNULL(t1.TIER1_STATUS, ''))), '') IS NOT NULL
  AND e.Id IS NULL
  AND t1.SUBSCRIBER_CORR_PIN_CODE IS NOT NULL
  AND TRY_CONVERT(
          BIGINT,
          REPLACE(LTRIM(RTRIM(CONVERT(NVARCHAR(50), t1.SUBSCRIBER_CORR_PIN_CODE))), N' ', N'')
      ) IS NULL;

/* -------------------------------------------------------------------------
   Section 3 — OPTIONAL: touch the universe view only if you need full columns.
   Expect Msg 8114 until offending PRAN row(s) are fixed (use Sections 1–2 first).
-------------------------------------------------------------------------- */
PRINT '--- Section 3 (optional): universe view WHERE SID IS NULL — may error if view has bad data ---';

BEGIN TRY
    IF COL_LENGTH('dbo.vw_State_T1NonSubscriberUniverse', 'SID') IS NOT NULL
        SELECT u.ImportId, u.PRAN_BI, u.PRAN, u.SID
        FROM dbo.vw_State_T1NonSubscriberUniverse AS u
        WHERE u.ImportId = @ImportId
          AND u.SID IS NULL;
    ELSE
        PRINT 'View has no SID column.';
END TRY
BEGIN CATCH
    PRINT CONCAT(
        'Section 3 failed: ',
        ERROR_MESSAGE(),
        ' (Line ',
        ERROR_LINE(),
        ') — skip Section 3; fix rows from Sections 1–2 / cleanse PRAN_MASTER.'
    );
END CATCH;
