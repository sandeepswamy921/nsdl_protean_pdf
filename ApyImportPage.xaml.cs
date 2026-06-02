using Microsoft.Data.SqlClient;
using Microsoft.Win32;
using NSDL_Protean_DNF.Infrastructure;
using QRCoder;
using System;
using System.Collections.Generic;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;



namespace NSDL_Protean_DNF
{
    public partial class ApyImportPage : Page
    {
        private const string ImportLogTag = "APY Import";
        private const int ApyParallelWorkerCount = 8;
        private static readonly Regex FileRowRegex =
            new(@"\brow\s+(\d+)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private int _totalFiles;
        private int _completedFiles;
        private readonly Dictionary<string, string> _columnListCache =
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

        private sealed class ImportFailureDetails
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

        public ApyImportPage()
        {
            InitializeComponent();
            BtnImport.IsEnabled = false;
        }

        private void UpdateImportButtonState()
        {
            var folderPath = TxtPath?.Text?.Trim();
            BtnImport.IsEnabled = !string.IsNullOrWhiteSpace(folderPath) && Directory.Exists(folderPath);
        }

        private void TxtPath_TextChanged(object sender, TextChangedEventArgs e)
        {
            UpdateImportButtonState();
        }

        private void ImportInput_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter && e.Key != Key.Return)
                return;

            e.Handled = true;
            Import_Click(BtnImport, new RoutedEventArgs(Button.ClickEvent));
        }

        private void UpdateProgress(string currentFile)
        {
            _completedFiles++;

            double percent = (_completedFiles * 100.0) / _totalFiles;

            Dispatcher.Invoke(() =>
            {
                ImportProgress.Value = percent;
                LblProgress.Text = $"Imported {_completedFiles}/{_totalFiles} files — {currentFile}";
            });
        }

