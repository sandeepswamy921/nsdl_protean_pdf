/*
SQL_Patch_T1NonSub_Speed_05_Snapshot.sql

Tier-1 Non-Subscriber speed pack, step 5 of 5.

PREREQUISITES (in order):
  - SQL_Patch_T1NonSub_Speed_01_ComputedColumns.sql
  - SQL_Patch_T1NonSub_Speed_02_Indexes.sql
  - SQL_Patch_T1NonSub_Speed_03_Views.sql
  - SQL_Patch_T1NonSub_Speed_04_Satellites.sql

Adds a per-import materialization of vw_State_T1NonSubscriberUniverse and
points SP_T1_NON_SUBSCRIBER_REPORT's row-window branch at it.

Why:
  vw_State_T1NonSubscriberUniverse self-joins PRAN_MASTER, joins
  vw_PRAN_CLASSIFICATION (which itself has two correlated EXISTS over
  CHANGE_SUBSCRIBER_DTLS) and LEFT JOINs ExcludedPRAN. Even with the v2
  indexes from Patch 2 + the view rewrites from Patch 3, every per-batch
  call still re-evaluates the entire graph. Materializing it once per
  import drops the main-report build-up to a single index seek into a
  flat clustered table.

The snapshot is keyed on (ImportId, PRAN_BI), so the SP_T1_NON_SUBSCRIBER_REPORT
row-window branch joins it via gsi.PRAN = snap.PRAN_BI (sargable).

usp_RefreshStateT1NonSubUniverseSnapshot is idempotent: it returns
immediately if the existing snapshot row count for the import already
matches the universe view's row count. The C# pipeline calls it once
per Tier-1 Non-Subscriber generation run (see
StateTier1GlobalSortHelper.EnsureT1NonSubUniverseSnapshotFresh).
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
   1. State_T1NonSub_UniverseSnapshot table
   ============================================================ */
IF OBJECT_ID(N'dbo.State_T1NonSub_UniverseSnapshot', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.State_T1NonSub_UniverseSnapshot
    (
        ImportId                            bigint          NOT NULL,
        PRAN_BI                             bigint          NOT NULL,
        SID                                 varchar(64)     NOT NULL,
        ImagePath                           nvarchar(80)    NULL,
        [PRAN Classification]               varchar(32)     NULL,
        [Tier-1 Status]                     varchar(64)     NULL,
        [Tier-2 Status]                     varchar(64)     NULL,
        [Tier-2 Tax Saver Status]           varchar(64)     NULL,
        [UPS Status]                        varchar(64)     NULL,
        [Tier-1 Virtual Account status]     varchar(64)     NULL,
        [Tier-2 Virtual Account status]     varchar(64)     NULL,
        [Generation Date]                   date            NULL,
        [Investment Choice]                 varchar(200)    NULL,
        [Subscriber First Name]             varchar(100)    NULL,
        [Subscriber Middle Name]            varchar(100)    NULL,
        [Subscriber Last Name]              varchar(100)    NULL,
        [Address]                           varchar(max)    NULL,
        [Subscriber Correspondence PIN Code] numeric(8, 0)  NULL,
        [DDO Reg No]                        varchar(20)     NULL,
        [DDO Office Name]                   varchar(200)    NULL,
        [PAO Reg. No]                       numeric(10, 0)  NULL,
        [PAO Name]                          varchar(200)    NULL,
        [IFA Status]                        varchar(10)     NULL,
        [pao_gov_type]                      varchar(10)     NULL,
        [pao_type]                          varchar(10)     NULL,
        [Language Flag]                     varchar(10)     NULL,
        [Subscriber Hindi First Name]       varchar(200)    NULL,
        [Subscriber Hindi Middle Name]      varchar(200)    NULL,
        [Subscriber Hindi Last Name]        varchar(200)    NULL,
        [Subscriber Mobile Number]          numeric(14, 0)  NULL,
        [Subscriber e-mail ID]              varchar(200)    NULL,
        [DOB]                               date            NULL,
        CONSTRAINT PK_State_T1NonSub_UniverseSnapshot
            PRIMARY KEY CLUSTERED (ImportId, PRAN_BI)
            WITH (DATA_COMPRESSION = PAGE, FILLFACTOR = 100)
    ) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY];
END;
GO

/* ============================================================
   2. usp_RefreshStateT1NonSubUniverseSnapshot
   ============================================================ */
