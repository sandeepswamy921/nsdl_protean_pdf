/*
  HOTFIX: Error 10611 creating UX_PRAN_MASTER_Import_Pran_Tier

  NORM_TIER_TYPE is varchar(8); filtered index predicates must use varchar
  literals ('T1','T2'), not nvarchar (N'T1', N'T2').
*/
SET NOCOUNT ON;
GO

IF EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.PRAN_MASTER')
      AND name = N'UX_PRAN_MASTER_Import_Pran_Tier')
BEGIN
    DROP INDEX UX_PRAN_MASTER_Import_Pran_Tier ON dbo.PRAN_MASTER;
    PRINT 'Dropped existing UX_PRAN_MASTER_Import_Pran_Tier (will recreate with correct filter).';
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.PRAN_MASTER')
      AND name = N'UX_PRAN_MASTER_Import_Pran_Tier')
   AND COL_LENGTH('dbo.PRAN_MASTER', 'NORM_TIER_TYPE') IS NOT NULL
BEGIN
    CREATE UNIQUE NONCLUSTERED INDEX UX_PRAN_MASTER_Import_Pran_Tier
        ON dbo.PRAN_MASTER (ImportId, PRAN_BI, TIER_TYPE)
        WHERE TIER_TYPE IN ('T1', 'T2');
    PRINT 'Created UX_PRAN_MASTER_Import_Pran_Tier.';
END
GO
