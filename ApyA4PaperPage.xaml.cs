using Microsoft.Data.SqlClient;
using NSDL_Protean_DNF.Infrastructure;
using NSDL_Protean_DNF.Services;
using System;
using System.Collections.Generic;
using System.Data;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using System.Linq;
using System.IO;

namespace NSDL_Protean_DNF
{
    public partial class ApyA4PaperPage : Page
    {
        private const string SingleLogTag = "APY A4 Single";
        private const string BatchLogTag = "APY A4 Batch";
        private const string RangeLogTag = "APY A4 Range";

        private long _currentImportId;
        private readonly GenerationProgressStore _progressStore = new GenerationProgressStore();
        private GenerationProgressState _multipleState;
        private GenerationProgressState _singleState;
        private GenerationProgressState _rangeState;
        // Must match ApyCrystalA4Service.ParallelBatchWorkerCount (6).
        private ParallelBatchWorkerProgressVisualizer _multipleWorkerProgress;
        private GenerationControl _rangeControl;
        private GenerationControl _multipleControl;
        private string _activeMultipleProgressKey;

        private const string MultipleProgressKey = nameof(ApyA4PaperPage) + ".Multiple";
        private const string SingleProgressKey = nameof(ApyA4PaperPage) + ".Single";
        private const string RangeProgressKey = nameof(ApyA4PaperPage) + ".Range";
        public ApyA4PaperPage()
        {
            InitializeComponent();
            InitializeSelector();

            _currentImportId = Properties.Settings.Default.CurrentImportId;
            LogHelper.LogInfo("APY A4 Page", $"Page initialized. CurrentImportId={_currentImportId}.");

            if (_currentImportId == 0)
            {
                LogHelper.LogWarning("APY A4 Page", "Page opened without a selected import batch.");
                MessageBox.Show("Please select an import batch first (Generate Multiple once or select dataset).");
            }

            
        }

        private void InitializeSelector()
        {
            if (ModeTabs == null)
            {
                return;
            }

            ModeTabs.SelectedIndex = 0;
            UpdateSelectorButtons(0);
        }

        private void SelectMultipleMode_Click(object sender, RoutedEventArgs e) => SetMode(0);
        private void SelectSingleMode_Click(object sender, RoutedEventArgs e) => SetMode(1);
        private void SelectRangeMode_Click(object sender, RoutedEventArgs e) => SetMode(2);

        private void SetMode(int index)
        {
            if (ModeTabs == null)
            {
                return;
            }

            ModeTabs.SelectedIndex = index;
            UpdateSelectorButtons(index);
        }

        private void UpdateSelectorButtons(int index)
        {
            SetSelectorButton(BtnSelectMultiple, index == 0);
            SetSelectorButton(BtnSelectSingle, index == 1);
            SetSelectorButton(BtnSelectRange, index == 2);
        }

        private void SetSelectorButton(Button button, bool isActive)
        {
            if (button == null)
            {
                return;
            }

            var bg = (Brush)FindResource(isActive ? "AccentSoftBrush" : "CardBrush");
            var border = (Brush)FindResource(isActive ? "AccentBrush" : "BorderStrongBrush");
            var fg = (Brush)FindResource("TextPrimaryBrush");

            button.Background = bg;
            button.BorderBrush = border;
            button.Foreground = fg;
        }

        private void SetRangeControlsRunning(bool isRunning)
        {
            BtnRowGenerate.IsEnabled = !isRunning;
            BtnSelectDatasetRange.IsEnabled = !isRunning;
            RangeBatchSizeCombo.IsEnabled = !isRunning;
            RangeWorkerCountCombo.IsEnabled = !isRunning;
            TxtFromRow.IsEnabled = !isRunning;
            TxtToRow.IsEnabled = !isRunning;

            BtnPauseRange.IsEnabled = isRunning;
            BtnCancelRange.IsEnabled = isRunning;

            if (!isRunning)
                BtnPauseRange.Content = "Pause";
        }

        private void SetMultipleControlsRunning(bool isRunning)
        {
            BtnGenerateMultipleA4.IsEnabled = !isRunning;
            BatchSizeCombo.IsEnabled = !isRunning;
            MultipleWorkerCountCombo.IsEnabled = !isRunning;
            BtnPauseMultipleA4.IsEnabled = isRunning;
            BtnCancelMultipleA4.IsEnabled = isRunning;

            if (!isRunning)
                BtnPauseMultipleA4.Content = "Pause";
        }

        private void BtnPauseMultipleA4_Click(object sender, RoutedEventArgs e)
        {
            if (_multipleControl == null)
                return;

            if (_multipleControl.IsPaused)
            {
                _multipleControl.Resume();
                BtnPauseMultipleA4.Content = "Pause";
                LblProgress.Text = "Resuming batch export...";
                if (!string.IsNullOrEmpty(_activeMultipleProgressKey))
                    SaveProgress(_activeMultipleProgressKey, _multipleState, "InProgress");
                return;
            }

            _multipleControl.Pause();
            BtnPauseMultipleA4.Content = "Resume";
            LblProgress.Text = "Batch export paused.";
            if (!string.IsNullOrEmpty(_activeMultipleProgressKey))
                SaveProgress(_activeMultipleProgressKey, _multipleState, "Paused");
        }

