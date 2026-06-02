using NSDL_Protean_DNF.Infrastructure;
using NSDL_Protean_DNF.Models;
using NSDL_Protean_DNF.Services;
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
    public partial class StateTier1SchemeSubscriberPage : Page
    {
        private const string LogFileName = "StateTier1SchemeSubscriberPage.txt";
        private static readonly string OutputFolder = OutputFolderHelper.StateTier1SchemePath;
        private readonly StateTier1SchemeCrystalService _service = new StateTier1SchemeCrystalService();
        private readonly StateImportCountsService _countsService = new StateImportCountsService();

        private long _currentImportId;
        private readonly GenerationProgressStore _progressStore = new GenerationProgressStore();
        private GenerationControl _multipleControl;
        private GenerationControl _singleControl;
        private GenerationControl _rangeControl;
        private GenerationProgressState _multipleState;
        private GenerationProgressState _singleState;
        private GenerationProgressState _rangeState;
        private ParallelBatchWorkerProgressVisualizer _multipleWorkerProgress;
        private (long ImportId, int? BatchSize)? _multipleResumeAcknowledgedFromLoad;

        private const string MultipleProgressKey = nameof(StateTier1SchemeSubscriberPage) + ".Multiple";
        private const string SingleProgressKey = nameof(StateTier1SchemeSubscriberPage) + ".Single";
        private const string RangeProgressKey = nameof(StateTier1SchemeSubscriberPage) + ".Range";

        public StateTier1SchemeSubscriberPage()
        {
            InitializeComponent();
            InitializeSelector();

            _currentImportId = 0;
            Loaded += StateTier1SchemeSubscriberPage_Loaded;
            LogInfo($"Page initialized. CurrentImportId={_currentImportId}.");
        }

        private void InitializeSelector()
        {
            if (ModeTabs == null)
                return;

            ModeTabs.SelectedIndex = 0;
            UpdateSelectorButtons(0);
            SetMultipleControlsRunning(false);
            SetSingleControlsRunning(false);
            SetRangeControlsRunning(false);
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
                return;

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
                return;

            var bg = (Brush)FindResource(isActive ? "AccentSoftBrush" : "CardBrush");
            var border = (Brush)FindResource(isActive ? "AccentBrush" : "BorderStrongBrush");
            var fg = (Brush)FindResource("TextPrimaryBrush");

            button.Background = bg;
            button.BorderBrush = border;
            button.Foreground = fg;
        }

        private async void StateTier1SchemeSubscriberPage_Loaded(object sender, RoutedEventArgs e)
        {
            LogInfo("Page Loaded event triggered.");
            await RefreshDatasetSummaryAsync();
            RestorePersistedMultipleProgressBanner();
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
                    LblMessage.Text = $"PRAN {pran} not found in any eligible state tier 1 scheme batch.";
                    return;
                }

                if (_currentImportId != 0 && foundImportId != _currentImportId)
                {
                    var msg =
                        $"PRAN {pran} was found in Import #{foundImportId}, " +
                        $"but your current batch is #{_currentImportId}.\n\n" +
                        "Do you want to switch to that batch and generate the PDF?";

                    if (MessageBox.Show(
                            msg,
                            "PRAN Found in Different Batch",
                            MessageBoxButton.YesNo,
                            MessageBoxImage.Question) != MessageBoxResult.Yes)
                    {
                        LogInfo($"User declined import switch for PRAN {pran}. CurrentImportId={_currentImportId}, FoundImportId={foundImportId}.");
                        return;
                    }
                }

                _currentImportId = foundImportId;
                Properties.Settings.Default.CurrentImportId = _currentImportId;
                Properties.Settings.Default.Save();
                LogInfo($"Current import updated for single generation. ImportId={_currentImportId}, Pran={pran}.");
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
                    PageKey = nameof(StateTier1SchemeSubscriberPage),
                    Mode = "Single",
                    Status = "InProgress",
                    ImportId = _currentImportId,
                    Pran = pran,
                    OutputFolder = OutputFolder,
                    UpdatedAt = DateTime.Now
                };

                var preferredOutput = resumeState?.OutputFolder ?? OutputFolder;
                var success = await TryRunWithFolderFallbackAsync(
                    preferredOutput,
                    "generate state T1 scheme PDFs",
                    outputFolder => RunCrystalAsync(() =>
                    {
                        _singleState.OutputFolder = outputFolder;
                        SaveProgress(SingleProgressKey, _singleState, "InProgress");
                        UpdateSingleProgress("Connecting to database...", 30);
                        Task.Delay(150).Wait();

                        _singleControl.WaitIfPaused();
                        _singleControl.ThrowIfCanceled();

                        UpdateSingleProgress("Loading dataset and generating PDF...", 70);
                        LogInfo($"Calling GenerateSinglePranPdf. ImportId={_currentImportId}, Pran={pran}, OutputFolder='{outputFolder}'.");
                        _service.GenerateSinglePranPdf(pran, _currentImportId, outputFolder, _singleControl);

                        UpdateSingleProgress("Finalizing...", 90);
                        Task.Delay(150).Wait();
                    }));

                if (!success)
                {
                    UpdateSingleProgress("Cancelled", 0);
                    return;
                }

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
                LogHelper.LogCrystalRuntimeInfo("State Tier1 Scheme Single");
                LogHelper.LogError("State Tier1 Scheme Single", ex);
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
            var runImportId = 0L;
            try
            {
                if (_currentImportId <= 0)
                {
                    LogWarning("Batch generation aborted because no dataset is selected.");
                    MessageBox.Show("Please select a dataset before starting batch generation.");
                    return;
                }

                runImportId = _currentImportId;
                var batchSize = GetSelectedBatchSize();
                var multipleWorkerCount = GetSelectedMultipleWorkerCount();
                LogInfo($"Batch generation starting. ImportId={runImportId}, BatchSize={batchSize}.");

                var resumeStartIndex = 0;
                List<BatchRange> resumeBatches = null;
                GenerationProgressState resumeState = null;
                GenerationProgressState savedProgressSnapshot = null;
                if (_progressStore.TryLoad(MultipleProgressKey, out var savedMultiple) &&
                    savedMultiple.ImportId == runImportId &&
                    savedMultiple.BatchSize == batchSize &&
                    savedMultiple.Batches?.Count > 0)
                {
                    savedProgressSnapshot = savedMultiple;
                    var totalBatches = savedMultiple.Batches.Count;
                    var resumeIndex = ResolveResumeStartIndex(savedMultiple, totalBatches, runImportId);
                    var resumeText =
                        $"A previous batch run was {savedMultiple.Status?.ToLower() ?? "stopped"} at batch " +
                        $"{Math.Min(resumeIndex + 1, totalBatches)} of {totalBatches}.\n\n" +
                        "Do you want to resume from there?";

                    var acknowledgedFromLoad = _multipleResumeAcknowledgedFromLoad.HasValue &&
                        _multipleResumeAcknowledgedFromLoad.Value.ImportId == runImportId &&
                        Nullable.Equals(_multipleResumeAcknowledgedFromLoad.Value.BatchSize, batchSize);
                    if (acknowledgedFromLoad)
                        _multipleResumeAcknowledgedFromLoad = null;

                    var ownerWindow = Window.GetWindow(this);
                    var resumeConfirmed = acknowledgedFromLoad ||
                        (ownerWindow != null
                            ? MessageBox.Show(ownerWindow, resumeText, "Resume Batch Generation",
                                MessageBoxButton.YesNo, MessageBoxImage.Question)
                            : MessageBox.Show(resumeText, "Resume Batch Generation",
                                MessageBoxButton.YesNo, MessageBoxImage.Question)) == MessageBoxResult.Yes;

                    if (resumeConfirmed)
                    {
                        resumeStartIndex = Math.Max(0, Math.Min(resumeIndex, totalBatches));
                        resumeBatches = savedMultiple.Batches;
                        resumeState = savedMultiple;
                    }
                    else
                    {
                        _progressStore.Clear(MultipleProgressKey);
                        resumeStartIndex = 0;

                        var reuseSavedPlan = savedMultiple.Batches != null && savedMultiple.Batches.Count > 0 &&
                                             (savedMultiple.BatchSize == null || savedMultiple.BatchSize == batchSize);
                        if (reuseSavedPlan)
                            resumeBatches = savedMultiple.Batches;

                        resumeState = null;
                    }
                }

                _multipleControl = new GenerationControl();
                SetMultipleControlsRunning(true);
                SetMultipleSessionLock(true);
                PdfProgress.Visibility = Visibility.Visible;
                LblProgress.Visibility = Visibility.Visible;
                LblCurrent.Visibility = Visibility.Visible;

                LblProgress.Text = $"Loading dataset index (Batch Size: {batchSize})...";
                LblCurrent.Text = $"Import #{runImportId}";
                PdfProgress.Value = 0;

                BatchPlan builtPlan = null;
                if (resumeBatches == null || resumeBatches.Count == 0)
                {
                    LblProgress.Text = "Preparing batch plan...";
                    builtPlan = await Task.Run(() => _service.BuildBatchPlan(runImportId, batchSize));
                    resumeBatches = builtPlan.Batches;
                }

                if (resumeStartIndex >= resumeBatches.Count)
                {
                    resumeStartIndex = 0;
                }

                _multipleWorkerProgress = new ParallelBatchWorkerProgressVisualizer(multipleWorkerCount);
                _multipleWorkerProgress.Initialize(LblCurrent, resumeBatches.Count, resumeStartIndex);

                _multipleState = resumeState ?? new GenerationProgressState
                {
                    PageKey = nameof(StateTier1SchemeSubscriberPage),
                    Mode = "Multiple",
                    Status = "InProgress",
                    ImportId = runImportId,
                    BatchSize = batchSize,
                    NextBatchIndex = resumeStartIndex,
                    Batches = resumeBatches,
                    OutputFolder = OutputFolder,
                    UpdatedAt = DateTime.Now
                };
                if (builtPlan != null)
                    _multipleState.TotalEligibleRecords = builtPlan.TotalRecords;
                else if (_multipleState.TotalEligibleRecords <= 0 &&
                         savedProgressSnapshot != null &&
                         savedProgressSnapshot.TotalEligibleRecords > 0)
                    _multipleState.TotalEligibleRecords = savedProgressSnapshot.TotalEligibleRecords;

                var preferredOutput = resumeState?.OutputFolder ?? OutputFolder;
                var success = await TryRunWithFolderFallbackAsync(
                    preferredOutput,
                    "generate state T1 scheme PDFs",
                    outputFolder => RunCrystalAsync(() =>
                    {
                        _multipleState.OutputFolder = outputFolder;
                        SaveProgress(MultipleProgressKey, _multipleState, "InProgress");
                        _multipleControl.WaitIfPaused();
                        _multipleControl.ThrowIfCanceled();

                        _service.GenerateBatchPdf(
                            runImportId,
                            outputFolder,
                            batchSize,
                            (percent, message) =>
                            {
                                LogInfo($"Batch generation progress callback. Percent={percent}, Message='{message}'.");
                                Dispatcher.BeginInvoke(new Action(() =>
                                {
                                    PdfProgress.Value = percent;
                                    LblProgress.Text = message;
                                    LblCurrent.Text = $"Import #{runImportId}";
                                    _multipleWorkerProgress?.HandleProgressMessage(message);
                                }));
                            },
                            _multipleControl,
                            resumeBatches,
                            resumeState == null ? 0 : resumeStartIndex,
                            nextIndex =>
                            {
                                _multipleState.NextBatchIndex = nextIndex;
                                SaveProgress(MultipleProgressKey, _multipleState, "InProgress");
                            },
                            multipleWorkerCount,
                            maxCrystalPdfExporters: 0,
                            precomputedEligibleTotalRecords: _multipleState.TotalEligibleRecords);
                    }));

                if (!success)
                    return;

                PdfProgress.Value = 100;
                LogInfo($"Batch generation completed successfully. ImportId={runImportId}, BatchSize={batchSize}.");

                _progressStore.Clear(MultipleProgressKey);
                MessageBox.Show(
                    $"Batch PDF generated successfully for Import #{runImportId}",
                    "Completed",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (OperationCanceledException)
            {
                LblProgress.Text = "Batch generation canceled.";
                LogInfo($"Batch generation canceled. ImportId={runImportId}.");
            }
            catch (Exception ex)
            {
                var baseEx = ex.GetBaseException();
                var summary = baseEx.Message;
                var checkpointHint = LogHelper.BuildLastCheckpointUserHint();
                LogError($"Batch generation failed. ImportId={(runImportId > 0 ? runImportId : _currentImportId)}.{Environment.NewLine}{ex}");

                void ShowBatchFailureOnUi()
                {
                    PdfProgress.Visibility = Visibility.Visible;
                    LblProgress.Visibility = Visibility.Visible;
                    LblCurrent.Visibility = Visibility.Visible;
                    LblCurrent.Text = $"Import #{(runImportId > 0 ? runImportId : _currentImportId)}";
                    LblProgress.Text = $"Batch export failed: {summary}";
                }

                if (Dispatcher.CheckAccess())
                    ShowBatchFailureOnUi();
                else
                    Dispatcher.Invoke(ShowBatchFailureOnUi);

                var owner = Window.GetWindow(this);
                var body = "Batch generation failed:\n\n" + summary;
                if (!string.IsNullOrWhiteSpace(checkpointHint))
                    body += "\n\n" + checkpointHint;

                if (owner != null)
                    MessageBox.Show(owner, body, "Batch export error", MessageBoxButton.OK, MessageBoxImage.Error);
                else
                    MessageBox.Show(body, "Batch export error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                SetMultipleControlsRunning(false);
                SetMultipleSessionLock(false);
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
                    PageKey = nameof(StateTier1SchemeSubscriberPage),
                    Mode = "Range",
                    Status = "InProgress",
                    ImportId = _currentImportId,
                    FromRow = fromRow,
                    ToRow = toRow,
                    BatchSize = rangeBatchSize,
                    OutputFolder = OutputFolder,
                    UpdatedAt = DateTime.Now
                };

                var preferredOutput = resumeState?.OutputFolder ?? OutputFolder;
                var success = await TryRunWithFolderFallbackAsync(
                    preferredOutput,
                    "generate state T1 scheme PDFs",
                    outputFolder => RunCrystalAsync(() =>
                    {
                        _rangeState.OutputFolder = outputFolder;
                        SaveProgress(RangeProgressKey, _rangeState, "InProgress");
                        _rangeControl.WaitIfPaused();
                        _rangeControl.ThrowIfCanceled();

                        RangeBatchExportRunner.Run(
                            fromRow,
                            toRow,
                            rangeBatchSize,
                            (chunkFrom, chunkTo, chunkProgress) =>
                            {
                                LogInfo($"Calling GenerateRangeSinglePdf. ImportId={_currentImportId}, FromRow={chunkFrom}, ToRow={chunkTo}, BatchSize={rangeBatchSize}, OutputFolder='{outputFolder}'.");
                                _service.GenerateRangeSinglePdf(
                                    _currentImportId,
                                    chunkFrom,
                                    chunkTo,
                                    outputFolder,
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
                    }));

                if (!success)
                    return;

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

            return Math.Max(1, Math.Min(32, Environment.ProcessorCount));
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
                    MessageBox.Show("No eligible state tier 1 scheme import batches found.");
                    return false;
                }

                var selector = new ApyDatasetSelectorWindow(availableBatches, tierNo: 1, category: "SCHEME");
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

                if (selector.SelectedDatasets.Count != 1)
                {
                    LogWarning($"Dataset selection dialog returned {selector.SelectedDatasets.Count} selections. Expected exactly one.");
                    MessageBox.Show("Please select exactly one dataset.");
                    return false;
                }
                var selected = selector.SelectedDatasets[0];

                _currentImportId = selected.ImportId;
                Properties.Settings.Default.CurrentImportId = _currentImportId;
                Properties.Settings.Default.Save();
                LogInfo($"Dataset selected. ImportId={selected.ImportId}, Description='{selected.Description}', Timestamp={selected.TimeStamp:g}.");

                LblSelectedDataset.Text = $"{selected.Description} (Import #{selected.ImportId})";
                LblTimestamp.Text = $"Timestamp: {selected.TimeStamp:g}";
                LblTimestamp.Visibility = Visibility.Visible;

                _ = RefreshDocumentCountsAsync();
                UpdateDatasetSelectionUiState();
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
                UpdateDatasetSelectionUiState();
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
            UpdateDatasetSelectionUiState();
            LogInfo("RefreshDatasetSummaryAsync completed.");
        }

        private Task RefreshDocumentCountsAsync()
        {
            return Task.Run(() =>
            {
                LogInfo($"RefreshDocumentCountsAsync started. ImportId={_currentImportId}.");
                StateImportCountsService.Counts counts;

                try
                {
                    counts = _countsService.GetCounts(_currentImportId);
                    var cat = counts.ForCategory(StateImportCountsService.Category.Scheme);
                    LogInfo(
                        $"Document counts loaded (SP). T1Sub={counts.T1Subscriber}, T1NonSub={counts.T1NonSubscriber}, T1Scheme={counts.T1Scheme}, " +
                        $"T2Sub={counts.T2Subscriber}, T2NonSub={counts.T2NonSubscriber}, T2Scheme={counts.T2Scheme}, " +
                        $"Tier1Display={cat.Tier1Display}, Tier2Display={cat.Tier2Display}, Total={cat.TotalDisplay}.");
                }
                catch (Exception ex)
                {
                    LogError($"RefreshDocumentCountsAsync failed while loading counts.{Environment.NewLine}{ex}");
                    counts = new StateImportCountsService.Counts(0, 0, 0, 0, 0, 0);
                }

                Dispatcher.Invoke(() =>
                {
                    // Tier 3/4 are not part of the state selector procs; keep them 0 for now.
                    var cat = counts.ForCategory(StateImportCountsService.Category.Scheme);
                    LblTier1Count.Text = cat.Tier1Display.ToString();
                    LblTier2Count.Text = cat.Tier2Display.ToString();
                    LblTier3Count.Text = "0";
                    LblTier4Count.Text = "0";
                    LblTotalCount.Text = cat.TotalDisplay.ToString();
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

        private void SetMultipleSessionLock(bool isRunning)
        {
            if (isRunning)
            {
                BtnGenerateSingle.IsEnabled = false;
                BtnGenerateRange.IsEnabled = false;
                BtnSelectDatasetRange.IsEnabled = false;
                RangeBatchSizeCombo.IsEnabled = false;
                RangeWorkerCountCombo.IsEnabled = false;
                return;
            }

            if (_singleControl == null)
                BtnGenerateSingle.IsEnabled = true;

            if (_rangeControl == null)
            {
                BtnGenerateRange.IsEnabled = true;
                BtnSelectDatasetRange.IsEnabled = true;
                RangeBatchSizeCombo.IsEnabled = true;
                RangeWorkerCountCombo.IsEnabled = true;
            }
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

        private void UpdateDatasetSelectionUiState()
        {
            if (_multipleControl != null)
                return;

            SetMultipleControlsRunning(false);
        }

        private void HideMultipleProgressBanner()
        {
            PdfProgress.Visibility = Visibility.Collapsed;
            LblProgress.Visibility = Visibility.Collapsed;
            LblCurrent.Visibility = Visibility.Collapsed;
            PdfProgress.Value = 0;
            LblProgress.Text = string.Empty;
            LblCurrent.Text = string.Empty;
        }

        private void RestorePersistedMultipleProgressBanner()
        {
            _multipleResumeAcknowledgedFromLoad = null;

            if (_multipleControl != null)
                return;

            if (!_progressStore.TryLoad(MultipleProgressKey, out var savedMultiple) ||
                savedMultiple == null ||
                !string.Equals(savedMultiple.Mode, "Multiple", StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(savedMultiple.Status, "InProgress", StringComparison.OrdinalIgnoreCase) ||
                savedMultiple.Batches == null ||
                savedMultiple.Batches.Count == 0)
            {
                return;
            }

            var totalBatches = savedMultiple.Batches.Count;
            var resumeIndex = ResolveResumeStartIndex(savedMultiple, totalBatches, savedMultiple.ImportId);
            var nextBatch = Math.Min(Math.Max(1, savedMultiple.NextBatchIndex + 1), totalBatches);
            var percent = (int)Math.Round(((nextBatch - 1) * 100.0) / Math.Max(1, totalBatches));

            var resumeText =
                $"A previous batch run was {savedMultiple.Status?.ToLower() ?? "stopped"} at batch " +
                $"{Math.Min(resumeIndex + 1, totalBatches)} of {totalBatches} for Import #{savedMultiple.ImportId}.\n\n" +
                "Do you want to resume from there when you run batch generation?";

            var owner = Window.GetWindow(this);
            var result = owner != null
                ? MessageBox.Show(owner, resumeText, "Resume Batch Generation",
                    MessageBoxButton.YesNo, MessageBoxImage.Question)
                : MessageBox.Show(resumeText, "Resume Batch Generation",
                    MessageBoxButton.YesNo, MessageBoxImage.Question);

            if (result != MessageBoxResult.Yes)
            {
                _progressStore.Clear(MultipleProgressKey);
                HideMultipleProgressBanner();
                LogInfo(
                    $"User declined persisted multiple-progress resume on load. Cleared store. ImportId={savedMultiple.ImportId}, " +
                    $"NextBatch={nextBatch}, TotalBatches={totalBatches}.");
                return;
            }

            _multipleResumeAcknowledgedFromLoad = (savedMultiple.ImportId, savedMultiple.BatchSize);

            PdfProgress.Visibility = Visibility.Visible;
            LblProgress.Visibility = Visibility.Visible;
            LblCurrent.Visibility = Visibility.Visible;
            PdfProgress.Value = Math.Max(0, Math.Min(99, percent));
            LblCurrent.Text = $"Import #{savedMultiple.ImportId}";
            LblProgress.Text = $"Last run was in progress at batch {nextBatch}/{totalBatches}. Click Generate Multiple to resume.";

            LogInfo(
                $"Restored persisted multiple-progress banner. ImportId={savedMultiple.ImportId}, " +
                $"NextBatch={nextBatch}, TotalBatches={totalBatches}.");
        }

        private void SaveProgress(string key, GenerationProgressState state, string status)
        {
            if (state == null)
                return;

            state.Status = status;
            state.UpdatedAt = DateTime.Now;
            _progressStore.Save(key, state);
        }

        private static int ResolveResumeStartIndex(GenerationProgressState state, int totalBatches, long importId)
        {
            if (state == null)
                return 0;

            _ = importId;
            return Math.Max(0, Math.Min(state.NextBatchIndex, Math.Max(0, totalBatches)));
        }

        private async Task<bool> TryRunWithFolderFallbackAsync(
            string preferredPath,
            string purpose,
            Func<string, Task> work)
        {
            LogInfo($"Resolving output folder. PreferredPath='{preferredPath}', Purpose='{purpose}'.");
            if (!OutputFolderHelper.TryResolveWritableFolder(preferredPath, purpose, out var outputFolder))
            {
                LogWarning($"Output folder resolution failed for preferred path '{preferredPath}'.");
                return false;
            }

            try
            {
                LogInfo($"Using output folder '{outputFolder}'.");
                await work(outputFolder);
                LogInfo($"Work completed successfully in output folder '{outputFolder}'.");
                return true;
            }
            catch (Exception ex) when (OutputFolderHelper.IsAccessDeniedException(ex))
            {
                LogWarning($"Access denied while using '{outputFolder}'. Attempting fallback folder. Error={ex.Message}");
                if (!OutputFolderHelper.TryPickAlternateFolder(outputFolder, purpose, out var fallbackFolder))
                {
                    LogWarning($"Fallback folder selection failed or was cancelled for purpose '{purpose}'.");
                    return false;
                }

                LogInfo($"Using fallback folder '{fallbackFolder}'.");
                await work(fallbackFolder);
                return true;
            }
        }

        private void LogInfo(string message)
        {
            LogHelper.LogInfoToFile(LogFileName, nameof(StateTier1SchemeSubscriberPage), message);
        }

        private void LogWarning(string message)
        {
            LogHelper.LogWarningToFile(LogFileName, nameof(StateTier1SchemeSubscriberPage), message);
        }

        private void LogError(string message)
        {
            LogHelper.LogErrorToFile(LogFileName, nameof(StateTier1SchemeSubscriberPage), message);
        }
    }
}

