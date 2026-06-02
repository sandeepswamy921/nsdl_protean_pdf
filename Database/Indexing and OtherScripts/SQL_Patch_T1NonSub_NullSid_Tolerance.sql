/*
SQL_Patch_T1NonSub_NullSid_Tolerance.sql

Optional hotfix after Tier-1 Non-Subscriber Speed Pack (Patch 5 snapshot).

Problem:
  vw_State_T1NonSubscriberUniverse can yield NULL SID when correspondence PIN is NULL
  (string concatenation with +). dbo.State_T1NonSub_UniverseSnapshot.SID is NOT NULL,
  so usp_RefreshStateT1NonSubUniverseSnapshot fails.

Fix:
  - Materialize only rows with non-NULL SID into the snapshot.
  - Build dbo.State_GlobalSortIndex NON_SUBSCRIBER rows from the same filtered set so
    SP_T1_NON_SUBSCRIBER_REPORT row-window INNER JOIN stays aligned.
  - Match snapshot “expected” row count to the filtered universe count.

Prerequisite:
  dbo.vw_State_T1NonSubscriberUniverse must expose column SID (Patch 3 universe view).

Apply on the Protean SG database (e.g. NSDLProteanSG).
*/

SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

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
          AND SID IS NOT NULL
    );

    IF @existing = @expected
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
        WHERE u.ImportId = @ImportId
          AND u.SID IS NOT NULL;

    COMMIT;
END;
GO

IF OBJECT_ID(N'dbo.usp_BuildStateT1NonSubscriberSortIndex', N'P') IS NULL
    EXEC(N'CREATE PROCEDURE dbo.usp_BuildStateT1NonSubscriberSortIndex @ImportId bigint AS BEGIN SET NOCOUNT ON; END');
GO

CREATE OR ALTER PROCEDURE dbo.usp_BuildStateT1NonSubscriberSortIndex
    @ImportId bigint
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF @ImportId <= 0
        THROW 50001, 'ImportId must be greater than zero.', 1;

    BEGIN TRAN;
    DELETE FROM dbo.State_GlobalSortIndex
    WHERE ImportId = @ImportId AND TierNo = 1 AND Category = 'NON_SUBSCRIBER';

    INSERT INTO dbo.State_GlobalSortIndex
        (ImportId, TierNo, Category, RowNo, PRAN, RW, SID, CreatedAtUtc, RefreshedAtUtc)
    SELECT
        @ImportId,
        1,
        'NON_SUBSCRIBER',
        ROW_NUMBER() OVER (ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(20)), u.PRAN),
        u.PRAN,
        ROW_NUMBER() OVER (ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(20)), u.PRAN),
        NULL,
        SYSUTCDATETIME(),
        SYSUTCDATETIME()
    FROM dbo.vw_State_T1NonSubscriberUniverse u
    WHERE u.ImportId = @ImportId
      AND u.SID IS NOT NULL;

    COMMIT;
END;
GO

PRINT 'SQL_Patch_T1NonSub_NullSid_Tolerance complete: snapshot + sort index skip NULL SID rows.';
GO

/* Align unified import counts SP with mailable non-subscriber universe (SID NOT NULL). */
IF OBJECT_ID(N'dbo.usp_GetStateImportCounts', N'P') IS NULL
    EXEC(N'CREATE PROCEDURE dbo.usp_GetStateImportCounts @ImportId BIGINT AS BEGIN SET NOCOUNT ON; END');
GO

CREATE OR ALTER PROCEDURE dbo.usp_GetStateImportCounts
    @ImportId BIGINT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        T1Subscriber     = (SELECT COUNT_BIG(1) FROM dbo.vw_State_T1SubscriberUniverse     WHERE ImportId = @ImportId),
        T1NonSubscriber  = (SELECT COUNT_BIG(1) FROM dbo.vw_State_T1NonSubscriberUniverse  WHERE ImportId = @ImportId AND SID IS NOT NULL),
        T1Scheme         = (SELECT COUNT_BIG(1) FROM dbo.vw_State_T1SchemeUniverse         WHERE ImportId = @ImportId),
        T2Subscriber     = (SELECT COUNT_BIG(1) FROM dbo.vw_State_T2SubscriberUniverse     WHERE ImportId = @ImportId),
        T2NonSubscriber  = (SELECT COUNT_BIG(1) FROM dbo.vw_State_T2NonSubscriberUniverse  WHERE ImportId = @ImportId),
        T2Scheme         = (SELECT COUNT_BIG(1) FROM dbo.vw_State_T2SchemeUniverse         WHERE ImportId = @ImportId);
END;
GO

