/*
SQL_Patch_T1NonSub_Speed_09_SatelliteSnapshots.sql

Tier-1 Non-Subscriber speed pack - Phase 2, step 3 of 4.

PREREQUISITES (in order):
  - SQL_Patch_T1NonSub_Speed_01_ComputedColumns.sql
  - SQL_Patch_T1NonSub_Speed_02_Indexes.sql
  - SQL_Patch_T1NonSub_Speed_03_Views.sql
  - SQL_Patch_T1NonSub_Speed_04_Satellites.sql
  - SQL_Patch_T1NonSub_Speed_05_Snapshot.sql
  - SQL_Patch_T1NonSub_Speed_07_NormalizedViews.sql
  - SQL_Patch_T1NonSub_Speed_08_MoreIndexes.sql

Adds 3 per-import satellite snapshots + 3 idempotent refresh procs, and
rewrites the row-window branch of 6 satellite SPs to read from those
snapshots (with a view fallback for exact parity).

Tables:
  - dbo.State_T1NonSub_SchemeSnapshot       (FIRST/SECOND/THIRD/FORTH_SCHEME_NON)
  - dbo.State_T1NonSub_NomineeSnapshot      (SP_NOMINEE_QUERY_NON)
  - dbo.State_T1NonSub_StatementFySnapshot  (SP_STATEMENT_DATE_NON, pre-aggregated)

Refresh procs (called from C#'s StateTier1GlobalSortHelper):
  - dbo.usp_RefreshStateT1NonSubSchemeSnapshot       @ImportId
  - dbo.usp_RefreshStateT1NonSubNomineeSnapshot      @ImportId
  - dbo.usp_RefreshStateT1NonSubStatementFySnapshot  @ImportId

Each refresh proc is no-op when the snapshot row count for the import already
matches the source view's row count (cheap fast path). Same pattern as
SQL_Patch_T1NonSub_Speed_05_Snapshot.sql.

SPs rewritten - row-window branch only; non-row-window branches preserved
verbatim from Patch 4:
  1. SP_FIRST_SCHEME_NON      (ROW_NO = 1)
  2. SP_SECOND_SCHEME_NON     (ROW_NO = 2)
  3. SP_THIRD_SCHEME_NON      (ROW_NO = 3)
  4. SP_FORTH_SCHEME_NON      (ROW_NO = 4)
  5. SP_NOMINEE_QUERY_NON
  6. SP_STATEMENT_DATE_NON

Each row-window branch uses:
    IF EXISTS (snapshot row for @ImportId)
        -> read from snapshot (single seek path)
    ELSE
        -> read from the underlying normalized view (Patch 7 path)

So if the C# helper forgets to call refresh, results stay correct - just
slower.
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

/* ===========================================================================
   1. dbo.State_T1NonSub_SchemeSnapshot
   ===========================================================================
   Mirrors the row shape of dbo.vw_State_SchemeSummary_Normalized after the
   final rn=1 dedup. The snapshot is filtered to DATA_TIER = N'T1' only -
   the satellite SPs only ever consume the T1 rows.
   --------------------------------------------------------------------------- */

