/*
  Purpose:
    Return all State Tier counts for a given import in ONE call.

  Sources:
    Universe views (as per repo / DB objects):
      - dbo.vw_State_T1SubscriberUniverse
      - dbo.vw_State_T1NonSubscriberUniverse
      - dbo.vw_State_T1SchemeUniverse
      - dbo.vw_State_T2SubscriberUniverse
      - dbo.vw_State_T2NonSubscriberUniverse
      - dbo.vw_State_T2SchemeUniverse

  Assumption:
    Each Universe view exposes a filterable ImportId column:
      - ImportId (BIGINT)

    If your view uses a different column name (e.g., IMPORT_ID) or needs a join,
    adjust the WHERE clause accordingly.
*/

IF OBJECT_ID('dbo.usp_GetStateImportCounts', 'P') IS NOT NULL
    DROP PROCEDURE dbo.usp_GetStateImportCounts;
GO

CREATE PROCEDURE dbo.usp_GetStateImportCounts
    @ImportId BIGINT
AS
BEGIN
    SET NOCOUNT ON;

    /*
      Counts are computed independently per Universe.
      If a Universe can contain duplicates per PRAN, switch COUNT(*) to COUNT(DISTINCT PRAN)
      (or your key) to match business intent.
    */

    SELECT
        T1Subscriber     = (SELECT COUNT_BIG(1) FROM dbo.vw_State_T1SubscriberUniverse     WHERE ImportId = @ImportId),
        T1NonSubscriber  = (SELECT COUNT_BIG(1) FROM dbo.vw_State_T1NonSubscriberUniverse  WHERE ImportId = @ImportId AND SID IS NOT NULL),
        T1Scheme         = (SELECT COUNT_BIG(1) FROM dbo.vw_State_T1SchemeUniverse         WHERE ImportId = @ImportId),
        T2Subscriber     = (SELECT COUNT_BIG(1) FROM dbo.vw_State_T2SubscriberUniverse     WHERE ImportId = @ImportId),
        T2NonSubscriber  = (SELECT COUNT_BIG(1) FROM dbo.vw_State_T2NonSubscriberUniverse  WHERE ImportId = @ImportId),
        T2Scheme         = (SELECT COUNT_BIG(1) FROM dbo.vw_State_T2SchemeUniverse         WHERE ImportId = @ImportId);
END
GO

