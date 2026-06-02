using Microsoft.Data.SqlClient;
using NSDL_Protean_DNF.Infrastructure;
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace NSDL_Protean_DNF.Services
{
    public sealed class ExcludedPranImportResult
    {
        public int Inserted { get; set; }
        public int Updated { get; set; }
        public int Skipped { get; set; }
        public int Errors { get; set; }
        public List<string> Messages { get; } = new List<string>();
    }

    public sealed class ExcludedPranImportProgress
    {
        public int TotalRows { get; set; }
        public int ProcessedRows { get; set; }
        public int CurrentRowNumber { get; set; }
        public long? CurrentPran { get; set; }
        public string CurrentStatus { get; set; }
        public int Inserted { get; set; }
        public int Updated { get; set; }
        public int Skipped { get; set; }
        public int Errors { get; set; }
    }

    internal sealed class ExcludedPranColumn
    {
        public string Name { get; set; }
        public string TypeName { get; set; }
        public bool IsIdentity { get; set; }
        public bool IsComputed { get; set; }
        public bool IsNullable { get; set; }
    }

    public sealed class ExcludedPranService
    {
        private const string TableName = "ExcludedPRAN";
        private const string ImportLogFile = "ExcludedPranImport.txt";
        private const int MaxImportMessages = 50;

        private readonly Func<SqlConnection> _openConnection;
        private readonly string _logTag;
        private Dictionary<string, ExcludedPranColumn> _schemaCache;

        public ExcludedPranService(Func<SqlConnection> openConnection, string logTag)
        {
            _openConnection = openConnection ?? throw new ArgumentNullException(nameof(openConnection));
            _logTag = string.IsNullOrWhiteSpace(logTag) ? nameof(ExcludedPranService) : logTag;
        }

        public static void EnsureSchema(Func<SqlConnection> openConnection, string logTag)
        {
            var service = new ExcludedPranService(openConnection, logTag);
            using var cn = service.OpenAndEnsureSchema();
        }

        public DataTable LoadExcluded()
        {
            using var cn = OpenAndEnsureSchema();
            var schema = GetSchema(cn);

            var idExpr = BuildPranSelectExpression(schema);
            var duplicateExpr = schema.ContainsKey("DuplicateCount") ? "[DuplicateCount]" : "CAST(NULL AS int)";
            var reasonExpr = schema.ContainsKey("Reason") ? "[Reason]" : "CAST(NULL AS nvarchar(4000))";
            var excludedOnExpr = schema.ContainsKey("ExcludedOn") ? "[ExcludedOn]" : "CAST(NULL AS datetime2)";
            var orderExpr = schema.ContainsKey("ExcludedOn")
                ? "[ExcludedOn] DESC"
                : idExpr + " DESC";

            using var cmd = cn.CreateCommand();
            cmd.CommandText = $@"
SELECT
    {idExpr} AS PRAN,
    {duplicateExpr} AS DuplicateCount,
    {reasonExpr} AS Reason,
    {excludedOnExpr} AS ExcludedOn
FROM dbo.{Quote(TableName)}
ORDER BY {orderExpr};";

            var dt = new DataTable();
            using var da = new SqlDataAdapter(cmd);
            da.Fill(dt);
            return dt;
        }

        public bool ExistsInSource(long pran)
        {
            using var cn = OpenAndEnsureSchema();
            return ExistsInMasterTable(cn, "PRAN_MASTER", pran) || ExistsInMasterTable(cn, "PRAN_MASTER_A4", pran);
        }

        public bool IsAlreadyExcluded(long pran)
        {
            using var cn = OpenAndEnsureSchema();
            var schema = GetSchema(cn);
            var predicate = BuildPranMatchPredicate(schema, "@pran");

            if (string.IsNullOrWhiteSpace(predicate))
                return false;

            using var cmd = cn.CreateCommand();
            cmd.CommandText = $"SELECT TOP 1 1 FROM dbo.{Quote(TableName)} WHERE {predicate};";
            cmd.Parameters.Add("@pran", SqlDbType.BigInt).Value = pran;
            return cmd.ExecuteScalar() != null;
        }

        public void Exclude(long pran, string reason)
        {
            using var cn = OpenAndEnsureSchema();
            var schema = GetSchema(cn);
            var predicate = BuildPranMatchPredicate(schema, "@pran");

            if (string.IsNullOrWhiteSpace(predicate))
                throw new InvalidOperationException("Unable to identify PRAN key columns in ExcludedPRAN table.");

            var insertColumns = new List<string>();
            var insertValues = new List<string>();

            if (CanWriteColumn(schema, "Id"))
            {
                insertColumns.Add("[Id]");
                insertValues.Add("@id");
            }

            if (CanWriteColumn(schema, "PRAN"))
            {
                insertColumns.Add("[PRAN]");
                insertValues.Add("@pranColumn");
            }

            if (CanWriteColumn(schema, "DuplicateCount"))
            {
                insertColumns.Add("[DuplicateCount]");
                insertValues.Add("@duplicateCount");
            }

            if (CanWriteColumn(schema, "Reason"))
            {
                insertColumns.Add("[Reason]");
                insertValues.Add("@reason");
            }

            if (CanWriteColumn(schema, "ExcludedOn"))
            {
                insertColumns.Add("[ExcludedOn]");
                insertValues.Add("SYSUTCDATETIME()");
            }

            if (insertColumns.Count == 0)
                throw new InvalidOperationException("No writable columns were found in ExcludedPRAN table.");

            using var cmd = cn.CreateCommand();
            cmd.CommandText = $@"
IF NOT EXISTS (SELECT 1 FROM dbo.{Quote(TableName)} WHERE {predicate})
BEGIN
    INSERT INTO dbo.{Quote(TableName)} ({string.Join(", ", insertColumns)})
    VALUES ({string.Join(", ", insertValues)});
END";

            cmd.Parameters.Add("@pran", SqlDbType.BigInt).Value = pran;
            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = pran;
            cmd.Parameters.Add("@pranColumn", SqlDbType.BigInt).Value = pran;
            cmd.Parameters.Add("@duplicateCount", SqlDbType.Int).Value = 1;
            cmd.Parameters.Add("@reason", SqlDbType.NVarChar, 512).Value = string.IsNullOrWhiteSpace(reason) ? "Manually excluded" : reason.Trim();
            cmd.ExecuteNonQuery();
        }

        public bool Include(long pran)
        {
            using var cn = OpenAndEnsureSchema();
            var schema = GetSchema(cn);
            var predicate = BuildPranMatchPredicate(schema, "@pran");

            if (string.IsNullOrWhiteSpace(predicate))
                return false;

            using var cmd = cn.CreateCommand();
            cmd.CommandText = $"DELETE FROM dbo.{Quote(TableName)} WHERE {predicate};";
            cmd.Parameters.Add("@pran", SqlDbType.BigInt).Value = pran;
            return cmd.ExecuteNonQuery() > 0;
        }

        public ExcludedPranImportResult ImportFromExcel(string excelPath, Action<ExcludedPranImportProgress> progress = null)
        {
            var result = new ExcludedPranImportResult();
            var importStartedAt = DateTime.UtcNow;

            try
            {
                if (string.IsNullOrWhiteSpace(excelPath))
                    throw new ArgumentException("Excel file path is required.", nameof(excelPath));

                var normalizedPath = excelPath.Trim();
                var extension = (Path.GetExtension(normalizedPath) ?? string.Empty).Trim();

                LogImportInfo($"Import requested. File='{normalizedPath}'.");

                if (!File.Exists(normalizedPath))
                {
                    LogImportWarning($"Import failed. Excel file not found: '{normalizedPath}'.");
                    throw new FileNotFoundException("Excel file not found.", normalizedPath);
                }

                if (!IsSupportedExcelExtension(extension))
                {
                    LogImportWarning($"Import failed. Unsupported extension '{extension}' for '{normalizedPath}'.");
                    throw new InvalidOperationException("Unsupported Excel format. Please save the file as .xlsx or .xlsm and retry.");
                }

                var workbook = ExcelSheetReader.ReadFirstSheet(normalizedPath);
                LogImportInfo($"Excel read completed. HeaderCount={workbook.Headers.Count}, DataRows={workbook.Rows.Count}, Headers=[{JoinForLog(workbook.Headers)}].");

                if (workbook.Rows.Count == 0)
                {
                    LogImportWarning("Import cancelled. Excel had no data rows after the header row.");
                    throw new InvalidOperationException("The selected Excel file does not contain any data rows.");
                }

                using var cn = OpenAndEnsureSchema();
                var schema = GetSchema(cn);
                var writable = schema.Values.Where(column => !column.IsIdentity && !column.IsComputed).ToList();

                var matchedByHeader = writable
                    .Where(column => HasMatchingHeader(workbook.Headers, column.Name))
                    .ToList();

                if (matchedByHeader.Count == 0)
                {
                    var dbHeaders = writable.Select(column => column.Name).ToList();
                    LogImportWarning(
                        "Import failed. No matching columns between Excel and ExcludedPRAN. " +
                        $"ExcelHeaders=[{JoinForLog(workbook.Headers)}], DbColumns=[{JoinForLog(dbHeaders)}].");
                    throw new InvalidOperationException(
                        "No matching columns were found between Excel headers and ExcludedPRAN table. " +
                        "Ensure the sheet has headers like PRAN, Id, DuplicateCount, Reason, etc.");
                }

                var updateColumns = matchedByHeader
                    .Where(column => !IsPranKeyColumn(column.Name))
                    .ToList();

                LogImportInfo(
                    $"Column mapping resolved. MatchedColumns=[{JoinForLog(matchedByHeader.Select(column => column.Name))}], " +
                    $"UpdateColumns=[{JoinForLog(updateColumns.Select(column => column.Name))}].");

                using var tx = cn.BeginTransaction();
                var rowNumber = 1; // first data row is Excel row 2
                var processedRows = 0;
                var totalRows = workbook.Rows.Count;
                var upsertSql = BuildUpsertSql(schema, updateColumns);
                using var cmd = cn.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText = upsertSql;

                AddOrUpdateParameter(cmd, "@pranKey", SqlDbType.BigInt, 0L);
                AddOrUpdateParameter(cmd, "@id", SqlDbType.BigInt, 0L);
                AddOrUpdateParameter(cmd, "@pranColumn", SqlDbType.BigInt, 0L);

                if (CanWriteColumn(schema, "DuplicateCount"))
                    AddOrUpdateParameter(cmd, "@duplicateCount", SqlDbType.Int, 1);

                if (CanWriteColumn(schema, "Reason"))
                    AddOrUpdateParameter(cmd, "@reason", SqlDbType.NVarChar, "Imported from Excel", 512);

                foreach (var column in updateColumns)
                {
                    var parameterName = "@" + ToParameterName(column.Name);
                    AddOrUpdateParameter(cmd, parameterName, DBNull.Value);
                }

                foreach (var row in workbook.Rows)
                {
                    rowNumber++;
                    processedRows++;
                    long? currentPranForProgress = null;
                    try
                    {
                        var keyRaw = GetFirstMatchingValue(row, "Id", "ID", "PRAN", "Pran", "SrNo", "Sr No", "SerialNo", "Serial No");
                        if (!TryParsePran(keyRaw, out var pran))
                        {
                            result.Skipped++;
                            AddImportMessage(result, $"Row {rowNumber}: skipped because PRAN/Id could not be parsed.");
                            LogImportWarning(
                                $"Row {rowNumber} skipped. Missing/invalid key. " +
                                $"Id='{GetFirstMatchingValue(row, "Id", "ID", "SrNo", "Sr No", "SerialNo", "Serial No")}', " +
                                $"PRAN='{GetFirstMatchingValue(row, "PRAN", "Pran")}'.");
                            ReportImportProgress(progress, totalRows, processedRows, rowNumber, null, "Skipped", result);
                            continue;
                        }

                        currentPranForProgress = pran;

                        AddOrUpdateParameter(cmd, "@pranKey", SqlDbType.BigInt, pran);
                        AddOrUpdateParameter(cmd, "@id", SqlDbType.BigInt, pran);
                        AddOrUpdateParameter(cmd, "@pranColumn", SqlDbType.BigInt, pran);

                        if (CanWriteColumn(schema, "DuplicateCount"))
                        {
                            var duplicateRaw = GetFirstMatchingValue(row, "DuplicateCount", "Duplicate Count");
                            var duplicateCount = TryParseInt(duplicateRaw, out var parsedCount) ? parsedCount : 1;
                            AddOrUpdateParameter(cmd, "@duplicateCount", SqlDbType.Int, duplicateCount);
                        }

                        if (CanWriteColumn(schema, "Reason"))
                        {
                            var reasonRaw = GetFirstMatchingValue(row, "Reason");
                            var reason = string.IsNullOrWhiteSpace(reasonRaw) ? "Imported from Excel" : reasonRaw.Trim();
                            AddOrUpdateParameter(cmd, "@reason", SqlDbType.NVarChar, reason, 512);
                        }

                        foreach (var column in updateColumns)
                        {
                            var rawValue = GetFirstMatchingValue(row, column.Name);
                            var parameterName = "@" + ToParameterName(column.Name);
                            AddOrUpdateParameter(cmd, parameterName, ConvertToDbValue(rawValue, column));
                        }

                        var inserted = Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                        if (inserted == 1)
                        {
                            result.Inserted++;
                            if (ShouldReportProgress("Inserted", processedRows, totalRows))
                                ReportImportProgress(progress, totalRows, processedRows, rowNumber, currentPranForProgress, "Inserted", result);
                        }
                        else
                        {
                            result.Updated++;
                            if (ShouldReportProgress("Updated", processedRows, totalRows))
                                ReportImportProgress(progress, totalRows, processedRows, rowNumber, currentPranForProgress, "Updated", result);
                        }
                    }
                    catch (Exception ex)
                    {
                        result.Errors++;
                        var rowMessage = $"Row {rowNumber}: import failed. {ex.Message}";
                        AddImportMessage(result, rowMessage);
                        LogHelper.LogErrorToFile(
                            ImportLogFile,
                            _logTag,
                            rowMessage + Environment.NewLine + ex);
                        ReportImportProgress(progress, totalRows, processedRows, rowNumber, currentPranForProgress, "Error", result);
                    }
                }

                tx.Commit();

                var elapsed = DateTime.UtcNow - importStartedAt;
                LogImportInfo(
                    $"Import completed. Inserted={result.Inserted}, Updated={result.Updated}, " +
                    $"Skipped={result.Skipped}, Errors={result.Errors}, DurationMs={(int)elapsed.TotalMilliseconds}.");

                if (result.Inserted == 0 && result.Updated == 0)
                {
                    LogImportWarning(
                        "Import finished with zero applied rows. " +
                        $"Skipped={result.Skipped}, Errors={result.Errors}. " +
                        "Check row keys (PRAN/Id), header names, and value formats.");
                }

                return result;
            }
            catch (Exception ex)
            {
                LogHelper.LogErrorToFile(
                    ImportLogFile,
                    _logTag,
                    $"Import aborted. File='{excelPath}'.{Environment.NewLine}{ex}");
                throw;
            }
        }

        private SqlConnection OpenAndEnsureSchema()
        {
            var cn = _openConnection();
            EnsureExcludedTableSchema(cn);
            return cn;
        }

        private void EnsureExcludedTableSchema(SqlConnection cn)
        {
            using (var cmd = cn.CreateCommand())
            {
                cmd.CommandText = @"
IF OBJECT_ID('dbo.ExcludedPRAN', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.ExcludedPRAN
    (
        Id bigint NULL,
        PRAN bigint NULL,
        DuplicateCount int NULL,
        Reason nvarchar(512) NULL,
        ExcludedOn datetime2(0) NOT NULL CONSTRAINT DF_ExcludedPRAN_ExcludedOn DEFAULT SYSUTCDATETIME()
    );
END";
                cmd.ExecuteNonQuery();
            }

            var columns = QueryColumnMap(cn);

            EnsureColumn(cn, columns, "Id", "ALTER TABLE dbo.ExcludedPRAN ADD Id bigint NULL;");
            EnsureColumn(cn, columns, "PRAN", "ALTER TABLE dbo.ExcludedPRAN ADD PRAN bigint NULL;");
            EnsureColumn(cn, columns, "DuplicateCount", "ALTER TABLE dbo.ExcludedPRAN ADD DuplicateCount int NULL;");
            EnsureColumn(cn, columns, "Reason", "ALTER TABLE dbo.ExcludedPRAN ADD Reason nvarchar(512) NULL;");
            EnsureColumn(cn, columns, "ExcludedOn", "ALTER TABLE dbo.ExcludedPRAN ADD ExcludedOn datetime2(0) NULL;");

            using (var syncCmd = cn.CreateCommand())
            {
                syncCmd.CommandText = @"
UPDATE dbo.ExcludedPRAN
SET Id = COALESCE(Id, TRY_CAST(PRAN AS bigint)),
    PRAN = COALESCE(PRAN, TRY_CAST(Id AS bigint)),
    ExcludedOn = COALESCE(ExcludedOn, SYSUTCDATETIME()),
    DuplicateCount = COALESCE(DuplicateCount, 1)
WHERE Id IS NULL OR PRAN IS NULL OR ExcludedOn IS NULL OR DuplicateCount IS NULL;";
                syncCmd.ExecuteNonQuery();
            }

            _schemaCache = QueryColumnMap(cn);
        }

        private void EnsureColumn(SqlConnection cn, IReadOnlyDictionary<string, ExcludedPranColumn> columns, string name, string alterSql)
        {
            if (columns.ContainsKey(name))
                return;

            using var cmd = cn.CreateCommand();
            cmd.CommandText = alterSql;
            cmd.ExecuteNonQuery();
        }

        private Dictionary<string, ExcludedPranColumn> GetSchema(SqlConnection cn)
        {
            if (_schemaCache != null)
                return _schemaCache;

            _schemaCache = QueryColumnMap(cn);
            return _schemaCache;
        }

        private static Dictionary<string, ExcludedPranColumn> QueryColumnMap(SqlConnection cn)
        {
            var map = new Dictionary<string, ExcludedPranColumn>(StringComparer.OrdinalIgnoreCase);

            using var cmd = cn.CreateCommand();
            cmd.CommandText = @"
SELECT
    c.name,
    ty.name AS TypeName,
    c.is_identity,
    c.is_computed,
    c.is_nullable
FROM sys.columns c
INNER JOIN sys.types ty
    ON c.user_type_id = ty.user_type_id
WHERE c.object_id = OBJECT_ID('dbo.ExcludedPRAN')
ORDER BY c.column_id;";

            using var rdr = cmd.ExecuteReader();
            while (rdr.Read())
            {
                var column = new ExcludedPranColumn
                {
                    Name = rdr.GetString(0),
                    TypeName = rdr.GetString(1),
                    IsIdentity = rdr.GetBoolean(2),
                    IsComputed = rdr.GetBoolean(3),
                    IsNullable = rdr.GetBoolean(4)
                };

                map[column.Name] = column;
            }

            return map;
        }

        private static bool CanWriteColumn(IReadOnlyDictionary<string, ExcludedPranColumn> schema, string column)
        {
            return schema.TryGetValue(column, out var info) && !info.IsIdentity && !info.IsComputed;
        }

        private static string BuildPranSelectExpression(IReadOnlyDictionary<string, ExcludedPranColumn> schema)
        {
            var hasId = schema.ContainsKey("Id");
            var hasPran = schema.ContainsKey("PRAN");

            if (hasId && hasPran)
                return "COALESCE(TRY_CAST([Id] AS bigint), TRY_CAST([PRAN] AS bigint))";
            if (hasId)
                return "TRY_CAST([Id] AS bigint)";
            if (hasPran)
                return "TRY_CAST([PRAN] AS bigint)";

            return "CAST(NULL AS bigint)";
        }

        private static string BuildPranMatchPredicate(IReadOnlyDictionary<string, ExcludedPranColumn> schema, string parameterName)
        {
            var conditions = new List<string>();

            if (schema.ContainsKey("Id"))
                conditions.Add($"TRY_CAST([Id] AS bigint) = {parameterName}");

            if (schema.ContainsKey("PRAN"))
                conditions.Add($"TRY_CAST([PRAN] AS bigint) = {parameterName}");

            return string.Join(" OR ", conditions);
        }

        private static bool ExistsInMasterTable(SqlConnection cn, string tableName, long pran)
        {
            if (!TableExists(cn, tableName))
                return false;

            var keyColumn = ResolveMasterPranColumn(cn, tableName);
            if (string.IsNullOrWhiteSpace(keyColumn))
                return false;

            using var cmd = cn.CreateCommand();
            cmd.CommandText = $"SELECT TOP 1 1 FROM dbo.{Quote(tableName)} WHERE TRY_CAST({Quote(keyColumn)} AS bigint) = @pran;";
            cmd.Parameters.Add("@pran", SqlDbType.BigInt).Value = pran;
            return cmd.ExecuteScalar() != null;
        }

        private static bool TableExists(SqlConnection cn, string tableName)
        {
            using var cmd = cn.CreateCommand();
            cmd.CommandText = "SELECT 1 FROM sys.tables t INNER JOIN sys.schemas s ON t.schema_id = s.schema_id WHERE s.name = 'dbo' AND t.name = @table;";
            cmd.Parameters.Add("@table", SqlDbType.NVarChar, 128).Value = tableName;
            return cmd.ExecuteScalar() != null;
        }

        private static string ResolveMasterPranColumn(SqlConnection cn, string tableName)
        {
            using var cmd = cn.CreateCommand();
            cmd.CommandText = @"
SELECT TOP 1 c.name
FROM sys.columns c
INNER JOIN sys.tables t ON c.object_id = t.object_id
INNER JOIN sys.schemas s ON t.schema_id = s.schema_id
WHERE s.name = 'dbo'
  AND t.name = @table
  AND c.name IN ('Id', 'ID', 'PRAN', 'Pran')
ORDER BY CASE c.name WHEN 'Id' THEN 1 WHEN 'ID' THEN 2 WHEN 'PRAN' THEN 3 WHEN 'Pran' THEN 4 ELSE 5 END;";
            cmd.Parameters.Add("@table", SqlDbType.NVarChar, 128).Value = tableName;

            var result = cmd.ExecuteScalar();
            return result == null || result == DBNull.Value ? null : Convert.ToString(result, CultureInfo.InvariantCulture);
        }

        private static string BuildUpsertSql(
            IReadOnlyDictionary<string, ExcludedPranColumn> schema,
            IReadOnlyCollection<ExcludedPranColumn> updateColumns)
        {
            string setClause;
            if (updateColumns.Count == 0)
            {
                var fallback = schema.Values.FirstOrDefault(column => !column.IsIdentity && !column.IsComputed);
                if (fallback == null)
                    throw new InvalidOperationException("No writable columns were found in ExcludedPRAN table.");

                setClause = $"{Quote(fallback.Name)} = {Quote(fallback.Name)}";
            }
            else
            {
                setClause = string.Join(", ", updateColumns.Select(column => $"{Quote(column.Name)} = @{ToParameterName(column.Name)}"));
            }

            var insertColumns = new List<string>();
            var insertValues = new List<string>();

            if (CanWriteColumn(schema, "Id"))
            {
                insertColumns.Add("[Id]");
                insertValues.Add("@id");
            }

            if (CanWriteColumn(schema, "PRAN"))
            {
                insertColumns.Add("[PRAN]");
                insertValues.Add("@pranColumn");
            }

            foreach (var column in updateColumns)
            {
                insertColumns.Add(Quote(column.Name));
                insertValues.Add("@" + ToParameterName(column.Name));
            }

            if (CanWriteColumn(schema, "DuplicateCount") && updateColumns.All(column => !string.Equals(column.Name, "DuplicateCount", StringComparison.OrdinalIgnoreCase)))
            {
                insertColumns.Add("[DuplicateCount]");
                insertValues.Add("@duplicateCount");
            }

            if (CanWriteColumn(schema, "Reason") && updateColumns.All(column => !string.Equals(column.Name, "Reason", StringComparison.OrdinalIgnoreCase)))
            {
                insertColumns.Add("[Reason]");
                insertValues.Add("@reason");
            }

            if (CanWriteColumn(schema, "ExcludedOn")
                && updateColumns.All(column => !string.Equals(column.Name, "ExcludedOn", StringComparison.OrdinalIgnoreCase)))
            {
                insertColumns.Add("[ExcludedOn]");
                insertValues.Add("SYSUTCDATETIME()");
            }

            var predicate = BuildPranMatchPredicate(schema, "@pranKey");
            if (string.IsNullOrWhiteSpace(predicate))
                throw new InvalidOperationException("Unable to identify PRAN key columns in ExcludedPRAN table.");

            return $@"
UPDATE dbo.{Quote(TableName)}
SET {setClause}
WHERE {predicate};

IF @@ROWCOUNT = 0
BEGIN
    INSERT INTO dbo.{Quote(TableName)} ({string.Join(", ", insertColumns)})
    VALUES ({string.Join(", ", insertValues)});
    SELECT CAST(1 AS int);
END
ELSE
BEGIN
    SELECT CAST(0 AS int);
END";
        }

        private static bool IsPranKeyColumn(string columnName)
        {
            return string.Equals(columnName, "Id", StringComparison.OrdinalIgnoreCase)
                   || string.Equals(columnName, "PRAN", StringComparison.OrdinalIgnoreCase)
                   || string.Equals(columnName, "Pran", StringComparison.OrdinalIgnoreCase)
                   || string.Equals(columnName, "ID", StringComparison.OrdinalIgnoreCase);
        }

        private static string GetFirstMatchingValue(IReadOnlyDictionary<string, string> row, params string[] headers)
        {
            foreach (var header in headers)
            {
                if (row.TryGetValue(header, out var value))
                    return value;
            }

            foreach (var header in headers)
            {
                var normalized = NormalizeToken(header);
                if (string.IsNullOrWhiteSpace(normalized))
                    continue;

                foreach (var pair in row)
                {
                    if (string.Equals(normalized, NormalizeToken(pair.Key), StringComparison.Ordinal))
                        return pair.Value;
                }
            }

            return null;
        }

        private static bool HasMatchingHeader(IEnumerable<string> excelHeaders, string columnName)
        {
            var normalizedColumn = NormalizeToken(columnName);
            if (string.IsNullOrWhiteSpace(normalizedColumn))
                return false;

            foreach (var header in excelHeaders)
            {
                if (string.Equals(NormalizeToken(header), normalizedColumn, StringComparison.Ordinal))
                    return true;
            }

            return false;
        }

        private static string NormalizeToken(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return string.Empty;

            var builder = new StringBuilder(value.Length);
            foreach (var ch in value)
            {
                if (char.IsLetterOrDigit(ch))
                    builder.Append(char.ToUpperInvariant(ch));
            }

            return builder.ToString();
        }

        private static object ConvertToDbValue(string rawValue, ExcludedPranColumn column)
        {
            if (string.IsNullOrWhiteSpace(rawValue))
                return DBNull.Value;

            var value = rawValue.Trim();
            var type = (column.TypeName ?? string.Empty).ToLowerInvariant();

            if (type == "bigint")
            {
                if (TryParsePran(value, out var parsedLong))
                    return parsedLong;
                return DBNull.Value;
            }

            if (type == "int" || type == "smallint" || type == "tinyint")
            {
                if (TryParseInt(value, out var parsedInt))
                    return parsedInt;
                return DBNull.Value;
            }

            if (type == "decimal" || type == "numeric" || type == "money" || type == "smallmoney")
            {
                if (decimal.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsedDecimal) ||
                    decimal.TryParse(value, NumberStyles.Any, CultureInfo.CurrentCulture, out parsedDecimal))
                {
                    return parsedDecimal;
                }

                return DBNull.Value;
            }

            if (type == "float" || type == "real")
            {
                if (double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsedDouble) ||
                    double.TryParse(value, NumberStyles.Any, CultureInfo.CurrentCulture, out parsedDouble))
                {
                    return parsedDouble;
                }

                return DBNull.Value;
            }

            if (type == "bit")
            {
                if (value == "1" || value.Equals("true", StringComparison.OrdinalIgnoreCase) || value.Equals("yes", StringComparison.OrdinalIgnoreCase))
                    return true;
                if (value == "0" || value.Equals("false", StringComparison.OrdinalIgnoreCase) || value.Equals("no", StringComparison.OrdinalIgnoreCase))
                    return false;
                return DBNull.Value;
            }

            if (type == "date" || type == "datetime" || type == "datetime2" || type == "smalldatetime")
            {
                if (DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var parsedDate) ||
                    DateTime.TryParse(value, CultureInfo.CurrentCulture, DateTimeStyles.AllowWhiteSpaces, out parsedDate))
                {
                    return parsedDate;
                }

                return DBNull.Value;
            }

            return value;
        }

        private static bool TryParsePran(string raw, out long pran)
        {
            pran = 0;
            if (string.IsNullOrWhiteSpace(raw))
                return false;

            var trimmed = raw.Trim();
            if (long.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out pran))
                return true;

            if (decimal.TryParse(trimmed, NumberStyles.Any, CultureInfo.InvariantCulture, out var decimalValue))
            {
                pran = Convert.ToInt64(decimal.Truncate(decimalValue));
                return true;
            }

            if (decimal.TryParse(trimmed, NumberStyles.Any, CultureInfo.CurrentCulture, out decimalValue))
            {
                pran = Convert.ToInt64(decimal.Truncate(decimalValue));
                return true;
            }

            return false;
        }

        private static bool TryParseInt(string raw, out int value)
        {
            value = 0;
            if (string.IsNullOrWhiteSpace(raw))
                return false;

            var trimmed = raw.Trim();
            if (int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
                return true;

            if (decimal.TryParse(trimmed, NumberStyles.Any, CultureInfo.InvariantCulture, out var decimalValue))
            {
                value = Convert.ToInt32(decimal.Truncate(decimalValue));
                return true;
            }

            if (decimal.TryParse(trimmed, NumberStyles.Any, CultureInfo.CurrentCulture, out decimalValue))
            {
                value = Convert.ToInt32(decimal.Truncate(decimalValue));
                return true;
            }

            return false;
        }

        private static string Quote(string identifier)
        {
            return "[" + (identifier ?? string.Empty).Replace("]", "]]" ) + "]";
        }

        private static string ToParameterName(string columnName)
        {
            var builder = new StringBuilder();
            foreach (var ch in columnName)
            {
                if (char.IsLetterOrDigit(ch) || ch == '_')
                    builder.Append(ch);
            }

            return builder.Length == 0 ? "p" : builder.ToString();
        }

        private static bool IsSupportedExcelExtension(string extension)
        {
            return string.Equals(extension, ".xlsx", StringComparison.OrdinalIgnoreCase)
                   || string.Equals(extension, ".xlsm", StringComparison.OrdinalIgnoreCase);
        }

        private static string JoinForLog(IEnumerable<string> values, int limit = 20)
        {
            var items = values?
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Select(value => value.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(limit)
                .ToList() ?? new List<string>();

            if (items.Count == 0)
                return "(none)";

            return string.Join(", ", items);
        }

        private static void AddOrUpdateParameter(SqlCommand command, string name, SqlDbType type, object value, int? size = null)
        {
            if (command.Parameters.Contains(name))
            {
                command.Parameters[name].Value = value ?? DBNull.Value;
                return;
            }

            SqlParameter parameter;
            if (size.HasValue)
                parameter = command.Parameters.Add(name, type, size.Value);
            else
                parameter = command.Parameters.Add(name, type);

            parameter.Value = value ?? DBNull.Value;
        }

        private static void AddOrUpdateParameter(SqlCommand command, string name, object value)
        {
            if (command.Parameters.Contains(name))
            {
                command.Parameters[name].Value = value ?? DBNull.Value;
                return;
            }

            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }

        private static void AddImportMessage(ExcludedPranImportResult result, string message)
        {
            if (result.Messages.Count >= MaxImportMessages)
                return;

            result.Messages.Add(message);
        }

        private static void ReportImportProgress(
            Action<ExcludedPranImportProgress> progress,
            int totalRows,
            int processedRows,
            int currentRowNumber,
            long? currentPran,
            string currentStatus,
            ExcludedPranImportResult result)
        {
            if (progress == null)
                return;

            progress(new ExcludedPranImportProgress
            {
                TotalRows = totalRows,
                ProcessedRows = processedRows,
                CurrentRowNumber = currentRowNumber,
                CurrentPran = currentPran,
                CurrentStatus = currentStatus ?? string.Empty,
                Inserted = result?.Inserted ?? 0,
                Updated = result?.Updated ?? 0,
                Skipped = result?.Skipped ?? 0,
                Errors = result?.Errors ?? 0
            });
        }

        private static bool ShouldReportProgress(string status, int processedRows, int totalRows)
        {
            if (processedRows <= 0)
                return false;

            if (processedRows >= totalRows)
                return true;

            if (string.Equals(status, "Error", StringComparison.OrdinalIgnoreCase)
                || string.Equals(status, "Skipped", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return processedRows % 25 == 0;
        }

        private void LogImportInfo(string message)
        {
            LogHelper.LogInfoToFile(ImportLogFile, _logTag, message);
        }

        private void LogImportWarning(string message)
        {
            LogHelper.LogWarningToFile(ImportLogFile, _logTag, message);
        }
    }
}