IF OBJECT_ID(N'dbo.State_T1NonSub_SchemeSnapshot', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.State_T1NonSub_SchemeSnapshot
    (
        ImportId             bigint           NOT NULL,
        PRAN_BI              bigint           NOT NULL,
        DATA_TIER            varchar(8)       NOT NULL,
        STATEMENT_TO_DATE    date             NULL,
        SCHEME_NAME          varchar(120)     NOT NULL,
        TOTAL_CONTRIBUTION   decimal(22, 2)   NULL,
        TOTAL_UNITS          decimal(20, 4)   NULL,
        LATEST_NAV           decimal(18, 4)   NULL,
        NAV_DATE             date             NULL,
        VALUE_AT_NAV         decimal(22, 2)   NULL,
        UNREALIZED_GAIN_LOSS decimal(22, 2)   NULL,
        ALLOCATION           decimal(20, 4)   NULL,
        SCHEME_NO            varchar(75)      NULL,
        SCHEME_COUNT         int              NULL,
        SCHEME_SOURCE        varchar(7)       NOT NULL,
        ROW_NO               int              NULL,
        rn                   bigint           NULL,
        CONSTRAINT PK_State_T1NonSub_SchemeSnapshot
            PRIMARY KEY CLUSTERED (ImportId, PRAN_BI, DATA_TIER, SCHEME_NAME)
            WITH (DATA_COMPRESSION = PAGE, FILLFACTOR = 100)
    ) ON [PRIMARY];
END;
GO

/* Secondary covering index so SP_*_SCHEME_NON can seek
   (ImportId, ROW_NO, PRAN_BI) directly without using the clustered key.
   The view's output is small (<= O(PRANs * schemes)), so the include list
   is cheap to maintain. */
IF OBJECT_ID(N'dbo.State_T1NonSub_SchemeSnapshot', N'U') IS NOT NULL
AND NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.State_T1NonSub_SchemeSnapshot')
      AND name = N'IX_State_T1NonSub_SchemeSnapshot_RowNo'
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_State_T1NonSub_SchemeSnapshot_RowNo
    ON dbo.State_T1NonSub_SchemeSnapshot (ImportId, ROW_NO, PRAN_BI)
    INCLUDE
    (
        DATA_TIER,
        STATEMENT_TO_DATE,
        SCHEME_NAME,
        TOTAL_CONTRIBUTION,
        TOTAL_UNITS,
        LATEST_NAV,
        NAV_DATE,
        VALUE_AT_NAV,
        UNREALIZED_GAIN_LOSS,
        ALLOCATION,
        SCHEME_NO,
        SCHEME_COUNT,
        SCHEME_SOURCE,
        rn
    )
    WITH (DATA_COMPRESSION = PAGE, FILLFACTOR = 100);
END;
GO

/* ===========================================================================
   2. dbo.State_T1NonSub_NomineeSnapshot
   --------------------------------------------------------------------------- */

IF OBJECT_ID(N'dbo.State_T1NonSub_NomineeSnapshot', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.State_T1NonSub_NomineeSnapshot
    (
        ImportId            bigint          NOT NULL,
        PRAN_BI             bigint          NOT NULL,
        NOMINEE_ROW         int             NOT NULL,
        DATA_TIER           varchar(8)      NOT NULL,
        NOMINEE_NAME        varchar(175)    NULL,
        NOMINEE_PERCENTAGE  decimal(9, 2)   NULL,
        CONSTRAINT PK_State_T1NonSub_NomineeSnapshot
            PRIMARY KEY CLUSTERED (ImportId, PRAN_BI, NOMINEE_ROW)
            WITH (DATA_COMPRESSION = PAGE, FILLFACTOR = 100)
    ) ON [PRIMARY];
END;
GO

/* ===========================================================================
   3. dbo.State_T1NonSub_StatementFySnapshot
   ---------------------------------------------------------------------------
   Pre-aggregates MIN(TXN_DATE) / MAX(TXN_DATE) per (ImportId, PRAN_BI) for
   DATA_TIER = N'T1'. SP_STATEMENT_DATE_NON computes FYStart/FYEnd from these.
   --------------------------------------------------------------------------- */

IF OBJECT_ID(N'dbo.State_T1NonSub_StatementFySnapshot', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.State_T1NonSub_StatementFySnapshot
    (
        ImportId      bigint        NOT NULL,
        PRAN_BI       bigint        NOT NULL,
        DATA_TIER     varchar(8)    NOT NULL,
        MIN_TXN_DATE  date          NULL,
        MAX_TXN_DATE  date          NULL,
        CONSTRAINT PK_State_T1NonSub_StatementFySnapshot
            PRIMARY KEY CLUSTERED (ImportId, PRAN_BI)
            WITH (DATA_COMPRESSION = PAGE, FILLFACTOR = 100)
    ) ON [PRIMARY];
END;
GO

/* ===========================================================================
   4. usp_RefreshStateT1NonSubSchemeSnapshot
   --------------------------------------------------------------------------- */
CREATE OR ALTER PROCEDURE dbo.usp_RefreshStateT1NonSubSchemeSnapshot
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
        FROM dbo.State_T1NonSub_SchemeSnapshot
        WHERE ImportId = @ImportId
    );

    DECLARE @expected bigint =
    (
        SELECT COUNT_BIG(1)
        FROM dbo.vw_State_SchemeSummary_Normalized
        WHERE ImportId = @ImportId
          AND DATA_TIER = N'T1'
    );

    IF @existing = @expected AND @expected > 0
        RETURN;

    BEGIN TRAN;

        DELETE FROM dbo.State_T1NonSub_SchemeSnapshot
        WHERE ImportId = @ImportId;

        INSERT INTO dbo.State_T1NonSub_SchemeSnapshot
        (
            ImportId,
            PRAN_BI,
            DATA_TIER,
            STATEMENT_TO_DATE,
            SCHEME_NAME,
            TOTAL_CONTRIBUTION,
            TOTAL_UNITS,
            LATEST_NAV,
            NAV_DATE,
            VALUE_AT_NAV,
            UNREALIZED_GAIN_LOSS,
            ALLOCATION,
            SCHEME_NO,
            SCHEME_COUNT,
            SCHEME_SOURCE,
            ROW_NO,
            rn
        )
        SELECT
            v.ImportId,
            v.PRAN,
            CAST(v.DATA_TIER AS varchar(8)),
            v.STATEMENT_TO_DATE,
            CAST(v.SCHEME_NAME AS varchar(120)),
            v.TOTAL_CONTRIBUTION,
            v.TOTAL_UNITS,
            v.LATEST_NAV,
            v.NAV_DATE,
            v.VALUE_AT_NAV,
            v.UNREALIZED_GAIN_LOSS,
            v.ALLOCATION,
            v.SCHEME_NO,
            v.SCHEME_COUNT,
            CAST(v.SCHEME_SOURCE AS varchar(7)),
            v.ROW_NO,
            v.rn
        FROM dbo.vw_State_SchemeSummary_Normalized AS v
        WHERE v.ImportId = @ImportId
          AND v.DATA_TIER = N'T1';

    COMMIT;
END;
GO

/* ===========================================================================
   5. usp_RefreshStateT1NonSubNomineeSnapshot
   --------------------------------------------------------------------------- */
CREATE OR ALTER PROCEDURE dbo.usp_RefreshStateT1NonSubNomineeSnapshot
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
        FROM dbo.State_T1NonSub_NomineeSnapshot
        WHERE ImportId = @ImportId
    );

    DECLARE @expected bigint =
    (
        SELECT COUNT_BIG(1)
        FROM dbo.vw_State_Nominee_Normalized
        WHERE ImportId = @ImportId
          AND DATA_TIER = N'T1'
    );

    IF @existing = @expected AND @expected > 0
        RETURN;

    BEGIN TRAN;

        DELETE FROM dbo.State_T1NonSub_NomineeSnapshot
        WHERE ImportId = @ImportId;

        INSERT INTO dbo.State_T1NonSub_NomineeSnapshot
        (
            ImportId,
            PRAN_BI,
            NOMINEE_ROW,
            DATA_TIER,
            NOMINEE_NAME,
            NOMINEE_PERCENTAGE
        )
        SELECT
            v.ImportId,
            v.PRAN,
            v.NOMINEE_ROW,
            CAST(v.DATA_TIER AS varchar(8)),
            CAST(v.NOMINEE_NAME AS varchar(175)),
            v.NOMINEE_PERCENTAGE
        FROM dbo.vw_State_Nominee_Normalized AS v
        WHERE v.ImportId = @ImportId
          AND v.DATA_TIER = N'T1';

    COMMIT;
END;
GO

/* ===========================================================================
   6. usp_RefreshStateT1NonSubStatementFySnapshot
   --------------------------------------------------------------------------- */
CREATE OR ALTER PROCEDURE dbo.usp_RefreshStateT1NonSubStatementFySnapshot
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
        FROM dbo.State_T1NonSub_StatementFySnapshot
        WHERE ImportId = @ImportId
    );

    DECLARE @expected bigint =
    (
        SELECT COUNT_BIG(1)
        FROM
        (
            SELECT t.PRAN
            FROM dbo.vw_State_Transaction_Normalized AS t
            WHERE t.ImportId = @ImportId
              AND t.DATA_TIER = N'T1'
            GROUP BY t.PRAN
        ) g
    );

    IF @existing = @expected AND @expected > 0
        RETURN;

    BEGIN TRAN;

        DELETE FROM dbo.State_T1NonSub_StatementFySnapshot
        WHERE ImportId = @ImportId;

        INSERT INTO dbo.State_T1NonSub_StatementFySnapshot
        (
            ImportId,
            PRAN_BI,
            DATA_TIER,
            MIN_TXN_DATE,
            MAX_TXN_DATE
        )
        SELECT
            @ImportId        AS ImportId,
            t.PRAN           AS PRAN_BI,
            N'T1'            AS DATA_TIER,
            MIN(t.TXN_DATE)  AS MIN_TXN_DATE,
            MAX(t.TXN_DATE)  AS MAX_TXN_DATE
        FROM dbo.vw_State_Transaction_Normalized AS t
        WHERE t.ImportId = @ImportId
          AND t.DATA_TIER = N'T1'
        GROUP BY t.PRAN;

    COMMIT;