CREATE OR ALTER PROCEDURE dbo.usp_RefreshStateT1NonSubUniverseSnapshot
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
        FROM dbo.State_T1NonSub_UniverseSnapshot
        WHERE ImportId = @ImportId
    );

    DECLARE @expected bigint =
    (
        SELECT COUNT_BIG(1)
        FROM dbo.vw_State_T1NonSubscriberUniverse
        WHERE ImportId = @ImportId
    );

    /* If already in sync, do nothing - cheap fast path that the C# helper
       additionally caches in-process, so this proc is a 2-COUNT call most
       of the time. */
    IF @existing = @expected AND @expected > 0
        RETURN;

    BEGIN TRAN;

        DELETE FROM dbo.State_T1NonSub_UniverseSnapshot
        WHERE ImportId = @ImportId;

        INSERT INTO dbo.State_T1NonSub_UniverseSnapshot
        (
            ImportId,
            PRAN_BI,
            SID,
            ImagePath,
            [PRAN Classification],
            [Tier-1 Status],
            [Tier-2 Status],
            [Tier-2 Tax Saver Status],
            [UPS Status],
            [Tier-1 Virtual Account status],
            [Tier-2 Virtual Account status],
            [Generation Date],
            [Investment Choice],
            [Subscriber First Name],
            [Subscriber Middle Name],
            [Subscriber Last Name],
            [Address],
            [Subscriber Correspondence PIN Code],
            [DDO Reg No],
            [DDO Office Name],
            [PAO Reg. No],
            [PAO Name],
            [IFA Status],
            [pao_gov_type],
            [pao_type],
            [Language Flag],
            [Subscriber Hindi First Name],
            [Subscriber Hindi Middle Name],
            [Subscriber Hindi Last Name],
            [Subscriber Mobile Number],
            [Subscriber e-mail ID],
            [DOB]
        )
        SELECT
            u.ImportId,
            u.PRAN_BI,
            CAST(u.SID AS varchar(64)),
            u.ImagePath,
            CAST(u.[PRAN Classification]            AS varchar(32)),
            CAST(u.[Tier-1 Status]                  AS varchar(64)),
            CAST(u.[Tier-2 Status]                  AS varchar(64)),
            CAST(u.[Tier-2 Tax Saver Status]        AS varchar(64)),
            CAST(u.[UPS Status]                     AS varchar(64)),
            CAST(u.[Tier-1 Virtual Account status]  AS varchar(64)),
            CAST(u.[Tier-2 Virtual Account status]  AS varchar(64)),
            u.[Generation Date],
            CAST(u.[Investment Choice] AS varchar(200)),
            CAST(u.[Subscriber First Name]  AS varchar(100)),
            CAST(u.[Subscriber Middle Name] AS varchar(100)),
            CAST(u.[Subscriber Last Name]   AS varchar(100)),
            CAST(u.[Address] AS varchar(max)),
            u.[Subscriber Correspondence PIN Code],
            CAST(u.[DDO Reg No]      AS varchar(20)),
            CAST(u.[DDO Office Name] AS varchar(200)),
            u.[PAO Reg. No],
            CAST(u.[PAO Name]       AS varchar(200)),
            CAST(u.[IFA Status]     AS varchar(10)),
            CAST(u.[pao_gov_type]   AS varchar(10)),
            CAST(u.[pao_type]       AS varchar(10)),
            CAST(u.[Language Flag]  AS varchar(10)),
            CAST(u.[Subscriber Hindi First Name]  AS varchar(200)),
            CAST(u.[Subscriber Hindi Middle Name] AS varchar(200)),
            CAST(u.[Subscriber Hindi Last Name]   AS varchar(200)),
            u.[Subscriber Mobile Number],
            CAST(u.[Subscriber e-mail ID] AS varchar(200)),
            u.[DOB]
        FROM dbo.vw_State_T1NonSubscriberUniverse u
        WHERE u.ImportId = @ImportId;

    COMMIT;
END;
GO