        private void BtnCancelMultipleA4_Click(object sender, RoutedEventArgs e)
        {
            if (_multipleControl == null)
                return;

            BtnPauseMultipleA4.IsEnabled = false;
            BtnCancelMultipleA4.IsEnabled = false;
            LblProgress.Text = "Canceling batch export...";
            if (!string.IsNullOrEmpty(_activeMultipleProgressKey))
                SaveProgress(_activeMultipleProgressKey, _multipleState, "Canceled");
            _multipleControl.Cancel();
        }

        private void BtnPauseRange_Click(object sender, RoutedEventArgs e)
        {
            if (_rangeControl == null)
                return;

            if (_rangeControl.IsPaused)
            {
                _rangeControl.Resume();
                BtnPauseRange.Content = "Pause";
                LblRowProgress.Text = "Resuming range export...";
                SaveProgress(RangeProgressKey, _rangeState, "InProgress");
                return;
            }

            _rangeControl.Pause();
            BtnPauseRange.Content = "Resume";
            LblRowProgress.Text = "Range export paused.";
            SaveProgress(RangeProgressKey, _rangeState, "Paused");
        }

        private void BtnCancelRange_Click(object sender, RoutedEventArgs e)
        {
            if (_rangeControl == null)
                return;

            BtnPauseRange.IsEnabled = false;
            BtnCancelRange.IsEnabled = false;
            LblRowProgress.Text = "Canceling range export...";
            SaveProgress(RangeProgressKey, _rangeState, "Canceled");
            _rangeControl.Cancel();
        }

        private static bool IsEnterKey(KeyEventArgs e) =>
            e.Key == Key.Enter || e.Key == Key.Return;

        private static bool IsComboDropDownOpen(object sender) =>
            sender is ComboBox comboBox && comboBox.IsDropDownOpen;

        private void BatchSizeCombo_KeyDown(object sender, KeyEventArgs e)
        {
            if (!IsEnterKey(e) || IsComboDropDownOpen(sender))
                return;

            e.Handled = true;
            BtnGenerateMultipleA4_Click(BtnGenerateMultipleA4, new RoutedEventArgs(Button.ClickEvent));
        }

        private void TxtPran_KeyDown(object sender, KeyEventArgs e)
        {
            if (!IsEnterKey(e))
                return;

            e.Handled = true;
            BtnGenerateSingleA4_Click(BtnGenerateSingle, new RoutedEventArgs(Button.ClickEvent));
        }

        private void RangeInput_KeyDown(object sender, KeyEventArgs e)
        {
            if (!IsEnterKey(e) || IsComboDropDownOpen(sender))
                return;

            e.Handled = true;
            BtnRowGenerate_Click(BtnRowGenerate, new RoutedEventArgs(Button.ClickEvent));
        }

        //        private async void BtnMultiGenerate_Click(object sender, RoutedEventArgs e)
        //        {
        //            try
        //            {
        //                var datasetService = new ApyDatasetService();

        //                List<ApyDatasetItem> datasets = datasetService.GetDatasets();

        //                var selector = new ApyDatasetSelectorWindow(datasets)
        //                {
        //                    Owner = Window.GetWindow(this)
        //                };

        //                if (selector.ShowDialog() != true)
        //                    return;

        //                var selectedImports = selector.SelectedDatasets
        //                    .Select(x => x.ImportId)
        //                    .ToList();

        //                if (selectedImports.Count == 0)
        //                {
        //                    MessageBox.Show("No dataset selected.");
        //                    return;
        //                }

        //                LblBatchStatus.Text = "Generating PDFs...";

        //                var batch = new ApyBatchReportService();

        //                var tasks = selectedImports.Select(importId =>
        //    batch.GenerateBatchA4(
        //        importId,
        //        @"D:\Create File\APY\A4",
        //        (done, total, msg) =>
        //        {
        //            Dispatcher.Invoke(() =>
        //            {
        //                double percent = (double)done / total * 100;

        //                BatchProgressBar.Value = percent;

        //                LblBatchCount.Text = $"{done} / {total}";

        //                LblBatchStatus.Text = msg;
        //            });
        //        })
        //);

        //                await Task.WhenAll(tasks);

        //                LblBatchStatus.Text = "Batch generation completed.";
        //            }
        //            catch (Exception ex)
        //            {
        //                LblMessage.Text = ex.Message;
        //            }
        //        }

        private long GetImportId(long pran)
        {
            using var cn = Db.Open();

            using var cmd = new SqlCommand(
                "SELECT ImportId FROM PRAN_MASTER WHERE Id = @Pran", cn);

            cmd.Parameters.Add("@Pran", SqlDbType.BigInt).Value = pran;

            var result = cmd.ExecuteScalar();

            if (result == null)
                throw new Exception("ImportId not found for PRAN.");

            return Convert.ToInt64(result);
        }