END;
GO

/* ===========================================================================
   7. SP_FIRST_SCHEME_NON  (ROW_NO = 1)
   --------------------------------------------------------------------------- */
CREATE OR ALTER PROCEDURE dbo.SP_FIRST_SCHEME_NON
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
            FROM dbo.State_T1NonSub_SchemeSnapshot
            WHERE ImportId = @ImportId
        )
        BEGIN
            SELECT
                s.ImportId,
                s.PRAN_BI AS PRAN,
                s.DATA_TIER,
                s.STATEMENT_TO_DATE,
                s.SCHEME_NAME,
                s.TOTAL_CONTRIBUTION,
                s.TOTAL_UNITS,
                s.LATEST_NAV,
                s.NAV_DATE,
                s.VALUE_AT_NAV,
                s.UNREALIZED_GAIN_LOSS,
                s.ALLOCATION,
                s.SCHEME_NO,
                s.SCHEME_COUNT,
                s.SCHEME_SOURCE,
                s.ROW_NO,
                s.rn
            FROM dbo.State_T1NonSub_SchemeSnapshot AS s
            INNER JOIN dbo.State_GlobalSortIndex AS gsi
                ON gsi.ImportId = s.ImportId
               AND gsi.PRAN     = s.PRAN_BI
               AND gsi.TierNo   = 1
               AND gsi.Category = N'NON_SUBSCRIBER'
            WHERE s.ImportId = @ImportId
              AND s.ROW_NO = 1
              AND gsi.RowNo BETWEEN @StartRow AND @EndRow
            ORDER BY s.PRAN_BI;
            RETURN;
        END;

        /* Fallback: snapshot empty -> normalized view path (Patch 4). */
        SELECT s.*
        FROM dbo.vw_State_SchemeSummary_Normalized AS s
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN     = s.PRAN
           AND gsi.TierNo   = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
        INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
            ON u.ImportId = s.ImportId
           AND u.PRAN_BI  = s.PRAN
        WHERE s.ImportId = @ImportId
          AND s.DATA_TIER = N'T1'
          AND s.ROW_NO = 1
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY s.PRAN;
        RETURN;
    END;

    /* Non-row-window branch preserved verbatim from Patch 4. */
    SELECT *
    FROM dbo.vw_State_SchemeSummary_Normalized AS s
    WHERE s.ImportId = @ImportId
      AND s.DATA_TIER = N'T1'
      AND s.ROW_NO = 1
      AND EXISTS
      (
          SELECT 1
          FROM dbo.vw_State_T1NonSubscriberUniverse AS u
          WHERE u.ImportId = s.ImportId
            AND u.PRAN = s.PRAN
      )
      AND (@Pran IS NULL OR s.PRAN = @Pran)
      AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR s.PRAN <= @EndPran)
    ORDER BY s.PRAN;