/* ============================================================
   3. SP_T1_NON_SUBSCRIBER_REPORT - row-window branch now reads the
   snapshot table instead of the universe view.
   ============================================================ */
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

    /* Row-window branch: read from the per-import snapshot. */
    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        /* If the snapshot is empty for some reason (e.g. caller forgot to
           refresh it), fall through to the universe view so the report
           still produces correct output - just slower. */
        IF EXISTS
        (
            SELECT 1
            FROM dbo.State_T1NonSub_UniverseSnapshot
            WHERE ImportId = @ImportId
        )
        BEGIN
            SELECT
                u.SID,
                CONCAT(
                    CAST(s.RowNo AS nvarchar(20)),
                    ' / ',
                    ISNULL(u.[DDO Reg No], ''),
                    ' / ',
                    ISNULL(CAST(u.[PAO Reg. No] AS nvarchar(20)), '')
                ) AS RW,
                u.[ImagePath] AS ImagePath,
                CAST('' AS nvarchar(260)) AS PRANPATH,
                s.RowNo AS [ROW],
                u.ImportId,
                u.PRAN_BI AS PRAN,
                u.PRAN_BI AS Id,
                u.[Tier-1 Status] AS ACTIVE,
                u.[Tier-2 Status] AS ACTIVE1,
                u.[Tier-2 Tax Saver Status] AS T2TSS,
                u.[Generation Date] AS PRANDATE,
                u.[Investment Choice] AS SCHEMESETUP,
                CONCAT_WS(' ',
                    NULLIF(LTRIM(RTRIM(u.[Subscriber First Name])), ''),
                    NULLIF(LTRIM(RTRIM(u.[Subscriber Middle Name])), ''),
                    NULLIF(LTRIM(RTRIM(u.[Subscriber Last Name])), '')
                ) AS NAME,
                u.[Address],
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
            FROM dbo.State_GlobalSortIndex AS s
            INNER JOIN dbo.State_T1NonSub_UniverseSnapshot AS u
                ON u.ImportId = s.ImportId
               AND u.PRAN_BI  = s.PRAN
            WHERE s.ImportId = @ImportId
              AND s.TierNo   = 1
              AND s.Category = N'NON_SUBSCRIBER'
              AND s.RowNo BETWEEN @StartRow AND @EndRow
            ORDER BY s.RowNo;
            RETURN;
        END;

        /* Snapshot empty -> safe fallback via the rewritten view. */
        SELECT
            u.SID,
            CONCAT(
                CAST(s.RowNo AS nvarchar(20)),
                ' / ',
                ISNULL(u.[DDO Reg No], ''),
                ' / ',
                ISNULL(CAST(u.[PAO Reg. No] AS nvarchar(20)), '')
            ) AS RW,
            u.[ImagePath] AS ImagePath,
            CAST('' AS nvarchar(260)) AS PRANPATH,
            s.RowNo AS [ROW],
            u.ImportId,
            u.PRAN,
            u.PRAN AS Id,
            u.[Tier-1 Status] AS ACTIVE,
            u.[Tier-2 Status] AS ACTIVE1,
            u.[Tier-2 Tax Saver Status] AS T2TSS,
            u.[Generation Date] AS PRANDATE,
            u.[Investment Choice] AS SCHEMESETUP,
            CONCAT_WS(' ',
                NULLIF(LTRIM(RTRIM(u.[Subscriber First Name])), ''),
                NULLIF(LTRIM(RTRIM(u.[Subscriber Middle Name])), ''),
                NULLIF(LTRIM(RTRIM(u.[Subscriber Last Name])), '')
            ) AS NAME,
            u.[Address],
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
        FROM dbo.State_GlobalSortIndex AS s
        INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
            ON u.ImportId = s.ImportId
           AND u.PRAN_BI  = s.PRAN
        WHERE s.ImportId = @ImportId
          AND s.TierNo   = 1
          AND s.Category = N'NON_SUBSCRIBER'
          AND s.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY s.RowNo;
        RETURN;
    END;

    /* Original non-window branch: single PRAN or PRAN range. */
    SELECT
        u.SID,
        CONCAT(
            ROW_NUMBER() OVER (ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), u.PRAN),
            ' / ',
            ISNULL(u.[DDO Reg No], ''),
            ' / ',
            ISNULL(CAST(u.[PAO Reg. No] AS nvarchar(20)), '')
        ) AS RW,
        u.[ImagePath] AS ImagePath,
        CAST('' AS nvarchar(260)) AS PRANPATH,
        ROW_NUMBER() OVER (ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), u.PRAN) AS [ROW],
        u.ImportId,
        u.PRAN,
        u.PRAN AS Id,
        u.[Tier-1 Status] AS ACTIVE,
        u.[Tier-2 Status] AS ACTIVE1,
        u.[Tier-2 Tax Saver Status] AS T2TSS,
        u.[Generation Date] AS PRANDATE,
        u.[Investment Choice] AS SCHEMESETUP,
        u.[Subscriber First Name] AS NAME,
        u.[Subscriber Middle Name] AS NAME1,
        u.[Subscriber Last Name] AS NAME2,
        u.[Address],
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
    FROM dbo.vw_State_T1NonSubscriberUniverse AS u
    WHERE u.ImportId = @ImportId
      AND (@Pran IS NULL OR u.PRAN = @Pran)
      AND (@StartPran IS NULL OR u.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR u.PRAN <= @EndPran)
    ORDER BY u.SID;
END;
GO

PRINT 'Patch 5 complete: State_T1NonSub_UniverseSnapshot + usp_RefreshStateT1NonSubUniverseSnapshot + SP_T1_NON_SUBSCRIBER_REPORT now reads from snapshot.';
GO
