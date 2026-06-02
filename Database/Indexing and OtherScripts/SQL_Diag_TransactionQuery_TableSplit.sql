/*
  Validate TransactionQuery table split for one PRAN (Tier-1 Subscriber).
  Run AFTER: fn_TransactionQueryPfmKey + BalanceFilter patches.

  Set @ImportId and @Pran, execute all sections.
*/
USE [NSDLProteanSG];
GO
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
CREATE OR ALTER FUNCTION dbo.fn_TransactionQueryPfmKey(@SchemeName nvarchar(500))
RETURNS nvarchar(300)
WITH RETURNS NULL ON NULL INPUT
AS
BEGIN
    DECLARE @s nvarchar(500) = UPPER(LTRIM(RTRIM(ISNULL(@SchemeName, N''))));
    IF @s = N'' RETURN N'';
    DECLARE @ac int = NULLIF(CHARINDEX(N' A/C ', @s), 0);
    IF @s LIKE N'NPS TRUST%' AND @ac > 0
        SET @s = LTRIM(SUBSTRING(@s, @ac + 5, 500));
    DECLARE @sch int = NULLIF(CHARINDEX(N' SCHEME ', @s), 0);
    IF @sch > 0 SET @s = LEFT(@s, @sch - 1);
    RETURN NULLIF(LTRIM(RTRIM(@s)), N'');
END;
GO

DECLARE @ImportId bigint = 0;  /* <-- your ImportId */
DECLARE @Pran bigint = 111004601512;  /* <-- test PRAN */

IF @ImportId <= 0
BEGIN
    RAISERROR('Set @ImportId.', 16, 1);
    RETURN;
END;

PRINT '--- 0) Raw UNIT_OPEN_BAL rows (must be 2+ for HDFC+AXIS split) ---';
SELECT
    u.Id AS SrcRowId,
    u.PRAN,
    u.FROM_DATE,
    dbo.fn_TransactionQueryPfmKey(u.SCHEME_NAME_1) AS Pfm1,
    u.SCHEME_UNITS_1,
    u.SCHEME_NAME_1
FROM dbo.UNIT_OPEN_BAL AS u WITH (NOLOCK)
WHERE u.ImportId = @ImportId
  AND u.PRAN = @Pran
  AND u.TIER_TYPE = N'T1'
ORDER BY u.Id;

PRINT '--- 1) Output from SP (what Crystal gets) ---';
CREATE TABLE #TQ
(
    S varchar(10), Id bigint, OBDate date, OBHeading nvarchar(200),
    Scheme nvarchar(500), Scheme1 nvarchar(500), Scheme2 nvarchar(500),
    T varchar(10), TId varchar(40), ST int, PRAN bigint
);

INSERT INTO #TQ (S, Id, OBDate, OBHeading, Scheme, Scheme1, Scheme2, T, TId, ST, PRAN)
EXEC dbo.SP_TRANSACTION_QUERY @ImportId = @ImportId, @Pran = @Pran;

SELECT
    PRAN,
    S,
    TId,
    ST,
    OBHeading,
    dbo.fn_TransactionQueryPfmKey(Scheme)  AS Pfm_A,
    dbo.fn_TransactionQueryPfmKey(Scheme1) AS Pfm_B,
    dbo.fn_TransactionQueryPfmKey(Scheme2) AS Pfm_C,
    Scheme,
    Scheme1,
    Scheme2
FROM #TQ
ORDER BY TRY_CAST(S AS int), OBDate, OBHeading;

PRINT '--- 2) Must pass: one S/TId per PFM table; TId = PRAN + T1 + table no ---';
SELECT
    PRAN,
    S,
    TId,
    COUNT(*) AS RowCnt,
    CASE
        WHEN TId = CAST(PRAN AS varchar(20)) + N'T1' + CAST(S AS varchar(10)) THEN N'OK'
        ELSE N'MISMATCH'
    END AS TIdCheck
FROM #TQ
GROUP BY PRAN, S, TId
ORDER BY TRY_CAST(S AS int);

PRINT '--- 3) Fail if same S has mixed PFM keys on opening/txn rows ---';
SELECT
    S,
    COUNT(DISTINCT COALESCE(
        dbo.fn_TransactionQueryPfmKey(Scheme),
        dbo.fn_TransactionQueryPfmKey(Scheme1),
        dbo.fn_TransactionQueryPfmKey(Scheme2))) AS DistinctPfmOnTable
FROM #TQ
GROUP BY S
HAVING COUNT(DISTINCT COALESCE(
    dbo.fn_TransactionQueryPfmKey(Scheme),
    dbo.fn_TransactionQueryPfmKey(Scheme1),
    dbo.fn_TransactionQueryPfmKey(Scheme2))) > 1;

DROP TABLE #TQ;
GO
