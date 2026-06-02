using NSDL_Protean_DNF.Services;
using NSDL_Protean_DNF.Infrastructure;
using NSDL_Protean_DNF.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace NSDL_Protean_DNF
{
    public partial class CentralTier2NonSubscriberPage : Page
    {
        private const string LogFileName = "CentralTier2NonSubscriberPage.txt";
        private static readonly string OutputFolder = OutputFolderHelper.CentralTier2NonSubscribersPath;
        private readonly CentralTier2NonSubscribersCrystalService _service = new CentralTier2NonSubscribersCrystalService();

        private long _currentImportId;
        private readonly GenerationProgressStore _progressStore = new GenerationProgressStore();
        private GenerationControl _multipleControl;
        private GenerationControl _singleControl;
        private GenerationControl _rangeControl;
        private GenerationProgressState _multipleState;
        private GenerationProgressState _singleState;
        private GenerationProgressState _rangeState;
        private ParallelBatchWorkerProgressVisualizer _multipleWorkerProgress;

        private const string MultipleProgressKey = nameof(CentralTier2NonSubscriberPage) + ".Multiple";
        private const string SingleProgressKey = nameof(CentralTier2NonSubscriberPage) + ".Single";
        private const string RangeProgressKey = nameof(CentralTier2NonSubscriberPage) + ".Range";

        public CentralTier2NonSubscriberPage()
        {
            InitializeComponent();
            InitializeSelector();

            _currentImportId = Properties.Settings.Default.CurrentImportId;
            Loaded += CentralTier2NonSubscriberPage_Loaded;
            LogInfo($"Page initialized. CurrentImportId={_currentImportId}.");

            if (_currentImportId == 0)
            {
                LogWarning("Page opened without a selected import batch.");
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

        private void BtnPauseMultiple_Click(object sender, RoutedEventArgs e)
        {
            if (_multipleControl == null)
                return;

            if (_multipleControl.IsPaused)
            {
                _multipleControl.Resume();
                BtnPauseMultiple.Content = "Pause";
                LblProgress.Text = "Resuming batch generation...";
                SaveProgress(MultipleProgressKey, _multipleState, "InProgress");
                return;
            }

            _multipleControl.Pause();
            BtnPauseMultiple.Content = "Resume";
            LblProgress.Text = "Batch generation paused.";
            SaveProgress(MultipleProgressKey, _multipleState, "Paused");
        }

        private void BtnCancelMultiple_Click(object sender, RoutedEventArgs e)
        {
            if (_multipleControl == null)
                return;

            BtnCancelMultiple.IsEnabled = false;
            BtnPauseMultiple.IsEnabled = false;
            LblProgress.Text = "Canceling batch generation...";
            SaveProgress(MultipleProgressKey, _multipleState, "Canceled");
            _multipleControl.Cancel();
        }

        private void BtnPauseSingle_Click(object sender, RoutedEventArgs e)
        {
            if (_singleControl == null)
                return;

            if (_singleControl.IsPaused)
            {
                _singleControl.Resume();
                BtnPauseSingle.Content = "Pause";
                LblProgressSingle.Text = "Resuming single PRAN generation...";
                SaveProgress(SingleProgressKey, _singleState, "InProgress");
                return;
            }

            _singleControl.Pause();
            BtnPauseSingle.Content = "Resume";
            LblProgressSingle.Text = "Single PRAN generation paused.";
            SaveProgress(SingleProgressKey, _singleState, "Paused");
        }

        private void BtnCancelSingle_Click(object sender, RoutedEventArgs e)
        {
            if (_singleControl == null)
                return;

            BtnCancelSingle.IsEnabled = false;
            BtnPauseSingle.IsEnabled = false;
            LblProgressSingle.Text = "Canceling single PRAN generation...";
            SaveProgress(SingleProgressKey, _singleState, "Canceled");
            _singleControl.Cancel();
        }

        private void BtnPauseRange_Click(object sender, RoutedEventArgs e)
        {
            if (_rangeControl == null)
                return;

            if (_rangeControl.IsPaused)
            {
                _rangeControl.Resume();
                BtnPauseRange.Content = "Pause";
                LblProgressR.Text = "Resuming range export...";
                SaveProgress(RangeProgressKey, _rangeState, "InProgress");
                return;
            }

            _rangeControl.Pause();
            BtnPauseRange.Content = "Resume";
            LblProgressR.Text = "Range export paused.";
            SaveProgress(RangeProgressKey, _rangeState, "Paused");
        }

        private void BtnCancelRange_Click(object sender, RoutedEventArgs e)
        {
            if (_rangeControl == null)
                return;

            BtnCancelRange.IsEnabled = false;
            BtnPauseRange.IsEnabled = false;
            LblProgressR.Text = "Canceling range export...";
            SaveProgress(RangeProgressKey, _rangeState, "Canceled");
            _rangeControl.Cancel();
        }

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

        private async void CentralTier2NonSubscriberPage_Loaded(object sender, RoutedEventArgs e)
        {
            LogInfo("Page Loaded event triggered.");
            await RefreshDatasetSummaryAsync();
            LogInfo("Page Loaded event completed.");
        }

        private void UpdateSingleProgress(string status, int percent)
        {
            LogInfo($"UpdateSingleProgress called. Status='{status}', Percent={percent}.");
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

        private Task RunCrystalAsync(Action action)
        {
            LogInfo("RunCrystalAsync starting background STA thread.");
            var tcs = new TaskCompletionSource<bool>();

            var thread = new Thread(() =>
            {
                try
                {
                    LogInfo("RunCrystalAsync worker started.");
                    action();
                    LogInfo("RunCrystalAsync worker completed successfully.");
                    tcs.TrySetResult(true);
                }
                catch (Exception ex)
                {
                    LogError($"RunCrystalAsync worker failed.{Environment.NewLine}{ex}");
                    tcs.TrySetException(ex);
                }
            })
            {
                IsBackground = true,
                Name = "CrystalExportThread"
            };

            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            LogInfo($"RunCrystalAsync thread started. ThreadName='{thread.Name}'.");

            return tcs.Task;
        }

        private async void BtnGenerateSingle_Click(object sender, RoutedEventArgs e)
        {
            LogInfo($"BtnGenerateSingle_Click triggered. CurrentImportId={_currentImportId}, TxtPran='{TxtPran.Text}'.");
            LblMessage.Text = string.Empty;

            if (string.IsNullOrWhiteSpace(TxtPran.Text))
            {
                LogWarning("Single generation aborted because PRAN textbox is empty.");
                LblMessage.Text = "Please enter PRAN number.";
                TxtPran.Focus();
                return;
            }

            if (!long.TryParse(TxtPran.Text.Trim(), out var pran))
            {
                LogWarning($"Single generation aborted because PRAN is invalid. Input='{TxtPran.Text}'.");
                LblMessage.Text = "Invalid PRAN number.";
                TxtPran.Focus();
                return;
            }

            try
            {
                if (!_service.TryFindEligiblePranBatch(pran, _currentImportId, out var foundImportId))
                {
                    LogWarning($"PRAN not found in eligible batch. Pran={pran}.");
                        LblMessage.Text = $"PRAN {pran} not found in any eligible state tier 2 non-subscriber batch.";
                    return;
                }

                if (_currentImportId != 0 && foundImportId != _currentImportId)
                {
                    var msg =
                        $"PRAN {pran} was found in Import #{foundImportId}, " +
                        $"but your current batch is #{_currentImportId}.\n\n" +
                        "Do you want to switch to that batch and generate the PDF?";

                    if (MessageBox.Show(msg, "PRAN Found in Different Batch",
                            MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                    {
                        LogInfo($"User declined import switch for PRAN {pran}. CurrentImportId={_currentImportId}, FoundImportId={foundImportId}.");
                        return;
                    }
                }

                _currentImportId = foundImportId;
                Properties.Settings.Default.CurrentImportId = _currentImportId;
                Properties.Settings.Default.Save();
                LogInfo($"Current import updated for single generation. ImportId={_currentImportId}, Pran={pran}.");

                if (!_service.HasReportData(_currentImportId, pran))
                {
                    LogWarning($"No report data found for PRAN {pran}. ImportId={_currentImportId}.");
                    MessageBox.Show(
                        "PDF generation failed:\nNo state tier-2 non-subscriber data found for this PRAN.",
                        "Error",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                    return;
                }

                await RefreshDatasetSummaryAsync();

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

                _singleControl = new GenerationControl();
                SetSingleControlsRunning(true);
                UpdateSingleProgress("Preparing report...", 10);

                _singleState = resumeState ?? new GenerationProgressState
                {
                    PageKey = nameof(CentralTier2NonSubscriberPage),
                    Mode = "Single",
                    Status = "InProgress",
                    ImportId = _currentImportId,
                    Pran = pran,
                    OutputFolder = OutputFolder,
                    UpdatedAt = DateTime.Now
                };
                SaveProgress(SingleProgressKey, _singleState, "InProgress");

                await RunCrystalAsync(() =>
                {
                    UpdateSingleProgress("Connecting to database...", 30);
                    Task.Delay(150).Wait();

                    UpdateSingleProgress("Loading dataset and generating PDF...", 70);
                    LogInfo($"Calling GenerateSinglePranPdf. ImportId={_currentImportId}, Pran={pran}.");
                    _service.GenerateSinglePranPdf(pran, _currentImportId, OutputFolder, _singleControl);

                    UpdateSingleProgress("Finalizing...", 90);
                    Task.Delay(150).Wait();
                });

                UpdateSingleProgress("Completed successfully", 100);
                LogInfo($"Single PDF generation completed successfully. ImportId={_currentImportId}, Pran={pran}.");

                _progressStore.Clear(SingleProgressKey);
                MessageBox.Show(
                    $"PDF generated successfully for PRAN {pran}",
                    "Success",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (OperationCanceledException)
            {
                UpdateSingleProgress("Canceled", 0);
                LogInfo($"Single PDF generation canceled. ImportId={_currentImportId}, Pran={pran}.");
            }
            catch (Exception ex)
            {
                UpdateSingleProgress("Failed", 0);
                LogHelper.LogCrystalRuntimeInfo("State Tier2 NonSubscribers Single");
                LogHelper.LogError("State Tier2 NonSubscribers Single", ex);
                LogError($"Single PDF generation failed. ImportId={_currentImportId}, Pran={pran}.{Environment.NewLine}{ex}");

                MessageBox.Show(
                    "PDF generation failed:\n" + ex.Message,
                    "Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            finally
            {
                SetSingleControlsRunning(false);
                _singleControl = null;
                LogInfo("BtnGenerateSingle_Click finally executed. Button re-enabled.");
            }
        }

        private async void BtnSelectDataset_Click(object sender, RoutedEventArgs e)
        {
            LogInfo("BtnSelectDataset_Click triggered.");
            try
            {
                await SelectDatasetAsync();
            }
            catch (Exception ex)
            {
                LogError($"Dataset selection failed.{Environment.NewLine}{ex}");
                MessageBox.Show(
                    "Unable to open dataset selector:\n" + ex.Message,
                    "Dataset Selector Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            LogInfo("BtnSelectDataset_Click completed.");
        }

        private async void BtnGenerateMultiple_Click(object sender, RoutedEventArgs e)
        {
            LogInfo($"BtnGenerateMultiple_Click triggered. CurrentImportId={_currentImportId}.");
            try
            {
                if (!await EnsureDatasetSelectedAsync())
                {
                    LogWarning("Batch generation aborted because no dataset is selected.");
                    return;
                }

                var batchSize = GetSelectedBatchSize();
                var multipleWorkerCount = GetSelectedMultipleWorkerCount();
                LogInfo($"Batch generation starting. ImportId={_currentImportId}, BatchSize={batchSize}.");

                if (!await StateTier2ReportPageBehaviors.EnsureEligiblePransForImportAsync(
                        id => _service.CountEligiblePrans(id),
                        _currentImportId,
                        Tier2ExportReportType.NonSubscriber,
                        Window.GetWindow(this),
                        Tier2ExportAudience.Central))
                {
                    return;
                }

                var resumeStartIndex = 0;
                List<BatchRange> resumeBatches = null;
                if (_progressStore.TryLoad(MultipleProgressKey, out var savedMultiple) &&
                    savedMultiple.ImportId == _currentImportId &&
                    savedMultiple.BatchSize == batchSize &&
                    savedMultiple.Batches?.Count > 0)
                {
                    var totalBatches = savedMultiple.Batches.Count;
                    var resumeIndex = savedMultiple.NextBatchIndex;
                    var resumeText =
                        $"A previous batch run was {savedMultiple.Status?.ToLower() ?? "stopped"} at batch " +
                        $"{Math.Min(resumeIndex + 1, totalBatches)} of {totalBatches}.\n\n" +
                        "Do you want to resume from there?";

                    if (MessageBox.Show(resumeText, "Resume Batch Generation",
                            MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                    {
                        resumeStartIndex = Math.Max(0, Math.Min(resumeIndex, totalBatches));
                        resumeBatches = savedMultiple.Batches;
                    }
                    else
                    {
                        _progressStore.Clear(MultipleProgressKey);
                    }
                }

                _multipleControl = new GenerationControl();
                SetMultipleControlsRunning(true);
                PdfProgress.Visibility = Visibility.Visible;
                LblProgress.Visibility = Visibility.Visible;
                LblCurrent.Visibility = Visibility.Visible;

                LblProgress.Text = $"Loading dataset index (Batch Size: {batchSize})...";
                LblCurrent.Text = $"Import #{_currentImportId}";
                PdfProgress.Value = 0;

                if (resumeBatches == null || resumeBatches.Count == 0)
                {
                    LblProgress.Text = "Preparing batch plan...";
                    var plan = await Task.Run(() => _service.BuildBatchPlan(_currentImportId, batchSize));
                    if (plan.TotalRecords <= 0 || plan.Batches == null || plan.Batches.Count == 0)
                    {
                        StateReportExportPageSupport.ShowNoEligibleTier2Prans(
                            Window.GetWindow(this),
                            Tier2ExportMessages.NoEligiblePransForBatch(
                                Tier2ExportAudience.Central,
                                Tier2ExportReportType.NonSubscriber,
                                _currentImportId));
                        return;
                    }

                    resumeBatches = plan.Batches;
                }

                if (resumeStartIndex >= resumeBatches.Count)
                {
                    resumeStartIndex = 0;
                }

                _multipleWorkerProgress = new ParallelBatchWorkerProgressVisualizer(multipleWorkerCount);
                _multipleWorkerProgress.Initialize(LblCurrent, resumeBatches.Count, resumeStartIndex);

                _multipleState = new GenerationProgressState
                {
                    PageKey = nameof(CentralTier2NonSubscriberPage),
                    Mode = "Multiple",
                    Status = "InProgress",
                    ImportId = _currentImportId,
                    BatchSize = batchSize,
                    NextBatchIndex = resumeStartIndex,
                    Batches = resumeBatches,
                    OutputFolder = OutputFolder,
                    UpdatedAt = DateTime.Now
                };
                SaveProgress(MultipleProgressKey, _multipleState, "InProgress");

                await RunCrystalAsync(() =>
                {
                    _service.GenerateBatchPdf(
                        _currentImportId,
                        OutputFolder,
                        batchSize,
                        (percent, message) =>
                        {
                            LogInfo($"Batch generation progress callback. Percent={percent}, Message='{message}'.");
                            Dispatcher.BeginInvoke(new Action(() =>
                            {
                                PdfProgress.Value = percent;
                                LblCurrent.Text = $"Import #{_currentImportId}";
                                if (_multipleWorkerProgress != null &&
                                    _multipleWorkerProgress.TryApplyTier2LaneTotalsMessage(message))
                                    return;

                                LblProgress.Text = message;
                                _multipleWorkerProgress?.HandleProgressMessage(message);
                            }));
                        },
                        _multipleControl,
                        resumeBatches,
                        resumeStartIndex,
                        nextIndex =>
                        {
                            _multipleState.NextBatchIndex = nextIndex;
                            SaveProgress(MultipleProgressKey, _multipleState, "InProgress");
                        },
                        multipleWorkerCount);
                });

                PdfProgress.Value = 100;
                LogInfo($"Batch generation completed successfully. ImportId={_currentImportId}, BatchSize={batchSize}.");

                _progressStore.Clear(MultipleProgressKey);
                MessageBox.Show(
                    $"Batch PDF generated successfully for Import #{_currentImportId}",
                    "Completed",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (OperationCanceledException)
            {
                LblProgress.Text = "Batch generation canceled.";
                LogInfo($"Batch generation canceled. ImportId={_currentImportId}.");
            }
            catch (Exception ex)
            {
                LogError($"Batch generation failed. ImportId={_currentImportId}.{Environment.NewLine}{ex}");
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
                LogInfo("BtnGenerateMultiple_Click finally executed. Button re-enabled.");
            }
        }

        private async void BtnGenerateRange_Click(object sender, RoutedEventArgs e)
        {
            LogInfo($"BtnGenerateRange_Click triggered. CurrentImportId={_currentImportId}, From='{TxtFromRow.Text}', To='{TxtToRow.Text}'.");
            if (!int.TryParse(TxtFromRow.Text, out var fromRow) ||
                !int.TryParse(TxtToRow.Text, out var toRow) ||
                fromRow <= 0 ||
                toRow < fromRow)
            {
                LogWarning($"Range generation aborted because row inputs are invalid. From='{TxtFromRow.Text}', To='{TxtToRow.Text}'.");
                MessageBox.Show("Invalid row range.");
                return;
            }

            if (_currentImportId == 0)
            {
                LogWarning("Range generation aborted because no import batch is selected.");
                MessageBox.Show("Please select a valid import batch first.");
                return;
            }

            var rangeBatchSize = GetSelectedRangeBatchSize();
            var rangeWorkerCount = GetSelectedRangeWorkerCount();
            LogInfo($"Range export requested with batch size {rangeBatchSize}. WorkerCount={rangeWorkerCount}, ImportId={_currentImportId}, FromRow={fromRow}, ToRow={toRow}.");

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

            _rangeControl = new GenerationControl();
            SetRangeControlsRunning(true);
            PdfProgressR.Visibility = Visibility.Visible;
            LblProgressR.Visibility = Visibility.Visible;
            PdfProgressR.Value = 0;
            LblProgressR.Text = "Starting range export...";

            try
            {
                _rangeState = resumeState ?? new GenerationProgressState
                {
                    PageKey = nameof(CentralTier2NonSubscriberPage),
                    Mode = "Range",
                    Status = "InProgress",
                    ImportId = _currentImportId,
                    FromRow = fromRow,
                    ToRow = toRow,
                    BatchSize = rangeBatchSize,
                    OutputFolder = OutputFolder,
                    UpdatedAt = DateTime.Now
                };
                SaveProgress(RangeProgressKey, _rangeState, "InProgress");

                await RunCrystalAsync(() =>
                {
                    RangeBatchExportRunner.Run(
                        fromRow,
                        toRow,
                        rangeBatchSize,
                        (chunkFrom, chunkTo, chunkProgress) =>
                        {
                            LogInfo($"Calling GenerateRangeSinglePdf. ImportId={_currentImportId}, FromRow={chunkFrom}, ToRow={chunkTo}, BatchSize={rangeBatchSize}.");
                            _service.GenerateRangeSinglePdf(
                                _currentImportId,
                                chunkFrom,
                                chunkTo,
                                OutputFolder,
                                chunkProgress,
                                _rangeControl);
                        },
                        (percent, message) =>
                        {
                            LogInfo($"Range generation progress callback. Percent={percent}, Message='{message}'.");
                            Dispatcher.BeginInvoke(new Action(() =>
                            {
                                PdfProgressR.Value = percent;
                                LblProgressR.Text = message;
                            }));
                        },
                        _rangeControl);
                });

                MessageBox.Show(
                    $"Single PDF generated for rows {fromRow} to {toRow}",
                    "Completed",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                LogInfo($"Range generation completed successfully. ImportId={_currentImportId}, FromRow={fromRow}, ToRow={toRow}.");
                _progressStore.Clear(RangeProgressKey);
            }
            catch (OperationCanceledException)
            {
                LblProgressR.Text = "Range export canceled.";
                LogInfo($"Range export canceled. ImportId={_currentImportId}, FromRow={fromRow}, ToRow={toRow}.");
            }
            catch (Exception ex)
            {
                LogError($"Range generation failed. ImportId={_currentImportId}, FromRow={fromRow}, ToRow={toRow}.{Environment.NewLine}{ex}");
                MessageBox.Show(
                    "Range export failed:\n" + ex.Message,
                    "Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            finally
            {
                SetRangeControlsRunning(false);
                _rangeControl = null;
                LogInfo("BtnGenerateRange_Click finally executed. Button re-enabled.");
            }
        }

        private int GetSelectedBatchSize()
        {
            if (BatchSizeCombo.SelectedItem is ComboBoxItem item &&
                int.TryParse(item.Content?.ToString(), out var batchSize))
            {
                LogInfo($"Batch size selected from UI. BatchSize={batchSize}.");
                return batchSize;
            }

            LogInfo("Batch size selection missing or invalid. Defaulting to 3000.");
            return 3000;
        }

        private int GetSelectedMultipleWorkerCount()
        {
            if (MultipleWorkerCountCombo.SelectedItem is ComboBoxItem item &&
                int.TryParse(item.Content?.ToString(), out var workerCount) &&
                workerCount > 0)
            {
                return workerCount;
            }

            return 6;
        }

        private int GetSelectedRangeWorkerCount()
        {
            if (RangeWorkerCountCombo.SelectedItem is ComboBoxItem item &&
                int.TryParse(item.Content?.ToString(), out var workerCount) &&
                workerCount > 0)
            {
                return workerCount;
            }

            return 6;
        }

        private int GetSelectedRangeBatchSize()
        {
            if (RangeBatchSizeCombo.SelectedItem is ComboBoxItem item &&
                int.TryParse(item.Content?.ToString(), out var batchSize) &&
                batchSize > 0)
            {
                LogInfo($"Range batch size selected from UI. BatchSize={batchSize}.");
                return batchSize;
            }

            var fallback = GetSelectedBatchSize();
            LogInfo($"Range batch size selection missing or invalid. Falling back to {fallback}.");
            return fallback;
        }

        private async Task<bool> EnsureDatasetSelectedAsync()
        {
            if (_currentImportId > 0)
            {
                LogInfo($"EnsureDatasetSelectedAsync succeeded with existing import. ImportId={_currentImportId}.");
                return true;
            }

            LogInfo("EnsureDatasetSelectedAsync did not find an existing import. Opening selector.");
            var result = await SelectDatasetAsync();
            LogInfo($"EnsureDatasetSelectedAsync completed. Result={result}, CurrentImportId={_currentImportId}.");
            return result;
        }

        private async Task<bool> SelectDatasetAsync()
        {
            try
            {
                LogInfo("SelectDatasetAsync started.");
                var availableBatches = await Task.Run(() => _service.LoadEligibleDatasets());
                LogInfo($"SelectDatasetAsync loaded datasets. Count={availableBatches.Count}.");

                if (availableBatches.Count == 0)
                {
                    LogWarning("SelectDatasetAsync found no eligible datasets.");
                    MessageBox.Show("No eligible state tier 2 non-subscriber import batches found.");
                    return false;
                }

                var selector = new ApyDatasetSelectorWindow(availableBatches, tierNo: 2, category: "NON_SUBSCRIBER");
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
                    LogInfo("Dataset selection dialog was cancelled.");
                    return false;
                }

                var selected = selector.SelectedDatasets.FirstOrDefault();
                if (selected == null)
                {
                    LogWarning("Dataset selection dialog returned without a selected dataset.");
                    MessageBox.Show("No dataset selected.");
                    return false;
                }

                _currentImportId = selected.ImportId;
                Properties.Settings.Default.CurrentImportId = _currentImportId;
                Properties.Settings.Default.Save();
                LogInfo($"Dataset selected. ImportId={selected.ImportId}, Description='{selected.Description}', Timestamp={selected.TimeStamp:g}.");

                LblSelectedDataset.Text = $"{selected.Description} (Import #{selected.ImportId})";
                LblTimestamp.Text = $"Timestamp: {selected.TimeStamp:g}";
                LblTimestamp.Visibility = Visibility.Visible;

                _ = RefreshDocumentCountsAsync();
                LogInfo("SelectDatasetAsync completed successfully.");
                return true;
            }
            catch (Exception ex)
            {
                LogError($"SelectDatasetAsync failed.{Environment.NewLine}{ex}");
                throw;
            }
        }

        private async Task RefreshDatasetSummaryAsync()
        {
            LogInfo($"RefreshDatasetSummaryAsync started. CurrentImportId={_currentImportId}.");
            if (_currentImportId <= 0)
            {
                LblSelectedDataset.Text = "No dataset selected";
                LblTimestamp.Visibility = Visibility.Collapsed;
                await RefreshDocumentCountsAsync();
                LogInfo("RefreshDatasetSummaryAsync completed with no selected dataset.");
                return;
            }

            ApyDatasetItem selected = null;
            try
            {
                selected = await Task.Run(() => _service.TryGetEligibleDataset(_currentImportId));
            }
            catch (Exception ex)
            {
                LogError($"RefreshDatasetSummaryAsync failed while loading dataset metadata.{Environment.NewLine}{ex}");
            }

            if (selected != null)
            {
                LblSelectedDataset.Text = $"{selected.Description} (Import #{selected.ImportId})";
                LblTimestamp.Text = $"Timestamp: {selected.TimeStamp:g}";
                LblTimestamp.Visibility = Visibility.Visible;
                LogInfo($"RefreshDatasetSummaryAsync matched selected dataset. ImportId={selected.ImportId}, Description='{selected.Description}'.");
            }
            else
            {
                LblSelectedDataset.Text = $"Import #{_currentImportId} selected";
                LblTimestamp.Visibility = Visibility.Collapsed;
                LogWarning($"RefreshDatasetSummaryAsync could not find metadata for ImportId={_currentImportId}.");
            }

            await RefreshDocumentCountsAsync();
            LogInfo("RefreshDatasetSummaryAsync completed.");
        }

        private Task RefreshDocumentCountsAsync()
        {
            return Task.Run(() =>
            {
                LogInfo($"RefreshDocumentCountsAsync started. ImportId={_currentImportId}.");
                (int T1, int T2, int T3, int T4, int Total) counts;

                try
                {
                    counts = _service.GetSubscriberDocumentCounts(_currentImportId);
                    LogInfo($"Document counts loaded. T1={counts.T1}, T2={counts.T2}, T3={counts.T3}, T4={counts.T4}, Total={counts.Total}.");
                }
                catch (Exception ex)
                {
                    LogError($"RefreshDocumentCountsAsync failed while loading counts.{Environment.NewLine}{ex}");
                    counts = (0, 0, 0, 0, 0);
                }

                Dispatcher.Invoke(() =>
                {
                    LblTier1Count.Text = counts.T1.ToString();
                    LblTier2Count.Text = counts.T2.ToString();
                    LblTier3Count.Text = counts.T3.ToString();
                    LblTier4Count.Text = counts.T4.ToString();
                    LblTotalCount.Text = counts.Total.ToString();
                });
                LogInfo("RefreshDocumentCountsAsync UI update completed.");
            });
        }
        private void SetMultipleControlsRunning(bool isRunning)
        {
            var hasDataset = _currentImportId > 0;

            BtnSelectDataset.IsEnabled = !isRunning;
            BtnGenerateMultiple.IsEnabled = !isRunning && hasDataset;
            BatchSizeCombo.IsEnabled = !isRunning && hasDataset;
            MultipleWorkerCountCombo.IsEnabled = !isRunning && hasDataset;
            BtnPauseMultiple.IsEnabled = isRunning;
            BtnCancelMultiple.IsEnabled = isRunning;
            if (!isRunning)
                BtnPauseMultiple.Content = "Pause";
        }

        private void SetSingleControlsRunning(bool isRunning)
        {
            BtnGenerateSingle.IsEnabled = !isRunning;
            BtnPauseSingle.IsEnabled = isRunning;
            BtnCancelSingle.IsEnabled = isRunning;
            if (!isRunning)
                BtnPauseSingle.Content = "Pause";
        }

        private void SetRangeControlsRunning(bool isRunning)
        {
            BtnGenerateRange.IsEnabled = !isRunning;
            BtnPauseRange.IsEnabled = isRunning;
            BtnCancelRange.IsEnabled = isRunning;
            BtnSelectDatasetRange.IsEnabled = !isRunning;
            RangeBatchSizeCombo.IsEnabled = !isRunning;
            RangeWorkerCountCombo.IsEnabled = !isRunning;
            if (!isRunning)
                BtnPauseRange.Content = "Pause";
        }

        private void SaveProgress(string key, GenerationProgressState state, string status)
        {
            if (state == null)
                return;

            state.Status = status;
            state.UpdatedAt = DateTime.Now;
            _progressStore.Save(key, state);
        }

        private void LogInfo(string message)
        {
            LogHelper.LogInfoToFile(LogFileName, nameof(CentralTier2NonSubscriberPage), message);
        }

        private void LogWarning(string message)
        {
            LogHelper.LogWarningToFile(LogFileName, nameof(CentralTier2NonSubscriberPage), message);
        }

        private void LogError(string message)
        {
            LogHelper.LogErrorToFile(LogFileName, nameof(CentralTier2NonSubscriberPage), message);
        }
    }
}