END;
GO

/* ===========================================================================
   8. SP_SECOND_SCHEME_NON  (ROW_NO = 2)
   --------------------------------------------------------------------------- */
CREATE OR ALTER PROCEDURE dbo.SP_SECOND_SCHEME_NON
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
            FROM dbo.State_T1NonSub_SchemeSnapshot
            WHERE ImportId = @ImportId
        )
        BEGIN
            SELECT
                s.ImportId,
                s.PRAN_BI AS PRAN,
                s.DATA_TIER,
                s.STATEMENT_TO_DATE,
                s.SCHEME_NAME,
                s.TOTAL_CONTRIBUTION,
                s.TOTAL_UNITS,
                s.LATEST_NAV,
                s.NAV_DATE,
                s.VALUE_AT_NAV,
                s.UNREALIZED_GAIN_LOSS,
                s.ALLOCATION,
                s.SCHEME_NO,
                s.SCHEME_COUNT,
                s.SCHEME_SOURCE,
                s.ROW_NO,
                s.rn
            FROM dbo.State_T1NonSub_SchemeSnapshot AS s
            INNER JOIN dbo.State_GlobalSortIndex AS gsi
                ON gsi.ImportId = s.ImportId
               AND gsi.PRAN     = s.PRAN_BI
               AND gsi.TierNo   = 1
               AND gsi.Category = N'NON_SUBSCRIBER'
            WHERE s.ImportId = @ImportId
              AND s.ROW_NO = 2
              AND gsi.RowNo BETWEEN @StartRow AND @EndRow
            ORDER BY s.PRAN_BI;
            RETURN;
        END;

        SELECT s.*
        FROM dbo.vw_State_SchemeSummary_Normalized AS s
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN     = s.PRAN
           AND gsi.TierNo   = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
        INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
            ON u.ImportId = s.ImportId
           AND u.PRAN_BI  = s.PRAN
        WHERE s.ImportId = @ImportId
          AND s.DATA_TIER = N'T1'
          AND s.ROW_NO = 2
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY s.PRAN;
        RETURN;
    END;

    SELECT *
    FROM dbo.vw_State_SchemeSummary_Normalized AS s
    WHERE s.ImportId = @ImportId
      AND s.DATA_TIER = N'T1'
      AND s.ROW_NO = 2
      AND EXISTS
      (
          SELECT 1
          FROM dbo.vw_State_T1NonSubscriberUniverse AS u
          WHERE u.ImportId = s.ImportId
            AND u.PRAN = s.PRAN
      )
      AND (@Pran IS NULL OR s.PRAN = @Pran)
      AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR s.PRAN <= @EndPran)
    ORDER BY s.PRAN;
