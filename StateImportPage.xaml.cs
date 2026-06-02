using NSDL_Protean_DNF.Infrastructure;
using NSDL_Protean_DNF.Services;
using QRCoder;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using WinForms = System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Media;

namespace NSDL_Protean_DNF
{
    public partial class StateImportPage : Page
    {
        private DateTime _nextCountsRefreshAt = DateTime.MinValue;
        private int _countsRefreshInFlight = 0;
        private const string LogFileName = "StateImportPage.txt";
        private const string LogTag = nameof(StateImportPage);
        private const int PostImportSqlCommandTimeoutSeconds = 600;

        private readonly StateImportCountsService _countsService = new StateImportCountsService();

        private string[] _files = Array.Empty<string>();
        private readonly Dictionary<string, int> _rowTotals =
            new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, ImportFileItem> _fileItemsByPath =
            new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _shownFailureDialogs =
            new(StringComparer.OrdinalIgnoreCase);

        public ObservableCollection<ImportFileItem> ImportFiles { get; } =
            new ObservableCollection<ImportFileItem>();

        public StateImportPage()
        {
            InitializeComponent();
            DataContext = this;
            BtnImport.IsEnabled = false;
            ResetStatusDisplay();
            ResetTierCounts();
            LogInfo("Page initialized. Import button disabled and status display reset.");
        }

        private void UpdateImportButtonState(bool requireLoadedFiles = false)
        {
            var folderPath = TxtPath?.Text?.Trim();
            var hasValidPath = !string.IsNullOrWhiteSpace(folderPath) && Directory.Exists(folderPath);
            BtnImport.IsEnabled = hasValidPath && (!requireLoadedFiles || _files.Length > 0);
        }

        private void TxtPath_TextChanged(object sender, TextChangedEventArgs e)
        {
            UpdateImportButtonState();
        }

        private void ImportInput_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key != Key.Enter && e.Key != Key.Return)
                return;

