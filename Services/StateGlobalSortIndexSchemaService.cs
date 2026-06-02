using Microsoft.Data.SqlClient;
using NSDL_Protean_DNF.Infrastructure;
using System;
using System.Data;
using System.Text.RegularExpressions;

namespace NSDL_Protean_DNF.Services
{
    public static class StateGlobalSortIndexSchemaService
    {
        private static readonly Regex CreateOrAlterProcedureRegex = new Regex(
            @"CREATE\s+OR\s+ALTER\s+PROCEDURE",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        public static void EnsureSchema(Func<SqlConnection> openConnection, string logTag)
        {
            if (openConnection == null)
                throw new ArgumentNullException(nameof(openConnection));

            var tag = string.IsNullOrWhiteSpace(logTag) ? nameof(StateGlobalSortIndexSchemaService) : logTag;

            using var cn = openConnection();
            Execute(cn, CreateTableSql);
            Execute(cn, CreateLookupIndexSql);
            Execute(cn, CreateSelectorCountsProcedureSql);

            LogHelper.LogInfo(tag, "State global sort index schema verification completed.");
        }

        private static void Execute(SqlConnection cn, string sql)
        {
            if (ContainsCreateOrAlterProcedure(sql))
            {
                ExecuteProcedureBatchCompat(cn, sql);
                return;
            }

            using var cmd = cn.CreateCommand();
            cmd.CommandType = CommandType.Text;
            cmd.CommandTimeout = 1800;
            cmd.CommandText = sql;
            cmd.ExecuteNonQuery();
        }

        private static bool ContainsCreateOrAlterProcedure(string sql)
        {
            return !string.IsNullOrWhiteSpace(sql) && CreateOrAlterProcedureRegex.IsMatch(sql);
        }

        private static void ExecuteProcedureBatchCompat(SqlConnection cn, string sql)
        {
            if (string.IsNullOrWhiteSpace(sql))
                return;

            var matches = CreateOrAlterProcedureRegex.Matches(sql);
            if (matches.Count == 0)
                return;

            for (var i = 0; i < matches.Count; i++)
            {
                var start = matches[i].Index;
                var end = i + 1 < matches.Count ? matches[i + 1].Index : sql.Length;
                var statement = sql.Substring(start, end - start).Trim();
                ExecuteSingleProcedureCompat(cn, statement, matches[i].Length);
            }
        }

        private static void ExecuteSingleProcedureCompat(SqlConnection cn, string createOrAlterSql, int markerLength)
        {
            if (string.IsNullOrWhiteSpace(createOrAlterSql) || markerLength <= 0 || createOrAlterSql.Length <= markerLength)
                return;

            var afterMarker = createOrAlterSql.Substring(markerLength).TrimStart();
            var procName = ExtractProcedureName(afterMarker);
            if (string.IsNullOrWhiteSpace(procName))
                throw new InvalidOperationException("Unable to resolve procedure name from SQL definition.");

            // SQL Server compatibility-safe create-or-alter:
            // 1) create a stub if missing, 2) apply ALTER PROCEDURE definition.
            using (var ensureCmd = cn.CreateCommand())
            {
                ensureCmd.CommandType = CommandType.Text;
                ensureCmd.CommandTimeout = 1800;
                ensureCmd.CommandText = $@"
IF OBJECT_ID('{procName}', 'P') IS NULL
    EXEC(N'CREATE PROCEDURE {procName} AS BEGIN SET NOCOUNT ON; END;');";
                ensureCmd.ExecuteNonQuery();
            }

            using (var alterCmd = cn.CreateCommand())
            {
                alterCmd.CommandType = CommandType.Text;
                alterCmd.CommandTimeout = 1800;
                alterCmd.CommandText = "ALTER PROCEDURE " + afterMarker;
                alterCmd.ExecuteNonQuery();
            }
        }

        private static string ExtractProcedureName(string sqlAfterProcedureKeyword)
        {
            if (string.IsNullOrWhiteSpace(sqlAfterProcedureKeyword))
                return null;

            var end = 0;
            while (end < sqlAfterProcedureKeyword.Length)
            {
                var ch = sqlAfterProcedureKeyword[end];
                if (char.IsWhiteSpace(ch) || ch == '(')
                    break;

                end++;
            }

            if (end <= 0)
                return null;

            return sqlAfterProcedureKeyword.Substring(0, end).Trim();
        }

        private const string CreateTableSql = @"
IF OBJECT_ID('dbo.State_GlobalSortIndex', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.State_GlobalSortIndex
    (
        ImportId BIGINT NOT NULL,
        TierNo TINYINT NOT NULL,
        Category VARCHAR(20) NOT NULL,
        RowNo INT NOT NULL,
        PRAN BIGINT NOT NULL,
        RW INT NULL,
        SID BIGINT NULL,
        CreatedAtUtc DATETIME2(3) NOT NULL CONSTRAINT DF_State_GlobalSortIndex_CreatedAtUtc DEFAULT SYSUTCDATETIME(),
        RefreshedAtUtc DATETIME2(3) NOT NULL CONSTRAINT DF_State_GlobalSortIndex_RefreshedAtUtc DEFAULT SYSUTCDATETIME(),
        CONSTRAINT PK_State_GlobalSortIndex PRIMARY KEY CLUSTERED (ImportId, TierNo, Category, RowNo),
        CONSTRAINT UQ_State_GlobalSortIndex_PRAN UNIQUE (ImportId, TierNo, Category, PRAN),
        CONSTRAINT CK_State_GlobalSortIndex_Tier CHECK (TierNo BETWEEN 1 AND 5),
        CONSTRAINT CK_State_GlobalSortIndex_Category CHECK (Category IN ('SUBSCRIBER','NON_SUBSCRIBER','SCHEME'))
    );
END;";

        private const string CreateLookupIndexSql = @"
IF OBJECT_ID('dbo.State_GlobalSortIndex', 'U') IS NOT NULL
AND NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID('dbo.State_GlobalSortIndex')
      AND name = 'IX_State_GlobalSortIndex_Lookup'
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_State_GlobalSortIndex_Lookup
    ON dbo.State_GlobalSortIndex (ImportId, TierNo, Category)
    INCLUDE (PRAN, RowNo, RW, SID, RefreshedAtUtc);
END;";

        private const string CreateSelectorCountsProcedureSql = @"
CREATE OR ALTER PROCEDURE dbo.usp_GetStateSelectorCounts
(
    @TierNo INT,
    @Category VARCHAR(20),
    @MaxImports INT = 200
)
AS
BEGIN
    SET NOCOUNT ON;

    SET @Category = UPPER(LTRIM(RTRIM(@Category)));
    IF @MaxImports IS NULL OR @MaxImports <= 0
        SET @MaxImports = 200;

    DECLARE @UniverseView SYSNAME =
        CASE
            WHEN @TierNo = 1 AND @Category = 'SUBSCRIBER' THEN 'dbo.vw_State_T1SubscriberUniverse'
            WHEN @TierNo = 1 AND @Category = 'NON_SUBSCRIBER' THEN 'dbo.vw_State_T1NonSubscriberUniverse'
            WHEN @TierNo = 1 AND @Category = 'SCHEME' THEN 'dbo.vw_State_T1SchemeUniverse'
            WHEN @TierNo = 2 AND @Category = 'SUBSCRIBER' THEN 'dbo.vw_State_T2SubscriberUniverse'
            WHEN @TierNo = 2 AND @Category = 'NON_SUBSCRIBER' THEN 'dbo.vw_State_T2NonSubscriberUniverse'
            WHEN @TierNo = 2 AND @Category = 'SCHEME' THEN 'dbo.vw_State_T2SchemeUniverse'
            ELSE NULL
        END;

    IF @UniverseView IS NULL OR OBJECT_ID(@UniverseView, 'V') IS NULL
    BEGIN
        SELECT CAST(NULL AS BIGINT) AS ImportId, CAST(0 AS INT) AS TotalCount WHERE 1 = 0;
        RETURN;
    END;

    DECLARE @SchemaName SYSNAME = ISNULL(PARSENAME(@UniverseView, 2), 'dbo');
    DECLARE @ObjectName SYSNAME = PARSENAME(@UniverseView, 1);

    DECLARE @Sql NVARCHAR(MAX) = N'
;WITH TopImports AS
(
    SELECT TOP (@TopN) TRY_CAST(ih.ImportId AS BIGINT) AS ImportId
    FROM dbo.ImportHistory ih
    WHERE TRY_CAST(ih.ImportId AS BIGINT) IS NOT NULL
    ORDER BY TRY_CAST(ih.ImportId AS BIGINT) DESC
)
SELECT
    ti.ImportId,
    CAST(COUNT(DISTINCT TRY_CAST(u.PRAN AS BIGINT)) AS INT) AS TotalCount
FROM TopImports ti
LEFT JOIN ' + QUOTENAME(@SchemaName) + N'.' + QUOTENAME(@ObjectName) + N' u
    ON TRY_CAST(u.ImportId AS BIGINT) = ti.ImportId
   AND TRY_CAST(u.PRAN AS BIGINT) IS NOT NULL
GROUP BY ti.ImportId
ORDER BY ti.ImportId DESC;';

    EXEC sp_executesql @Sql, N'@TopN INT', @TopN = @MaxImports;
END;";
    }
}
