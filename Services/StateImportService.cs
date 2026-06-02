using Microsoft.Data.SqlClient;
using NSDL_Protean_DNF.Infrastructure;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace NSDL_Protean_DNF.Services
{
    public class StateImportService
    {
        private const string LogFileName = "StateImportPage.txt";
        private const string LogTag = nameof(StateImportService);

        private static readonly Dictionary<string, string> FileTableMap =
            new(StringComparer.OrdinalIgnoreCase)
        {
            {"AMT_OPEN_BAL","AMT_OPEN_BAL"},
            {"CHANGE_SUBSCRIBER_DTLS","CHANGE_SUBSCRIBER_DTLS"},
            {"DDO_MASTER","DDO_MASTER"},
            {"INV_REDEM_DTLS","INV_REDEM_DTLS"},
            {"INVESTMENT_DETAILS_BLOCK1","INVESTMENT_DETAILS_BLOCK1"},
            {"INVESTMENT_DETAILS_BLOCK2","INVESTMENT_DETAILS_BLOCK2"},
            {"NOM_DTLS","NOM_DTLS"},
            {"PRAN_MASTER","PRAN_MASTER"},
            {"SCHEME_PREF_DTLS","SCHEME_PREF_DTLS"},
            {"TOTAL_INV_DTLS_BLOCK2","TOTAL_INV_DTLS_BLOCK2"},
            {"TOTAL_INV_REDEM_DTLS","TOTAL_INV_REDEM_DTLS"},
            {"TOTAL_TXN_DTLS_PART2","TOTAL_TXN_DTLS_PART2"},
            {"TXN_DTLS_PART","TXN_DTLS_PART"},
            {"UNIT_OPEN_BAL","UNIT_OPEN_BAL"},

            // legacy mappings
            {"LEGACY_INVESTMENT_DETAILS_BLOCK2","LEGACY_INVST_DTLS_BLK2"},
            {"LEGACY_TOTAL_INV_DTLS_BLOCK2","LEGACY_TOT_INST_DTLS_BLK2"},
            {"LEGACY_TOTAL_TXN_DTLS_PART2","LEGACY_TOT_TXN_DTLS_PART2"},
            {"LEGACY_TXN_DTLS_PART","LEGACY_TXN_DTLS_PART"},
            {"LEGACY_UNIT_OPEN_BAL","LEGACY_UNIT_OPEN_BAL"},
            {"UPS_IC_BC","UPS_IC_BC"},
        };

        private static readonly object _logLock = new object();
        private static readonly Regex FileRowRegex =
            new(@"\brow\s+(\d+)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private readonly Dictionary<string, ImportFailureDetails> _failureDetailsByFile =
            new(StringComparer.OrdinalIgnoreCase);

        private sealed class SqlCommandExecutionException : Exception
        {
            public SqlCommandExecutionException(string operation, string sqlText, Exception innerException)
                : base($"SQL execution failed during '{operation}'.", innerException)
            {
                Operation = operation ?? string.Empty;
                SqlText = sqlText ?? string.Empty;
            }

            public string Operation { get; }

            public string SqlText { get; }
        }

        public sealed class ImportFailureDetails
        {
            public string Reason { get; set; }

            public int? SqlLineNumber { get; set; }

            public string SqlLineText { get; set; }

            public int? InputFileLineNumber { get; set; }

            public string InputFileLineText { get; set; }

            public string ToDisplayMessage(string filePath)
            {
                var safePath = string.IsNullOrWhiteSpace(filePath)
                    ? "(unknown)"
                    : Path.GetFullPath(filePath);

                var lines = new List<string>
                {
                    $"File: {Path.GetFileName(filePath)}",
                    $"Path: {safePath}",
                    $"Reason: {Reason ?? "Unknown error"}"
                };

                if (InputFileLineNumber.HasValue)
                {
                    lines.Add($"Input file line {InputFileLineNumber.Value}:");
                    lines.Add(InputFileLineText ?? "(exact line could not be read)");
                }
                else
                {
                    lines.Add("Input file line: (not available from SQL engine)");
                }

                if (SqlLineNumber.HasValue)
                {
                    lines.Add($"SQL line {SqlLineNumber.Value}:");
                    lines.Add(SqlLineText ?? "(exact SQL line could not be resolved)");
                }
                else
                {
                    lines.Add("SQL line: (not available from SQL engine)");
                }

                return string.Join(Environment.NewLine, lines);
            }
        }

        public static string[] GetImportableFiles(string rootFolder)
        {
            return GetImportableFiles(rootFolder, includeSubfolders: true);
        }

        public static string[] GetImportableFiles(string rootFolder, bool includeSubfolders)
        {
            LogInfo($"Scanning folder for importable files. RootFolder='{rootFolder ?? "(null)"}'.");

            if (string.IsNullOrWhiteSpace(rootFolder) || !Directory.Exists(rootFolder))
            {
                LogWarning($"Folder is invalid or does not exist. RootFolder='{rootFolder ?? "(null)"}'.");
                return Array.Empty<string>();
            }

            var files = Directory
                .EnumerateFiles(
                    rootFolder,
                    "*.del",
                    includeSubfolders ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly)
                .Where(file => new FileInfo(file).Length > 0)
                .Where(file => !IsLegacyFile(file))
                .Where(IsSupportedFile)
                .OrderBy(file => file, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            LogInfo($"Scan completed. Found {files.Length} supported non-empty files.");
            foreach (var file in files)
                LogInfo($"Importable file detected: {file}");

            return files;
        }

        public async Task RunImport(
            IReadOnlyList<string> files,
            long importId,
            Action<string, int> progress)
        {
            LogInfo($"RunImport started. ImportId={importId}, FileCount={files?.Count ?? 0}.");
            ClearFailureDetails();

            await Task.Run(() =>
            {
                using var cn = Db.OpenProtean();
                using var tx = cn.BeginTransaction();
                SetXactAbortOn(cn, tx);
                var transactionCompleted = false;

                try
                {
                    EnsureFilesHistoryTable(cn, tx);
                    LogInfo("FilesHistory table verification completed.");

                    foreach (var file in files)
                    {
                        try
                        {
                            LogInfo($"Processing file started. Path='{file}'.");

                            if (!File.Exists(file))
                            {
                                LogWarning($"File missing during import. Path='{file}'.");
                                throw new FileNotFoundException(
                                    $"Input file not found at path: {file}",
                                    file);
                            }

                            var fileName = Path.GetFileName(file);
                            var fileInfo = new FileInfo(file);
                            var hash = ComputeSha256(file);
                            LogInfo($"SHA256 calculated for '{fileName}'.");

                            if (FileAlreadyImported(cn, tx, fileName, fileInfo, hash, out var importedAt))
                            {
                                LogInfo($"File skipped because same file signature already imported. File='{fileName}', ImportedAt='{importedAt}'.");
                                ClearFailureDetails(file);
                                progress?.Invoke(file, -1);
                                continue;
                            }

                            var result = ImportFile(cn, tx, file, importId);
                            InsertFileHistory(cn, tx, importId, fileName, fileInfo, hash);
                            LogInfo($"File import completed successfully. File='{fileName}', Rows={result}.");

                            ClearFailureDetails(file);
                            progress?.Invoke(file, result);
                        }
                        catch (Exception ex)
                        {
                            var details = BuildFailureDetails(file, ex);
                            StoreFailureDetails(file, details);

                            LogError($"Unhandled exception while importing file '{file}'.{Environment.NewLine}{ex}");
                            LogImportFailure(file, details);

                            lock (_logLock)
                            {
                                File.AppendAllText(
                                    "import_errors.log",
                                    $"{DateTime.Now} {file} {details.ToDisplayMessage(file)}{Environment.NewLine}");
                            }

                            progress?.Invoke(file, -2);
                            throw;
                        }
                    }

                    tx.Commit();
                    transactionCompleted = true;
                }
                catch (Exception ex)
                {
                    if (!transactionCompleted)
                    {
                        try
                        {
                            tx.Rollback();
                        }
                        catch (Exception rollbackEx)
                        {
                            LogError($"Rollback failed for ImportId={importId}.{Environment.NewLine}{rollbackEx}");
                        }
                    }

                    LogError($"RunImport failed for ImportId={importId}. Entire batch rolled back.{Environment.NewLine}{ex}");
                    throw;
                }
            });

            LogInfo($"RunImport finished. ImportId={importId}.");
        }

        public bool TryGetFailureDetails(string filePath, out ImportFailureDetails details)
        {
            lock (_failureDetailsByFile)
            {
                return _failureDetailsByFile.TryGetValue(filePath, out details);
            }
        }

        private void StoreFailureDetails(string filePath, ImportFailureDetails details)
        {
            lock (_failureDetailsByFile)
            {
                _failureDetailsByFile[filePath] = details;
            }
        }

        private void ClearFailureDetails(string filePath)
        {
            lock (_failureDetailsByFile)
            {
                _failureDetailsByFile.Remove(filePath);
            }
        }

        private void ClearFailureDetails()
        {
            lock (_failureDetailsByFile)
            {
                _failureDetailsByFile.Clear();
            }
        }

        private int ImportFile(SqlConnection cn, SqlTransaction tx, string filePath, long importId)
        {
            LogInfo($"ImportFile entered. ImportId={importId}, FilePath='{filePath}'.");
            string fileName = Path.GetFileNameWithoutExtension(filePath);

            if (!FileTableMap.TryGetValue(fileName, out string table))
            {
                LogWarning($"Unknown import file encountered. FileName='{fileName}'.");
                throw new Exception($"Unknown file: {fileName}");
            }

            LogInfo($"File mapped to table='{table}'.");

            using var cmd = CreateCommand(cn, tx);

            
            string stage = "STG_" + table;

            char delimiter =
                table == "CHANGE_SUBSCRIBER_DTLS"
                ? '#'
                : '^';

            cmd.CommandTimeout = 0;
            LogInfo($"Using staging table '{stage}' with delimiter '{delimiter}'.");

            // clear staging
            cmd.CommandText = $"TRUNCATE TABLE dbo.{stage}";
            LogInfo($"Executing truncate on staging table '{stage}'.");
            ExecuteNonQueryWithSqlContext(
                cmd,
                $"TRUNCATE staging table dbo.{stage}");

            EnsureStageSchema(cn, tx, table);

            string sanitizedPath = null;
            try
            {
                sanitizedPath = CreateSanitizedBulkImportFile(filePath, fileName);
                string sourcePath = sanitizedPath ?? filePath;
                string safePath = Path.GetFullPath(sourcePath).Replace("'", "''");

                string rowTerminator = DetectRowTerminator(sourcePath);
                LogInfo($"Detected row terminator '{rowTerminator}' for '{sourcePath}'.");

                // bulk insert
                cmd.CommandText = $@"
BULK INSERT dbo.{stage}
FROM '{safePath}'
WITH (
    FIELDTERMINATOR = '{delimiter}',
    ROWTERMINATOR = '{rowTerminator}',
    CODEPAGE = '65001',
    TABLOCK,
    BATCHSIZE = 500000,
    MAXERRORS = 0,
    KEEPNULLS
);";
                LogInfo($"Executing BULK INSERT into '{stage}' from '{safePath}'.");
                ExecuteNonQueryWithSqlContext(
                    cmd,
                    $"BULK INSERT into dbo.{stage} from '{safePath}'");
            }
            finally
            {
                TryDeleteTempFile(sanitizedPath);
            }

            // count rows
            cmd.CommandText = $"SELECT COUNT(*) FROM dbo.{stage}";
            int rows = Convert.ToInt32(
                ExecuteScalarWithSqlContext(
                    cmd,
                    $"count rows in dbo.{stage}"));
            LogInfo($"Staging table '{stage}' contains {rows} rows after BULK INSERT.");

            if (rows <= 0)
            {
                throw new InvalidOperationException(
                    $"No data rows were loaded from file '{Path.GetFileName(filePath)}'.");
            }

            NormalizeStageColumns(cn, tx, stage);
            string pranMasterTier = null;
            if (string.Equals(table, "PRAN_MASTER", StringComparison.OrdinalIgnoreCase))
            {
                pranMasterTier = PranMasterTierImportHelper.ResolveTierTypeFromImportPath(filePath);
                EnsurePranMasterStagingMatchesDelFile(cn, tx);
                LogInfo($"PRAN_MASTER import tier resolved from path: {pranMasterTier}. File='{Path.GetFileName(filePath)}'.");
            }

            LogTierBreakdown(cn, tx, stage, fileName);
            ValidateRequiredKeyColumns(cn, tx, table, filePath);

            LogInfo($"Inserting staging data into destination table '{table}'.");
            ExecuteInsertForTable(cn, tx, table, importId, pranMasterTier);
            LogInfo($"Destination insert completed for table '{table}'. Rows={rows}.");

            return rows;
        }

        private static byte[] ComputeSha256(string path)
        {
            using var sha = SHA256.Create();
            using var stream = File.OpenRead(path);
            return sha.ComputeHash(stream);
        }

        private static void ValidateRequiredKeyColumns(SqlConnection cn, SqlTransaction tx, string table, string filePath)
        {
            if (!string.Equals(table, "PRAN_MASTER", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(table, "INVESTMENT_DETAILS_BLOCK1", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(table, "UPS_IC_BC", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            var stage = $"dbo.STG_{table}";
            using var cmd = CreateCommand(cn, tx);
            cmd.CommandTimeout = 0;
            cmd.CommandText = $@"
;WITH src AS
(
    SELECT
        ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS RowNum,
        LTRIM(RTRIM(COALESCE(PRAN, ''))) AS PranText
    FROM {stage}
)
SELECT TOP 1 RowNum, PranText
FROM src
WHERE PranText = ''
   OR TRY_CAST(PranText AS numeric(12,0)) IS NULL
ORDER BY RowNum;";

            using var reader = cmd.ExecuteReader();
            if (!reader.Read())
                return;

            var rowNum = reader.GetInt64(0);
            var rawPran = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
            var fileName = Path.GetFileName(filePath);

            throw new InvalidOperationException(
                $"Invalid PRAN at input row {rowNum} in file '{fileName}'. Value='{rawPran}'.");
        }

        private static void SetXactAbortOn(SqlConnection cn, SqlTransaction tx)
        {
            using var cmd = CreateCommand(cn, tx);
            cmd.CommandTimeout = 0;
            cmd.CommandText = "SET XACT_ABORT ON;";
            cmd.ExecuteNonQuery();
            LogInfo("SET XACT_ABORT ON applied for import session.");
        }

        private static SqlCommand CreateCommand(SqlConnection cn, SqlTransaction tx)
        {
            var cmd = cn.CreateCommand();
            cmd.Transaction = tx;
            return cmd;
        }

        private static string DetectRowTerminator(string filePath)
        {
            const int bufferSize = 16 * 1024;
            try
            {
                using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                var buffer = new byte[bufferSize];
                int read = fs.Read(buffer, 0, buffer.Length);
                if (read <= 0)
                    return "0x0A";

                for (int i = 0; i < read - 1; i++)
                {
                    if (buffer[i] == 0x0D && buffer[i + 1] == 0x0A)
                        return "0x0D0A";
                    if (buffer[i] == 0x0A)
                        return "0x0A";
                }
            }
            catch (Exception ex)
            {
                LogWarning($"DetectRowTerminator failed for '{filePath}'. Defaulting to LF. Error: {ex.Message}");
            }

            return "0x0A";
        }

        private static void ExecuteNonQueryWithSqlContext(SqlCommand cmd, string operation)
        {
            try
            {
                cmd.ExecuteNonQuery();
            }
            catch (Exception ex)
            {
                throw new SqlCommandExecutionException(operation, cmd.CommandText, ex);
            }
        }

        private static object ExecuteScalarWithSqlContext(SqlCommand cmd, string operation)
        {
            try
            {
                return cmd.ExecuteScalar();
            }
            catch (Exception ex)
            {
                throw new SqlCommandExecutionException(operation, cmd.CommandText, ex);
            }
        }

        private static ImportFailureDetails BuildFailureDetails(string filePath, Exception ex)
        {
            var sqlException = FindSqlException(ex);
            var sqlText = FindSqlText(ex);
            var sqlLineNumber = TryGetSqlLineNumber(sqlException);
            var sqlLineText = TryGetSqlLineText(sqlText, sqlLineNumber);
            var inputFileLineNumber = TryExtractInputFileLineNumber(sqlException);
            var inputFileLineText = inputFileLineNumber.HasValue
                ? TryReadExactFileLine(filePath, inputFileLineNumber.Value)
                : null;

            return new ImportFailureDetails
            {
                Reason = GetFailureSummary(ex),
                SqlLineNumber = sqlLineNumber,
                SqlLineText = sqlLineText,
                InputFileLineNumber = inputFileLineNumber,
                InputFileLineText = inputFileLineText
            };
        }

        private static SqlException FindSqlException(Exception ex)
        {
            for (var current = ex; current != null; current = current.InnerException)
            {
                if (current is SqlException sqlException)
                    return sqlException;
            }

            return null;
        }

        private static string FindSqlText(Exception ex)
        {
            for (var current = ex; current != null; current = current.InnerException)
            {
                if (current is SqlCommandExecutionException commandException &&
                    !string.IsNullOrWhiteSpace(commandException.SqlText))
                {
                    return commandException.SqlText;
                }
            }

            return null;
        }

        private static int? TryGetSqlLineNumber(SqlException sqlException)
        {
            if (sqlException == null)
                return null;

            foreach (SqlError error in sqlException.Errors)
            {
                if (error.LineNumber > 0)
                    return error.LineNumber;
            }

            return null;
        }

        private static int? TryExtractInputFileLineNumber(SqlException sqlException)
        {
            if (sqlException == null)
                return null;

            foreach (SqlError error in sqlException.Errors)
            {
                if (TryExtractLineNumberFromMessage(error.Message, out var lineNumber))
                    return lineNumber;
            }

            return null;
        }

        private static bool TryExtractLineNumberFromMessage(string message, out int lineNumber)
        {
            lineNumber = 0;

            if (string.IsNullOrWhiteSpace(message))
                return false;

            var rowMatch = FileRowRegex.Match(message);
            if (!rowMatch.Success)
                return false;

            return int.TryParse(rowMatch.Groups[1].Value, out lineNumber) &&
                   lineNumber > 0;
        }

        private static string TryGetSqlLineText(string sqlText, int? lineNumber)
        {
            if (string.IsNullOrWhiteSpace(sqlText) ||
                !lineNumber.HasValue ||
                lineNumber.Value <= 0)
            {
                return null;
            }

            var normalized = sqlText
                .Replace("\r\n", "\n")
                .Replace('\r', '\n');

            var lines = normalized.Split('\n');
            if (lineNumber.Value > lines.Length)
                return null;

            return lines[lineNumber.Value - 1];
        }

        private static string TryReadExactFileLine(string filePath, int lineNumber)
        {
            if (lineNumber <= 0 ||
                string.IsNullOrWhiteSpace(filePath) ||
                !File.Exists(filePath))
            {
                return null;
            }

            try
            {
                using var stream = new FileStream(
                    filePath,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.ReadWrite);
                using var reader = new StreamReader(stream, detectEncodingFromByteOrderMarks: true);

                for (int currentLine = 1; currentLine <= lineNumber; currentLine++)
                {
                    var line = reader.ReadLine();
                    if (line == null)
                        return null;

                    if (currentLine == lineNumber)
                        return line;
                }
            }
            catch (Exception readEx)
            {
                LogWarning($"Failed to read exact line {lineNumber} from '{filePath}'. Error: {readEx.Message}");
            }

            return null;
        }

        private static void EnsureFilesHistoryTable(SqlConnection cn)
        {
            LogInfo("Ensuring FilesHistory table exists.");
            using var cmd = cn.CreateCommand();
            cmd.CommandText = @"
IF OBJECT_ID('dbo.FilesHistory', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.FilesHistory
    (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        fkIHId BIGINT NOT NULL,
        FileName NVARCHAR(260) NOT NULL,
        CreationDate DATETIME NULL,
        FileSize BIGINT NULL,
        FileHash VARBINARY(32) NULL
    );
END";
            cmd.ExecuteNonQuery();
            LogInfo("EnsureFilesHistoryTable execution completed.");
        }

        private static void EnsureFilesHistoryTable(SqlConnection cn, SqlTransaction tx)
        {
            LogInfo("Ensuring FilesHistory table exists.");
            using var cmd = CreateCommand(cn, tx);
            cmd.CommandText = @"
IF OBJECT_ID('dbo.FilesHistory', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.FilesHistory
    (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        fkIHId BIGINT NOT NULL,
        FileName NVARCHAR(260) NOT NULL,
        CreationDate DATETIME NULL,
        FileSize BIGINT NULL,
        FileHash VARBINARY(32) NULL
    );
END";
            cmd.ExecuteNonQuery();
            LogInfo("EnsureFilesHistoryTable execution completed.");
        }

        private static bool FileAlreadyImported(
            SqlConnection cn,
            SqlTransaction tx,
            string fileName,
            FileInfo fi,
            byte[] hash,
            out string importedAt)
        {
            importedAt = string.Empty;
            using var cmd = CreateCommand(cn, tx);
            cmd.CommandText = @"
SELECT TOP 1 COALESCE(ih.ImportCompleted, ih.ImportStarted)
FROM dbo.FilesHistory fh
INNER JOIN dbo.ImportHistory ih ON ih.ImportId = fh.fkIHId
WHERE fh.FileName = @f
  AND (
        (fh.FileHash IS NOT NULL AND fh.FileHash = @h)
        OR (fh.CreationDate = @cd AND fh.FileSize = @sz)
      )
ORDER BY COALESCE(ih.ImportCompleted, ih.ImportStarted) DESC;";

            cmd.Parameters.AddWithValue("@f", fileName);
            cmd.Parameters.Add("@h", System.Data.SqlDbType.VarBinary, 32).Value = hash;
            cmd.Parameters.AddWithValue("@cd", fi.CreationTime);
            cmd.Parameters.AddWithValue("@sz", fi.Length);

            using var rdr = cmd.ExecuteReader();
            if (!rdr.Read())
            {
                LogInfo($"FileAlreadyImported checked. File='{fileName}', Exists=False.");
                return false;
            }

            importedAt = rdr.IsDBNull(0)
                ? "unknown time"
                : rdr.GetDateTime(0).ToString("dd/MMM/yyyy HH:mm:ss");
            LogInfo($"FileAlreadyImported checked. File='{fileName}', Exists=True, ImportedAt='{importedAt}'.");
            return true;
        }

        private static void InsertFileHistory(
            SqlConnection cn,
            SqlTransaction tx,
            long importId,
            string fileName,
            FileInfo fi,
            byte[] hash)
        {
            using var cmd = CreateCommand(cn, tx);
            cmd.CommandText = @"
INSERT INTO dbo.FilesHistory (fkIHId, FileName, CreationDate, FileSize, FileHash)
VALUES (@id, @f, @cd, @sz, @h);";

            cmd.Parameters.AddWithValue("@id", importId);
            cmd.Parameters.AddWithValue("@f", fileName);
            cmd.Parameters.AddWithValue("@cd", fi.CreationTime);
            cmd.Parameters.AddWithValue("@sz", fi.Length);
            cmd.Parameters.Add("@h", System.Data.SqlDbType.VarBinary, 32).Value = hash;
            cmd.ExecuteNonQuery();
        }

        private static bool IsSupportedFile(string filePath)
        {
            string fileName = Path.GetFileNameWithoutExtension(filePath);
            return FileTableMap.ContainsKey(fileName);
        }

        private static bool IsLegacyFile(string filePath)
        {
            string fileName = Path.GetFileNameWithoutExtension(filePath);
            return fileName.StartsWith("LEGACY_", StringComparison.OrdinalIgnoreCase);
        }

        private static bool ColumnExists(SqlConnection cn, string table, string column)
        {
            using var cmd = cn.CreateCommand();
            cmd.CommandText = $"SELECT COL_LENGTH('{table}', '{column}')";
            var result = cmd.ExecuteScalar();
            return result != null && result != DBNull.Value;
        }

        private static bool ColumnExists(SqlConnection cn, SqlTransaction tx, string table, string column)
        {
            using var cmd = CreateCommand(cn, tx);
            cmd.CommandText = $"SELECT COL_LENGTH('{table}', '{column}')";
            var result = cmd.ExecuteScalar();
            return result != null && result != DBNull.Value;
        }

        private static bool IsTextColumn(SqlConnection cn, string table, string column)
        {
            using var cmd = cn.CreateCommand();
            cmd.CommandText = @"
SELECT ty.name
FROM sys.columns c
JOIN sys.types ty ON c.user_type_id = ty.user_type_id
WHERE c.object_id = OBJECT_ID(@table)
  AND c.name = @col;";
            cmd.Parameters.AddWithValue("@table", table);
            cmd.Parameters.AddWithValue("@col", column);

            var type = cmd.ExecuteScalar() as string;
            return type != null &&
                   (type.Equals("varchar", StringComparison.OrdinalIgnoreCase) ||
                    type.Equals("nvarchar", StringComparison.OrdinalIgnoreCase) ||
                    type.Equals("char", StringComparison.OrdinalIgnoreCase) ||
                    type.Equals("nchar", StringComparison.OrdinalIgnoreCase));
        }

        private static bool IsTextColumn(SqlConnection cn, SqlTransaction tx, string table, string column)
        {
            using var cmd = CreateCommand(cn, tx);
            cmd.CommandText = @"
SELECT ty.name
FROM sys.columns c
JOIN sys.types ty ON c.user_type_id = ty.user_type_id
WHERE c.object_id = OBJECT_ID(@table)
  AND c.name = @col;";
            cmd.Parameters.AddWithValue("@table", table);
            cmd.Parameters.AddWithValue("@col", column);

            var type = cmd.ExecuteScalar() as string;
            return type != null &&
                   (type.Equals("varchar", StringComparison.OrdinalIgnoreCase) ||
                    type.Equals("nvarchar", StringComparison.OrdinalIgnoreCase) ||
                    type.Equals("char", StringComparison.OrdinalIgnoreCase) ||
                    type.Equals("nchar", StringComparison.OrdinalIgnoreCase));
        }

        private static bool TableExists(SqlConnection cn, string table)
        {
            using var cmd = cn.CreateCommand();
            cmd.CommandText = "SELECT OBJECT_ID(@table, 'U')";
            cmd.Parameters.AddWithValue("@table", table);
            var result = cmd.ExecuteScalar();
            return result != null && result != DBNull.Value;
        }

        private static int GetRowCount(SqlConnection cn, string table)
        {
            using var cmd = cn.CreateCommand();
            cmd.CommandText = $"SELECT COUNT(*) FROM {table}";
            return Convert.ToInt32(cmd.ExecuteScalar());
        }

        private static void NormalizeStageColumns(SqlConnection cn, SqlTransaction tx, string stage)
        {
            NormalizeStageColumn(cn, tx, stage, "PRAN");
            NormalizeStageColumn(cn, tx, stage, "TIER_TYPE");
            NormalizeStageColumn(cn, tx, stage, "TIER_TYPE_FLAG");
        }

        private static void NormalizeStageColumn(SqlConnection cn, SqlTransaction tx, string table, string column)
        {
            if (!ColumnExists(cn, tx, table, column))
                return;
            if (!IsTextColumn(cn, tx, table, column))
                return;

            using var cmd = CreateCommand(cn, tx);
            cmd.CommandText = $@"
UPDATE {table}
SET [{column}] = NULLIF(LTRIM(RTRIM(REPLACE(REPLACE([{column}], CHAR(13), ''), CHAR(10), ''))), '')
WHERE [{column}] IS NOT NULL;";
            cmd.ExecuteNonQuery();
            LogInfo($"Normalized column '{column}' in '{table}'.");
        }

        private static void LogTierBreakdown(SqlConnection cn, SqlTransaction tx, string stage, string fileName)
        {
            if (ColumnExists(cn, tx, stage, "TIER_TYPE"))
            {
                using var cmd = CreateCommand(cn, tx);
                cmd.CommandText = $@"
SELECT UPPER(LTRIM(RTRIM(COALESCE([TIER_TYPE], '')))) AS Tier, COUNT(*) AS Cnt
FROM {stage}
GROUP BY UPPER(LTRIM(RTRIM(COALESCE([TIER_TYPE], ''))));";

                using var rdr = cmd.ExecuteReader();
                while (rdr.Read())
                {
                    var tier = rdr.IsDBNull(0) ? "(null)" : rdr.GetString(0);
                    var cnt = rdr.IsDBNull(1) ? 0 : rdr.GetInt32(1);
                    LogInfo($"Tier breakdown for '{fileName}' in '{stage}': Tier='{tier}', Count={cnt}.");
                }

                return;
            }

            if (ColumnExists(cn, tx, stage, "TIER_TYPE_FLAG"))
            {
                using var cmd = CreateCommand(cn, tx);
                cmd.CommandText = $@"
SELECT UPPER(LTRIM(RTRIM(COALESCE([TIER_TYPE_FLAG], '')))) AS Tier, COUNT(*) AS Cnt
FROM {stage}
GROUP BY UPPER(LTRIM(RTRIM(COALESCE([TIER_TYPE_FLAG], ''))));";

                using var rdr = cmd.ExecuteReader();
                while (rdr.Read())
                {
                    var tier = rdr.IsDBNull(0) ? "(null)" : rdr.GetString(0);
                    var cnt = rdr.IsDBNull(1) ? 0 : rdr.GetInt32(1);
                    LogInfo($"Tier breakdown for '{fileName}' in '{stage}': TierFlag='{tier}', Count={cnt}.");
                }
            }
        }

        private static void ExecuteInsertForTable(SqlConnection cn, string table, long importId, string pranMasterTier = null)
        {
            using var cmd = cn.CreateCommand();
            cmd.CommandTimeout = 0;

            if (table == "PRAN_MASTER")
            {
                EnsurePranMasterTierTypeSchema(cn);
                EnsurePranMasterDobWidth(cn);
                bool hasUpsStatus =
                    ColumnExists(cn, "dbo.PRAN_MASTER", "UPS_STATUS") &&
                    ColumnExists(cn, "dbo.STG_PRAN_MASTER", "UPS_STATUS");

                bool hasT2TaxSaver =
                    ColumnExists(cn, "dbo.PRAN_MASTER", "TIER2_TAX_SAVER_STATUS") &&
                    ColumnExists(cn, "dbo.STG_PRAN_MASTER", "TIER2_TAX_SAVER_STATUS");
                bool hasT1Vas =
                    ColumnExists(cn, "dbo.PRAN_MASTER", "TIER1_VIRTUAL_ACCOUNT_STATUS") &&
                    ColumnExists(cn, "dbo.STG_PRAN_MASTER", "TIER1_VIRTUAL_ACCOUNT_STATUS");
                bool hasT2Vas =
                    ColumnExists(cn, "dbo.PRAN_MASTER", "TIER2_VIRTUAL_ACCOUNT_STATUS") &&
                    ColumnExists(cn, "dbo.STG_PRAN_MASTER", "TIER2_VIRTUAL_ACCOUNT_STATUS");

                var tier = PranMasterTierImportHelper.NormalizeTierType(pranMasterTier);
                cmd.CommandText = BuildPranMasterMergeSql(
                    hasUpsStatus,
                    hasT2TaxSaver,
                    hasT1Vas,
                    hasT2Vas);
                cmd.Parameters.Clear();
                cmd.Parameters.AddWithValue("@importId", importId);
                cmd.Parameters.AddWithValue("@pranMasterTier", tier);
                ExecuteNonQueryWithSqlContext(
                    cmd,
                    $"merge dbo.{table} from staging (tier={tier})");
                return;
            }
            else if (table == "INVESTMENT_DETAILS_BLOCK1")
            {
                cmd.CommandText = @"
INSERT INTO INVESTMENT_DETAILS_BLOCK1
(
PRAN,
STATEMENT_TO_DATE,
TOTAL_CONTRIBUTION,
NO_OF_CONTRIBUTION,
TOTAL_WITHDRAWAL,
CURRENT_VALUATION,
GAIN_LOSS,
TIER_TYPE,
WITHDRAWAL_DEDUCTION_UNITS,
ImportId
)
SELECT
TRY_CAST(PRAN AS numeric(12,0)),

TRY_CONVERT(date, STATEMENT_TO_DATE,106),

TRY_CAST(TOTAL_CONTRIBUTION AS decimal(22,2)),
TRY_CAST(NO_OF_CONTRIBUTION AS numeric(9,0)),
TRY_CAST(TOTAL_WITHDRAWAL AS decimal(22,2)),
TRY_CAST(CURRENT_VALUATION AS decimal(22,2)),
TRY_CAST(GAIN_LOSS AS decimal(22,2)),

TIER_TYPE,

TRY_CAST(WITHDRAWAL_DEDUCTION_UNITS AS decimal(22,2)),

@importId
FROM STG_INVESTMENT_DETAILS_BLOCK1
WHERE TRY_CAST(PRAN AS numeric(12,0)) IS NOT NULL";
            }
            else if (table == "UPS_IC_BC")
            {
                cmd.CommandText = @"
INSERT INTO UPS_IC_BC
(
PRAN,
OPEN_BALANCE,
CURRENT_BALANCE,
DIFFERENCE,
ImportId
)
SELECT
TRY_CAST(PRAN AS numeric(12,0)),
TRY_CAST(OPEN_BALANCE AS decimal(22,2)),
TRY_CAST(CURRENT_BALANCE AS decimal(22,2)),
TRY_CAST(DIFFERENCE AS decimal(22,2)),
@importId
FROM STG_UPS_IC_BC
WHERE TRY_CAST(PRAN AS numeric(12,0)) IS NOT NULL";
            }
            else if (table == "TOTAL_TXN_DTLS_PART2" || table == "UNIT_OPEN_BAL")
            {
                cmd.CommandText = BuildSafeInsertSql(table);
            }
            else
            {
                cmd.CommandText = BuildGenericInsertSql(table);
            }

            cmd.Parameters.Clear();
            cmd.Parameters.AddWithValue("@importId", importId);
            ExecuteNonQueryWithSqlContext(
                cmd,
                $"insert data into dbo.{table} from staging");
        }

        private static void ExecuteInsertForTable(SqlConnection cn, SqlTransaction tx, string table, long importId, string pranMasterTier = null)
        {
            using var cmd = CreateCommand(cn, tx);
            cmd.CommandTimeout = 0;

            if (table == "PRAN_MASTER")
            {
                EnsurePranMasterTierTypeSchema(cn, tx);
                EnsurePranMasterDobWidth(cn, tx);
                bool hasUpsStatus =
                    ColumnExists(cn, tx, "dbo.PRAN_MASTER", "UPS_STATUS") &&
                    ColumnExists(cn, tx, "dbo.STG_PRAN_MASTER", "UPS_STATUS");

                bool hasT2TaxSaver =
                    ColumnExists(cn, tx, "dbo.PRAN_MASTER", "TIER2_TAX_SAVER_STATUS") &&
                    ColumnExists(cn, tx, "dbo.STG_PRAN_MASTER", "TIER2_TAX_SAVER_STATUS");
                bool hasT1Vas =
                    ColumnExists(cn, tx, "dbo.PRAN_MASTER", "TIER1_VIRTUAL_ACCOUNT_STATUS") &&
                    ColumnExists(cn, tx, "dbo.STG_PRAN_MASTER", "TIER1_VIRTUAL_ACCOUNT_STATUS");
                bool hasT2Vas =
                    ColumnExists(cn, tx, "dbo.PRAN_MASTER", "TIER2_VIRTUAL_ACCOUNT_STATUS") &&
                    ColumnExists(cn, tx, "dbo.STG_PRAN_MASTER", "TIER2_VIRTUAL_ACCOUNT_STATUS");

                var tier = PranMasterTierImportHelper.NormalizeTierType(pranMasterTier);
                cmd.CommandText = BuildPranMasterMergeSql(
                    hasUpsStatus,
                    hasT2TaxSaver,
                    hasT1Vas,
                    hasT2Vas);
                cmd.Parameters.Clear();
                cmd.Parameters.AddWithValue("@importId", importId);
                cmd.Parameters.AddWithValue("@pranMasterTier", tier);
                ExecuteNonQueryWithSqlContext(
                    cmd,
                    $"merge dbo.{table} from staging (tier={tier})");
                return;
            }
            else if (table == "INVESTMENT_DETAILS_BLOCK1")
            {
                cmd.CommandText = @"
INSERT INTO INVESTMENT_DETAILS_BLOCK1
(
PRAN,
STATEMENT_TO_DATE,
TOTAL_CONTRIBUTION,
NO_OF_CONTRIBUTION,
TOTAL_WITHDRAWAL,
CURRENT_VALUATION,
GAIN_LOSS,
TIER_TYPE,
WITHDRAWAL_DEDUCTION_UNITS,
ImportId
)
SELECT
TRY_CAST(PRAN AS numeric(12,0)),

TRY_CONVERT(date, STATEMENT_TO_DATE,106),

TRY_CAST(TOTAL_CONTRIBUTION AS decimal(22,2)),
TRY_CAST(NO_OF_CONTRIBUTION AS numeric(9,0)),
TRY_CAST(TOTAL_WITHDRAWAL AS decimal(22,2)),
TRY_CAST(CURRENT_VALUATION AS decimal(22,2)),
TRY_CAST(GAIN_LOSS AS decimal(22,2)),

TIER_TYPE,

TRY_CAST(WITHDRAWAL_DEDUCTION_UNITS AS decimal(22,2)),

@importId
FROM STG_INVESTMENT_DETAILS_BLOCK1
WHERE TRY_CAST(PRAN AS numeric(12,0)) IS NOT NULL";
            }
            else if (table == "UPS_IC_BC")
            {
                cmd.CommandText = @"
INSERT INTO UPS_IC_BC
(
PRAN,
OPEN_BALANCE,
CURRENT_BALANCE,
DIFFERENCE,
ImportId
)
SELECT
TRY_CAST(PRAN AS numeric(12,0)),
TRY_CAST(OPEN_BALANCE AS decimal(22,2)),
TRY_CAST(CURRENT_BALANCE AS decimal(22,2)),
TRY_CAST(DIFFERENCE AS decimal(22,2)),
@importId
FROM STG_UPS_IC_BC
WHERE TRY_CAST(PRAN AS numeric(12,0)) IS NOT NULL";
            }
            else if (table == "TOTAL_TXN_DTLS_PART2" || table == "UNIT_OPEN_BAL")
            {
                cmd.CommandText = BuildSafeInsertSql(table);
            }
            else
            {
                cmd.CommandText = BuildGenericInsertSql(table);
            }

            cmd.Parameters.Clear();
            cmd.Parameters.AddWithValue("@importId", importId);
            ExecuteNonQueryWithSqlContext(
                cmd,
                $"insert data into dbo.{table} from staging");
        }

        private static string BuildGenericInsertSql(string table)
        {
            var stage = "STG_" + table;
            return $@"
DECLARE @dest sysname = N'{table}';
DECLARE @stage sysname = N'{stage}';
DECLARE @cols nvarchar(max);

SELECT @cols = STUFF((
    SELECT ',' + QUOTENAME(d.name)
    FROM sys.columns d
    INNER JOIN sys.columns s ON s.name = d.name AND s.object_id = OBJECT_ID(N'dbo.' + @stage)
    WHERE d.object_id = OBJECT_ID(N'dbo.' + @dest)
      AND d.is_identity = 0
      AND d.is_computed = 0
      AND d.name <> 'ImportId'
    FOR XML PATH(''), TYPE).value('.', 'nvarchar(max)'), 1, 1, '');

IF @cols IS NULL OR LTRIM(RTRIM(@cols)) = ''
BEGIN
    RAISERROR('No matching columns between staging and destination tables.', 16, 1);
END

DECLARE @insertCols nvarchar(max) = @cols;
DECLARE @selectCols nvarchar(max) = @cols;

IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.' + @dest) AND name = 'ImportId')
BEGIN
    SET @insertCols = @insertCols + ',[ImportId]';
    SET @selectCols = @selectCols + ',@importId';
END

DECLARE @sql nvarchar(max) = N'INSERT INTO dbo.' + QUOTENAME(@dest) +
    N' (' + @insertCols + N') SELECT ' + @selectCols + N' FROM dbo.' + QUOTENAME(@stage) + N';';

EXEC sp_executesql @sql, N'@importId bigint', @importId = @importId;";
        }

        private static string BuildSafeInsertSql(string table)
        {
            var stage = "STG_" + table;
            return $@"
DECLARE @dest sysname = N'{table}';
DECLARE @stage sysname = N'{stage}';
DECLARE @insertCols nvarchar(max);
DECLARE @selectCols nvarchar(max);

;WITH c AS
(
    SELECT d.name,
           ty.name AS type_name,
           d.max_length,
           d.precision,
           d.scale
    FROM sys.columns d
    JOIN sys.types ty ON d.user_type_id = ty.user_type_id
    JOIN sys.columns s ON s.name = d.name AND s.object_id = OBJECT_ID(N'dbo.' + @stage)
    WHERE d.object_id = OBJECT_ID(N'dbo.' + @dest)
      AND d.is_identity = 0
      AND d.is_computed = 0
      AND d.name <> 'ImportId'
)
SELECT
    @insertCols = STUFF((
        SELECT ',' + QUOTENAME(name)
        FROM c
        FOR XML PATH(''), TYPE).value('.', 'nvarchar(max)'), 1, 1, ''),
    @selectCols = STUFF((
        SELECT ',' +
        CASE
            WHEN type_name IN ('decimal','numeric') THEN
                'TRY_CAST(s.' + QUOTENAME(name) + ' AS ' + type_name + '(' + CAST(precision AS nvarchar(10)) + ',' + CAST(scale AS nvarchar(10)) + '))'
            WHEN type_name IN ('int','bigint','smallint','tinyint','float','real','money','smallmoney','bit') THEN
                'TRY_CAST(s.' + QUOTENAME(name) + ' AS ' + type_name + ')'
            WHEN type_name IN ('date','datetime','datetime2','smalldatetime','time') THEN
                'COALESCE(' +
                'TRY_CONVERT(' + type_name + ', s.' + QUOTENAME(name) + ', 105),' +
                'TRY_CONVERT(' + type_name + ', s.' + QUOTENAME(name) + ', 103),' +
                'TRY_CONVERT(' + type_name + ', s.' + QUOTENAME(name) + ', 101),' +
                'TRY_CONVERT(' + type_name + ', s.' + QUOTENAME(name) + ', 120),' +
                'TRY_CONVERT(' + type_name + ', s.' + QUOTENAME(name) + ', 121),' +
                'TRY_CONVERT(' + type_name + ', s.' + QUOTENAME(name) + '))'
            ELSE 's.' + QUOTENAME(name)
        END
        FROM c
        FOR XML PATH(''), TYPE).value('.', 'nvarchar(max)'), 1, 1, '');

IF @insertCols IS NULL OR LTRIM(RTRIM(@insertCols)) = ''
BEGIN
    RAISERROR('No matching columns between staging and destination tables.', 16, 1);
END

DECLARE @finalInsertCols nvarchar(max) = @insertCols;
DECLARE @finalSelectCols nvarchar(max) = @selectCols;

IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.' + @dest) AND name = 'ImportId')
BEGIN
    SET @finalInsertCols = @finalInsertCols + ',[ImportId]';
    SET @finalSelectCols = @finalSelectCols + ',@importId';
END

DECLARE @sql nvarchar(max) = N'INSERT INTO dbo.' + QUOTENAME(@dest) +
    N' (' + @finalInsertCols + N') SELECT ' + @finalSelectCols + N' FROM dbo.' + QUOTENAME(@stage) + N' AS s;';

EXEC sp_executesql @sql, N'@importId bigint', @importId = @importId;";
        }

        public void FlushPendingStaging(long importId)
        {
            LogInfo($"FlushPendingStaging started. ImportId={importId}.");
            using var cn = Db.OpenProtean();

            foreach (var table in FileTableMap.Values.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var stage = $"dbo.STG_{table}";
                if (!TableExists(cn, stage))
                    continue;

                var rows = GetRowCount(cn, stage);
                if (rows <= 0)
                    continue;

                LogInfo($"Flushing staging table '{stage}' into '{table}'. Rows={rows}.");
                ExecuteInsertForTable(cn, table, importId, pranMasterTier: null);

                using var truncate = cn.CreateCommand();
                truncate.CommandText = $"TRUNCATE TABLE {stage}";
                truncate.ExecuteNonQuery();
                LogInfo($"Flushed and truncated '{stage}'.");
            }

            LogInfo($"FlushPendingStaging completed. ImportId={importId}.");
        }

        /// <summary>
        /// PRAN_MASTER.del has 34 columns (ends with T1/T2 virtual account status).
        /// TIER_TYPE is not in the file — it is supplied from the import folder path at MERGE time.
        /// </summary>
        private static void EnsurePranMasterStagingMatchesDelFile(SqlConnection cn, SqlTransaction tx)
        {
            using var cmd = CreateCommand(cn, tx);
            cmd.CommandTimeout = 0;
            cmd.CommandText = @"
IF COL_LENGTH('dbo.STG_PRAN_MASTER', 'TIER_TYPE') IS NOT NULL
BEGIN
    ALTER TABLE dbo.STG_PRAN_MASTER DROP COLUMN TIER_TYPE;
END";
            ExecuteNonQueryWithSqlContext(cmd, "ensure STG_PRAN_MASTER column layout matches PRAN_MASTER.del");
        }

        private static void EnsurePranMasterTierTypeSchema(SqlConnection cn) =>
            EnsurePranMasterTierTypeSchema(cn, null);

        private static void EnsurePranMasterTierTypeSchema(SqlConnection cn, SqlTransaction tx)
        {
            EnsurePranMasterTierTypeColumn(cn, "dbo.PRAN_MASTER", tx);
            EnsurePranMasterStagingMatchesDelFile(cn, tx);
            EnsurePranMasterTierUniqueIndex(cn, tx);
        }

        private static void EnsurePranMasterTierTypeColumn(SqlConnection cn, string tableName, SqlTransaction tx = null)
        {
            using var cmd = tx == null ? cn.CreateCommand() : CreateCommand(cn, tx);
            cmd.CommandTimeout = 0;
            cmd.CommandText = @"
IF COL_LENGTH(@tableName, 'TIER_TYPE') IS NULL
BEGIN
    DECLARE @sql nvarchar(max) = N'ALTER TABLE ' + @tableName + N' ADD TIER_TYPE varchar(2) NULL;';
    EXEC (@sql);
END";
            cmd.Parameters.AddWithValue("@tableName", tableName);
            ExecuteNonQueryWithSqlContext(cmd, $"ensure TIER_TYPE column on {tableName}");

            if (!string.Equals(tableName, "dbo.PRAN_MASTER", StringComparison.OrdinalIgnoreCase))
                return;

            cmd.Parameters.Clear();
            cmd.CommandText = @"
IF COL_LENGTH('dbo.PRAN_MASTER', 'NORM_TIER_TYPE') IS NULL
BEGIN
    ALTER TABLE dbo.PRAN_MASTER
    ADD NORM_TIER_TYPE AS (CONVERT(varchar(8), UPPER(LTRIM(RTRIM(TIER_TYPE))))) PERSISTED;
END";
            ExecuteNonQueryWithSqlContext(cmd, "ensure PRAN_MASTER.NORM_TIER_TYPE computed column");
        }

        private static void EnsurePranMasterTierUniqueIndex(SqlConnection cn, SqlTransaction tx)
        {
            using var cmd = tx == null ? cn.CreateCommand() : CreateCommand(cn, tx);
            cmd.CommandTimeout = 0;
            cmd.CommandText = @"
IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.PRAN_MASTER')
      AND name = N'UX_PRAN_MASTER_Import_Pran_Tier')
BEGIN
    CREATE UNIQUE NONCLUSTERED INDEX UX_PRAN_MASTER_Import_Pran_Tier
        ON dbo.PRAN_MASTER (ImportId, PRAN_BI, TIER_TYPE)
        WHERE TIER_TYPE IN ('T1', 'T2');
END";
            ExecuteNonQueryWithSqlContext(cmd, "ensure UX_PRAN_MASTER_Import_Pran_Tier index");
        }

        private static string BuildPranMasterMergeSql(
            bool hasUpsStatus,
            bool hasT2TaxSaver,
            bool hasT1Vas,
            bool hasT2Vas)
        {
            string srcUps = hasUpsStatus
                ? ", NULLIF(LTRIM(RTRIM(UPS_STATUS)), '') AS UPS_STATUS"
                : string.Empty;
            string srcT2Tax = hasT2TaxSaver
                ? ", NULLIF(LTRIM(RTRIM(TIER2_TAX_SAVER_STATUS)), '') AS TIER2_TAX_SAVER_STATUS"
                : string.Empty;
            string srcT1Vas = hasT1Vas
                ? ", NULLIF(LTRIM(RTRIM(TIER1_VIRTUAL_ACCOUNT_STATUS)), '') AS TIER1_VIRTUAL_ACCOUNT_STATUS"
                : string.Empty;
            string srcT2Vas = hasT2Vas
                ? ", NULLIF(LTRIM(RTRIM(TIER2_VIRTUAL_ACCOUNT_STATUS)), '') AS TIER2_VIRTUAL_ACCOUNT_STATUS"
                : string.Empty;

            string updUps = hasUpsStatus ? ",\r\n        tgt.UPS_STATUS = COALESCE(src.UPS_STATUS, tgt.UPS_STATUS)" : string.Empty;
            string updT2Tax = hasT2TaxSaver ? ",\r\n        tgt.TIER2_TAX_SAVER_STATUS = COALESCE(src.TIER2_TAX_SAVER_STATUS, tgt.TIER2_TAX_SAVER_STATUS)" : string.Empty;
            string updT1Vas = hasT1Vas ? ",\r\n        tgt.TIER1_VIRTUAL_ACCOUNT_STATUS = COALESCE(src.TIER1_VIRTUAL_ACCOUNT_STATUS, tgt.TIER1_VIRTUAL_ACCOUNT_STATUS)" : string.Empty;
            string updT2Vas = hasT2Vas ? ",\r\n        tgt.TIER2_VIRTUAL_ACCOUNT_STATUS = COALESCE(src.TIER2_VIRTUAL_ACCOUNT_STATUS, tgt.TIER2_VIRTUAL_ACCOUNT_STATUS)" : string.Empty;

            string insUps = hasUpsStatus ? ",\r\n        UPS_STATUS" : string.Empty;
            string insT2Tax = hasT2TaxSaver ? ",\r\n        TIER2_TAX_SAVER_STATUS" : string.Empty;
            string insT1Vas = hasT1Vas ? ",\r\n        TIER1_VIRTUAL_ACCOUNT_STATUS" : string.Empty;
            string insT2Vas = hasT2Vas ? ",\r\n        TIER2_VIRTUAL_ACCOUNT_STATUS" : string.Empty;

            string valUps = hasUpsStatus ? ",\r\n        src.UPS_STATUS" : string.Empty;
            string valT2Tax = hasT2TaxSaver ? ",\r\n        src.TIER2_TAX_SAVER_STATUS" : string.Empty;
            string valT1Vas = hasT1Vas ? ",\r\n        src.TIER1_VIRTUAL_ACCOUNT_STATUS" : string.Empty;
            string valT2Vas = hasT2Vas ? ",\r\n        src.TIER2_VIRTUAL_ACCOUNT_STATUS" : string.Empty;

            return $@"
MERGE INTO dbo.PRAN_MASTER AS tgt
USING
(
    SELECT
        TRY_CAST(LTRIM(RTRIM(PRAN)) AS numeric(12, 0)) AS PRAN,
        @pranMasterTier AS TIER_TYPE,
        NULLIF(LTRIM(RTRIM(TIER1_STATUS)), '') AS TIER1_STATUS,
        NULLIF(LTRIM(RTRIM(TIER2_STATUS)), '') AS TIER2_STATUS{srcT2Tax}{srcUps}{srcT1Vas}{srcT2Vas},
        TRY_CONVERT(date, GENERATION_DATE) AS GENERATION_DATE,
        NULLIF(LTRIM(RTRIM(INVESTMENT_CHOICE)), '') AS INVESTMENT_CHOICE,
        NULLIF(LTRIM(RTRIM(SUBSCRIBER_FIRST_NAME)), '') AS SUBSCRIBER_FIRST_NAME,
        NULLIF(LTRIM(RTRIM(SUBSCRIBER_MIDDLE_NAME)), '') AS SUBSCRIBER_MIDDLE_NAME,
        NULLIF(LTRIM(RTRIM(SUBSCRIBER_LAST_NAME)), '') AS SUBSCRIBER_LAST_NAME,
        NULLIF(LTRIM(RTRIM(SUBSCRIBER_CORR_ADDR_LN1)), '') AS SUBSCRIBER_CORR_ADDR_LN1,
        NULLIF(LTRIM(RTRIM(SUBSCRIBER_CORR_ADDR_LN2)), '') AS SUBSCRIBER_CORR_ADDR_LN2,
        NULLIF(LTRIM(RTRIM(SUBSCRIBER_CORR_ADDR_LN3)), '') AS SUBSCRIBER_CORR_ADDR_LN3,
        NULLIF(LTRIM(RTRIM(ROAD_STREET_NO)), '') AS ROAD_STREET_NO,
        NULLIF(LTRIM(RTRIM(LANDMARK)), '') AS LANDMARK,
        NULLIF(LTRIM(RTRIM(UPPER(SUBSCRIBER_CORR_ADDR_LN4))), '') AS SUBSCRIBER_CORR_ADDR_LN4,
        TRY_CAST(SUBSCRIBER_CORR_PIN_CODE AS numeric(8, 0)) AS SUBSCRIBER_CORR_PIN_CODE,
        NULLIF(LTRIM(RTRIM(SUBSCRIBER_CORR_STATE_CODE)), '') AS SUBSCRIBER_CORR_STATE_CODE,
        NULLIF(LTRIM(RTRIM(SUBSCRIBER_CORR_COUNTRY_CODE)), '') AS SUBSCRIBER_CORR_COUNTRY_CODE,
        NULLIF(LTRIM(RTRIM(DDO_REG_NO)), '') AS DDO_REG_NO,
        NULLIF(LTRIM(RTRIM(DDO_OFFICE_NAME)), '') AS DDO_OFFICE_NAME,
        TRY_CAST(PAO_REG_NO AS numeric(10, 0)) AS PAO_REG_NO,
        NULLIF(LTRIM(RTRIM(PAO_NAME)), '') AS PAO_NAME,
        NULLIF(LTRIM(RTRIM(IFA_STATUS)), '') AS IFA_STATUS,
        NULLIF(LTRIM(RTRIM(PAO_GOV_TYPE)), '') AS PAO_GOV_TYPE,
        NULLIF(LTRIM(RTRIM(PAO_TYPE)), '') AS PAO_TYPE,
        NULLIF(LTRIM(RTRIM(LANGUAGE_FLAG)), '') AS LANGUAGE_FLAG,
        NULLIF(LTRIM(RTRIM(SUBSCRIBER_HINDI_FIRST_NAME)), '') AS SUBSCRIBER_HINDI_FIRST_NAME,
        NULLIF(LTRIM(RTRIM(SUBSCRIBER_HINDI_MIDDLE_NAME)), '') AS SUBSCRIBER_HINDI_MIDDLE_NAME,
        NULLIF(LTRIM(RTRIM(SUBSCRIBER_HINDI_LAST_NAME)), '') AS SUBSCRIBER_HINDI_LAST_NAME,
        TRY_CAST(MOBILE_NUMBER AS numeric(14, 0)) AS MOBILE_NUMBER,
        NULLIF(LTRIM(RTRIM(EMAIL_ID)), '') AS EMAIL_ID,
        TRY_CONVERT(date, DOB, 105) AS DOB,
        @importId AS ImportId
    FROM dbo.STG_PRAN_MASTER
    WHERE TRY_CAST(LTRIM(RTRIM(PRAN)) AS numeric(12, 0)) IS NOT NULL
) AS src
ON tgt.ImportId = src.ImportId
 AND tgt.PRAN = src.PRAN
 AND tgt.NORM_TIER_TYPE = src.TIER_TYPE
WHEN MATCHED THEN
    UPDATE SET
        tgt.TIER_TYPE = src.TIER_TYPE,
        tgt.TIER1_STATUS = COALESCE(src.TIER1_STATUS, tgt.TIER1_STATUS),
        tgt.TIER2_STATUS = COALESCE(src.TIER2_STATUS, tgt.TIER2_STATUS){updT2Tax}{updUps}{updT1Vas}{updT2Vas},
        tgt.GENERATION_DATE = COALESCE(src.GENERATION_DATE, tgt.GENERATION_DATE),
        tgt.INVESTMENT_CHOICE = COALESCE(src.INVESTMENT_CHOICE, tgt.INVESTMENT_CHOICE),
        tgt.SUBSCRIBER_FIRST_NAME = COALESCE(src.SUBSCRIBER_FIRST_NAME, tgt.SUBSCRIBER_FIRST_NAME),
        tgt.SUBSCRIBER_MIDDLE_NAME = COALESCE(src.SUBSCRIBER_MIDDLE_NAME, tgt.SUBSCRIBER_MIDDLE_NAME),
        tgt.SUBSCRIBER_LAST_NAME = COALESCE(src.SUBSCRIBER_LAST_NAME, tgt.SUBSCRIBER_LAST_NAME),
        tgt.SUBSCRIBER_CORR_ADDR_LN1 = COALESCE(src.SUBSCRIBER_CORR_ADDR_LN1, tgt.SUBSCRIBER_CORR_ADDR_LN1),
        tgt.SUBSCRIBER_CORR_ADDR_LN2 = COALESCE(src.SUBSCRIBER_CORR_ADDR_LN2, tgt.SUBSCRIBER_CORR_ADDR_LN2),
        tgt.SUBSCRIBER_CORR_ADDR_LN3 = COALESCE(src.SUBSCRIBER_CORR_ADDR_LN3, tgt.SUBSCRIBER_CORR_ADDR_LN3),
        tgt.ROAD_STREET_NO = COALESCE(src.ROAD_STREET_NO, tgt.ROAD_STREET_NO),
        tgt.LANDMARK = COALESCE(src.LANDMARK, tgt.LANDMARK),
        tgt.SUBSCRIBER_CORR_ADDR_LN4 = COALESCE(src.SUBSCRIBER_CORR_ADDR_LN4, tgt.SUBSCRIBER_CORR_ADDR_LN4),
        tgt.SUBSCRIBER_CORR_PIN_CODE = COALESCE(src.SUBSCRIBER_CORR_PIN_CODE, tgt.SUBSCRIBER_CORR_PIN_CODE),
        tgt.SUBSCRIBER_CORR_STATE_CODE = COALESCE(src.SUBSCRIBER_CORR_STATE_CODE, tgt.SUBSCRIBER_CORR_STATE_CODE),
        tgt.SUBSCRIBER_CORR_COUNTRY_CODE = COALESCE(src.SUBSCRIBER_CORR_COUNTRY_CODE, tgt.SUBSCRIBER_CORR_COUNTRY_CODE),
        tgt.DDO_REG_NO = COALESCE(src.DDO_REG_NO, tgt.DDO_REG_NO),
        tgt.DDO_OFFICE_NAME = COALESCE(src.DDO_OFFICE_NAME, tgt.DDO_OFFICE_NAME),
        tgt.PAO_REG_NO = COALESCE(src.PAO_REG_NO, tgt.PAO_REG_NO),
        tgt.PAO_NAME = COALESCE(src.PAO_NAME, tgt.PAO_NAME),
        tgt.IFA_STATUS = COALESCE(src.IFA_STATUS, tgt.IFA_STATUS),
        tgt.PAO_GOV_TYPE = COALESCE(src.PAO_GOV_TYPE, tgt.PAO_GOV_TYPE),
        tgt.PAO_TYPE = COALESCE(src.PAO_TYPE, tgt.PAO_TYPE),
        tgt.LANGUAGE_FLAG = COALESCE(src.LANGUAGE_FLAG, tgt.LANGUAGE_FLAG),
        tgt.SUBSCRIBER_HINDI_FIRST_NAME = COALESCE(src.SUBSCRIBER_HINDI_FIRST_NAME, tgt.SUBSCRIBER_HINDI_FIRST_NAME),
        tgt.SUBSCRIBER_HINDI_MIDDLE_NAME = COALESCE(src.SUBSCRIBER_HINDI_MIDDLE_NAME, tgt.SUBSCRIBER_HINDI_MIDDLE_NAME),
        tgt.SUBSCRIBER_HINDI_LAST_NAME = COALESCE(src.SUBSCRIBER_HINDI_LAST_NAME, tgt.SUBSCRIBER_HINDI_LAST_NAME),
        tgt.MOBILE_NUMBER = COALESCE(src.MOBILE_NUMBER, tgt.MOBILE_NUMBER),
        tgt.EMAIL_ID = COALESCE(src.EMAIL_ID, tgt.EMAIL_ID),
        tgt.DOB = COALESCE(src.DOB, tgt.DOB)
WHEN NOT MATCHED THEN
    INSERT
    (
        PRAN,
        TIER_TYPE,
        TIER1_STATUS,
        TIER2_STATUS{insT2Tax}{insUps}{insT1Vas}{insT2Vas},
        GENERATION_DATE,
        INVESTMENT_CHOICE,
        SUBSCRIBER_FIRST_NAME,
        SUBSCRIBER_MIDDLE_NAME,
        SUBSCRIBER_LAST_NAME,
        SUBSCRIBER_CORR_ADDR_LN1,
        SUBSCRIBER_CORR_ADDR_LN2,
        SUBSCRIBER_CORR_ADDR_LN3,
        ROAD_STREET_NO,
        LANDMARK,
        SUBSCRIBER_CORR_ADDR_LN4,
        SUBSCRIBER_CORR_PIN_CODE,
        SUBSCRIBER_CORR_STATE_CODE,
        SUBSCRIBER_CORR_COUNTRY_CODE,
        DDO_REG_NO,
        DDO_OFFICE_NAME,
        PAO_REG_NO,
        PAO_NAME,
        IFA_STATUS,
        PAO_GOV_TYPE,
        PAO_TYPE,
        LANGUAGE_FLAG,
        SUBSCRIBER_HINDI_FIRST_NAME,
        SUBSCRIBER_HINDI_MIDDLE_NAME,
        SUBSCRIBER_HINDI_LAST_NAME,
        MOBILE_NUMBER,
        EMAIL_ID,
        DOB,
        ImportId
    )
    VALUES
    (
        src.PRAN,
        src.TIER_TYPE,
        src.TIER1_STATUS,
        src.TIER2_STATUS{valT2Tax}{valUps}{valT1Vas}{valT2Vas},
        src.GENERATION_DATE,
        src.INVESTMENT_CHOICE,
        src.SUBSCRIBER_FIRST_NAME,
        src.SUBSCRIBER_MIDDLE_NAME,
        src.SUBSCRIBER_LAST_NAME,
        src.SUBSCRIBER_CORR_ADDR_LN1,
        src.SUBSCRIBER_CORR_ADDR_LN2,
        src.SUBSCRIBER_CORR_ADDR_LN3,
        src.ROAD_STREET_NO,
        src.LANDMARK,
        src.SUBSCRIBER_CORR_ADDR_LN4,
        src.SUBSCRIBER_CORR_PIN_CODE,
        src.SUBSCRIBER_CORR_STATE_CODE,
        src.SUBSCRIBER_CORR_COUNTRY_CODE,
        src.DDO_REG_NO,
        src.DDO_OFFICE_NAME,
        src.PAO_REG_NO,
        src.PAO_NAME,
        src.IFA_STATUS,
        src.PAO_GOV_TYPE,
        src.PAO_TYPE,
        src.LANGUAGE_FLAG,
        src.SUBSCRIBER_HINDI_FIRST_NAME,
        src.SUBSCRIBER_HINDI_MIDDLE_NAME,
        src.SUBSCRIBER_HINDI_LAST_NAME,
        src.MOBILE_NUMBER,
        src.EMAIL_ID,
        src.DOB,
        src.ImportId
    );";
        }

        private static void LogInfo(string message)
        {
            LogHelper.LogInfoToFile(LogFileName, LogTag, message);
        }

        private static void LogWarning(string message)
        {
            LogHelper.LogWarningToFile(LogFileName, LogTag, message);
        }

        private static void LogError(string message)
        {
            LogHelper.LogErrorToFile(LogFileName, LogTag, message);
        }

        private static void LogImportFailure(string filePath, ImportFailureDetails details)
        {
            var builder = new StringBuilder();
            builder.Append($"Import failed. File='{filePath}'. Reason: {details?.Reason ?? "Unknown error"}");

            if (details?.InputFileLineNumber is int inputLineNumber)
            {
                builder.Append($" | InputLine={inputLineNumber}");
                builder.Append($" | InputText='{AbbreviateForLog(details.InputFileLineText)}'");
            }

            if (details?.SqlLineNumber is int sqlLineNumber)
            {
                builder.Append($" | SqlLine={sqlLineNumber}");
                builder.Append($" | SqlText='{AbbreviateForLog(details.SqlLineText)}'");
            }

            LogHelper.LogErrorToFile("StateImportFailures.txt", LogTag, builder.ToString());
        }

        private static string GetFailureSummary(Exception ex)
        {
            var sqlEx = FindSqlException(ex);
            if (sqlEx != null && sqlEx.Errors.Count > 0)
            {
                var errors = sqlEx.Errors
                    .Cast<SqlError>()
                    .Select(err => $"[{err.Number}] {err.Message}")
                    .Distinct()
                    .Take(5)
                    .ToList();

                if (errors.Count > 0)
                    return string.Join(" | ", errors);
            }

            return ex?.GetBaseException()?.Message ?? ex?.Message ?? "Unknown error";
        }

        private static string AbbreviateForLog(string value, int maxLength = 600)
        {
            if (string.IsNullOrEmpty(value))
                return string.Empty;

            var singleLine = value
                .Replace('\r', ' ')
                .Replace('\n', ' ');

            if (singleLine.Length <= maxLength)
                return singleLine;

            return singleLine.Substring(0, maxLength) + "...";
        }

        private static void EnsureTierTypeWidth(SqlConnection cn, string table)
        {
            if (!string.Equals(table, "TOTAL_TXN_DTLS_PART2", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(table, "LEGACY_TOT_TXN_DTLS_PART2", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            EnsureTierTypeWidthForTable(cn, $"dbo.{table}");
            EnsureTierTypeWidthForTable(cn, $"dbo.STG_{table}");
        }

        private static void EnsureTierTypeWidthForTable(SqlConnection cn, string tableName)
        {
            using var cmd = cn.CreateCommand();
            cmd.CommandText = @"
DECLARE @tableName sysname = @t;
DECLARE @len int = COL_LENGTH(@tableName, 'TIER_TYPE');
IF @len IS NOT NULL AND @len < 2
BEGIN
    DECLARE @nullable bit = COLUMNPROPERTY(OBJECT_ID(@tableName), 'TIER_TYPE', 'AllowsNull');
    DECLARE @sql nvarchar(max) = N'ALTER TABLE ' + @tableName + N' ALTER COLUMN TIER_TYPE varchar(2) ' +
        CASE WHEN @nullable = 1 THEN 'NULL' ELSE 'NOT NULL' END;
    EXEC (@sql);
END";
            cmd.Parameters.Clear();
            cmd.Parameters.AddWithValue("@t", tableName);

            cmd.ExecuteNonQuery();
            LogInfo($"Ensured TIER_TYPE width for '{tableName}'.");
        }

        private static void EnsurePranMasterDobWidth(SqlConnection cn)
        {
            EnsurePranMasterDobWidth(cn, tx: null);
        }

        private static void EnsurePranMasterDobWidth(SqlConnection cn, SqlTransaction tx)
        {
            EnsurePranMasterDobWidthForTable(cn, tx, "dbo.STG_PRAN_MASTER");
        }

        private static void EnsureStageSchema(SqlConnection cn, SqlTransaction tx, string table)
        {
            string stage = $"dbo.STG_{table}";
            string dest = $"dbo.{table}";

            BulkImportSchemaHelper.EnsureStageSchema(cn, stage, dest, tx);

            if (string.Equals(table, "PRAN_MASTER", StringComparison.OrdinalIgnoreCase))
            {
                BulkImportSchemaHelper.EnsureTextColumnMinWidth(cn, stage, "DOB", 20, tx);
                BulkImportSchemaHelper.EnsureTextColumnMinWidth(cn, stage, "SUBSCRIBER_CORR_STATE_CODE", 10, tx);
                EnsurePranMasterStagingMatchesDelFile(cn, tx);

                // Some upstream files can contain long descriptive values in status fields.
                // Ensure both staging and destination can store them to avoid truncation failures.
                var textMaxColumns = new[]
                {
                    "TIER1_STATUS",
                    "TIER2_STATUS",
                    "TIER2_TAX_SAVER_STATUS",
                    "UPS_STATUS",
                    "TIER1_VIRTUAL_ACCOUNT_STATUS",
                    "TIER2_VIRTUAL_ACCOUNT_STATUS"
                };

                foreach (var column in textMaxColumns)
                {
                    BulkImportSchemaHelper.EnsureTextColumnMax(cn, stage, column, tx);
                    BulkImportSchemaHelper.EnsureTextColumnMax(cn, dest, column, tx);
                }
            }

            if (string.Equals(table, "TOTAL_TXN_DTLS_PART2", StringComparison.OrdinalIgnoreCase))
            {
                BulkImportSchemaHelper.EnsureAllStageColumnsText(cn, stage, tx);
                BulkImportSchemaHelper.EnsureTextColumnMax(cn, stage, "FILLER_1", tx);
                BulkImportSchemaHelper.EnsureTextColumnMax(cn, dest, "FILLER_1", tx);
                BulkImportSchemaHelper.EnsureTextColumnMax(cn, stage, "TIER_TYPE", tx);
                BulkImportSchemaHelper.EnsureTextColumnMax(cn, dest, "TIER_TYPE", tx);
            }

            if (string.Equals(table, "TXN_DTLS_PART", StringComparison.OrdinalIgnoreCase))
            {
                BulkImportSchemaHelper.EnsureTextColumnMax(cn, stage, "FILLER_1", tx);
                BulkImportSchemaHelper.EnsureTextColumnMax(cn, dest, "FILLER_1", tx);
            }

            if (string.Equals(table, "UNIT_OPEN_BAL", StringComparison.OrdinalIgnoreCase))
            {
                BulkImportSchemaHelper.EnsureAllStageColumnsText(cn, stage, tx);
                BulkImportSchemaHelper.EnsureTextColumnMax(cn, stage, "FILLER_1", tx);
                BulkImportSchemaHelper.EnsureTextColumnMax(cn, dest, "FILLER_1", tx);
                BulkImportSchemaHelper.EnsureTextColumnMax(cn, stage, "FILLER_2", tx);
                BulkImportSchemaHelper.EnsureTextColumnMax(cn, dest, "FILLER_2", tx);
                BulkImportSchemaHelper.EnsureTextColumnMax(cn, stage, "TIER_TYPE", tx);
                BulkImportSchemaHelper.EnsureTextColumnMax(cn, dest, "TIER_TYPE", tx);
                BulkImportSchemaHelper.EnsureTextColumnMax(cn, stage, "SCHEME_UNITS_3", tx);
                BulkImportSchemaHelper.EnsureDecimalColumnMinPrecisionScale(cn, dest, "SCHEME_UNITS_3", 38, 18, tx);
            }
        }

        private static void EnsurePranMasterDobWidthForTable(SqlConnection cn, SqlTransaction tx, string tableName)
        {
            using var cmd = tx == null ? cn.CreateCommand() : CreateCommand(cn, tx);
            cmd.CommandText = @"
DECLARE @tableName sysname = @t;
DECLARE @type sysname;
DECLARE @len int;
DECLARE @nullable bit;

SELECT
    @type = ty.name,
    @len = c.max_length,
    @nullable = c.is_nullable
FROM sys.columns c
JOIN sys.types ty ON c.user_type_id = ty.user_type_id
WHERE c.object_id = OBJECT_ID(@tableName)
  AND c.name = 'DOB';

IF @type IS NOT NULL AND @type IN ('varchar', 'nvarchar', 'char', 'nchar')
BEGIN
    IF @len IS NOT NULL AND @len < 10
    BEGIN
        DECLARE @sql nvarchar(max) = N'ALTER TABLE ' + @tableName +
            N' ALTER COLUMN DOB ' + @type + N'(20) ' +
            CASE WHEN @nullable = 1 THEN 'NULL' ELSE 'NOT NULL' END;
        EXEC (@sql);
    END
END";
            cmd.Parameters.Clear();
            cmd.Parameters.AddWithValue("@t", tableName);

            cmd.ExecuteNonQuery();
            LogInfo($"Ensured DOB width for '{tableName}'.");
        }

        /// <summary>
        /// Builds a UTF-8 (no BOM) temp copy of the source <c>.del</c> file with problematic characters removed
        /// so BULK INSERT (<c>CODEPAGE 65001</c>) sees the same text the app decoded — avoiding mis-parsed fields
        /// and truncation errors when raw bytes are invalid UTF-8 or contain control/zero-width characters.
        /// </summary>
        /// <param name="fileNameWithoutExtension">e.g. <c>DDO_MASTER</c> from <c>DDO_MASTER.del</c>.</param>
        private static string CreateSanitizedBulkImportFile(string sourcePath, string fileNameWithoutExtension)
        {
            if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
                return null;

            var forceUtf8NormalizedCopy =
                string.Equals(fileNameWithoutExtension, "DDO_MASTER", StringComparison.OrdinalIgnoreCase);

            string tempPath = null;
            var removedCount = 0;
            try
            {
                tempPath = Path.Combine(
                    Path.GetTempPath(),
                    $"state_sanitized_{Guid.NewGuid():N}{Path.GetExtension(sourcePath)}");

                using var sourceStream = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var reader = new StreamReader(
                    sourceStream,
                    new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: false),
                    detectEncodingFromByteOrderMarks: true);
                using var writer = new StreamWriter(
                    tempPath,
                    append: false,
                    encoding: new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

                while (!reader.EndOfStream)
                {
                    var line = reader.ReadLine();
                    if (line == null)
                        continue;

                    var sanitizedLine = RemoveProblemCharacters(line, ref removedCount);
                    writer.WriteLine(sanitizedLine);
                }

                if (removedCount == 0 && !forceUtf8NormalizedCopy)
                {
                    TryDeleteTempFile(tempPath);
                    return null;
                }

                if (removedCount > 0)
                {
                    LogWarning(
                        $"Sanitized file '{Path.GetFileName(sourcePath)}' by removing {removedCount} problematic character(s) before BULK INSERT.");
                }
                else if (forceUtf8NormalizedCopy)
                {
                    LogInfo(
                        $"Using UTF-8 normalized temp copy of '{Path.GetFileName(sourcePath)}' for BULK INSERT (matches Tier-1 DDO layout / CODEPAGE 65001).");
                }

                return tempPath;
            }
            catch (Exception ex)
            {
                TryDeleteTempFile(tempPath);
                LogWarning($"Sanitization skipped for '{sourcePath}'. Using original file. Error: {ex.Message}");
                return null;
            }
        }

        private static string RemoveProblemCharacters(string value, ref int removedCount)
        {
            if (string.IsNullOrEmpty(value))
                return value ?? string.Empty;

            StringBuilder sb = null;
            for (int i = 0; i < value.Length; i++)
            {
                var ch = value[i];
                var keep = IsAllowedDataCharacter(ch);

                if (keep && char.IsHighSurrogate(ch))
                {
                    if (i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
                    {
                        if (sb != null)
                        {
                            sb.Append(ch);
                            sb.Append(value[i + 1]);
                        }
                        i++;
                        continue;
                    }

                    keep = false;
                }
                else if (keep && char.IsLowSurrogate(ch))
                {
                    keep = false;
                }

                if (keep)
                {
                    if (sb != null)
                        sb.Append(ch);
                    continue;
                }

                removedCount++;
                sb ??= new StringBuilder(value.Length);
                if (sb.Length == 0 && i > 0)
                    sb.Append(value, 0, i);
            }

            return sb == null ? value : sb.ToString();
        }

        private static bool IsAllowedDataCharacter(char ch)
        {
            // Replacement from invalid UTF-8 or corrupt byte sequences
            if (ch == '\uFFFD')
                return false;

            if (ch == '\0')
                return false;

            // C0/C1 controls (keep tab — rare in field text but harmless for ^ delimited rows)
            if (ch < '\u0020' && ch != '\t')
                return false;

            if (ch == '\u007F')
                return false;

            // NEL / Unicode line & paragraph separators — can break record parsing or confuse BULK column alignment
            if (ch == '\u0085' || ch == '\u2028' || ch == '\u2029')
                return false;

            // Zero-width space, ZWJ/ZWNJ, BOM as data
            if (ch == '\u200B' || ch == '\u200C' || ch == '\u200D' || ch == '\uFEFF')
                return false;

            // Soft hyphen — often appears in legacy extracts and can interact badly with varchar sizing
            if (ch == '\u00AD')
                return false;

            return true;
        }

        private static void TryDeleteTempFile(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                return;

            try
            {
                File.Delete(filePath);
            }
            catch (Exception ex)
            {
                LogWarning($"Failed to delete temp sanitized file '{filePath}'. Error: {ex.Message}");
            }
        }
    }
}