            e.Handled = true;
            Import_Click(BtnImport, new RoutedEventArgs(Button.ClickEvent));
        }

        private void LoadFiles(string folder)
        {
            LogInfo($"LoadFiles started. Folder='{folder ?? "(null)"}'.");
            _files = StateImportService.GetImportableFiles(folder);
            TxtTotalFiles.Text = _files.Length.ToString();
            TxtCompletedFiles.Text = "0";
            ImportProgress.Value = 0;
            ResetTierCounts();
            BuildImportFileItems(folder, _files);
            LblProgress.Text = _files.Length > 0
                ? $"Found {_files.Length} importable files."
                : "No supported non-empty .del files found.";
            LogInfo($"LoadFiles completed. FileCount={_files.Length}.");
        }

        private void Browse_Click(object sender, RoutedEventArgs e)
        {
            LogInfo("Browse_Click triggered.");
            using (var dialog = new WinForms.FolderBrowserDialog())
            {
                if (dialog.ShowDialog() == WinForms.DialogResult.OK)
                {
                    LogInfo($"Folder selected from browser. Path='{dialog.SelectedPath}'.");
                    TxtPath.Text = dialog.SelectedPath;

                    ResetStatusDisplay();
                    LoadFiles(dialog.SelectedPath);
                    UpdateImportButtonState(requireLoadedFiles: true);
                    LogInfo($"Browse_Click completed. ImportEnabled={BtnImport.IsEnabled}, FileCount={_files.Length}.");
                }
                else
                {
                    LogInfo("Browse dialog cancelled by user.");
                }
            }
        }

        private async void Import_Click(object sender, RoutedEventArgs e)
        {
            LogInfo($"Import_Click triggered. Path='{TxtPath.Text}', Description='{TxtDescription.Text}'.");
            if (!Directory.Exists(TxtPath.Text))
            {
                LogWarning($"Import aborted because folder is invalid. Path='{TxtPath.Text}'.");
                System.Windows.MessageBox.Show("Invalid folder.");
                return;
            }

            _files = StateImportService.GetImportableFiles(TxtPath.Text);
            LogInfo($"Import_Click refreshed file list. FileCount={_files.Length}.");

            if (_files.Length == 0)
            {
                LogWarning("Import aborted because no supported files were found.");
                System.Windows.MessageBox.Show("No supported non-empty .del files were found in this folder or its subfolders.");
                BtnImport.IsEnabled = false;
                return;
            }

            ResetStatusDisplay(preserveFiles: true);
            TxtTotalFiles.Text = _files.Length.ToString();
            BtnImport.IsEnabled = false;
            _shownFailureDialogs.Clear();
            long importId = 0;
            StateImportService service = null;
            string failedFilePath = null;
            StateImportService.ImportFailureDetails latestFailureDetails = null;
            var importDataCommitted = false;

            try
            {
                importId = CreateImportHistory(TxtDescription.Text);
                LogInfo($"Import history created. ImportId={importId}.");

                service = new StateImportService();

                int completed = 0;

                await service.RunImport(
                    _files,
                    importId,
                    (file, rows) =>
                    {
                        StateImportService.ImportFailureDetails failureDetails = null;
                        if (rows == -2 &&
                            service.TryGetFailureDetails(file, out var resolvedFailureDetails))
                        {
                            failureDetails = resolvedFailureDetails;
                        }

                        if (rows == -2)
                        {
                            Dispatcher.Invoke(() =>
                            {
                                ApplyImportFileProgress(
                                    file,
                                    rows,
                                    failureDetails,
                                    ref completed,
                                    ref failedFilePath,
                                    ref latestFailureDetails,
                                    importId);
                            });
                            return;
                        }

                        var completedNow = System.Threading.Interlocked.Increment(ref completed);
                        Dispatcher.BeginInvoke(new Action(() =>
                        {
                            ApplyImportFileProgress(
                                file,
                                rows,
                                failureDetails,
                                completedNow,
                                ref failedFilePath,
                                ref latestFailureDetails,
                                importId);
                        }));
                    });

                importDataCommitted = true;
                ImportProgress.Value = 86;
                LblProgress.Text = "Finalizing import history...";

                var completedFiles = completed;
                var totalRows = GetTotalRows();
                await CompleteImportAsync(importId, completedFiles, totalRows);
                LogInfo(
                    $"Import history marked completed. ImportId={importId}, TotalRows={totalRows}, CompletedFiles={completedFiles}.");

                ImportProgress.Value = 88;
                LblProgress.Text = "Generating QR Codes...";
                LogInfo($"QR code generation started. ImportId={importId}.");
                await GenerateQrCodesForImportAsync(importId);
                ImportProgress.Value = 95;
                LblProgress.Text = "QR Codes generated successfully.";
                LogInfo($"QR code generation finished. ImportId={importId}.");

                ImportProgress.Value = 97;
                LblProgress.Text = "Refreshing tier counts...";
                await RefreshTierCountsAfterImportAsync(importId);
                ImportProgress.Value = 100;
                LblProgress.Text = "Import completed.";

                System.Windows.MessageBox.Show("Import completed.");

                LogInfo($"Import_Click finished successfully. ImportId={importId}.");
            }
            catch (Exception ex)
            {
                LogError($"Import_Click failed.{Environment.NewLine}{ex}");
                if (importDataCommitted)
                {
                    LblProgress.Text = "Import data saved, but post-import steps failed.";
                    System.Windows.MessageBox.Show(
                        "Import data was saved, but a post-import step failed:\n" + ex.Message,
                        "Post-Import Warning",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                }
                else
                {
                    LblProgress.Text = "Import failed. Entire batch was rolled back.";
                    if (importId > 0)
                    {
                        MarkImportFailed(importId, ex.Message);
                    }

                    if (!string.IsNullOrWhiteSpace(failedFilePath))
                    {
                        if (latestFailureDetails == null &&
                            service != null &&
                            service.TryGetFailureDetails(failedFilePath, out var resolvedFailureDetails))
                        {
                            latestFailureDetails = resolvedFailureDetails;
                        }

                        ShowFailureDialog(failedFilePath, latestFailureDetails);
                    }
                    else
                    {
                        System.Windows.MessageBox.Show(
                            "Import failed:\n" + ex.Message,
                            "Error",
                            MessageBoxButton.OK,
                            MessageBoxImage.Error);
                    }
                }
            }
            finally
            {
                BtnImport.IsEnabled = true;
                LogInfo("Import_Click finally executed. Import button re-enabled.");
            }
        }

        private void ApplyImportFileProgress(
            string file,
            int rows,
            StateImportService.ImportFailureDetails failureDetails,
            ref int completedFiles,
            ref string failedFilePath,
            ref StateImportService.ImportFailureDetails latestFailureDetails,
            long importId)
        {
            completedFiles++;
            ApplyImportFileProgressCore(
                file,
                rows,
                failureDetails,
                completedFiles,
                ref failedFilePath,
                ref latestFailureDetails,
                importId);
        }

        private void ApplyImportFileProgress(
            string file,
            int rows,
            StateImportService.ImportFailureDetails failureDetails,
            int completedFiles,
            ref string failedFilePath,
            ref StateImportService.ImportFailureDetails latestFailureDetails,
            long importId)
        {
            ApplyImportFileProgressCore(
                file,
                rows,
                failureDetails,
                completedFiles,
                ref failedFilePath,
                ref latestFailureDetails,
                importId);
        }

        private void ApplyImportFileProgressCore(
            string file,
            int rows,
            StateImportService.ImportFailureDetails failureDetails,
            int completedFiles,
            ref string failedFilePath,
            ref StateImportService.ImportFailureDetails latestFailureDetails,
            long importId)
        {
            LogInfo(
                $"Progress callback received. File='{file}', Rows={rows}, " +
                $"Completed={completedFiles}/{_files.Length}, " +
                $"FailureReason='{failureDetails?.Reason ?? "(none)"}'.");

            UpdateFileStatus(file, rows, failureDetails);
            TriggerCountsRefreshDuringImport(importId);

            if (_files.Length > 0)
            {
                ImportProgress.Value = Math.Min(85, (completedFiles * 85) / _files.Length);
            }
            else
            {
                ImportProgress.Value = 0;
            }

            TxtCompletedFiles.Text = completedFiles.ToString();

            if (rows == -2)
            {
                failedFilePath = file;
                latestFailureDetails = failureDetails;
                LblProgress.Text = $"Failed to import {Path.GetFileName(file)}";
                ShowFailureDialog(file, failureDetails);
            }
            else if (rows == -1)
            {
                LblProgress.Text = $"Skipped {Path.GetFileName(file)} (already imported)";
            }
            else
            {
                LblProgress.Text = $"Imported {Path.GetFileName(file)} ({rows})";
            }
        }

        private void ResetTierCounts()
        {
            if (LblTier1Data == null)
                return;

            LblTier1Data.Text = "0";
            LblTier2Data.Text = "0";
            LblTier3Data.Text = "0";
            LblTier4Data.Text = "0";
            LblTotalData.Text = "0";
        }

        private async Task RefreshTierCountsAfterImportAsync(long importId)
        {
            try
            {
                StateImportCountsService.InvalidateCache(importId);
                var counts = await Task.Run(() => _countsService.GetCounts(importId));
                var totals = new StateImportCountsService.CategoryCounts(
                    counts.T1Subscriber + counts.T1NonSubscriber + counts.T1Scheme,
                    counts.T2Subscriber + counts.T2NonSubscriber + counts.T2Scheme);

                LblTier1Data.Text = totals.Tier1Display.ToString();
                LblTier2Data.Text = totals.Tier2Display.ToString();
                LblTier3Data.Text = "0";
                LblTier4Data.Text = "0";
                LblTotalData.Text = totals.TotalDisplay.ToString();
                LblTier1BreakdownSub.Text = $"Subscriber: {counts.T1Subscriber}";
                LblTier1BreakdownNonSub.Text = $"Non-Subscriber: {counts.T1NonSubscriber}";
                LblTier1BreakdownScheme.Text = $"Scheme: {counts.T1Scheme}";

                LogInfo(
                    $"Tier counts refreshed after import. ImportId={importId}, " +
                    $"T1Display={totals.Tier1Display}, T2Display={totals.Tier2Display}, Total={totals.TotalDisplay}.");
            }
            catch (Exception ex)
            {
                LogWarning($"Tier counts refresh failed for ImportId={importId}. {ex.Message}");
            }
        }

        private void TriggerCountsRefreshDuringImport(long importId)
        {
            if (importId <= 0)
                return;

            var now = DateTime.UtcNow;
            if (now < _nextCountsRefreshAt)
                return;

            // only one refresh at a time
            if (System.Threading.Interlocked.Exchange(ref _countsRefreshInFlight, 1) == 1)
                return;

            _nextCountsRefreshAt = now.AddSeconds(2);

            Task.Run(() =>
            {
                try
                {
                    // Do the DB call in the background; only UI updates go through Dispatcher.
                    var counts = _countsService.GetCounts(importId);
                    var totals = new StateImportCountsService.CategoryCounts(
                        counts.T1Subscriber + counts.T1NonSubscriber + counts.T1Scheme,
                        counts.T2Subscriber + counts.T2NonSubscriber + counts.T2Scheme);

                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        LblTier1Data.Text = totals.Tier1Display.ToString();
                        LblTier2Data.Text = totals.Tier2Display.ToString();
                        LblTier3Data.Text = "0";
                        LblTier4Data.Text = "0";
                        LblTotalData.Text = totals.TotalDisplay.ToString();

                        LblTier1BreakdownSub.Text = $"Subscriber: {counts.T1Subscriber}";
                        LblTier1BreakdownNonSub.Text = $"Non-Subscriber: {counts.T1NonSubscriber}";
                        LblTier1BreakdownScheme.Text = $"Scheme: {counts.T1Scheme}";
                    }));
                }
                catch
                {
                    // ignore; keep import running smoothly
                }
                finally
                {
                    System.Threading.Interlocked.Exchange(ref _countsRefreshInFlight, 0);
                }
            });
        }

        private void BuildImportFileItems(string baseFolder, IEnumerable<string> files)
        {
            _fileItemsByPath.Clear();
            ImportFiles.Clear();

            foreach (var file in files)
            {
                var item = new ImportFileItem
                {
                    FilePath = file,
                    DisplayName = GetRelativePathSafe(baseFolder, file),
                    Action = "Import",
                    Status = string.Empty,
                    Rows = string.Empty,
                    StatusDetails = string.Empty,
                    StatusBrush = Brushes.Black
                };

                _fileItemsByPath[file] = item;
                ImportFiles.Add(item);
            }
        }

        private void UpdateFileStatus(
            string filePath,
            int rows,
            StateImportService.ImportFailureDetails failureDetails = null)
        {
            if (!_fileItemsByPath.TryGetValue(filePath, out var item))
            {
                LogWarning($"UpdateFileStatus could not map file '{filePath}'.");
                return;
            }

            if (rows == -2)
            {
                item.Status = "Failed";
                item.StatusBrush = Brushes.Red;
                item.Rows = "-";
                item.StatusDetails =
                    failureDetails?.ToDisplayMessage(filePath) ??
                    $"Failed to import '{Path.GetFileName(filePath)}'.";
                return;
            }

            if (rows == -1)
            {
                item.Status = "Already Imported";
                item.StatusBrush = Brushes.DarkOrange;
                item.Rows = "-";
                item.StatusDetails = "Skipped because this file signature was already imported in an earlier completed run.";
                return;
            }

            _rowTotals[filePath] = rows;
            item.Status = "Completed";
            item.StatusBrush = Brushes.Green;
            item.Rows = rows.ToString();
            item.StatusDetails = $"Imported successfully. Rows inserted: {rows}.";
        }

        private void ShowFailureDialog(
            string filePath,
            StateImportService.ImportFailureDetails failureDetails)
        {
            if (!_shownFailureDialogs.Add(filePath))
                return;

            var message = failureDetails?.ToDisplayMessage(filePath) ??
                          $"File: {Path.GetFileName(filePath)}{Environment.NewLine}" +
                          "Reason: Import failed.";

            System.Windows.MessageBox.Show(
                message,
                "File Import Failed (Exact Error)",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }

        private long CreateImportHistory(string description)
        {
            LogInfo($"CreateImportHistory started. Description='{description}'.");
            using var cn = Db.OpenProtean();
            using var cmd = cn.CreateCommand();

            cmd.CommandText = @"
INSERT INTO ImportHistory
(ImportStarted, Status, TotalFiles, TotalRecords, Remarks)
VALUES(@started, 'Started', 0, 0, @remarks);

SELECT CAST(SCOPE_IDENTITY() AS BIGINT);";

            cmd.Parameters.AddWithValue("@started", DateTime.Now);
            var remarks = string.IsNullOrWhiteSpace(description) ? "Import" : description.Trim();
            cmd.Parameters.AddWithValue("@remarks", remarks);

            var importId = Convert.ToInt64(cmd.ExecuteScalar());
            LogInfo($"CreateImportHistory completed. ImportId={importId}.");
            return importId;
        }

        private Task CompleteImportAsync(long importId, int totalFiles, int totalRows)
        {
            return Task.Run(() =>
            {
                LogInfo($"CompleteImport started. ImportId={importId}.");
                using var cn = Db.OpenProtean();
                using var cmd = cn.CreateCommand();
                cmd.CommandTimeout = PostImportSqlCommandTimeoutSeconds;

                cmd.CommandText = @"
UPDATE ImportHistory
SET
ImportCompleted = @completed,
Status = 'Completed',
TotalFiles = @files,
TotalRecords = @rows
WHERE ImportId = @id";

                cmd.Parameters.AddWithValue("@completed", DateTime.Now);
                cmd.Parameters.AddWithValue("@files", totalFiles);
                cmd.Parameters.AddWithValue("@rows", totalRows);
                cmd.Parameters.AddWithValue("@id", importId);

                cmd.ExecuteNonQuery();
                LogInfo($"CompleteImport completed. ImportId={importId}, TotalFiles={totalFiles}, TotalRows={totalRows}.");
            });
        }

        private void MarkImportFailed(long importId, string reason)
        {
            LogWarning($"MarkImportFailed started. ImportId={importId}, Reason='{reason}'.");
            using var cn = Db.OpenProtean();
            using var cmd = cn.CreateCommand();

            cmd.CommandText = @"
UPDATE ImportHistory
SET
ImportCompleted = @completed,
Status = 'Failed',
TotalFiles = 0,
TotalRecords = 0,
Remarks = CONCAT(COALESCE(Remarks, ''), CASE WHEN COALESCE(Remarks, '') = '' THEN '' ELSE ' | ' END, @reason)
WHERE ImportId = @id";

            cmd.Parameters.AddWithValue("@completed", DateTime.Now);
            cmd.Parameters.AddWithValue("@reason", $"Failed: {reason}");
            cmd.Parameters.AddWithValue("@id", importId);

            cmd.ExecuteNonQuery();
            LogWarning($"MarkImportFailed completed. ImportId={importId}.");
        }

        private void LblTier1Data_MouseLeftButtonUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            try
            {
                var message =
                    "Tier 1 breakdown (exact counts)\n\n" +
                    $"{LblTier1BreakdownSub.Text}\n" +
                    $"{LblTier1BreakdownNonSub.Text}\n" +
                    $"{LblTier1BreakdownScheme.Text}";

                System.Windows.MessageBox.Show(
                    message,
                    "Tier 1 breakdown",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch
            {
                // ignore
            }
        }

        private int GetTotalRows()
        {
            var totalRows = _rowTotals.Values.Sum();
            LogInfo($"GetTotalRows calculated value {totalRows}.");
            return totalRows;
        }

        private async Task GenerateQrCodesForImportAsync(long importId)
        {
            LogInfo($"GenerateQrCodesForImportAsync started. ImportId={importId}.");
            var pincodes = await Task.Run(() => GetDistinctPincodes(importId));
            if (pincodes.Count == 0)
            {
                LogInfo($"No pincodes found for QR generation. ImportId={importId}.");
                return;
            }

            var qrDir = GetQrFolder();
            var toGenerate = pincodes
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Where(p => !File.Exists(Path.Combine(qrDir, $"{p}.png")))
                .ToList();

            LogInfo($"QR generation scan completed. ImportId={importId}, PincodeCount={pincodes.Count}, PendingCount={toGenerate.Count}, Folder='{qrDir}'.");

            if (toGenerate.Count == 0)
            {
                LogInfo($"All QR files already exist. ImportId={importId}.");
                return;
            }

            await Task.Run(() =>
            {
                foreach (var pincode in toGenerate)
                {
                    var imagePath = Path.Combine(qrDir, $"{pincode}.png");
                    if (File.Exists(imagePath))
                    {
                        LogInfo($"QR file already exists at generation time. Pincode='{pincode}', Path='{imagePath}'.");
                        continue;
                    }

                    LogInfo($"Generating QR code. Pincode='{pincode}', Path='{imagePath}'.");
                    QrImageHelper.SaveQrPng(pincode, imagePath);
                    LogInfo($"QR code saved. Pincode='{pincode}', Path='{imagePath}'.");
                }
            });
            LogInfo($"GenerateQrCodesForImportAsync completed. ImportId={importId}.");
        }

        private static string GetQrFolder()
        {
            // QR PNGs are generated next to the running EXE so every build is self-contained
            // and Crystal Reports renders them at the fixed 1.76 cm × 1.76 cm physical size
            // baked into each PNG by QrImageHelper.
            return QrImageHelper.QrFolder;
        }

        private static List<string> GetDistinctPincodes(long importId)
        {
            var list = new List<string>();

            using var cn = Db.OpenProtean();
            using var cmd = cn.CreateCommand();
            cmd.CommandTimeout = PostImportSqlCommandTimeoutSeconds;
            cmd.CommandText = @"
SELECT DISTINCT TRY_CAST(SUBSCRIBER_CORR_PIN_CODE AS bigint)
FROM dbo.PRAN_MASTER
WHERE ImportId = @ImportId
  AND TRY_CAST(SUBSCRIBER_CORR_PIN_CODE AS bigint) IS NOT NULL;";
            cmd.Parameters.AddWithValue("@ImportId", importId);

            using var rdr = cmd.ExecuteReader();
            while (rdr.Read())
            {
                if (!rdr.IsDBNull(0))
                    list.Add(rdr.GetInt64(0).ToString());
            }

            LogHelper.LogInfoToFile(LogFileName, LogTag, $"GetDistinctPincodes completed. ImportId={importId}, Count={list.Count}.");
            return list;
        }

        private void ResetStatusDisplay()
        {
            ResetStatusDisplay(preserveFiles: false);
        }

        private void ResetStatusDisplay(bool preserveFiles)
        {
            _rowTotals.Clear();
            _shownFailureDialogs.Clear();
            if (preserveFiles)
            {
                foreach (var item in ImportFiles)
                {
                    item.Status = string.Empty;
                    item.StatusBrush = Brushes.Black;
                    item.Rows = string.Empty;
                    item.StatusDetails = string.Empty;
                }
            }
            else
            {
                _fileItemsByPath.Clear();
                ImportFiles.Clear();
            }

            TxtCompletedFiles.Text = "0";
            ImportProgress.Value = 0;
            LblProgress.Text = "Waiting to start...";
            LogInfo("Status display reset.");
        }

        private static string GetRelativePathSafe(string basePath, string fullPath)
        {
            if (string.IsNullOrWhiteSpace(basePath))
                return fullPath ?? string.Empty;
            if (string.IsNullOrWhiteSpace(fullPath))
                return string.Empty;

            try
            {
                var baseUri = new Uri(AppendDirectorySeparator(basePath), UriKind.Absolute);
                var fileUri = new Uri(fullPath, UriKind.Absolute);

                if (!string.Equals(baseUri.Scheme, fileUri.Scheme, StringComparison.OrdinalIgnoreCase))
                    return fullPath;

                var relative = baseUri.MakeRelativeUri(fileUri).ToString();
                relative = Uri.UnescapeDataString(relative)
                    .Replace('/', Path.DirectorySeparatorChar);
                return relative;
            }
            catch
            {
                return fullPath;
            }
        }

        private static string AppendDirectorySeparator(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return path ?? string.Empty;
            if (path.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal) ||
                path.EndsWith(Path.AltDirectorySeparatorChar.ToString(), StringComparison.Ordinal))
                return path;
            return path + Path.DirectorySeparatorChar;
        }

        public class ImportFileItem : INotifyPropertyChanged
        {
            private string _displayName;
            private string _action;
            private string _status;
            private string _rows;
            private string _statusDetails;
            private Brush _statusBrush;

            public string FilePath { get; set; }

            public string DisplayName
            {
                get => _displayName;
                set => SetField(ref _displayName, value);
            }

            public string Action
            {
                get => _action;
                set => SetField(ref _action, value);
            }

            public string Status
            {
                get => _status;
                set => SetField(ref _status, value);
            }

            public string Rows
            {
                get => _rows;
                set => SetField(ref _rows, value);
            }

            public string StatusDetails
            {
                get => _statusDetails;
                set => SetField(ref _statusDetails, value);
            }

            public Brush StatusBrush
            {
                get => _statusBrush;
                set => SetField(ref _statusBrush, value);
            }

            public event PropertyChangedEventHandler PropertyChanged;

            protected void OnPropertyChanged([CallerMemberName] string propertyName = null)
            {
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
            }

            protected bool SetField<T>(ref T field, T value, [CallerMemberName] string propertyName = null)
            {
                if (EqualityComparer<T>.Default.Equals(field, value))
                    return false;
                field = value;
                OnPropertyChanged(propertyName);
                return true;
            }
        }

        private void LogInfo(string message)
        {
            LogHelper.LogInfoToFile(LogFileName, LogTag, message);
        }

        private void LogWarning(string message)
        {
            LogHelper.LogWarningToFile(LogFileName, LogTag, message);
        }

        private void LogError(string message)
        {
            LogHelper.LogErrorToFile(LogFileName, LogTag, message);
        }
    }
}