        // ===============================
        // UI EVENTS
        // ===============================
        private void Browse_Click(object sender, RoutedEventArgs e)
        {
            LogHelper.LogInfo(ImportLogTag, "Browse dialog opened for APY folder selection.");

            var dlg = new OpenFileDialog
            {
                Title = "Select any file inside APY folder",
                Filter = "All Files (*.*)|*.*",
                CheckFileExists = true
            };

            if (dlg.ShowDialog() == true && !string.IsNullOrWhiteSpace(dlg.FileName))
            {
                string folderPath = Path.GetDirectoryName(dlg.FileName);

                if (!string.IsNullOrWhiteSpace(folderPath) && Directory.Exists(folderPath))
                {
                    TxtPath.Text = folderPath;
                    UpdateImportButtonState();
                    LogHelper.LogInfo(ImportLogTag, $"APY folder selected: {folderPath}");
                }
                else
                {
                    LogHelper.LogWarning(ImportLogTag, $"Invalid folder selected from browse dialog. Candidate path: {folderPath ?? "(null)"}");
                    MessageBox.Show("Invalid folder selected.", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            else
            {
                LogHelper.LogInfo(ImportLogTag, "Browse dialog closed without selecting a folder.");
            }
        }
        private static byte[] ComputeSha256(string path)
        {
            using var sha = SHA256.Create();
            using var stream = File.OpenRead(path);
            return sha.ComputeHash(stream);
        }

        private bool FileAlreadyImported(SqlConnection cn, string fileName, FileInfo fi, byte[] hash, out string importedAt)
        {
            importedAt = "";
            using var cmd = cn.CreateCommand();
            cmd.CommandText = @"
        SELECT TOP 1 ih.TimeStamp
        FROM FilesHistory fh
        JOIN ImportHistory ih ON fh.fkIHId = ih.Id
        WHERE fh.FileName = @f
          AND (
                (fh.FileHash IS NOT NULL AND fh.FileHash = @h)
                OR (fh.CreationDate = @cd AND fh.FileSize = @sz)
              )";
            cmd.Parameters.AddWithValue("@f", fileName);
            cmd.Parameters.Add("@h", System.Data.SqlDbType.VarBinary, 32).Value = hash;
            cmd.Parameters.AddWithValue("@cd", fi.CreationTime);
            cmd.Parameters.AddWithValue("@sz", fi.Length);

            using var rdr = cmd.ExecuteReader();
            if (rdr.Read())
            {
                importedAt = rdr.GetDateTime(0).ToString("dd/MMM/yyyy HH:mm:ss");
                return true;
            }
            return false;
        }

        private void Import_Click(object sender, RoutedEventArgs e)
        {
            LogHelper.LogInfo(ImportLogTag, $"Import requested. Description='{TxtDescription.Text?.Trim()}', Folder='{TxtPath.Text?.Trim()}'.");

            if (string.IsNullOrWhiteSpace(TxtDescription.Text))
            {
                LogHelper.LogWarning(ImportLogTag, "Import blocked because description is empty.");
                MessageBox.Show("Please enter Description.");
                TxtDescription.Focus();
                return;
            }

            if (string.IsNullOrWhiteSpace(TxtPath.Text) || !Directory.Exists(TxtPath.Text))
            {
                LogHelper.LogWarning(ImportLogTag, $"Import blocked because APY folder is invalid: {TxtPath.Text?.Trim() ?? "(null)"}");
                MessageBox.Show("Please select a valid APY folder first.");
                return;
            }

            StartImport(TxtPath.Text);
        }

        // ===============================
        // MAIN IMPORT PIPELINE
        // ===============================

        private static string SafeSuffix(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return "";

            var sb = new System.Text.StringBuilder(input.Length);
            foreach (var c in input)
            {
                if (char.IsLetterOrDigit(c) || c == '_')
                    sb.Append(c);
            }
            return sb.ToString();
        }

//        private void CreateTempViewsForInLandCount(long importId)
//        {
//            using var cn = Db.Open();
//            using var cmd = cn.CreateCommand();
//            cmd.CommandTimeout = 0;

//            void Exec(string sql)
//            {
//                cmd.CommandText = sql;
//                cmd.ExecuteNonQuery();
//            }

//            // Drop old temp views
//            Exec("IF OBJECT_ID('dbo.MainQuery_TMP', 'V') IS NOT NULL DROP VIEW dbo.MainQuery_TMP;");
//            Exec("IF OBJECT_ID('dbo.APYQueryInLand_TMP', 'V') IS NOT NULL DROP VIEW dbo.APYQueryInLand_TMP;");
//            Exec("IF OBJECT_ID('dbo.APYQueryA4_TMP', 'V') IS NOT NULL DROP VIEW dbo.APYQueryA4_TMP;");

//            // Create MainQuery_TMP
//            Exec($@"
//CREATE VIEW dbo.MainQuery_TMP AS
//SELECT 0 AS A, a.Id
//FROM dbo.AMT_OPEN_BAL a
//LEFT JOIN dbo.ExcludedPRAN e ON a.Id = e.Id
//WHERE e.Id IS NULL
//  AND a.ImportId = {importId}

//UNION ALL

//SELECT 1 AS A, r.Id
//FROM dbo.INV_REDEM_DTLS r
//LEFT JOIN dbo.ExcludedPRAN e ON r.Id = e.Id
//WHERE e.Id IS NULL
//  AND r.ImportId = {importId}

//UNION ALL

//SELECT 2 AS A, t.Id
//FROM dbo.TOTAL_INV_REDEM_DTLS t
//LEFT JOIN dbo.ExcludedPRAN e ON t.Id = e.Id
//WHERE e.Id IS NULL
//  AND t.ImportId = {importId};
//");

//            // Create APYQueryInLand_TMP
//            Exec(@"
//CREATE VIEW dbo.APYQueryInLand_TMP AS
//SELECT COUNT(Id) AS C, Id
//FROM dbo.MainQuery_TMP
//GROUP BY Id
//HAVING COUNT(Id) < 30;
//");

//            // Create APYQueryA4_TMP
//            Exec(@"
//CREATE VIEW dbo.APYQueryA4_TMP AS
//SELECT COUNT(Id) AS C, Id
//FROM dbo.MainQuery_TMP
//GROUP BY Id
//HAVING COUNT(Id) >= 30;
//");
//        }





        private async void StartImport(string folderPath)
        {
            BtnBrowse.IsEnabled = false;
            BtnImport.IsEnabled = false;
            LogHelper.LogInfo(ImportLogTag, $"Import pipeline started for folder: {folderPath}");

            string bulkErrorDir = string.Empty;
            if (!OutputFolderHelper.TryResolveWritableFolder(
                Path.Combine(OutputFolderHelper.LogPath, "BulkErrors"),
                "write logs",
                out bulkErrorDir))
            {
                LogHelper.LogWarning(ImportLogTag, "Bulk error folder could not be resolved. Legacy runtime error logs will be skipped.");
                MessageBox.Show(
                    "Log folder is not accessible. Error logs will be skipped.",
                    "Log Folder Access",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
            else
            {
                LogHelper.LogInfo(ImportLogTag, $"Bulk error folder resolved: {bulkErrorDir}");
            }

            ImportFailureDetails latestFailureDetails = null;
            string failedFilePath = null;
            long importId = 0;

            try
            {
                if (string.IsNullOrWhiteSpace(TxtDescription.Text))
                {
                    LogHelper.LogWarning(ImportLogTag, "Import stopped because description became empty before processing.");
                    MessageBox.Show("Please enter Description.");
                    TxtDescription.Focus();
                    return;
                }

                if (DescriptionExists(TxtDescription.Text.Trim()))
                {
                    LogHelper.LogWarning(ImportLogTag, $"Import stopped because description already exists: {TxtDescription.Text.Trim()}");
                    MessageBox.Show("Description already exists. Please enter new description.");
                    TxtDescription.Focus();
                    return;
                }

                string[] files =
                {
                    "AMT_OPEN_BAL.del",
                    "BILL_SUMMARY.del",
                    "CHANGE_SUBSCRIBER_DTLS.del",
                    "COCNT_DTLS.del",
                    "DDO_MASTER.del",
                    "INV_REDEM_DTLS.del",
                    "INVESTMENT_DETAILS_BLOCK1.del",
                    "NOM_DTLS.del",
                    "PRAN_MASTER.del",
                    "SCHEME_PREF_DTLS.del",
                    "TOTAL_INV_REDEM_DTLS.del"
                };

                _totalFiles = files.Length;
                _completedFiles = 0;
                LogHelper.LogInfo(ImportLogTag, $"Import will process {_totalFiles} required files.");

                ImportProgress.Value = 0;
                LblProgress.Text = "Starting import...";

                TextBlock[] msgLabels =
                {
                    Msg1, Msg2, Msg3, Msg4, Msg5, Msg6, Msg7, Msg8, Msg9, Msg10, Msg11
                };

                using var cn = Db.Open();
                LogHelper.LogInfo(ImportLogTag, "Database connection opened for APY import.");
                BeginImportTransaction(cn);
                var transactionCommitted = false;
                var inLand = 0;
                var a4 = 0;
                try
                {
                    importId = CreateImportHistory(cn, TxtDescription.Text.Trim());
                    LogHelper.LogInfo(ImportLogTag, $"Import history row created. ImportId={importId}, Description='{TxtDescription.Text.Trim()}'.");

                    for (int i = 0; i < files.Length; i++)
                    {
                        var fileName = files[i];
                        var fullPath = Path.Combine(folderPath, fileName);
                        failedFilePath = fullPath;
                        try
                        {
                            LogHelper.LogInfo(ImportLogTag, $"Starting file {i + 1}/{files.Length}: {fileName} from '{fullPath}'.");

                            if (!File.Exists(fullPath))
                                throw new FileNotFoundException("Source file not found.", fullPath);

                            var fi = new FileInfo(fullPath);
                            var hash = ComputeSha256(fullPath);
                            LogHelper.LogInfo(ImportLogTag, $"Hash computed for {fileName}. Size={fi.Length} bytes, Created={fi.CreationTime:yyyy-MM-dd HH:mm:ss}.");

                            if (FileAlreadyImported(cn, fileName, fi, hash, out var ts))
                            {
                                msgLabels[i].Text = $"Already imported at {ts}";
                                msgLabels[i].Foreground = Brushes.DarkOrange;
                                LogHelper.LogInfo(ImportLogTag, $"Skipped {fileName} because the same file signature was already imported at {ts}.");
                                continue;
                            }

                            msgLabels[i].Text = "Started...";
                            msgLabels[i].Foreground = Brushes.DodgerBlue;

                            string tableName = Path.GetFileNameWithoutExtension(fileName);
                            char delimiter = fileName == "CHANGE_SUBSCRIBER_DTLS.del" ? '#' : '^';
                            LogHelper.LogInfo(ImportLogTag, $"Bulk insert beginning for {fileName}. Table={tableName}, Delimiter='{delimiter}', ImportId={importId}.");

                            await Task.Run(() => BulkInsert(cn, tableName, fullPath, delimiter, importId));
                            LogHelper.LogInfo(ImportLogTag, $"Bulk insert completed for {fileName}.");

                            // write history only after successful insert
                            InsertFileHistory(cn, importId, fileName, fi, hash);
                            LogHelper.LogInfo(ImportLogTag, $"File history recorded for {fileName} under ImportId={importId}.");

                            msgLabels[i].Text = "✔ Done";
                            msgLabels[i].Foreground = Brushes.Green;
                            LogHelper.LogInfo(ImportLogTag, $"Finished file {fileName} successfully.");
                        }
                        catch
                        {
                            msgLabels[i].Text = "❌ Failed";
                            msgLabels[i].Foreground = Brushes.Red;
                            throw;
                        }
                        finally
                        {
                            UpdateProgress(fileName);
                            LogHelper.LogInfo(ImportLogTag, $"Progress updated after {fileName}. Completed={_completedFiles}/{_totalFiles}.");
                        }
                    }

                    failedFilePath = null;
                    LogHelper.LogInfo(ImportLogTag, $"Starting A4 separation for ImportId={importId}.");
                    SeparateA4Records(cn, importId);
                    LogHelper.LogInfo(ImportLogTag, $"A4 separation completed for ImportId={importId}.");

                    (inLand, a4) = CalculateCounts(cn, importId);
                    LogHelper.LogInfo(ImportLogTag, $"Calculated counts for ImportId={importId}. Inland={inLand}, A4={a4}, Total={inLand + a4}.");

                    CommitImportTransaction(cn);
                    transactionCommitted = true;
                }
                catch (Exception ex)
                {
                    if (!transactionCommitted)
                    {
                        try
                        {
                            RollbackImportTransaction(cn);
                        }
                        catch (Exception rollbackEx)
                        {
                            LogHelper.LogError(ImportLogTag, rollbackEx);
                        }
                    }

                    latestFailureDetails = BuildFailureDetails(failedFilePath, ex);
                    LogImportFailure(failedFilePath, latestFailureDetails);

                    if (!string.IsNullOrWhiteSpace(bulkErrorDir))
                    {
                        try
                        {
                            File.AppendAllText(
                                Path.Combine(bulkErrorDir, "import_runtime_errors.log"),
                                $"{DateTime.Now}: {(failedFilePath ?? "(unknown file)")} -> {latestFailureDetails.ToDisplayMessage(failedFilePath)}{Environment.NewLine}");
                        }
                        catch (Exception logEx)
                        {
                            LogHelper.LogError(ImportLogTag, logEx);
                        }
                    }

                    throw;
                }

                
                TxtInLand.Text = inLand.ToString();
                TxtA4.Text = a4.ToString();
                TxtTotal.Text = (inLand + a4).ToString();

                // ===============================
                // QR GENERATION
                // ===============================
                LblMessages.Text = "Generating QR Codes...";
                LogHelper.LogInfo(ImportLogTag, "QR code generation step started.");

                var pincodes = GetDistinctPincodes(importId);
                LogHelper.LogInfo(ImportLogTag, $"Loaded {pincodes.Count} distinct pincodes from PRAN_MASTER for ImportId={importId}.");

                // QR PNGs always live next to the running EXE — no fallbacks, no PDF-output folder.
                var qrDir = QrImageHelper.QrFolder;
                LogHelper.LogInfo(ImportLogTag, $"QR output folder resolved: {qrDir}");

                var existing = new HashSet<string>(
                    Directory.GetFiles(qrDir, "*.png")
                        .Select(f => Path.GetFileNameWithoutExtension(f)!)
                        .Where(s => !string.IsNullOrWhiteSpace(s))
                );

                var toGenerate = pincodes.Where(p => !existing.Contains(p)).ToList();
                LogHelper.LogInfo(
                    ImportLogTag,
                    $"QR code scan complete. AlreadyExist={existing.Count}, ToGenerate={toGenerate.Count}.");
                await GenerateQrCodesAsync(toGenerate, qrDir);
                LogHelper.LogInfo(ImportLogTag, $"QR code generation finished. Generated={toGenerate.Count}, AlreadyExist={existing.Count}, OutputFolder='{qrDir}'.");

                LblMessages.Text = "QR Codes generated successfully.";

                LogHelper.LogInfo(ImportLogTag, $"Import pipeline completed successfully for ImportId={importId}.");
            }
            catch (Exception ex)
            {
                LogHelper.LogError(ImportLogTag, ex);
                LblMessages.Text = "Import failed. Entire batch was rolled back.";
                LblProgress.Text = "Import failed.";
                if (latestFailureDetails != null)
                {
                    ShowFailureDialog(failedFilePath, latestFailureDetails);
                }
                else
                {
                    MessageBox.Show(
                        "Import failed:\n" + ex.Message,
                        "Error",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                }
            }
            finally
            {
                BtnImport.IsEnabled = true; BtnBrowse.IsEnabled = false;
                BtnBrowse.IsEnabled = true;
                LogHelper.LogInfo(ImportLogTag, "Import pipeline finished. Buttons restored.");
            }
        }



        // ===============================
        // SQL SERVER HELPERS
        // ===============================
        

        private bool DescriptionExists(string desc)
        {
            using var cn = Db.Open();
            using var cmd = cn.CreateCommand();
            cmd.CommandText = "SELECT TOP 1 1 FROM ImportHistory WHERE Description = @d";
            cmd.Parameters.AddWithValue("@d", desc);
            using var rdr = cmd.ExecuteReader();
            return rdr.Read();
        }

        private long CreateImportHistory(SqlConnection cn, string desc)
        {
            using var cmd = cn.CreateCommand();
            cmd.CommandText = "INSERT INTO ImportHistory (Description, TimeStamp) VALUES (@d, @t); SELECT CAST(SCOPE_IDENTITY() AS BIGINT);";
            cmd.Parameters.AddWithValue("@d", desc);
            cmd.Parameters.AddWithValue("@t", DateTime.Now);
            return Convert.ToInt64(ExecuteScalarWithSqlContext(cmd, "create import history"));
        }

        private bool FileAlreadyImported(string fileName, FileInfo fi, out string importedAt)
        {
            importedAt = "";
            using var cn = Db.Open();
            using var cmd = cn.CreateCommand();
            cmd.CommandText = @"
                SELECT TOP 1 ih.TimeStamp
                FROM FilesHistory fh
                JOIN ImportHistory ih ON fh.fkIHId = ih.Id
                WHERE fh.FileName = @f AND fh.CreationDate = @cd AND fh.FileSize = @sz";

            cmd.Parameters.AddWithValue("@f", fileName);
            cmd.Parameters.AddWithValue("@cd", fi.CreationTime);
            cmd.Parameters.AddWithValue("@sz", fi.Length);

            using var rdr = cmd.ExecuteReader();
            if (rdr.Read())
            {
                importedAt = rdr.GetDateTime(0).ToString("dd/MMM/yyyy HH:mm:ss");
                return true;
            }
            return false;
        }



        private void InsertFileHistory(SqlConnection cn, long importId, string fileName, FileInfo fi, byte[] hash)
        {
            using var cmd = cn.CreateCommand();
            cmd.CommandText = @"INSERT INTO FilesHistory (fkIHId, FileName, CreationDate, FileSize, FileHash)
                        VALUES (@id, @f, @cd, @sz, @h)";
            cmd.Parameters.AddWithValue("@id", importId);
            cmd.Parameters.AddWithValue("@f", fileName);
            cmd.Parameters.AddWithValue("@cd", fi.CreationTime);
            cmd.Parameters.AddWithValue("@sz", fi.Length);
            cmd.Parameters.Add("@h", System.Data.SqlDbType.VarBinary, 32).Value = hash;
            cmd.ExecuteNonQuery();
        }

        private string GetColumnListExcludingImportId(SqlConnection cn, string tableName)
        {
            if (_columnListCache.TryGetValue(tableName, out var cached))
                return cached;

            bool excludePranMasterTierType = string.Equals(
                tableName,
                "PRAN_MASTER",
                StringComparison.OrdinalIgnoreCase);

            using var cmd = cn.CreateCommand();
            cmd.CommandText = @"
SELECT STUFF(
(
    SELECT ',' + QUOTENAME(name)
    FROM sys.columns
    WHERE object_id = OBJECT_ID(@tbl)
      AND name <> 'ImportId'
      AND is_computed = 0
      AND is_identity = 0
      AND (@excludePranMasterTierType = 0 OR name <> 'TIER_TYPE')
    ORDER BY column_id
    FOR XML PATH(''), TYPE
).value('.', 'NVARCHAR(MAX)'),1,1,'')";
            cmd.Parameters.AddWithValue("@tbl", "dbo." + tableName);
            cmd.Parameters.AddWithValue("@excludePranMasterTierType", excludePranMasterTierType);
            var columns = (string)cmd.ExecuteScalar();
            _columnListCache[tableName] = columns;
            return columns;
        }

        /// <summary>
        /// APY PRAN_MASTER.del has no TIER_TYPE; staging must not have an extra column (State tier patch may add it).
        /// </summary>
        private static void EnsureApyPranMasterStagingNoTierType(SqlConnection cn, string stageTable)
        {
            using var cmd = cn.CreateCommand();
            cmd.CommandTimeout = 0;
            cmd.CommandText = @"
IF COL_LENGTH(@stageTable, 'TIER_TYPE') IS NOT NULL
BEGIN
    DECLARE @sql nvarchar(max) = N'ALTER TABLE ' + @stageTable + N' DROP COLUMN TIER_TYPE;';
    EXEC (@sql);
END";
            cmd.Parameters.AddWithValue("@stageTable", stageTable);
            ExecuteNonQueryWithSqlContext(cmd, $"ensure APY staging table {stageTable} has no TIER_TYPE column");
        }

        private void BulkInsert(SqlConnection cn, string tableName, string fullPath, char delimiter, long importId)
        {
            using var cmd = cn.CreateCommand();
            cmd.CommandTimeout = 0;

            string stageTable = $"{tableName}_STAGE";
            LogHelper.LogInfo(ImportLogTag, $"BulkInsert entered. Table={tableName}, StageTable={stageTable}, ImportId={importId}, Path='{fullPath}'.");

            if (string.Equals(tableName, "PRAN_MASTER", StringComparison.OrdinalIgnoreCase))
            {
                EnsureApyPranMasterStagingNoTierType(cn, $"dbo.{stageTable}");
            }

            BulkImportSchemaHelper.EnsureStageSchema(cn, $"dbo.{stageTable}", $"dbo.{tableName}");
            if (string.Equals(tableName, "PRAN_MASTER", StringComparison.OrdinalIgnoreCase))
            {
                BulkImportSchemaHelper.EnsureTextColumnMinWidth(cn, $"dbo.{stageTable}", "DOB", 20);
                BulkImportSchemaHelper.EnsureTextColumnMinWidth(cn, $"dbo.{stageTable}", "SUBSCRIBER_CORR_STATE_CODE", 10);
            }

            // 1. Clean staging table
            cmd.CommandText = $"TRUNCATE TABLE dbo.{stageTable};";
            ExecuteNonQueryWithSqlContext(cmd, $"TRUNCATE staging table dbo.{stageTable}");
            LogHelper.LogInfo(ImportLogTag, $"Staging table truncated: dbo.{stageTable}");

            string sanitizedPath = null;
            // 2. BULK INSERT into STAGING
            try
            {
                sanitizedPath = CreateSanitizedBulkImportFile(fullPath);
                string sourcePath = sanitizedPath ?? fullPath;
                string safePath = Path.GetFullPath(sourcePath).Replace("'", "''");
                string rowTerminator = DetectRowTerminator(sourcePath);
                cmd.CommandText = $@"
BULK INSERT dbo.{stageTable}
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
                ExecuteNonQueryWithSqlContext(
                    cmd,
                    $"BULK INSERT into dbo.{stageTable} from '{safePath}'");
                LogHelper.LogInfo(ImportLogTag, $"BULK INSERT completed into dbo.{stageTable} from '{safePath}'.");
            }
            finally
            {
                TryDeleteTempFile(sanitizedPath);
            }

            cmd.CommandText = $"SELECT COUNT(*) FROM dbo.{stageTable};";
            var stagedRows = Convert.ToInt32(
                ExecuteScalarWithSqlContext(cmd, $"count rows in dbo.{stageTable}"));
            if (stagedRows <= 0)
            {
                throw new InvalidOperationException(
                    $"No data rows were loaded from file '{Path.GetFileName(fullPath)}'.");
            }
            LogHelper.LogInfo(ImportLogTag, $"Stage row count for {stageTable}: {stagedRows}.");

            // 3. Move data into FINAL table with ImportId tagging
            var insertColumns = GetColumnListExcludingImportId(cn, tableName);
            cmd.CommandText = $@"
INSERT INTO dbo.{tableName} WITH (TABLOCK) (
    {insertColumns}, ImportId
)
SELECT
    {insertColumns}, @importId
FROM dbo.{stageTable};";

            cmd.Parameters.Clear();
            cmd.Parameters.AddWithValue("@importId", importId);
            ExecuteNonQueryWithSqlContext(
                cmd,
                $"insert data into dbo.{tableName} from dbo.{stageTable}");
            LogHelper.LogInfo(ImportLogTag, $"Final table load completed for dbo.{tableName} with ImportId={importId}.");
        }

       
        private static string CreateSanitizedBulkImportFile(string sourcePath)
        {
            if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
                return null;

            string tempPath = null;
            var removedCount = 0;
            try
            {
                tempPath = Path.Combine(
                    Path.GetTempPath(),
                    $"apy_sanitized_{Guid.NewGuid():N}{Path.GetExtension(sourcePath)}");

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

                if (removedCount == 0)
                {
                    TryDeleteTempFile(tempPath);
                    return null;
                }

                LogHelper.LogWarning(
                    ImportLogTag,
                    $"Sanitized file '{Path.GetFileName(sourcePath)}' by removing {removedCount} problematic character(s) before BULK INSERT.");
                return tempPath;
            }
            catch (Exception ex)
            {
                TryDeleteTempFile(tempPath);
                LogHelper.LogWarning(ImportLogTag, $"Sanitization skipped for '{sourcePath}'. Using original file. Error: {ex.Message}");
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
            if (ch == '\uFFFD')
                return false;

            if (ch == '\0')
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
                LogHelper.LogWarning(ImportLogTag, $"Failed to delete temp sanitized file '{filePath}'. Error: {ex.Message}");
            }
        }



        // ===============================
        // QR CODE HELPERS
        // ===============================
        private List<string> GetDistinctPincodes(long importId)
        {
            var list = new List<string>();

            using var cn = Db.Open();
            using var cmd = cn.CreateCommand();
            cmd.CommandText = @"
SELECT DISTINCT Pincode
FROM dbo.PRAN_MASTER
WHERE ImportId = @importId
  AND Pincode IS NOT NULL";
            cmd.Parameters.AddWithValue("@importId", importId);
            using var rdr = cmd.ExecuteReader();

            while (rdr.Read())
            {
                list.Add(rdr.IsDBNull(0) ? "" : rdr.GetValue(0).ToString()!);
            }

            return list;
        }

        private async Task GenerateQrCodesAsync(IEnumerable<string> pincodes, string qrDir)
        {
            var pincodeList = pincodes.Where(p => !string.IsNullOrWhiteSpace(p)).Distinct().ToList();
            LogHelper.LogInfo(
                ImportLogTag,
                $"GenerateQrCodesAsync started. Count={pincodeList.Count}, OutputFolder='{qrDir}', Workers={ApyParallelWorkerCount}.");

            if (pincodeList.Count == 0)
            {
                LogHelper.LogInfo(ImportLogTag, "GenerateQrCodesAsync skipped because no valid pincodes were provided.");
                return;
            }

            var options = new ParallelOptions
            {
                MaxDegreeOfParallelism = ApyParallelWorkerCount
            };

            await Task.Run(() =>
            {
                Parallel.ForEach(pincodeList, options, pincode =>
                {
                    string imgPath = Path.Combine(qrDir, $"{pincode}.png");
                    if (File.Exists(imgPath))
                    {
                        LogHelper.LogInfo(ImportLogTag, $"QR already exists for pincode {pincode}. Skipping '{imgPath}'.");
                        return;
                    }

                    QrImageHelper.SaveQrPng(pincode, imgPath);
                    LogHelper.LogInfo(ImportLogTag, $"QR generated for pincode {pincode} at '{imgPath}'.");
                });
            });

            LogHelper.LogInfo(ImportLogTag, "GenerateQrCodesAsync completed.");
        }

        private void SeparateA4Records(SqlConnection cn, long importId)
        {
            using var cmd = cn.CreateCommand();
            cmd.CommandTimeout = 0;
            LogHelper.LogInfo(ImportLogTag, $"SeparateA4Records started for ImportId={importId}.");

            cmd.CommandText = @"

IF OBJECT_ID('tempdb..#A4_IDS') IS NOT NULL
DROP TABLE #A4_IDS;

WITH MainQuery AS
(
    SELECT a.Id
    FROM AMT_OPEN_BAL a
    LEFT JOIN ExcludedPRAN e ON TRY_CAST(a.Id AS bigint) = TRY_CAST(e.PRAN AS bigint)
    WHERE e.PRAN IS NULL AND a.ImportId=@importId

    UNION ALL

    SELECT r.Id
    FROM INV_REDEM_DTLS r
    LEFT JOIN ExcludedPRAN e ON TRY_CAST(r.Id AS bigint) = TRY_CAST(e.PRAN AS bigint)
    WHERE e.PRAN IS NULL AND r.ImportId=@importId

    UNION ALL

    SELECT t.Id
    FROM TOTAL_INV_REDEM_DTLS t
    LEFT JOIN ExcludedPRAN e ON TRY_CAST(t.Id AS bigint) = TRY_CAST(e.PRAN AS bigint)
    WHERE e.PRAN IS NULL AND t.ImportId=@importId
)
SELECT Id
INTO #A4_IDS
FROM MainQuery
GROUP BY Id
HAVING COUNT(*) >= 30;


DECLARE @sql NVARCHAR(MAX)='';

SELECT @sql = ISNULL((
    SELECT
        '
INSERT INTO ' + QUOTENAME(t.name + '_A4') + '
SELECT *
FROM ' + QUOTENAME(t.name) + ' m
WHERE m.ImportId=@importId
AND EXISTS (SELECT 1 FROM #A4_IDS a WHERE a.Id = m.Id);

DELETE m
FROM ' + QUOTENAME(t.name) + ' m
WHERE m.ImportId=@importId
AND EXISTS (SELECT 1 FROM #A4_IDS a WHERE a.Id = m.Id);
'
    FROM sys.tables t
    WHERE t.name NOT LIKE '%_A4'
    AND t.name NOT LIKE '%_STAGE%'
    AND t.name <> 'DDO_MASTER'
    AND EXISTS
    (
        SELECT 1
        FROM sys.tables t2
        WHERE t2.name = t.name + '_A4'
    )
    FOR XML PATH(''), TYPE
).value('.', 'NVARCHAR(MAX)'), '');

EXEC sp_executesql
@sql,
N'@importId BIGINT',
@importId=@importId;
";

            cmd.Parameters.AddWithValue("@importId", importId);
            ExecuteNonQueryWithSqlContext(cmd, $"separate A4 records for ImportId={importId}");
            LogHelper.LogInfo(ImportLogTag, $"SeparateA4Records finished for ImportId={importId}.");
        }

        private (int Inland, int A4) CalculateCounts(SqlConnection cn, long importId)
        {
            using var cmd = cn.CreateCommand();

            cmd.CommandText = "SELECT COUNT(DISTINCT Id)\r\nFROM\r\n(\r\n    SELECT Id FROM AMT_OPEN_BAL WHERE ImportId=@id\r\n    UNION\r\n    SELECT Id FROM INV_REDEM_DTLS WHERE ImportId=@id\r\n    UNION\r\n    SELECT Id FROM TOTAL_INV_REDEM_DTLS WHERE ImportId=@id\r\n) x";
            cmd.Parameters.AddWithValue("@id", importId);

            int inland = Convert.ToInt32(ExecuteScalarWithSqlContext(cmd, $"calculate inland count for ImportId={importId}"));

            cmd.CommandText = "SELECT COUNT(DISTINCT Id)\r\nFROM\r\n(\r\n    SELECT Id FROM AMT_OPEN_BAL_A4 WHERE ImportId=@id\r\n    UNION\r\n    SELECT Id FROM INV_REDEM_DTLS_A4 WHERE ImportId=@id\r\n    UNION\r\n    SELECT Id FROM TOTAL_INV_REDEM_DTLS_A4 WHERE ImportId=@id\r\n) x";

            int a4 = Convert.ToInt32(ExecuteScalarWithSqlContext(cmd, $"calculate A4 count for ImportId={importId}"));

            return (inland, a4);
        }

        private static void BeginImportTransaction(SqlConnection cn)
        {
            using var cmd = cn.CreateCommand();
            cmd.CommandTimeout = 0;
            cmd.CommandText = "SET XACT_ABORT ON; BEGIN TRANSACTION;";
            cmd.ExecuteNonQuery();
            LogHelper.LogInfo(ImportLogTag, "APY import SQL transaction started.");
        }

        private static void CommitImportTransaction(SqlConnection cn)
        {
            using var cmd = cn.CreateCommand();
            cmd.CommandTimeout = 0;
            cmd.CommandText = "COMMIT TRANSACTION;";
            cmd.ExecuteNonQuery();
            LogHelper.LogInfo(ImportLogTag, "APY import SQL transaction committed.");
        }

        private static void RollbackImportTransaction(SqlConnection cn)
        {
            using var cmd = cn.CreateCommand();
            cmd.CommandTimeout = 0;
            cmd.CommandText = "IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;";
            cmd.ExecuteNonQuery();
            LogHelper.LogWarning(ImportLogTag, "APY import SQL transaction rolled back.");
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
                LogHelper.LogWarning(ImportLogTag, $"Failed to read exact line {lineNumber} from '{filePath}'. Error: {readEx.Message}");
            }

            return null;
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

            LogHelper.LogError("APY Import Failure", new Exception(builder.ToString()));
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

        private static void ShowFailureDialog(string filePath, ImportFailureDetails failureDetails)
        {
            var message = failureDetails?.ToDisplayMessage(filePath) ??
                          $"File: {Path.GetFileName(filePath)}{Environment.NewLine}" +
                          "Reason: Import failed.";

            MessageBox.Show(
                message,
                "File Import Failed (Exact Error)",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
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
                LogHelper.LogWarning(ImportLogTag, $"DetectRowTerminator failed for '{filePath}'. Defaulting to LF. Error: {ex.Message}");
            }

            return "0x0A";
        }
    }
}
