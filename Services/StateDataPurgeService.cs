using Microsoft.Data.SqlClient;
using NSDL_Protean_DNF.Infrastructure;
using System;

namespace NSDL_Protean_DNF.Services
{
    public static class StateDataPurgeService
    {
        public static void DeleteStateImport(long importId)
        {
            if (importId <= 0)
                throw new ArgumentOutOfRangeException(nameof(importId));

            using var cn = Db.OpenProtean();
            using var tx = cn.BeginTransaction();
            using var cmd = cn.CreateCommand();

            cmd.Transaction = tx;
            cmd.CommandTimeout = 0;

            try
            {
                cmd.CommandText = @"
SET NOCOUNT ON;

DECLARE @ImportId bigint = @P_ImportId;

DECLARE @Tables TABLE (Name sysname NOT NULL);
INSERT INTO @Tables (Name) VALUES
('dbo.STG_AMT_OPEN_BAL'),
('dbo.STG_CHANGE_SUBSCRIBER_DTLS'),
('dbo.STG_DDO_MASTER'),
('dbo.STG_INV_REDEM_DTLS'),
('dbo.STG_INVESTMENT_DETAILS_BLOCK1'),
('dbo.STG_INVESTMENT_DETAILS_BLOCK2'),
('dbo.STG_LEGACY_INVST_DTLS_BLK2'),
('dbo.STG_LEGACY_TOT_INST_DTLS_BLK2'),
('dbo.STG_LEGACY_TOT_TXN_DTLS_PART2'),
('dbo.STG_LEGACY_TXN_DTLS_PART'),
('dbo.STG_LEGACY_UNIT_OPEN_BAL'),
('dbo.STG_NOM_DTLS'),
('dbo.STG_PRAN_MASTER'),
('dbo.STG_SCHEME_PREF_DTLS'),
('dbo.STG_TOTAL_INV_DTLS_BLOCK2'),
('dbo.STG_TOTAL_INV_REDEM_DTLS'),
('dbo.STG_TOTAL_TXN_DTLS_PART2'),
('dbo.STG_TXN_DTLS_PART'),
('dbo.STG_UNIT_OPEN_BAL'),
('dbo.STG_UPS_IC_BC'),
('dbo.INV_REDEM_DTLS'),
('dbo.INVESTMENT_DETAILS_BLOCK1'),
('dbo.INVESTMENT_DETAILS_BLOCK2'),
('dbo.TOTAL_INV_DTLS_BLOCK2'),
('dbo.TOTAL_INV_REDEM_DTLS'),
('dbo.TOTAL_TXN_DTLS_PART2'),
('dbo.TXN_DTLS_PART'),
('dbo.UNIT_OPEN_BAL'),
('dbo.UPS_IC_BC'),
('dbo.LEGACY_INVST_DTLS_BLK2'),
('dbo.LEGACY_TOT_INST_DTLS_BLK2'),
('dbo.LEGACY_TOT_TXN_DTLS_PART2'),
('dbo.LEGACY_TXN_DTLS_PART'),
('dbo.LEGACY_UNIT_OPEN_BAL'),
('dbo.NOM_DTLS'),
('dbo.SCHEME_PREF_DTLS'),
('dbo.DDO_MASTER'),
('dbo.CHANGE_SUBSCRIBER_DTLS'),
('dbo.AMT_OPEN_BAL'),
('dbo.PRAN_MASTER'),
('dbo.ImportedFiles'),
('dbo.FilesHistory'),
('dbo.FileHistory'),
('dbo.ExcludedPRAN');

DECLARE @t sysname;
DECLARE @sql nvarchar(max);
DECLARE cur CURSOR LOCAL FAST_FORWARD FOR SELECT Name FROM @Tables;
OPEN cur;
FETCH NEXT FROM cur INTO @t;
WHILE @@FETCH_STATUS = 0
BEGIN
    IF OBJECT_ID(@t, 'U') IS NOT NULL
    BEGIN
        IF COL_LENGTH(@t, 'ImportId') IS NOT NULL
        BEGIN
            SET @sql = N'DELETE FROM ' + @t + N' WHERE ImportId = @ImportId';
            EXEC sp_executesql @sql, N'@ImportId bigint', @ImportId = @ImportId;
        END
        ELSE IF COL_LENGTH(@t, 'IMPORTID') IS NOT NULL
        BEGIN
            SET @sql = N'DELETE FROM ' + @t + N' WHERE IMPORTID = @ImportId';
            EXEC sp_executesql @sql, N'@ImportId bigint', @ImportId = @ImportId;
        END
        ELSE IF COL_LENGTH(@t, 'ImportID') IS NOT NULL
        BEGIN
            SET @sql = N'DELETE FROM ' + @t + N' WHERE ImportID = @ImportId';
            EXEC sp_executesql @sql, N'@ImportId bigint', @ImportId = @ImportId;
        END
        ELSE IF COL_LENGTH(@t, 'Import_Id') IS NOT NULL
        BEGIN
            SET @sql = N'DELETE FROM ' + @t + N' WHERE Import_Id = @ImportId';
            EXEC sp_executesql @sql, N'@ImportId bigint', @ImportId = @ImportId;
        END
        ELSE IF COL_LENGTH(@t, 'fkIHId') IS NOT NULL
        BEGIN
            SET @sql = N'DELETE FROM ' + @t + N' WHERE fkIHId = @ImportId';
            EXEC sp_executesql @sql, N'@ImportId bigint', @ImportId = @ImportId;
        END
        ELSE IF COL_LENGTH(@t, 'FKIHID') IS NOT NULL
        BEGIN
            SET @sql = N'DELETE FROM ' + @t + N' WHERE FKIHID = @ImportId';
            EXEC sp_executesql @sql, N'@ImportId bigint', @ImportId = @ImportId;
        END
    END

    FETCH NEXT FROM cur INTO @t;
END
CLOSE cur;
DEALLOCATE cur;

IF OBJECT_ID('dbo.ImportHistory', 'U') IS NOT NULL
BEGIN
    DECLARE @ihCol sysname = NULL;
    SELECT TOP 1 @ihCol = c.name
    FROM sys.columns c
    WHERE c.object_id = OBJECT_ID('dbo.ImportHistory')
      AND UPPER(c.name) IN ('IMPORTID', 'ID');

    IF @ihCol IS NOT NULL
    BEGIN
        SET @sql = N'DELETE FROM dbo.ImportHistory WHERE ' + QUOTENAME(@ihCol) + N' = @ImportId';
        EXEC sp_executesql @sql, N'@ImportId bigint', @ImportId = @ImportId;
    END
END

-- FilesHistory drives the 'already imported' check. Clean up any stale rows left
-- behind by older delete logic so deleted State imports can be imported again.
IF OBJECT_ID('dbo.FilesHistory', 'U') IS NOT NULL
   AND OBJECT_ID('dbo.ImportHistory', 'U') IS NOT NULL
   AND COL_LENGTH('dbo.FilesHistory', 'fkIHId') IS NOT NULL
BEGIN
    DELETE fh
    FROM dbo.FilesHistory fh
    LEFT JOIN dbo.ImportHistory ih ON ih.ImportId = fh.fkIHId
    WHERE ih.ImportId IS NULL;
END
";

                cmd.Parameters.Add(new SqlParameter("@P_ImportId", System.Data.SqlDbType.BigInt) { Value = importId });
                cmd.ExecuteNonQuery();
                tx.Commit();
            }
            catch
            {
                try { tx.Rollback(); } catch { }
                throw;
            }
        }

