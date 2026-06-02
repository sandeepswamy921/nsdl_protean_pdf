using Microsoft.Data.SqlClient;
using NSDL_Protean_DNF.Infrastructure;
using System;

namespace NSDL_Protean_DNF.Services
{
    public static class ApyDataPurgeService
    {
        public static void DeleteApyImport(long importId)
        {
            if (importId <= 0)
                throw new ArgumentOutOfRangeException(nameof(importId));

            using var cn = Db.Open();
            using var tx = cn.BeginTransaction();
            using var cmd = cn.CreateCommand();

            cmd.Transaction = tx;
            cmd.CommandTimeout = 0;

            try
            {
                cmd.CommandText = @"
SET NOCOUNT ON;

DECLARE @ImportId bigint = @P_ImportId;

-- Delete only rows for this import where the column exists.
-- Use COL_LENGTH checks so we don't break on schema differences.

DECLARE @Tables TABLE (Name sysname NOT NULL);
INSERT INTO @Tables (Name) VALUES
('dbo.AMT_OPEN_BAL_STAGE'),
('dbo.AMT_OPEN_BAL_STAGE_A4'),
('dbo.BILL_SUMMARY_STAGE'),
('dbo.BILL_SUMMARY_STAGE_A4'),
('dbo.CHANGE_SUBSCRIBER_DTLS_STAGE'),
('dbo.CHANGE_SUBSCRIBER_DTLS_STAGE_A4'),
('dbo.COCNT_DTLS_STAGE'),
('dbo.COCNT_DTLS_STAGE_A4'),
('dbo.DDO_MASTER_STAGE'),
('dbo.DDO_MASTER_STAGE_A4'),
('dbo.INV_REDEM_DTLS_STAGE'),
('dbo.INV_REDEM_DTLS_STAGE_A4'),
('dbo.INVESTMENT_DETAILS_BLOCK1_STAGE'),
('dbo.INVESTMENT_DETAILS_BLOCK1_STAGE_A4'),
('dbo.NOM_DTLS_STAGE'),
('dbo.NOM_DTLS_STAGE_A4'),
('dbo.PRAN_MASTER_STAGE'),
('dbo.PRAN_MASTER_STAGE_A4'),
('dbo.SCHEME_PREF_DTLS_STAGE'),
('dbo.SCHEME_PREF_DTLS_STAGE_A4'),
('dbo.TOTAL_INV_REDEM_DTLS_STAGE'),
('dbo.TOTAL_INV_REDEM_DTLS_STAGE_A4'),
('dbo.AMT_OPEN_BAL_A4'),
('dbo.BILL_SUMMARY_A4'),
('dbo.CHANGE_SUBSCRIBER_DTLS_A4'),
('dbo.COCNT_DTLS_A4'),
('dbo.DDO_MASTER_A4'),
('dbo.INV_REDEM_DTLS_A4'),
('dbo.INVESTMENT_DETAILS_BLOCK1_A4'),
('dbo.NOM_DTLS_A4'),
('dbo.PRAN_MASTER_A4'),
('dbo.SCHEME_PREF_DTLS_A4'),
('dbo.TOTAL_INV_REDEM_DTLS_A4'),
('dbo.AMT_OPEN_BAL'),
('dbo.BILL_SUMMARY'),
('dbo.CHANGE_SUBSCRIBER_DTLS'),
('dbo.COCNT_DTLS'),
('dbo.DDO_MASTER'),
('dbo.INV_REDEM_DTLS'),
('dbo.INVESTMENT_DETAILS_BLOCK1'),
('dbo.NOM_DTLS'),
('dbo.PRAN_MASTER'),
('dbo.SCHEME_PREF_DTLS'),
('dbo.TOTAL_INV_REDEM_DTLS'),
('dbo.FilesHistory');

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

-- ImportHistory schema differs: default/APY DB usually uses Id as the import identifier.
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

IF OBJECT_ID('dbo.ExcludedPRAN', 'U') IS NOT NULL
BEGIN
    IF COL_LENGTH('dbo.ExcludedPRAN', 'ImportId') IS NOT NULL
        DELETE FROM dbo.ExcludedPRAN WHERE ImportId = @ImportId;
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

        public static void DeleteAllApyData()
        {
            using var cn = Db.Open();
            using var tx = cn.BeginTransaction();
            using var cmd = cn.CreateCommand();

            cmd.Transaction = tx;
            cmd.CommandTimeout = 0;

            try
            {
                cmd.CommandText = @"
SET NOCOUNT ON;

-- Staging tables
IF OBJECT_ID('dbo.AMT_OPEN_BAL_STAGE', 'U') IS NOT NULL DELETE FROM dbo.AMT_OPEN_BAL_STAGE;
IF OBJECT_ID('dbo.AMT_OPEN_BAL_STAGE_A4', 'U') IS NOT NULL DELETE FROM dbo.AMT_OPEN_BAL_STAGE_A4;
IF OBJECT_ID('dbo.BILL_SUMMARY_STAGE', 'U') IS NOT NULL DELETE FROM dbo.BILL_SUMMARY_STAGE;
IF OBJECT_ID('dbo.BILL_SUMMARY_STAGE_A4', 'U') IS NOT NULL DELETE FROM dbo.BILL_SUMMARY_STAGE_A4;
IF OBJECT_ID('dbo.CHANGE_SUBSCRIBER_DTLS_STAGE', 'U') IS NOT NULL DELETE FROM dbo.CHANGE_SUBSCRIBER_DTLS_STAGE;
IF OBJECT_ID('dbo.CHANGE_SUBSCRIBER_DTLS_STAGE_A4', 'U') IS NOT NULL DELETE FROM dbo.CHANGE_SUBSCRIBER_DTLS_STAGE_A4;
IF OBJECT_ID('dbo.COCNT_DTLS_STAGE', 'U') IS NOT NULL DELETE FROM dbo.COCNT_DTLS_STAGE;
IF OBJECT_ID('dbo.COCNT_DTLS_STAGE_A4', 'U') IS NOT NULL DELETE FROM dbo.COCNT_DTLS_STAGE_A4;
IF OBJECT_ID('dbo.DDO_MASTER_STAGE', 'U') IS NOT NULL DELETE FROM dbo.DDO_MASTER_STAGE;
IF OBJECT_ID('dbo.DDO_MASTER_STAGE_A4', 'U') IS NOT NULL DELETE FROM dbo.DDO_MASTER_STAGE_A4;
IF OBJECT_ID('dbo.INV_REDEM_DTLS_STAGE', 'U') IS NOT NULL DELETE FROM dbo.INV_REDEM_DTLS_STAGE;
IF OBJECT_ID('dbo.INV_REDEM_DTLS_STAGE_A4', 'U') IS NOT NULL DELETE FROM dbo.INV_REDEM_DTLS_STAGE_A4;
IF OBJECT_ID('dbo.INVESTMENT_DETAILS_BLOCK1_STAGE', 'U') IS NOT NULL DELETE FROM dbo.INVESTMENT_DETAILS_BLOCK1_STAGE;
IF OBJECT_ID('dbo.INVESTMENT_DETAILS_BLOCK1_STAGE_A4', 'U') IS NOT NULL DELETE FROM dbo.INVESTMENT_DETAILS_BLOCK1_STAGE_A4;
IF OBJECT_ID('dbo.NOM_DTLS_STAGE', 'U') IS NOT NULL DELETE FROM dbo.NOM_DTLS_STAGE;
IF OBJECT_ID('dbo.NOM_DTLS_STAGE_A4', 'U') IS NOT NULL DELETE FROM dbo.NOM_DTLS_STAGE_A4;
IF OBJECT_ID('dbo.PRAN_MASTER_STAGE', 'U') IS NOT NULL DELETE FROM dbo.PRAN_MASTER_STAGE;
IF OBJECT_ID('dbo.PRAN_MASTER_STAGE_A4', 'U') IS NOT NULL DELETE FROM dbo.PRAN_MASTER_STAGE_A4;
IF OBJECT_ID('dbo.SCHEME_PREF_DTLS_STAGE', 'U') IS NOT NULL DELETE FROM dbo.SCHEME_PREF_DTLS_STAGE;
IF OBJECT_ID('dbo.SCHEME_PREF_DTLS_STAGE_A4', 'U') IS NOT NULL DELETE FROM dbo.SCHEME_PREF_DTLS_STAGE_A4;
IF OBJECT_ID('dbo.TOTAL_INV_REDEM_DTLS_STAGE', 'U') IS NOT NULL DELETE FROM dbo.TOTAL_INV_REDEM_DTLS_STAGE;
IF OBJECT_ID('dbo.TOTAL_INV_REDEM_DTLS_STAGE_A4', 'U') IS NOT NULL DELETE FROM dbo.TOTAL_INV_REDEM_DTLS_STAGE_A4;

-- A4 tables
IF OBJECT_ID('dbo.AMT_OPEN_BAL_A4', 'U') IS NOT NULL DELETE FROM dbo.AMT_OPEN_BAL_A4;
IF OBJECT_ID('dbo.BILL_SUMMARY_A4', 'U') IS NOT NULL DELETE FROM dbo.BILL_SUMMARY_A4;
IF OBJECT_ID('dbo.CHANGE_SUBSCRIBER_DTLS_A4', 'U') IS NOT NULL DELETE FROM dbo.CHANGE_SUBSCRIBER_DTLS_A4;
IF OBJECT_ID('dbo.COCNT_DTLS_A4', 'U') IS NOT NULL DELETE FROM dbo.COCNT_DTLS_A4;
IF OBJECT_ID('dbo.DDO_MASTER_A4', 'U') IS NOT NULL DELETE FROM dbo.DDO_MASTER_A4;
IF OBJECT_ID('dbo.INV_REDEM_DTLS_A4', 'U') IS NOT NULL DELETE FROM dbo.INV_REDEM_DTLS_A4;
IF OBJECT_ID('dbo.INVESTMENT_DETAILS_BLOCK1_A4', 'U') IS NOT NULL DELETE FROM dbo.INVESTMENT_DETAILS_BLOCK1_A4;
IF OBJECT_ID('dbo.NOM_DTLS_A4', 'U') IS NOT NULL DELETE FROM dbo.NOM_DTLS_A4;
IF OBJECT_ID('dbo.PRAN_MASTER_A4', 'U') IS NOT NULL DELETE FROM dbo.PRAN_MASTER_A4;
IF OBJECT_ID('dbo.SCHEME_PREF_DTLS_A4', 'U') IS NOT NULL DELETE FROM dbo.SCHEME_PREF_DTLS_A4;
IF OBJECT_ID('dbo.TOTAL_INV_REDEM_DTLS_A4', 'U') IS NOT NULL DELETE FROM dbo.TOTAL_INV_REDEM_DTLS_A4;

-- Main tables
IF OBJECT_ID('dbo.AMT_OPEN_BAL', 'U') IS NOT NULL DELETE FROM dbo.AMT_OPEN_BAL;
IF OBJECT_ID('dbo.BILL_SUMMARY', 'U') IS NOT NULL DELETE FROM dbo.BILL_SUMMARY;
IF OBJECT_ID('dbo.CHANGE_SUBSCRIBER_DTLS', 'U') IS NOT NULL DELETE FROM dbo.CHANGE_SUBSCRIBER_DTLS;
IF OBJECT_ID('dbo.COCNT_DTLS', 'U') IS NOT NULL DELETE FROM dbo.COCNT_DTLS;
IF OBJECT_ID('dbo.DDO_MASTER', 'U') IS NOT NULL DELETE FROM dbo.DDO_MASTER;
IF OBJECT_ID('dbo.INV_REDEM_DTLS', 'U') IS NOT NULL DELETE FROM dbo.INV_REDEM_DTLS;
IF OBJECT_ID('dbo.INVESTMENT_DETAILS_BLOCK1', 'U') IS NOT NULL DELETE FROM dbo.INVESTMENT_DETAILS_BLOCK1;
IF OBJECT_ID('dbo.NOM_DTLS', 'U') IS NOT NULL DELETE FROM dbo.NOM_DTLS;
IF OBJECT_ID('dbo.PRAN_MASTER', 'U') IS NOT NULL DELETE FROM dbo.PRAN_MASTER;
IF OBJECT_ID('dbo.SCHEME_PREF_DTLS', 'U') IS NOT NULL DELETE FROM dbo.SCHEME_PREF_DTLS;
IF OBJECT_ID('dbo.TOTAL_INV_REDEM_DTLS', 'U') IS NOT NULL DELETE FROM dbo.TOTAL_INV_REDEM_DTLS;

-- Import history tables
IF OBJECT_ID('dbo.FilesHistory', 'U') IS NOT NULL DELETE FROM dbo.FilesHistory;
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