END;
GO

/* ===========================================================================
   9. SP_THIRD_SCHEME_NON  (ROW_NO = 3)
   --------------------------------------------------------------------------- */
CREATE OR ALTER PROCEDURE dbo.SP_THIRD_SCHEME_NON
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
            FROM dbo.State_T1NonSub_SchemeSnapshot
            WHERE ImportId = @ImportId
        )
        BEGIN
            SELECT
                s.ImportId,
                s.PRAN_BI AS PRAN,
                s.DATA_TIER,
                s.STATEMENT_TO_DATE,
                s.SCHEME_NAME,
                s.TOTAL_CONTRIBUTION,
                s.TOTAL_UNITS,
                s.LATEST_NAV,
                s.NAV_DATE,
                s.VALUE_AT_NAV,
                s.UNREALIZED_GAIN_LOSS,
                s.ALLOCATION,
                s.SCHEME_NO,
                s.SCHEME_COUNT,
                s.SCHEME_SOURCE,
                s.ROW_NO,
                s.rn
            FROM dbo.State_T1NonSub_SchemeSnapshot AS s
            INNER JOIN dbo.State_GlobalSortIndex AS gsi
                ON gsi.ImportId = s.ImportId
               AND gsi.PRAN     = s.PRAN_BI
               AND gsi.TierNo   = 1
               AND gsi.Category = N'NON_SUBSCRIBER'
            WHERE s.ImportId = @ImportId
              AND s.ROW_NO = 3
              AND gsi.RowNo BETWEEN @StartRow AND @EndRow
            ORDER BY s.PRAN_BI;
            RETURN;
        END;

        SELECT s.*
        FROM dbo.vw_State_SchemeSummary_Normalized AS s
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN     = s.PRAN
           AND gsi.TierNo   = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
        INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
            ON u.ImportId = s.ImportId
           AND u.PRAN_BI  = s.PRAN
        WHERE s.ImportId = @ImportId
          AND s.DATA_TIER = N'T1'
          AND s.ROW_NO = 3
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY s.PRAN;
        RETURN;
    END;

    SELECT *
    FROM dbo.vw_State_SchemeSummary_Normalized AS s
    WHERE s.ImportId = @ImportId
      AND s.DATA_TIER = N'T1'
      AND s.ROW_NO = 3
      AND EXISTS
      (
          SELECT 1
          FROM dbo.vw_State_T1NonSubscriberUniverse AS u
          WHERE u.ImportId = s.ImportId
            AND u.PRAN = s.PRAN
      )
      AND (@Pran IS NULL OR s.PRAN = @Pran)
      AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR s.PRAN <= @EndPran)
    ORDER BY s.PRAN;
END;
GO

/* ===========================================================================
   10. SP_FORTH_SCHEME_NON  (ROW_NO = 4)
   --------------------------------------------------------------------------- */
