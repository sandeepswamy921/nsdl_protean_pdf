/*
Tier-2 State subscriber global sort: same row model as T1, separate partition in dbo.State_GlobalSortIndex
(TierNo = 2, Category = SUBSCRIBER).

Build: pincode, then PRAN — aligned with usp_BuildStateT1SubscriberSortIndex but sourced from
dbo.vw_State_T2SubscriberUniverse.

Requires: dbo.vw_State_T2SubscriberUniverse with columns at least:
  ImportId, PRAN, [Subscriber Correspondence PIN Code]  (match T1 universe naming for sort consistency)

Index recommendations (see footer). Existing IX_State_GlobalSortIndex_RowWindow / Lookup cover batch/count
queries on State_GlobalSortIndex once those indexes are deployed.
*/

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'dbo.usp_BuildStateT2SubscriberSortIndex', N'P') IS NULL
    EXEC(N'CREATE PROCEDURE dbo.usp_BuildStateT2SubscriberSortIndex @ImportId bigint AS BEGIN SET NOCOUNT ON; END');
GO

CREATE OR ALTER PROCEDURE dbo.usp_BuildStateT2SubscriberSortIndex
    @ImportId bigint
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF @ImportId <= 0
        THROW 50001, 'ImportId must be greater than zero.', 1;

    BEGIN TRAN;
    DELETE FROM dbo.State_GlobalSortIndex
    WHERE ImportId = @ImportId AND TierNo = 2 AND Category = 'SUBSCRIBER';

    INSERT INTO dbo.State_GlobalSortIndex
        (ImportId, TierNo, Category, RowNo, PRAN, RW, SID, CreatedAtUtc, RefreshedAtUtc)
    SELECT
        @ImportId,
        2,
        'SUBSCRIBER',
        ROW_NUMBER() OVER (ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(20)), u.PRAN),
        u.PRAN,
        ROW_NUMBER() OVER (ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(20)), u.PRAN),
        NULL,
        SYSUTCDATETIME(),
        SYSUTCDATETIME()
    FROM dbo.vw_State_T2SubscriberUniverse u
    WHERE u.ImportId = @ImportId;

    COMMIT;
END;
GO

IF OBJECT_ID(N'dbo.usp_GetStateT2SubscriberBatch', N'P') IS NULL
    EXEC(N'CREATE PROCEDURE dbo.usp_GetStateT2SubscriberBatch @ImportId bigint, @StartRow int, @BatchSize int AS BEGIN SET NOCOUNT ON; END');
GO

CREATE OR ALTER PROCEDURE dbo.usp_GetStateT2SubscriberBatch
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
      AND s.TierNo = 2
      AND s.Category = 'SUBSCRIBER'
      AND s.RowNo BETWEEN @StartRow AND @EndRow
    ORDER BY s.RowNo;
END;
GO

IF OBJECT_ID(N'dbo.usp_GetStateT2SubscriberCount', N'P') IS NULL
    EXEC(N'CREATE PROCEDURE dbo.usp_GetStateT2SubscriberCount @ImportId bigint AS BEGIN SET NOCOUNT ON; END');
GO

CREATE OR ALTER PROCEDURE dbo.usp_GetStateT2SubscriberCount
    @ImportId bigint
AS
BEGIN
    SET NOCOUNT ON;

    SELECT CAST(COUNT_BIG(1) AS INT) AS TotalRows
    FROM dbo.State_GlobalSortIndex s
    WHERE s.ImportId = @ImportId
      AND s.TierNo = 2
      AND s.Category = 'SUBSCRIBER';
END;
GO

/*
-- ---------------------------------------------------------------------------
-- Recommended indexes (skip any that already exist in your environment)
-- ---------------------------------------------------------------------------
--
-- 1) State_GlobalSortIndex — batch + count (Tier 2 subscriber)
--    Often already present from SQL_State_Performance_Indexes.sql:
--
--    CREATE NONCLUSTERED INDEX IX_State_GlobalSortIndex_RowWindow
--    ON dbo.State_GlobalSortIndex (ImportId, TierNo, Category, RowNo);
--
--    And/or from StateGlobalSortIndexSchemaService (lookup):
--
--    CREATE NONCLUSTERED INDEX IX_State_GlobalSortIndex_Lookup
--    ON dbo.State_GlobalSortIndex (ImportId, TierNo, Category)
--    INCLUDE (PRAN, RowNo, RW, SID, RefreshedAtUtc);
--
-- 2) vw_State_T2SubscriberUniverse — depends on your view definition. Typical pattern (mirroring T1):
--    - Supporting indexes on base table(s) on (ImportId) or (ImportId, PRAN) for joins/filters
--    - If the view sorts/outputs pincode from PRAN_MASTER (or similar), a narrow index on
--      (ImportId, PRAN) INCLUDE (SUBSCRIBER_CORR_PIN_CODE) or the column you map to
--      [Subscriber Correspondence PIN Code] can speed the build procedure’s source scan
--
-- Copy the same physical indexes you maintain for vw_State_T1SubscriberUniverse onto the T2 path if the
-- two views differ only by tier predicates.
-- ---------------------------------------------------------------------------
*/