        public static void DeleteAllStateData()
        {
            using var cn = Db.OpenProtean();
            using var tx = cn.BeginTransaction();
            using var cmd = cn.CreateCommand();

            cmd.Transaction = tx;
            cmd.CommandTimeout = 0;

            try
            {
                cmd.CommandText = @"
SET NOCOUNT ON;

-- Staging tables
IF OBJECT_ID('dbo.STG_AMT_OPEN_BAL', 'U') IS NOT NULL DELETE FROM dbo.STG_AMT_OPEN_BAL;
IF OBJECT_ID('dbo.STG_CHANGE_SUBSCRIBER_DTLS', 'U') IS NOT NULL DELETE FROM dbo.STG_CHANGE_SUBSCRIBER_DTLS;
IF OBJECT_ID('dbo.STG_DDO_MASTER', 'U') IS NOT NULL DELETE FROM dbo.STG_DDO_MASTER;
IF OBJECT_ID('dbo.STG_INV_REDEM_DTLS', 'U') IS NOT NULL DELETE FROM dbo.STG_INV_REDEM_DTLS;
IF OBJECT_ID('dbo.STG_INVESTMENT_DETAILS_BLOCK1', 'U') IS NOT NULL DELETE FROM dbo.STG_INVESTMENT_DETAILS_BLOCK1;
IF OBJECT_ID('dbo.STG_INVESTMENT_DETAILS_BLOCK2', 'U') IS NOT NULL DELETE FROM dbo.STG_INVESTMENT_DETAILS_BLOCK2;
IF OBJECT_ID('dbo.STG_LEGACY_INVST_DTLS_BLK2', 'U') IS NOT NULL DELETE FROM dbo.STG_LEGACY_INVST_DTLS_BLK2;
IF OBJECT_ID('dbo.STG_LEGACY_TOT_INST_DTLS_BLK2', 'U') IS NOT NULL DELETE FROM dbo.STG_LEGACY_TOT_INST_DTLS_BLK2;
IF OBJECT_ID('dbo.STG_LEGACY_TOT_TXN_DTLS_PART2', 'U') IS NOT NULL DELETE FROM dbo.STG_LEGACY_TOT_TXN_DTLS_PART2;
IF OBJECT_ID('dbo.STG_LEGACY_TXN_DTLS_PART', 'U') IS NOT NULL DELETE FROM dbo.STG_LEGACY_TXN_DTLS_PART;
IF OBJECT_ID('dbo.STG_LEGACY_UNIT_OPEN_BAL', 'U') IS NOT NULL DELETE FROM dbo.STG_LEGACY_UNIT_OPEN_BAL;
IF OBJECT_ID('dbo.STG_NOM_DTLS', 'U') IS NOT NULL DELETE FROM dbo.STG_NOM_DTLS;
IF OBJECT_ID('dbo.STG_PRAN_MASTER', 'U') IS NOT NULL DELETE FROM dbo.STG_PRAN_MASTER;
IF OBJECT_ID('dbo.STG_SCHEME_PREF_DTLS', 'U') IS NOT NULL DELETE FROM dbo.STG_SCHEME_PREF_DTLS;
IF OBJECT_ID('dbo.STG_TOTAL_INV_DTLS_BLOCK2', 'U') IS NOT NULL DELETE FROM dbo.STG_TOTAL_INV_DTLS_BLOCK2;
IF OBJECT_ID('dbo.STG_TOTAL_INV_REDEM_DTLS', 'U') IS NOT NULL DELETE FROM dbo.STG_TOTAL_INV_REDEM_DTLS;
IF OBJECT_ID('dbo.STG_TOTAL_TXN_DTLS_PART2', 'U') IS NOT NULL DELETE FROM dbo.STG_TOTAL_TXN_DTLS_PART2;
IF OBJECT_ID('dbo.STG_TXN_DTLS_PART', 'U') IS NOT NULL DELETE FROM dbo.STG_TXN_DTLS_PART;
IF OBJECT_ID('dbo.STG_UNIT_OPEN_BAL', 'U') IS NOT NULL DELETE FROM dbo.STG_UNIT_OPEN_BAL;
IF OBJECT_ID('dbo.STG_UPS_IC_BC', 'U') IS NOT NULL DELETE FROM dbo.STG_UPS_IC_BC;

-- Detail tables
IF OBJECT_ID('dbo.INV_REDEM_DTLS', 'U') IS NOT NULL DELETE FROM dbo.INV_REDEM_DTLS;
IF OBJECT_ID('dbo.INVESTMENT_DETAILS_BLOCK1', 'U') IS NOT NULL DELETE FROM dbo.INVESTMENT_DETAILS_BLOCK1;
IF OBJECT_ID('dbo.INVESTMENT_DETAILS_BLOCK2', 'U') IS NOT NULL DELETE FROM dbo.INVESTMENT_DETAILS_BLOCK2;
IF OBJECT_ID('dbo.TOTAL_INV_DTLS_BLOCK2', 'U') IS NOT NULL DELETE FROM dbo.TOTAL_INV_DTLS_BLOCK2;
IF OBJECT_ID('dbo.TOTAL_INV_REDEM_DTLS', 'U') IS NOT NULL DELETE FROM dbo.TOTAL_INV_REDEM_DTLS;
IF OBJECT_ID('dbo.TOTAL_TXN_DTLS_PART2', 'U') IS NOT NULL DELETE FROM dbo.TOTAL_TXN_DTLS_PART2;
IF OBJECT_ID('dbo.TXN_DTLS_PART', 'U') IS NOT NULL DELETE FROM dbo.TXN_DTLS_PART;
IF OBJECT_ID('dbo.UNIT_OPEN_BAL', 'U') IS NOT NULL DELETE FROM dbo.UNIT_OPEN_BAL;
IF OBJECT_ID('dbo.UPS_IC_BC', 'U') IS NOT NULL DELETE FROM dbo.UPS_IC_BC;
IF OBJECT_ID('dbo.LEGACY_INVST_DTLS_BLK2', 'U') IS NOT NULL DELETE FROM dbo.LEGACY_INVST_DTLS_BLK2;
IF OBJECT_ID('dbo.LEGACY_TOT_INST_DTLS_BLK2', 'U') IS NOT NULL DELETE FROM dbo.LEGACY_TOT_INST_DTLS_BLK2;
IF OBJECT_ID('dbo.LEGACY_TOT_TXN_DTLS_PART2', 'U') IS NOT NULL DELETE FROM dbo.LEGACY_TOT_TXN_DTLS_PART2;
IF OBJECT_ID('dbo.LEGACY_TXN_DTLS_PART', 'U') IS NOT NULL DELETE FROM dbo.LEGACY_TXN_DTLS_PART;
IF OBJECT_ID('dbo.LEGACY_UNIT_OPEN_BAL', 'U') IS NOT NULL DELETE FROM dbo.LEGACY_UNIT_OPEN_BAL;
IF OBJECT_ID('dbo.NOM_DTLS', 'U') IS NOT NULL DELETE FROM dbo.NOM_DTLS;
IF OBJECT_ID('dbo.SCHEME_PREF_DTLS', 'U') IS NOT NULL DELETE FROM dbo.SCHEME_PREF_DTLS;
IF OBJECT_ID('dbo.DDO_MASTER', 'U') IS NOT NULL DELETE FROM dbo.DDO_MASTER;
IF OBJECT_ID('dbo.CHANGE_SUBSCRIBER_DTLS', 'U') IS NOT NULL DELETE FROM dbo.CHANGE_SUBSCRIBER_DTLS;
IF OBJECT_ID('dbo.AMT_OPEN_BAL', 'U') IS NOT NULL DELETE FROM dbo.AMT_OPEN_BAL;
IF OBJECT_ID('dbo.PRAN_MASTER', 'U') IS NOT NULL DELETE FROM dbo.PRAN_MASTER;

-- Import history tables
IF OBJECT_ID('dbo.ImportedFiles', 'U') IS NOT NULL DELETE FROM dbo.ImportedFiles;
IF OBJECT_ID('dbo.FilesHistory', 'U') IS NOT NULL DELETE FROM dbo.FilesHistory;
IF OBJECT_ID('dbo.FileHistory', 'U') IS NOT NULL DELETE FROM dbo.FileHistory;
IF OBJECT_ID('dbo.ImportHistory', 'U') IS NOT NULL DELETE FROM dbo.ImportHistory;

-- Misc
IF OBJECT_ID('dbo.ExcludedPRAN', 'U') IS NOT NULL DELETE FROM dbo.ExcludedPRAN;
";

                cmd.ExecuteNonQuery();
                tx.Commit();
            }
            catch
            {
                try
                {
                    tx.Rollback();
                }
                catch
                {
                    // ignore rollback failures
                }

                throw;
            }
        }
    }
}