CREATE OR ALTER PROCEDURE dbo.SP_FORTH_SCHEME_NON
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
            FROM dbo.State_T1NonSub_SchemeSnapshot
            WHERE ImportId = @ImportId
        )
        BEGIN
            SELECT
                s.ImportId,
                s.PRAN_BI AS PRAN,
                s.DATA_TIER,
                s.STATEMENT_TO_DATE,
                s.SCHEME_NAME,
                s.TOTAL_CONTRIBUTION,
                s.TOTAL_UNITS,
                s.LATEST_NAV,
                s.NAV_DATE,
                s.VALUE_AT_NAV,
                s.UNREALIZED_GAIN_LOSS,
                s.ALLOCATION,
                s.SCHEME_NO,
                s.SCHEME_COUNT,
                s.SCHEME_SOURCE,
                s.ROW_NO,
                s.rn
            FROM dbo.State_T1NonSub_SchemeSnapshot AS s
            INNER JOIN dbo.State_GlobalSortIndex AS gsi
                ON gsi.ImportId = s.ImportId
               AND gsi.PRAN     = s.PRAN_BI
               AND gsi.TierNo   = 1
               AND gsi.Category = N'NON_SUBSCRIBER'
            WHERE s.ImportId = @ImportId
              AND s.ROW_NO = 4
              AND gsi.RowNo BETWEEN @StartRow AND @EndRow
            ORDER BY s.PRAN_BI;
            RETURN;
        END;

        SELECT s.*
        FROM dbo.vw_State_SchemeSummary_Normalized AS s
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN     = s.PRAN
           AND gsi.TierNo   = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
        INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
            ON u.ImportId = s.ImportId
           AND u.PRAN_BI  = s.PRAN
        WHERE s.ImportId = @ImportId
          AND s.DATA_TIER = N'T1'
          AND s.ROW_NO = 4
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY s.PRAN;
        RETURN;
    END;

    SELECT *
    FROM dbo.vw_State_SchemeSummary_Normalized AS s
    WHERE s.ImportId = @ImportId
      AND s.DATA_TIER = N'T1'
      AND s.ROW_NO = 4
      AND EXISTS
      (
          SELECT 1
          FROM dbo.vw_State_T1NonSubscriberUniverse AS u
          WHERE u.ImportId = s.ImportId
            AND u.PRAN = s.PRAN
      )
      AND (@Pran IS NULL OR s.PRAN = @Pran)
      AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR s.PRAN <= @EndPran)
    ORDER BY s.PRAN;
END;
GO

/* ===========================================================================
   11. SP_NOMINEE_QUERY_NON
   --------------------------------------------------------------------------- */
CREATE OR ALTER PROCEDURE dbo.SP_NOMINEE_QUERY_NON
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
            FROM dbo.State_T1NonSub_NomineeSnapshot
            WHERE ImportId = @ImportId
        )
        BEGIN
            SELECT
                n.NOMINEE_ROW,
                n.PRAN_BI AS PRAN,
                n.PRAN_BI AS Id,
                n.DATA_TIER,
                n.NOMINEE_NAME,
                n.NOMINEE_PERCENTAGE
            FROM dbo.State_T1NonSub_NomineeSnapshot AS n
            INNER JOIN dbo.State_GlobalSortIndex AS gsi
                ON gsi.ImportId = n.ImportId
               AND gsi.PRAN     = n.PRAN_BI
               AND gsi.TierNo   = 1
               AND gsi.Category = N'NON_SUBSCRIBER'
            WHERE n.ImportId = @ImportId
              AND gsi.RowNo BETWEEN @StartRow AND @EndRow
            ORDER BY n.PRAN_BI, n.NOMINEE_ROW;
            RETURN;
        END;

        /* Fallback: view path (Patch 4). */
        SELECT
            n.NOMINEE_ROW,
            n.PRAN,
            n.PRAN AS Id,
            n.DATA_TIER,
            n.NOMINEE_NAME,
            n.NOMINEE_PERCENTAGE
        FROM dbo.vw_State_Nominee_Normalized AS n
        INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
            ON u.ImportId = n.ImportId
           AND u.PRAN_BI  = n.PRAN
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = n.ImportId
           AND gsi.PRAN     = n.PRAN
           AND gsi.TierNo   = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
        WHERE u.ImportId = @ImportId
          AND n.DATA_TIER = N'T1'
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY n.PRAN, n.NOMINEE_ROW;
        RETURN;
    END;

    /* Non-row-window branch preserved verbatim from Patch 4. */
    SELECT
        n.NOMINEE_ROW,
        n.PRAN,
        n.PRAN AS Id,
        n.DATA_TIER,
        n.NOMINEE_NAME,
        n.NOMINEE_PERCENTAGE
    FROM dbo.vw_State_Nominee_Normalized AS n
    INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
        ON u.ImportId = n.ImportId
       AND u.PRAN = n.PRAN
    WHERE u.ImportId = @ImportId
      AND n.DATA_TIER = N'T1'
      AND (@Pran IS NULL OR n.PRAN = @Pran)
      AND (@StartPran IS NULL OR n.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR n.PRAN <= @EndPran)
    ORDER BY n.PRAN, n.NOMINEE_ROW;