        //private List<long> GetPransByImport(long importId)
        //{
        //    var prans = new List<long>();

        //    using var cn = Db.Open();

        //    using var cmd = new SqlCommand(
        //        "SELECT Id FROM PRAN_MASTER WHERE ImportId = @ImportId",
        //        cn);

        //    cmd.Parameters.Add("@ImportId", SqlDbType.BigInt).Value = importId;

        //    using var rdr = cmd.ExecuteReader();

        //    while (rdr.Read())
        //        prans.Add(Convert.ToInt64(rdr["Id"]));

        //    return prans;
        //}

        private void UpdateSingleProgress(string status, int percent)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                PdfProgressSingle.Visibility = Visibility.Visible;
                LblProgressSingle.Visibility = Visibility.Visible;
                LblPercentSingle.Visibility = Visibility.Visible;

                PdfProgressSingle.Value = percent;
                LblProgressSingle.Text = status;
                LblPercentSingle.Text = percent + "%";
            }));
        }

        private async void BtnGenerateSingleA4_Click(object sender, RoutedEventArgs e)
        {
            LblMessage.Text = "";
            LogHelper.LogInfo(SingleLogTag, $"Single A4 generation requested. CurrentImportId={_currentImportId}, RawPran='{TxtPRAN.Text?.Trim()}'.");

            if (string.IsNullOrWhiteSpace(TxtPRAN.Text))
            {
                LogHelper.LogWarning(SingleLogTag, "Single A4 generation blocked because PRAN is empty.");
                LblMessage.Text = "Please enter PRAN number.";
                TxtPRAN.Focus();
                return;
            }

            if (!long.TryParse(TxtPRAN.Text.Trim(), out var pran))
            {
                LogHelper.LogWarning(SingleLogTag, $"Single A4 generation blocked because PRAN is invalid: {TxtPRAN.Text.Trim()}");
                LblMessage.Text = "Invalid PRAN number.";
                TxtPRAN.Focus();
                return;
            }

            using var cn = Db.Open();

            // 1?? Check PRAN exists
            // 1?? Try current batch
            using (var cmd = cn.CreateCommand())
            {
                cmd.CommandText = @"
SELECT 1 
FROM dbo.PRAN_MASTER_A4 
WHERE (TRY_CAST(Id AS bigint) = @id OR TRY_CAST(PRAN AS bigint) = @id)
  AND ImportId = @importId";
                cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = pran;
                cmd.Parameters.Add("@importId", SqlDbType.BigInt).Value = _currentImportId;

                if (cmd.ExecuteScalar() != null)
                {
                    // Found in current batch ? continue
                    LogHelper.LogInfo(SingleLogTag, $"PRAN {pran} found in current batch {_currentImportId}.");
                }
                else
                {
                    // 2?? Try ANY batch
                    long? foundImportId = null;

                    using (var cmd2 = cn.CreateCommand())
                    {
                        cmd2.CommandText = @"
SELECT TOP 1 ImportId
FROM dbo.PRAN_MASTER_A4
WHERE TRY_CAST(Id AS bigint) = @id OR TRY_CAST(PRAN AS bigint) = @id
ORDER BY ImportId DESC";
                        cmd2.Parameters.Add("@id", SqlDbType.BigInt).Value = pran;

                        var result = cmd2.ExecuteScalar();
                        if (result != null && result != DBNull.Value)
                            foundImportId = Convert.ToInt64(result);
                    }

                    if (foundImportId.HasValue)
                    {
                        LogHelper.LogInfo(SingleLogTag, $"PRAN {pran} not found in current batch {_currentImportId}, found in batch {foundImportId.Value}.");
                        var msg =
                            $"PRAN {pran} was found in Import #{foundImportId.Value}, " +
                            $"but your current batch is #{_currentImportId}.\n\n" +
                            "Do you want to switch to that batch and generate the PDF?";

                        if (MessageBox.Show(msg, "PRAN Found in Different Batch",
                                            MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                        {
                            _currentImportId = foundImportId.Value;
                            Properties.Settings.Default.CurrentImportId = _currentImportId;
                            Properties.Settings.Default.Save();
                            LogHelper.LogInfo(SingleLogTag, $"User switched to ImportId={_currentImportId} for PRAN {pran}.");
                        }
                        else
                        {
                            LogHelper.LogInfo(SingleLogTag, $"User declined batch switch for PRAN {pran}. Generation cancelled.");
                            return;
                        }
                    }
                    else
                    {
                        LogHelper.LogWarning(SingleLogTag, $"PRAN {pran} was not found in any A4 import batch.");
                        LblMessage.Text = $"PRAN {pran} not found in any import batch.";
                        return;
                    }
                }
            }

            BtnGenerateSingle.IsEnabled = false;
            LblMessage.Text = "";

            UpdateSingleProgress("Preparing report...", 10);

            try
            {
                var service = new Services.ApyCrystalA4Service();
                LogHelper.LogInfo(SingleLogTag, $"Starting A4 single PDF service call. PRAN={pran}, ImportId={_currentImportId}.");

                var resumeState = (GenerationProgressState)null;
                if (_progressStore.TryLoad(SingleProgressKey, out var savedSingle) &&
                    savedSingle.ImportId == _currentImportId &&
                    savedSingle.Pran == pran)
                {
                    var resumeText =
                        $"A previous single PRAN generation was {savedSingle.Status?.ToLower() ?? "stopped"}. " +
                        "Do you want to resume it now?";

                    if (MessageBox.Show(resumeText, "Resume Generation",
                            MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                    {
                        resumeState = savedSingle;
                    }
                    else
                    {
                        _progressStore.Clear(SingleProgressKey);
                    }
                }

                _singleState = resumeState ?? new GenerationProgressState
                {
                    PageKey = nameof(ApyA4PaperPage),
                    Mode = "Single",
                    Status = "InProgress",
                    ImportId = _currentImportId,
                    Pran = pran,
                    OutputFolder = OutputFolderHelper.ApyA4Path,
                    UpdatedAt = DateTime.Now
                };

                var preferredOutput = resumeState?.OutputFolder ?? OutputFolderHelper.ApyA4Path;
                var success = await TryRunWithFolderFallbackAsync(
                    preferredOutput,
                    "generate APY A4 PDFs",
                    async outputFolder =>
                    {
                        await Task.Run(() =>
                        {
                            _singleState.OutputFolder = outputFolder;
                            SaveProgress(SingleProgressKey, _singleState, "InProgress");
                            UpdateSingleProgress("Connecting to database...", 30);
                            Task.Delay(150).Wait();

                            UpdateSingleProgress("Loading dataset and generating PDF...", 70);
                            LogHelper.LogInfo(SingleLogTag, $"Invoking Crystal A4 single export. OutputFolder='{outputFolder}'.");
                            service.GenerateSinglePranPdfA4(pran, _currentImportId, outputFolder);

                            UpdateSingleProgress("Finalizing...", 90);
                            Task.Delay(150).Wait();
                        });
                    });

                if (!success)
                {
                    LogHelper.LogWarning(SingleLogTag, $"A4 single generation cancelled during folder resolution or fallback. PRAN={pran}, ImportId={_currentImportId}.");
                    UpdateSingleProgress("Cancelled ?", 0);
                    return;
                }

                LogHelper.LogInfo(SingleLogTag, $"A4 single generation completed successfully. PRAN={pran}, ImportId={_currentImportId}.");
                UpdateSingleProgress("Completed successfully ?", 100);

                _progressStore.Clear(SingleProgressKey);
                MessageBox.Show($"PDF generated successfully for PRAN {pran}",
                    "Success",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                UpdateSingleProgress("Failed ?", 0);

                LogHelper.LogCrystalRuntimeInfo("APY A4 Single");
                LogHelper.LogError("APY A4 Single", ex);

                MessageBox.Show("PDF generation failed:\n" + ex.Message,
                    "Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            finally
            {
                BtnGenerateSingle.IsEnabled = true;
            }
        }

        private async void BtnGenerateMultipleA4_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var service = new Services.ApyCrystalA4Service();
                LogHelper.LogInfo(BatchLogTag, "Batch A4 generation requested.");

                var availableBatches = await Task.Run(() => service.LoadEligibleDatasets());
                LogHelper.LogInfo(BatchLogTag, $"Eligible A4 datasets loaded. Count={availableBatches.Count}.");
                if (availableBatches.Count == 0)
                {
                    LogHelper.LogWarning(BatchLogTag, "Batch A4 generation stopped because no import batches were found.");
                    MessageBox.Show("No import batches found.");
                    return;
                }

                var selector = new ApyDatasetSelectorWindow(availableBatches);
                var ownerWindow = Window.GetWindow(this);
                if (ownerWindow != null)
                {
                    selector.Owner = ownerWindow;
                }
                else
                {
                    selector.WindowStartupLocation = WindowStartupLocation.CenterScreen;
                }

                if (selector.ShowDialog() != true)
                {
                    LogHelper.LogInfo(BatchLogTag, "Dataset selector closed without confirmation for A4 batch generation.");
                    return;
                }

                var selected = selector.SelectedDatasets.FirstOrDefault();
                if (selected == null)
                {
                    LogHelper.LogWarning(BatchLogTag, "Dataset selector returned no selected dataset for A4 batch generation.");
                    MessageBox.Show("No dataset selected.");
                    return;
                }

                _currentImportId = selected.ImportId;
                Properties.Settings.Default.CurrentImportId = _currentImportId;
                Properties.Settings.Default.Save();
                LogHelper.LogInfo(BatchLogTag, $"Selected ImportId={_currentImportId} for batch A4 generation.");

                var batchSize = int.Parse(((ComboBoxItem)BatchSizeCombo.SelectedItem).Content.ToString());
                var multipleWorkerCount = GetSelectedMultipleWorkerCount();
                var resumeStartIndex = 0;
                List<BatchRange> resumeBatches = null;
                GenerationProgressState resumeState = null;
                var scopedProgressKey = BuildScopedMultipleProgressKey(_currentImportId);
                _activeMultipleProgressKey = scopedProgressKey;

                if (TryLoadMultipleProgressForImport(_currentImportId, out var savedMultiple, out var loadedProgressKey))
                {
                    var savedTotalBatches = savedMultiple.Batches?.Count ?? 0;
                    var resumeIndex = ResolveResumeStartIndex(savedMultiple, savedTotalBatches, _currentImportId);
                    var resumeBatchLabel = savedTotalBatches > 0
                        ? $"{Math.Min(resumeIndex + 1, savedTotalBatches)} of {savedTotalBatches}"
                        : $"{Math.Max(1, resumeIndex + 1)}";
                    var resumeText =
                        $"A previous batch run for Import #{_currentImportId} was {savedMultiple.Status?.ToLower() ?? "stopped"} at batch " +
                        $"{resumeBatchLabel}.\n\n" +
                        "Do you want to resume from there?";

                    if (MessageBox.Show(resumeText, "Resume Batch Generation",
                            MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                    {
                        resumeState = savedMultiple;
                        batchSize = savedMultiple.BatchSize ?? batchSize;
                        resumeStartIndex = resumeIndex;
                        resumeBatches = savedMultiple.Batches != null && savedMultiple.Batches.Count > 0
                            ? savedMultiple.Batches
                            : null;

                        if (!string.Equals(loadedProgressKey, scopedProgressKey, StringComparison.OrdinalIgnoreCase))
                        {
                            _progressStore.Clear(loadedProgressKey);
                        }
                    }
                    else
                    {
                        _progressStore.Clear(loadedProgressKey);
                        resumeStartIndex = 0;

                        var reuseSavedPlan = savedMultiple.Batches != null && savedMultiple.Batches.Count > 0 &&
                                             (savedMultiple.BatchSize == null || savedMultiple.BatchSize == batchSize);
                        if (reuseSavedPlan)
                        {
                            resumeBatches = savedMultiple.Batches;
                            batchSize = savedMultiple.BatchSize ?? batchSize;
                        }

                        resumeState = null;
                    }
                }

                BtnGenerateMultipleA4.IsEnabled = false;
                BatchSizeCombo.IsEnabled = false;

                LblProgress.Text = $"Loading dataset index (Batch Size: {batchSize})...";
                PdfProgress.Visibility = Visibility.Visible;
                PdfProgress.Value = 0;

                if (resumeBatches == null || resumeBatches.Count == 0)
                {
                    LblProgress.Text = $"Building batch plan (Batch Size: {batchSize})...";
                    var plan = await Task.Run(() => service.BuildBatchPlan(_currentImportId, batchSize));
                    resumeBatches = plan?.Batches;
                }

                if (resumeBatches == null || resumeBatches.Count == 0)
                {
                    MessageBox.Show("Unable to build a batch plan for the selected import.");
                    BtnGenerateMultipleA4.IsEnabled = true;
                    BatchSizeCombo.IsEnabled = true;
                    return;
                }

                if (resumeStartIndex >= resumeBatches.Count)
                {
                    resumeStartIndex = 0;
                }

                _multipleControl = new GenerationControl();
                SetMultipleControlsRunning(true);

                _multipleWorkerProgress = new ParallelBatchWorkerProgressVisualizer(multipleWorkerCount);
                _multipleWorkerProgress.Initialize(LblCurrent, resumeBatches.Count, resumeStartIndex);

                _multipleState = resumeState ?? new GenerationProgressState
                {
                    PageKey = nameof(ApyA4PaperPage),
                    Mode = "Multiple",
                    Status = "InProgress",
                    ImportId = _currentImportId,
                };
                _multipleState.BatchSize = batchSize;
                _multipleState.ImportId = _currentImportId;
                _multipleState.NextBatchIndex = resumeStartIndex;
                _multipleState.Batches = resumeBatches;
                _multipleState.OutputFolder = resumeState?.OutputFolder ?? _multipleState.OutputFolder ?? OutputFolderHelper.ApyA4Path;
                _multipleState.GeneratedPrans ??= new List<long>();
                _multipleState.GeneratedFiles ??= new List<string>();
                SaveProgress(_activeMultipleProgressKey, _multipleState, "InProgress");

                var preferredOutput = _multipleState.OutputFolder;
                var success = await TryRunWithFolderFallbackAsync(
                    preferredOutput,
                    "generate APY A4 PDFs",
                    async outputFolder =>
                    {
                        LogHelper.LogInfo(BatchLogTag, $"Starting A4 batch export. ImportId={_currentImportId}, BatchSize={batchSize}, OutputFolder='{outputFolder}'.");
                        await Task.Run(() =>
                        {
                            _multipleState.OutputFolder = outputFolder;
                            SaveProgress(_activeMultipleProgressKey, _multipleState, "InProgress");
                            service.GenerateBatchPdfA4(
                                _currentImportId,
                                outputFolder,
                                batchSize,
                                (percent, message) =>
                                {
                                    Dispatcher.BeginInvoke(new Action(() =>
                                    {
                                        PdfProgress.Value = percent;
                                        LblProgress.Text = message;

                                        PdfProgress.Visibility = Visibility.Visible;
                                        LblProgress.Visibility = Visibility.Visible;
                                        LblCurrent.Text = message;
                                        _multipleWorkerProgress?.HandleProgressMessage(message);
                                        LblCurrent.Visibility = Visibility.Visible;
                                    }));

                                    LogHelper.LogInfo(BatchLogTag, $"Progress update: {percent}% - {message}");
                                },
                                resumeBatches,
                                // If user did NOT choose resume, always start from batch 1 (index 0).
                                resumeState == null ? 0 : resumeStartIndex,
                                (nextIndex, filePath, generatedPrans) =>
                                {
                                    _multipleState.NextBatchIndex = nextIndex;
                                    TrackGeneratedBatch(_multipleState, filePath, generatedPrans);
                                    SaveProgress(_activeMultipleProgressKey, _multipleState, "InProgress");
                                },
                                _multipleControl,
                                multipleWorkerCount);
                        });
                    });

                if (!success)
                {
                    LogHelper.LogWarning(BatchLogTag, $"A4 batch generation cancelled during folder resolution or fallback. ImportId={_currentImportId}.");
                    MessageBox.Show(
                        "Batch generation cancelled due to folder access.",
                        "Cancelled",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }

                PdfProgress.Value = 100;
                LogHelper.LogInfo(BatchLogTag, $"A4 batch generation completed successfully for ImportId={_currentImportId}.");

                var generatedCount = _multipleState?.GeneratedFiles?.Count ?? 0;
                if (generatedCount <= 0)
                {
                    MessageBox.Show(
                        "Batch run finished but no PDFs were created.\n\n" +
                        "Most common causes:\n" +
                        "- The batch PRAN query returned no rows\n" +
                        "- ReportQuery returned no rows for the selected PRANs\n\n" +
                        "Please check the logs for the exact batch that failed.",
                        "No Output",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }

                _progressStore.Clear(_activeMultipleProgressKey);
                MessageBox.Show(
                    $"Batch PDF generated successfully for Import #{_currentImportId}\nFiles generated: {generatedCount}",
                    "Completed",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (OperationCanceledException)
            {
                LblProgress.Text = "Batch generation canceled.";
                LogHelper.LogInfo(BatchLogTag, $"A4 batch generation canceled. ImportId={_currentImportId}.");
            }
            catch (Exception ex)
            {
                LogHelper.LogCrystalRuntimeInfo("APY A4 Batch");
                LogHelper.LogError("APY A4 Batch", ex);

                MessageBox.Show(
                    "Batch generation failed:\n" + ex.Message,
                    "Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            finally
            {
                SetMultipleControlsRunning(false);
                _multipleControl = null;
                _activeMultipleProgressKey = null;
            }
        }

        private async void BtnSelectDatasetRange_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var service = new Services.ApyCrystalA4Service();
                var availableBatches = await Task.Run(() => service.LoadEligibleDatasets());

                if (availableBatches.Count == 0)
                {
                    MessageBox.Show("No import batches found.");
                    return;
                }

                var selector = new ApyDatasetSelectorWindow(availableBatches);
                var ownerWindow = Window.GetWindow(this);
                if (ownerWindow != null)
                {
                    selector.Owner = ownerWindow;
                }
                else
                {
                    selector.WindowStartupLocation = WindowStartupLocation.CenterScreen;
                }

                if (selector.ShowDialog() != true)
                {
                    return;
                }

                var selected = selector.SelectedDatasets.FirstOrDefault();
                if (selected == null)
                {
                    MessageBox.Show("No dataset selected.");
                    return;
                }

                _currentImportId = selected.ImportId;
                Properties.Settings.Default.CurrentImportId = _currentImportId;
                Properties.Settings.Default.Save();

                LblRowProgress.Visibility = Visibility.Visible;
                LblRowProgress.Text = $"Selected dataset: Import #{_currentImportId}";
            }
            catch (Exception ex)
            {
                LogHelper.LogError("APY A4 Range Dataset", ex);
                MessageBox.Show(
                    "Unable to open dataset selector:\n" + ex.Message,
                    "Dataset Selector Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private async void BtnRowGenerate_Click(object sender, RoutedEventArgs e)
        {
            LogHelper.LogInfo(RangeLogTag, $"A4 range generation requested. CurrentImportId={_currentImportId}, From='{TxtFromRow.Text}', To='{TxtToRow.Text}'.");
            if (!int.TryParse(TxtFromRow.Text, out int fromRow) ||
                !int.TryParse(TxtToRow.Text, out int toRow) ||
                fromRow <= 0 || toRow < fromRow)
            {
                LogHelper.LogWarning(RangeLogTag, $"Invalid A4 row range supplied. From='{TxtFromRow.Text}', To='{TxtToRow.Text}'.");
                MessageBox.Show("Invalid row range.");
                return;
            }

            var rangeBatchSize = GetSelectedRangeBatchSize();
            var rangeWorkerCount = GetSelectedRangeWorkerCount();
            LogHelper.LogInfo(RangeLogTag, $"A4 range export batch size selected: {rangeBatchSize}, WorkerCount={rangeWorkerCount}.");

            var resumeState = (GenerationProgressState)null;
            if (_progressStore.TryLoad(RangeProgressKey, out var savedRange) &&
                savedRange.ImportId == _currentImportId &&
                savedRange.FromRow == fromRow &&
                savedRange.ToRow == toRow &&
                savedRange.BatchSize == rangeBatchSize)
            {
                var resumeText =
                    $"A previous range export was {savedRange.Status?.ToLower() ?? "stopped"}. " +
                    "Do you want to resume it now?";

                if (MessageBox.Show(resumeText, "Resume Range Export",
                        MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                {
                    resumeState = savedRange;
                }
                else
                {
                    _progressStore.Clear(RangeProgressKey);
                }
            }

            RowPdfProgress.Visibility = Visibility.Visible;
            LblRowProgress.Visibility = Visibility.Visible;
            LblRowPercent.Visibility = Visibility.Visible;

            RowPdfProgress.Value = 0;
            LblRowProgress.Text = "Starting range export...";
            LblRowPercent.Text = "0%";
            _rangeControl = new GenerationControl();
            SetRangeControlsRunning(true);

            try
            {
                var service = new Services.ApyCrystalA4Service();
                LogHelper.LogInfo(RangeLogTag, $"Starting A4 range export. ImportId={_currentImportId}, FromRow={fromRow}, ToRow={toRow}.");

                _rangeState = resumeState ?? new GenerationProgressState
                {
                    PageKey = nameof(ApyA4PaperPage),
                    Mode = "Range",
                    Status = "InProgress",
                    ImportId = _currentImportId,
                    FromRow = fromRow,
                    ToRow = toRow,
                    BatchSize = rangeBatchSize,
                    OutputFolder = OutputFolderHelper.ApyA4Path,
                    UpdatedAt = DateTime.Now
                };

                var preferredOutput = resumeState?.OutputFolder ?? OutputFolderHelper.ApyA4Path;
                var success = await TryRunWithFolderFallbackAsync(
                    preferredOutput,
                    "generate APY A4 PDFs",
                    async outputFolder =>
                    {
                        LogHelper.LogInfo(RangeLogTag, $"Resolved output folder for A4 range export: {outputFolder}");
                        await Task.Run(() =>
                        {
                            _rangeState.OutputFolder = outputFolder;
                            SaveProgress(RangeProgressKey, _rangeState, "InProgress");
                            RangeBatchExportRunner.Run(
                                fromRow,
                                toRow,
                                rangeBatchSize,
                                (chunkFrom, chunkTo, chunkProgress) =>
                                {
                                    service.GenerateRangeSinglePdf(
                                        _currentImportId,
                                        chunkFrom,
                                        chunkTo,
                                        outputFolder,
                                        chunkProgress);
                                },
                                (percent, msg) =>
                                {
                                    Dispatcher.BeginInvoke(new Action(() =>
                                    {
                                        RowPdfProgress.Value = percent;
                                        LblRowProgress.Text = msg;
                                        LblRowPercent.Text = percent + "%";
                                    }));

                                    LogHelper.LogInfo(RangeLogTag, $"Progress update: {percent}% - {msg}");
                                },
                                _rangeControl);
                        });
                    });

                if (!success)
                {
                    LogHelper.LogWarning(RangeLogTag, $"A4 range export cancelled during folder resolution or fallback. ImportId={_currentImportId}, FromRow={fromRow}, ToRow={toRow}.");
                    MessageBox.Show(
                        "Range export cancelled due to folder access.",
                        "Cancelled",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }

                LogHelper.LogInfo(RangeLogTag, $"A4 range export completed successfully. ImportId={_currentImportId}, FromRow={fromRow}, ToRow={toRow}.");
                MessageBox.Show(
                    $"Single PDF generated for rows {fromRow} ? {toRow}",
                    "Completed",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                _progressStore.Clear(RangeProgressKey);
            }
            catch (OperationCanceledException)
            {
                LblRowProgress.Text = "Range export canceled.";
                LogHelper.LogInfo(RangeLogTag, $"A4 range export canceled. ImportId={_currentImportId}, FromRow={fromRow}, ToRow={toRow}.");
            }
            catch (Exception ex)
            {
                LogHelper.LogCrystalRuntimeInfo("APY A4 Range");
                LogHelper.LogError("APY A4 Range", ex);

                MessageBox.Show(
                    "Range export failed:\n" + ex.Message);
            }
            finally
            {
                SetRangeControlsRunning(false);
                _rangeControl = null;
            }
        }

        private void SaveProgress(string key, GenerationProgressState state, string status)
        {
            if (state == null)
                return;

            state.Status = status;
            state.UpdatedAt = DateTime.Now;
            _progressStore.Save(key, state);
        }

        private static string BuildScopedMultipleProgressKey(long importId)
        {
            return $"{nameof(ApyA4PaperPage)}.Multiple.Import.{importId}";
        }

        private int GetSelectedMultipleWorkerCount()
        {
            if (MultipleWorkerCountCombo.SelectedItem is ComboBoxItem item &&
                int.TryParse(item.Content?.ToString(), out var workerCount) &&
                workerCount > 0)
            {
                return workerCount;
            }

            return 3;
        }

        private int GetSelectedRangeWorkerCount()
        {
            if (RangeWorkerCountCombo.SelectedItem is ComboBoxItem item &&
                int.TryParse(item.Content?.ToString(), out var workerCount) &&
                workerCount > 0)
            {
                return workerCount;
            }

            return 3;
        }

        private int GetSelectedRangeBatchSize()
        {
            if (RangeBatchSizeCombo.SelectedItem is ComboBoxItem item &&
                int.TryParse(item.Content?.ToString(), out var batchSize) &&
                batchSize > 0)
            {
                return batchSize;
            }

            return 1000;
        }

        private bool TryLoadMultipleProgressForImport(
            long importId,
            out GenerationProgressState state,
            out string loadedKey)
        {
            var scopedKey = BuildScopedMultipleProgressKey(importId);
            if (_progressStore.TryLoad(scopedKey, out state) &&
                state?.ImportId == importId)
            {
                loadedKey = scopedKey;
                return true;
            }

            if (_progressStore.TryLoad(MultipleProgressKey, out var legacyState) &&
                legacyState?.ImportId == importId)
            {
                state = legacyState;
                loadedKey = MultipleProgressKey;
                return true;
            }

            state = null;
            loadedKey = scopedKey;
            return false;
        }

        private static int ResolveResumeStartIndex(GenerationProgressState state, int totalBatches, long importId)
        {
            if (state == null)
                return 0;

            _ = importId;
            return Math.Max(0, Math.Min(state.NextBatchIndex, Math.Max(0, totalBatches)));
        }

        private static bool TryParseGeneratedBatchNumber(string filePathOrName, long importId, out int batchNumber)
        {
            batchNumber = 0;
            if (string.IsNullOrWhiteSpace(filePathOrName))
                return false;

            var fileName = System.IO.Path.GetFileNameWithoutExtension(filePathOrName.Trim());
            var prefix = $"APY_IMPORT_{importId}_";
            if (!fileName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return false;

            var suffix = fileName.Substring(prefix.Length);
            return int.TryParse(suffix, out batchNumber) && batchNumber > 0;
        }

        private static void TrackGeneratedBatch(
            GenerationProgressState state,
            string filePath,
            IReadOnlyCollection<long> generatedPrans)
        {
            if (state == null)
                return;

            if (!string.IsNullOrWhiteSpace(filePath))
            {
                var fileName = System.IO.Path.GetFileName(filePath);
                state.LastGeneratedFileName = fileName;
                state.GeneratedFiles ??= new List<string>();
                if (!state.GeneratedFiles.Any(item => string.Equals(item, fileName, StringComparison.OrdinalIgnoreCase)))
                    state.GeneratedFiles.Add(fileName);
            }

            if (generatedPrans == null || generatedPrans.Count == 0)
                return;

            state.GeneratedPrans ??= new List<long>();
            var merged = new HashSet<long>(state.GeneratedPrans);
            foreach (var pran in generatedPrans)
            {
                if (pran > 0)
                    merged.Add(pran);
            }

            state.GeneratedPrans = merged.ToList();
        }

        private async Task<bool> TryRunWithFolderFallbackAsync(
            string preferredPath,
            string purpose,
            Func<string, Task> work)
        {
            LogHelper.LogInfo("APY A4 Folder", $"Resolving output folder. PreferredPath='{preferredPath}', Purpose='{purpose}'.");
            if (!OutputFolderHelper.TryResolveWritableFolder(preferredPath, purpose, out var outputFolder))
            {
                LogHelper.LogWarning("APY A4 Folder", $"Output folder resolution failed for preferred path '{preferredPath}'.");
                return false;
            }

            try
            {
                LogHelper.LogInfo("APY A4 Folder", $"Using output folder '{outputFolder}'.");
                await work(outputFolder);
                LogHelper.LogInfo("APY A4 Folder", $"Work completed successfully in output folder '{outputFolder}'.");
                return true;
            }
            catch (Exception ex) when (OutputFolderHelper.IsAccessDeniedException(ex))
            {
                LogHelper.LogWarning("APY A4 Folder", $"Access denied while using '{outputFolder}'. Attempting fallback folder. Error={ex.Message}");
                if (!OutputFolderHelper.TryPickAlternateFolder(outputFolder, purpose, out var fallbackFolder))
                {
                    LogHelper.LogWarning("APY A4 Folder", $"Fallback folder selection failed or was cancelled for purpose '{purpose}'.");
                    return false;
                }

                LogHelper.LogInfo("APY A4 Folder", $"Retrying work in fallback folder '{fallbackFolder}'.");
                await work(fallbackFolder);
                LogHelper.LogInfo("APY A4 Folder", $"Work completed successfully in fallback folder '{fallbackFolder}'.");
                return true;
            }
        }

    }

}






