/*
  HOTFIX: PRAN_MASTER BULK INSERT truncation on column 35 (TIER_TYPE)

  Cause: STG_PRAN_MASTER had an extra TIER_TYPE column (varchar(2)).
  The .del file has 34 fields; the last values are virtual-account statuses
  (e.g. "Not Activated", "Not Applicable"), not tier codes.

  Run this on the Protean database, then rebuild/redeploy the app and re-import.
*/
SET NOCOUNT ON;
GO

IF COL_LENGTH('dbo.STG_PRAN_MASTER', 'TIER_TYPE') IS NOT NULL
BEGIN
    ALTER TABLE dbo.STG_PRAN_MASTER DROP COLUMN TIER_TYPE;
    PRINT 'Dropped TIER_TYPE from dbo.STG_PRAN_MASTER.';
END
ELSE
    PRINT 'dbo.STG_PRAN_MASTER already has no TIER_TYPE column.';
GO