END;
GO

/* ===========================================================================
   12. SP_STATEMENT_DATE_NON
   ---------------------------------------------------------------------------
   The snapshot is already pre-aggregated, so the row-window branch just
   emits a row per (PRAN, T1) with computed FYStart/FYEnd/SDate/GDate.
   --------------------------------------------------------------------------- */
CREATE OR ALTER PROCEDURE dbo.SP_STATEMENT_DATE_NON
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
            FROM dbo.State_T1NonSub_StatementFySnapshot
            WHERE ImportId = @ImportId
        )
        BEGIN
            SELECT
                f.PRAN_BI AS PRAN,
                f.DATA_TIER,
                f.MIN_TXN_DATE AS FYStart,
                DATEADD(DAY, -1, DATEADD(YEAR, 1, f.MAX_TXN_DATE)) AS FYEnd,
                DATEADD(YEAR, 1, f.MIN_TXN_DATE) AS SDate,
                GETDATE() AS GDate
            FROM dbo.State_T1NonSub_StatementFySnapshot AS f
            INNER JOIN dbo.State_GlobalSortIndex AS gsi
                ON gsi.ImportId = f.ImportId
               AND gsi.PRAN     = f.PRAN_BI
               AND gsi.TierNo   = 1
               AND gsi.Category = N'NON_SUBSCRIBER'
            WHERE f.ImportId = @ImportId
              AND gsi.RowNo BETWEEN @StartRow AND @EndRow
            ORDER BY f.PRAN_BI;
            RETURN;
        END;

        /* Fallback: view path (Patch 4). */
        SELECT
            t.PRAN,
            t.DATA_TIER,
            MIN(t.TXN_DATE) AS FYStart,
            DATEADD(DAY, -1, DATEADD(YEAR, 1, MAX(t.TXN_DATE))) AS FYEnd,
            DATEADD(YEAR, 1, MIN(t.TXN_DATE)) AS SDate,
            GETDATE() AS GDate
        FROM dbo.vw_State_Transaction_Normalized AS t
        INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
            ON u.ImportId = t.ImportId
           AND u.PRAN_BI  = t.PRAN
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = t.ImportId
           AND gsi.PRAN     = t.PRAN
           AND gsi.TierNo   = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
        WHERE u.ImportId = @ImportId
          AND t.DATA_TIER = N'T1'
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        GROUP BY t.PRAN, t.DATA_TIER
        ORDER BY t.PRAN;
        RETURN;
    END;

    /* Non-row-window branch preserved verbatim from Patch 4. */
    SELECT
        t.PRAN,
        t.DATA_TIER,
        MIN(t.TXN_DATE) AS FYStart,
        DATEADD(DAY, -1, DATEADD(YEAR, 1, MAX(t.TXN_DATE))) AS FYEnd,
        DATEADD(YEAR, 1, MIN(t.TXN_DATE)) AS SDate,
        GETDATE() AS GDate
    FROM dbo.vw_State_Transaction_Normalized AS t
    INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
        ON u.ImportId = t.ImportId
       AND u.PRAN = t.PRAN
    WHERE u.ImportId = @ImportId
      AND t.DATA_TIER = N'T1'
      AND (@Pran IS NULL OR t.PRAN = @Pran)
      AND (@StartPran IS NULL OR t.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR t.PRAN <= @EndPran)
    GROUP BY t.PRAN, t.DATA_TIER
    ORDER BY t.PRAN;
END;
GO

PRINT 'Patch 9 complete: 3 satellite snapshots + 3 refresh procs created; 6 satellite SPs now read snapshot in row-window branch with view fallback.';
GO
