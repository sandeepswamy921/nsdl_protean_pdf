using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using NSDL_Protean_DNF.Infrastructure;
using PdfSharp.Pdf;
using PdfSharp.Pdf.Content;
using PdfSharp.Pdf.Content.Objects;
using PdfSharp.Pdf.IO;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using WinForms = System.Windows.Forms;

namespace NSDL_Protean_DNF
{
    public partial class ImpressionFileBreakerWindow : Window
    {
        private const string LogTag = "File Breaker";
        private const int MaxPageColumns = 100;
        private sealed class FileBreakingFlowException : Exception
        {
            public MessageBoxImage Image { get; }

            public FileBreakingFlowException(string message, MessageBoxImage image)
                : base(message)
            {
                Image = image;
            }
        }

        /// <summary>
        /// Parallel source PDF workers (each opens its own document).
        /// Optional override: <c>NSDL_FILEBREAKER_MAX_PARALLEL</c> (1–96). Default scales with CPU (8–48).
        /// </summary>
        private static int SourceFileParallelism
        {
            get
            {
                var computed = Math.Min(48, Math.Max(8, Environment.ProcessorCount * 2));
                try
                {
                    var s = Environment.GetEnvironmentVariable("NSDL_FILEBREAKER_MAX_PARALLEL");
                    if (!string.IsNullOrWhiteSpace(s) &&
                        int.TryParse(s.Trim(), out var v) &&
                        v >= 1)
                        return Math.Min(96, v);
                }
                catch
                {
                    // ignored
                }

                return Math.Max(1, computed);
            }
        }

        /// <summary>Range chunk size for partitioned parallel file work (batch-style scheduling).</summary>
        private static int FileBreakingIndexChunkSize =>
            Math.Max(16, Math.Min(512, SourceFileParallelism * 16));
        private static readonly Regex PranRegex = new Regex(@"\b\d{12}\b", RegexOptions.Compiled);
        private static readonly Regex PranLabelRegex = new Regex(
            @"\bPRAN\b[^0-9]{0,120}((?:\d[\s\-/]{0,2}){12})",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex PranGroupedRegex = new Regex(@"(?:\d[\s\-/]{0,2}){12}", RegexOptions.Compiled);
        private static readonly Regex SplitInputFileRegex = new Regex(
            @"^(?<batch>.+)_(?<pran>\d{12})_(?<pages>\d+)P$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex SequenceNumberRegex = new Regex(
            @"\b(?:PKG|PACKAGE|PACKET|ROW|SEQ|SERIAL|SR\.?\s*NO\.?)\b[^0-9]{0,40}(?<num>\d{1,9})",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex PackageNumberNearLabelRegex = new Regex(
            @"\b(?:PKG|PACKAGE|PACKET)\s*(?:NO|NUMBER|#|:|-)?\s*(?<num>\d{1,9})\b",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private string _selectedFolder;
        private string _lastReportPath;
        private static readonly object QpdfResolveSync = new object();
        private static bool _qpdfResolved;
        private static string _qpdfPath;

        public ImpressionFileBreakerWindow()
        {
            InitializeComponent();
            BtnCheckSummary.IsEnabled = false;
            TxtFileCount.Text = "0";
            TxtTotalFileCount.Text = "0";
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void Browse_Click(object sender, RoutedEventArgs e)
        {
            using var dialog = new WinForms.FolderBrowserDialog
            {
                Description = "Select the folder with generated PDFs"
            };

            if (dialog.ShowDialog() != WinForms.DialogResult.OK ||
                string.IsNullOrWhiteSpace(dialog.SelectedPath))
            {
                return;
            }

            if (!Directory.Exists(dialog.SelectedPath))
            {
                MessageBox.Show(
                    "Please select a valid folder.",
                    "File Breaking",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            TxtPath.Text = dialog.SelectedPath;
            LoadFolderMetadata(dialog.SelectedPath);
        }

        private void BrowseExcel_Click(object sender, RoutedEventArgs e)
        {
            using var dialog = new WinForms.OpenFileDialog
            {
                Filter = "Excel Workbook (*.xlsx)|*.xlsx|All files (*.*)|*.*",
                Title = "Select Impression Excel",
                CheckFileExists = true,
                Multiselect = false
            };

            var currentPath = TxtExcelPath.Text?.Trim();
            if (!string.IsNullOrWhiteSpace(currentPath))
            {
                try
                {
                    var currentFolder = Path.GetDirectoryName(currentPath);
                    if (!string.IsNullOrWhiteSpace(currentFolder) && Directory.Exists(currentFolder))
                        dialog.InitialDirectory = currentFolder;
                }
                catch
                {
                    // ignore invalid initial path
                }
            }

            if (dialog.ShowDialog() != WinForms.DialogResult.OK ||
                string.IsNullOrWhiteSpace(dialog.FileName))
            {
                return;
            }

            if (!File.Exists(dialog.FileName))
            {
                MessageBox.Show(
                    "Please select a valid Excel file.",
                    "File Breaking",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            TxtExcelPath.Text = dialog.FileName;
            _lastReportPath = null;
        }

        private async void BuildImpression_Click(object sender, RoutedEventArgs e)
        {
            await RunImpressionOnlyAsync();
        }

        private async void FileBreaking_Click(object sender, RoutedEventArgs e)
        {
            await RunFileBreakingOnlyAsync();
        }

        private async void CombineImpression_Click(object sender, RoutedEventArgs e)
        {
            await RunCombineImpressionExcelAsync();
        }

        private async Task RunCombineImpressionExcelAsync()
        {
            try
            {
                var folder = TxtPath.Text?.Trim();
                if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
                {
                    MessageBox.Show(
                        "Please select a valid main folder.",
                        "Combine Impression Excel",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }

                var impressionFiles = ImpressionReportGenerator.FindImpressionExcelInSubfolders(folder);
                if (impressionFiles.Count == 0)
                {
                    MessageBox.Show(
                        "No Impression Excel files were found in subfolders.\n\n" +
                        "Expected files named like Impression_*.xlsx inside subfolders of the selected path.",
                        "Combine Impression Excel",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                    return;
                }

                var outputPath = Path.Combine(
                    folder,
                    $"Impression_Combined_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx");

                SetControlsEnabled(false);
                BtnCheckSummary.IsEnabled = false;
                ShowRunProgress(0, $"Combining 0/{impressionFiles.Count} impression workbooks...");
                TxtTotalFileCount.Text = impressionFiles.Count.ToString();
                TxtFileCount.Text = "0";
                TxtRunningFile.Text = string.Empty;

                var combinedPath = await Task.Run(() =>
                    ImpressionReportGenerator.CombineImpressionWorkbooks(
                        impressionFiles,
                        outputPath,
                        (index, total, fileName) =>
                        {
                            var percent = total <= 0
                                ? 0
                                : (int)Math.Round((index * 100.0) / total);
                            Dispatcher.BeginInvoke(new Action(() =>
                            {
                                SetRunProgress(percent, $"Combining {index + 1}/{total}: {fileName}");
                                TxtFileCount.Text = (index + 1).ToString();
                                TxtRunningFile.Text = fileName ?? string.Empty;
                            }));
                        }));

                if (string.IsNullOrWhiteSpace(combinedPath) || !File.Exists(combinedPath))
                {
                    MessageBox.Show(
                        "No impression rows could be loaded from the selected subfolder workbooks.",
                        "Combine Impression Excel",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }

                TxtExcelPath.Text = combinedPath;
                _lastReportPath = null;
                SetRunProgress(100, "Combined Impression Excel completed.");

                MessageBox.Show(
                    $"Combined Impression Excel completed.\n\nSource workbooks: {impressionFiles.Count}\n\nOutput:\n{combinedPath}",
                    "Combine Impression Excel",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                LogHelper.LogError(LogTag, ex);
                MessageBox.Show(
                    "Combine Impression Excel stopped because of an unexpected error. Please check the logs for details.\n\n" +
                    ex.GetBaseException().Message,
                    "Combine Impression Excel",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            finally
            {
                try
                {
                    SetControlsEnabled(true);
                    BtnCheckSummary.IsEnabled = !string.IsNullOrWhiteSpace(_lastReportPath);
                    TxtRunningFile.Text = string.Empty;
                    HideRunProgress();
                }
                catch
                {
                    // UI may already be closing.
                }
            }
        }

        private async Task RunImpressionOnlyAsync()
        {
            try
            {
                var folder = TxtPath.Text?.Trim();
                if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
                {
                    MessageBox.Show(
                        "Please select a valid folder.",
                        "Impression",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }

                var allTopLevelPdfs = Directory
                    .EnumerateFiles(folder, "*.pdf", SearchOption.TopDirectoryOnly)
                    .Where(path => !IsGeneratedFileBreakerPdf(path))
                    .ToList();
                if (allTopLevelPdfs.Count == 0)
                {
                    MessageBox.Show(
                        "No PDF files were found in the selected folder.",
                        "Impression",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                    return;
                }

                SetControlsEnabled(false);
                BtnCheckSummary.IsEnabled = false;
                ShowRunProgress(0, "Preparing Impression Excel...");
                TxtFileCount.Text = "0";
                TxtRunningFile.Text = string.Empty;
                TxtTotalFileCount.Text = allTopLevelPdfs.Count.ToString();

                var customDescription = TxtDescription.Text?.Trim();
                var orderedFiles = OrderSourceBatchFiles(allTopLevelPdfs, null);
                var generatedImpressionPath = await Task.Run(() =>
                    TryWriteImpressionExcel(
                        folder,
                        orderedFiles,
                        customDescription,
                        ReportImpressionBuildProgress));

                if (string.IsNullOrWhiteSpace(generatedImpressionPath) || !File.Exists(generatedImpressionPath))
                {
                    MessageBox.Show(
                        "No Impression rows could be generated. Please check the source PDFs.",
                        "Impression",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }

                TxtExcelPath.Text = generatedImpressionPath;
                _lastReportPath = null;
                TxtRunningFile.Text = string.Empty;
                TxtFileCount.Text = orderedFiles.Count.ToString();
                SetRunProgress(100, "Impression Excel completed.");

                MessageBox.Show(
                    $"Impression Excel completed.\n\nSource PDFs: {orderedFiles.Count}\n\nImpression Excel:\n{generatedImpressionPath}",
                    "Impression",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                LogHelper.LogError(LogTag, ex);
                MessageBox.Show(
                    "Impression generation stopped because of an unexpected error. Please check the logs for details.\n\n" +
                    ex.GetBaseException().Message,
                    "Impression",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            finally
            {
                try
                {
                    SetControlsEnabled(true);
                    BtnCheckSummary.IsEnabled = !string.IsNullOrWhiteSpace(_lastReportPath);
                    TxtRunningFile.Text = string.Empty;
                    HideRunProgress();
                }
                catch
                {
                    // UI may already be closing.
                }
            }
        }

        private async Task RunFileBreakingOnlyAsync()
        {
            try
            {
                var folder = TxtPath.Text?.Trim();
                if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
                {
                    MessageBox.Show(
                        "Please select a valid folder.",
                        "File Breaking",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }

            var allTopLevelPdfs = Directory
                .EnumerateFiles(folder, "*.pdf", SearchOption.TopDirectoryOnly)
                .ToList();
            if (allTopLevelPdfs.Count == 0)
            {
                MessageBox.Show(
                    "No PDF files were found in the selected folder.",
                    "File Breaking",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            var splitInputFiles = allTopLevelPdfs
                .Where(IsSplitInputFile)
                .ToList();

            var isSplitInputMode = splitInputFiles.Count > 0;
            var selectedExcelPath = TxtExcelPath.Text?.Trim();
            var hasSelectedExcel = !string.IsNullOrWhiteSpace(selectedExcelPath) && File.Exists(selectedExcelPath);
            if (!isSplitInputMode && !hasSelectedExcel)
            {
                MessageBox.Show(
                    "Please build or select the Impression Excel before running File Breaking.",
                    "File Breaking",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            SetControlsEnabled(false);
            BtnCheckSummary.IsEnabled = false;

            ShowRunProgress(0, "Preparing file breaking...");
            TxtFileCount.Text = "0";
            TxtRunningFile.Text = string.Empty;
            TxtTotalFileCount.Text = "...";

            await Task.Yield();

            var useCombinedImpressionAndBreaking = false;
            var generatedDate = DateTime.Now.ToString("dd-MM-yyyy");
            var customDescription = TxtDescription.Text?.Trim();
            var combinedImpressionRows = useCombinedImpressionAndBreaking
                ? new ConcurrentBag<ImpressionRow>()
                : null;

            Dictionary<string, List<ExcelImpressionRow>> excelRowsByFile = null;
            List<string> files = null;
            string summaryExcelPath = null;
            List<SplitBatchGroup> splitBatchGroups = null;
            var totalWorkItems = 0;

            var processedSourceFiles = 0;
            var generatedPranFiles = 0;
            var errors = 0;
            var twoPagesOrLess = 0;
            var moreThanTwoPages = 0;
            var sampleTwoPages = new List<string>();
            var sampleMorePages = new List<string>();
            var twoPagesSourceFiles = new List<OrderedPdfFile>();
            var morePagesSourceFiles = new List<OrderedPdfFile>();

            try
            {
                await Task.Run(() =>
            {
                var parallelOptions = new ParallelOptions { MaxDegreeOfParallelism = SourceFileParallelism };
                var indexChunk = FileBreakingIndexChunkSize;

                Dispatcher.Invoke(() =>
                    SetRunProgress(3, "Cleaning outputs and loading mapping (parallel)..."));

                PrepareFileBreakingWork(
                    folder,
                    isSplitInputMode,
                    splitInputFiles,
                    hasSelectedExcel,
                    selectedExcelPath,
                    allTopLevelPdfs,
                    out excelRowsByFile,
                    out files,
                    out summaryExcelPath,
                    out splitBatchGroups,
                    out totalWorkItems);

                Dispatcher.Invoke(() =>
                {
                    TxtTotalFileCount.Text = totalWorkItems.ToString();
                    TxtRunningFile.Text = files != null && files.Count > 0
                        ? Path.GetFileName(files[0]) ?? string.Empty
                        : string.Empty;
                    SetRunProgress(6, $"Breaking files (0/{totalWorkItems})...");
                });

                if (isSplitInputMode)
                {
                    var splitCount = splitBatchGroups.Count;
                    var splitResults = new BreakResult[splitCount];
                    var splitFailed = new bool[splitCount];
                    Parallel.ForEach(
                        Partitioner.Create(0, splitCount, indexChunk),
                        parallelOptions,
                        range =>
                        {
                            for (var i = range.Item1; i < range.Item2; i++)
                            {
                                try
                                {
                                    splitResults[i] = CombineSplitBatchGroup(splitBatchGroups[i], folder);
                                }
                                catch (Exception ex)
                                {
                                    splitFailed[i] = true;
                                    LogHelper.LogError(LogTag, ex);
                                }
                            }
                        });

                    for (var i = 0; i < splitCount; i++)
                    {
                        var group = splitBatchGroups[i];
                        Dispatcher.Invoke(() => TxtRunningFile.Text = group.BatchKey);

                        if (!splitFailed[i] && splitResults[i] != null)
                            MergeBreakResult(
                                splitResults[i],
                                ref generatedPranFiles,
                                ref twoPagesOrLess,
                                ref moreThanTwoPages,
                                twoPagesSourceFiles,
                                morePagesSourceFiles,
                                sampleTwoPages,
                                sampleMorePages);
                        if (splitFailed[i])
                            errors++;

                        processedSourceFiles++;
                        var splitDone = processedSourceFiles;
                        var splitPercent = totalWorkItems == 0
                            ? 0
                            : (splitDone * 100) / Math.Max(1, totalWorkItems);
                        Dispatcher.Invoke(() =>
                        {
                            TxtFileCount.Text = splitDone.ToString();
                            SetRunProgress(splitPercent, $"Breaking files ({splitDone}/{totalWorkItems})");
                        });
                    }

                    return;
                }

                var sourceCount = files.Count;
                if (useCombinedImpressionAndBreaking)
                {
                    var combinedResults = new BreakResult[sourceCount];
                    var combinedFailed = new bool[sourceCount];
                    Parallel.ForEach(
                        Partitioner.Create(0, sourceCount, indexChunk),
                        parallelOptions,
                        range =>
                        {
                            for (var i = range.Item1; i < range.Item2; i++)
                            {
                                try
                                {
                                    combinedResults[i] = ProcessSourceBatchPdfCombined(
                                        files[i],
                                        folder,
                                        customDescription,
                                        generatedDate,
                                        combinedImpressionRows);
                                }
                                catch (Exception ex)
                                {
                                    combinedFailed[i] = true;
                                    LogHelper.LogError(LogTag, ex);
                                }
                            }
                        });

                    for (var i = 0; i < sourceCount; i++)
                    {
                        var currentFile = Path.GetFileName(files[i]) ?? files[i];
                        Dispatcher.Invoke(() => TxtRunningFile.Text = currentFile);

                        if (!combinedFailed[i] && combinedResults[i] != null)
                            MergeBreakResult(
                                combinedResults[i],
                                ref generatedPranFiles,
                                ref twoPagesOrLess,
                                ref moreThanTwoPages,
                                twoPagesSourceFiles,
                                morePagesSourceFiles,
                                sampleTwoPages,
                                sampleMorePages);
                        if (combinedFailed[i])
                            errors++;

                        processedSourceFiles++;
                        var breakDone = processedSourceFiles;
                        var breakPercent = totalWorkItems == 0
                            ? 0
                            : (breakDone * 100) / Math.Max(1, totalWorkItems);
                        Dispatcher.Invoke(() =>
                        {
                            TxtFileCount.Text = breakDone.ToString();
                            SetRunProgress(breakPercent, $"Impression and file breaking ({breakDone}/{totalWorkItems})");
                        });
                    }
                }
                else
                {
                    var breakResults = new BreakResult[sourceCount];
                    var breakFailed = new bool[sourceCount];
                    Parallel.ForEach(
                        Partitioner.Create(0, sourceCount, indexChunk),
                        parallelOptions,
                        range =>
                        {
                            for (var i = range.Item1; i < range.Item2; i++)
                            {
                                try
                                {
                                    breakResults[i] = BreakAndBucketPrans(files[i], folder, excelRowsByFile);
                                }
                                catch (Exception ex)
                                {
                                    breakFailed[i] = true;
                                    LogHelper.LogError(LogTag, ex);
                                }
                            }
                        });

                    for (var i = 0; i < sourceCount; i++)
                    {
                        var currentFile = Path.GetFileName(files[i]) ?? files[i];
                        Dispatcher.Invoke(() => TxtRunningFile.Text = currentFile);

                        if (!breakFailed[i] && breakResults[i] != null)
                            MergeBreakResult(
                                breakResults[i],
                                ref generatedPranFiles,
                                ref twoPagesOrLess,
                                ref moreThanTwoPages,
                                twoPagesSourceFiles,
                                morePagesSourceFiles,
                                sampleTwoPages,
                                sampleMorePages);
                        if (breakFailed[i])
                            errors++;

                        processedSourceFiles++;
                        var breakDone = processedSourceFiles;
                        var breakPercent = totalWorkItems == 0
                            ? 0
                            : (breakDone * 100) / Math.Max(1, totalWorkItems);
                        Dispatcher.Invoke(() =>
                        {
                            TxtFileCount.Text = breakDone.ToString();
                            SetRunProgress(breakPercent, $"Breaking files ({breakDone}/{totalWorkItems})");
                        });
                    }
                }
            });

            }
            catch (FileBreakingFlowException fex)
            {
                MessageBox.Show(
                    fex.Message,
                    "File Breaking",
                    MessageBoxButton.OK,
                    fex.Image);
                return;
            }

            TxtRunningFile.Text = string.Empty;
            SetRunProgress(100, "File breaking completed.");

            string generatedImpressionPath = null;

            _lastReportPath = null;
            try
            {
                _lastReportPath = CreateSummaryReport(
                    folder,
                    summaryExcelPath,
                    generatedImpressionPath,
                    totalWorkItems,
                    generatedPranFiles,
                    twoPagesOrLess,
                    moreThanTwoPages,
                    errors,
                    sampleTwoPages,
                    sampleMorePages);
            }
            catch (Exception ex)
            {
                LogHelper.LogError(LogTag, ex);
            }

            SetControlsEnabled(true);
            BtnCheckSummary.IsEnabled = !string.IsNullOrWhiteSpace(_lastReportPath);

            var doneMsg =
                $"File breaking completed.\n\nSource PDFs: {processedSourceFiles}\nBucketed batch PDFs: {generatedPranFiles}\nTwo pages or fewer: {twoPagesOrLess}\nMore than two pages: {moreThanTwoPages}\nErrors: {errors}";
            if (!string.IsNullOrWhiteSpace(generatedImpressionPath))
                doneMsg += $"\n\nImpression Excel:\n{generatedImpressionPath}";

            MessageBox.Show(
                doneMsg,
                "File Breaking",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                LogHelper.LogError(LogTag, ex);
                MessageBox.Show(
                    "File breaking stopped because of an unexpected error. Please check the logs for details.\n\n" +
                    ex.GetBaseException().Message,
                    "File Breaking",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            finally
            {
                try
                {
                    SetControlsEnabled(true);
                    BtnCheckSummary.IsEnabled = !string.IsNullOrWhiteSpace(_lastReportPath);
                    TxtRunningFile.Text = string.Empty;
                    HideRunProgress();
                }
                catch
                {
                    // UI may already be closing.
                }
            }
        }

        private void SetControlsEnabled(bool isEnabled)
        {
            BtnBuildImpression.IsEnabled = isEnabled;
            BtnCombineImpression.IsEnabled = isEnabled;
            BtnFileBreaking.IsEnabled = isEnabled;
            BtnBrowse.IsEnabled = isEnabled;
            BtnBrowseExcel.IsEnabled = isEnabled;
        }

        private void ShowRunProgress(int percent, string message)
        {
            PrgRun.Visibility = Visibility.Visible;
            LblRunProgress.Visibility = Visibility.Visible;
            PrgRun.Value = Math.Max(0, Math.Min(100, percent));
            LblRunProgress.Text = message ?? string.Empty;
        }

        private void SetRunProgress(int percent, string message)
        {
            PrgRun.Value = Math.Max(0, Math.Min(100, percent));
            LblRunProgress.Text = message ?? string.Empty;
        }

        private void HideRunProgress()
        {
            PrgRun.Visibility = Visibility.Collapsed;
            LblRunProgress.Visibility = Visibility.Collapsed;
            PrgRun.Value = 0;
            LblRunProgress.Text = string.Empty;
        }

        private void ReportImpressionBuildProgress(int percent, string message)
        {
            Dispatcher.BeginInvoke(new Action(() => ShowRunProgress(percent, message)));
        }

        private static List<string> OrderSourceBatchFiles(
            IEnumerable<string> paths,
            Dictionary<string, List<ExcelImpressionRow>> excelRowsByFile)
        {
            _ = excelRowsByFile;

            return (paths ?? Enumerable.Empty<string>())
                .Where(path => !string.IsNullOrWhiteSpace(path) && File.Exists(path))
                .Select(path =>
                {
                    var fileName = Path.GetFileName(path);
                    return new
                    {
                        Path = path,
                        Name = fileName ?? string.Empty
                    };
                })
                .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.Path, StringComparer.OrdinalIgnoreCase)
                .Select(x => x.Path)
                .ToList();
        }

        private static void MergeBreakResult(
            BreakResult result,
            ref int generatedPranFiles,
            ref int twoPagesOrLess,
            ref int moreThanTwoPages,
            List<OrderedPdfFile> twoPagesSourceFiles,
            List<OrderedPdfFile> morePagesSourceFiles,
            List<string> sampleTwoPages,
            List<string> sampleMorePages)
        {
            if (result == null)
                return;

            generatedPranFiles += result.GeneratedFiles;
            twoPagesOrLess += result.TwoPagesOrLess;
            moreThanTwoPages += result.MoreThanTwoPages;
            twoPagesSourceFiles.AddRange(result.TwoPagesFiles);
            morePagesSourceFiles.AddRange(result.MoreThanTwoPagesFiles);

            foreach (var sample in result.SampleTwoPages)
            {
                if (sampleTwoPages.Count >= 12)
                    break;
                sampleTwoPages.Add(sample);
            }

            foreach (var sample in result.SampleMorePages)
            {
                if (sampleMorePages.Count >= 12)
                    break;
                sampleMorePages.Add(sample);
            }
        }

        private static List<ExcelImpressionRow> ToExcelImpressionRows(IEnumerable<ImpressionRow> rows)
        {
            return (rows ?? Enumerable.Empty<ImpressionRow>())
                .Where(row => row != null && !string.IsNullOrWhiteSpace(row.Pran))
                .Select(row => new ExcelImpressionRow
                {
                    FileName = row.FileName,
                    Pran = row.Pran.Trim(),
                    RowOrder = row.RowOrder,
                    Pages = row.TotalPages > 0
                        ? Enumerable.Range(1, row.TotalPages).ToList()
                        : new List<int>()
                })
                .ToList();
        }

        private static BreakResult ProcessSourceBatchPdfCombined(
            string sourcePdfPath,
            string baseFolder,
            string customDescription,
            string generatedDate,
            ConcurrentBag<ImpressionRow> impressionRows)
        {
            var fileFolder = Path.GetDirectoryName(sourcePdfPath) ?? baseFolder;
            var type = ImpressionReportGenerator.DeriveTypeFromFileName(sourcePdfPath, fileFolder);
            var description = string.IsNullOrWhiteSpace(customDescription)
                ? ImpressionReportGenerator.ResolveDescriptionFromFileName(sourcePdfPath)
                : customDescription;
            if (string.IsNullOrWhiteSpace(description))
                description = Path.GetFileNameWithoutExtension(sourcePdfPath);

            using var source = PdfReader.Open(sourcePdfPath, PdfDocumentOpenMode.Import);
            var sourcePageTexts = PdfTextExtractor.ExtractPages(
                sourcePdfPath,
                source.PageCount,
                pageIndex => ExtractPageText(source.Pages[pageIndex]));

            var builtRows = ImpressionReportGenerator.BuildImpressionRowsFromExtracted(
                sourcePdfPath,
                source.PageCount,
                sourcePageTexts,
                type,
                description,
                generatedDate);
            if (impressionRows != null)
            {
                foreach (var row in builtRows)
                    impressionRows.Add(row);
            }

            var excelRows = ToExcelImpressionRows(builtRows);
            if (!TryBreakAndBucketPransUsingExcel(
                    sourcePdfPath,
                    baseFolder,
                    excelRows,
                    out var result,
                    source,
                    sourcePageTexts))
            {
                throw new InvalidOperationException(
                    $"Unable to break source file '{Path.GetFileName(sourcePdfPath)}' after building impression rows.");
            }

            return result;
        }

        private string TryWriteImpressionWorkbook(
            string folder,
            List<ImpressionRow> rows,
            Action<int, string> progress = null)
        {
            if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder) || rows == null || rows.Count == 0)
                return null;

            progress?.Invoke(92, "Writing Impression Excel...");
            var filePath = Path.Combine(folder, $"Impression_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx");
            ImpressionReportGenerator.WriteWorkbook(filePath, rows);
            progress?.Invoke(100, "Impression Excel completed.");
            LogHelper.LogInfo(LogTag, $"Impression excel written to '{filePath}' ({rows.Count} rows).");
            return filePath;
        }

        private string TryWriteImpressionExcel(
            string folder,
            List<string> sourcePdfPaths,
            string customDescription,
            Action<int, string> progress = null)
        {
            if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder) ||
                sourcePdfPaths == null || sourcePdfPaths.Count == 0)
                return null;

            var rows = new ConcurrentBag<ImpressionRow>();
            var generatedDate = DateTime.Now.ToString("dd-MM-yyyy");
            var desc = customDescription?.Trim();
            var orderedSources = OrderSourceBatchFiles(sourcePdfPaths, null);
            var parallelism = Math.Max(1, Environment.ProcessorCount);
            var totalSources = orderedSources.Count;
            var processedSources = 0;
            progress?.Invoke(1, $"Building impression rows (0/{totalSources})...");

            Parallel.ForEach(
                orderedSources,
                new ParallelOptions { MaxDegreeOfParallelism = parallelism },
                pdf =>
            {
                try
                {
                    var fileFolder = Path.GetDirectoryName(pdf) ?? folder;
                    var type = ImpressionReportGenerator.DeriveTypeFromFileName(pdf, fileFolder);
                    var description = string.IsNullOrWhiteSpace(desc)
                        ? ImpressionReportGenerator.ResolveDescriptionFromFileName(pdf)
                        : desc;
                    if (string.IsNullOrWhiteSpace(description))
                        description = Path.GetFileNameWithoutExtension(pdf);

                    foreach (var row in ImpressionReportGenerator.BuildImpressionRows(pdf, type, description, generatedDate))
                        rows.Add(row);
                }
                catch (Exception ex)
                {
                    LogHelper.LogWarning(LogTag, $"Impression row build skipped for '{pdf}': {ex.Message}");
                }

                var done = Interlocked.Increment(ref processedSources);
                var percent = Math.Max(1, Math.Min(90, (done * 90) / Math.Max(1, totalSources)));
                var currentFile = Path.GetFileName(pdf) ?? pdf;
                progress?.Invoke(percent, $"Building impression rows ({done}/{totalSources}): {currentFile}");
            });

            if (rows.Count == 0)
                return null;

            progress?.Invoke(92, "Writing Impression Excel...");
            var filePath = Path.Combine(folder, $"Impression_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx");
            ImpressionReportGenerator.WriteWorkbook(filePath, rows.ToList());
            progress?.Invoke(100, "Impression Excel completed.");
            LogHelper.LogInfo(LogTag, $"Impression excel written to '{filePath}' ({rows.Count} rows).");
            return filePath;
        }

        private void CheckSummaryReport_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_lastReportPath) || !File.Exists(_lastReportPath))
            {
                MessageBox.Show(
                    "No summary report is available yet.",
                    "File Breaking",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = _lastReportPath,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                LogHelper.LogError(LogTag, ex);
                MessageBox.Show(
                    "Unable to open the summary report. Please check logs.",
                    "File Breaking",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private void LoadFolderMetadata(string folder)
        {
            _selectedFolder = folder;
            _lastReportPath = null;

            var folderName = Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            TxtDescription.Text = string.IsNullOrWhiteSpace(folderName) ? folder : folderName;
        }

        private static BreakResult BreakAndBucketPrans(
            string sourcePdfPath,
            string baseFolder,
            Dictionary<string, List<ExcelImpressionRow>> excelRowsByFile)
        {
            var sourceFileName = Path.GetFileName(sourcePdfPath);
            if (!string.IsNullOrWhiteSpace(sourceFileName) &&
                excelRowsByFile != null &&
                excelRowsByFile.TryGetValue(sourceFileName, out var excelRows) &&
                excelRows.Count > 0)
            {
                if (TryBreakAndBucketPransUsingExcel(
                        sourcePdfPath,
                        baseFolder,
                        excelRows,
                        out var excelResult))
                    return excelResult;

                throw new InvalidOperationException(
                    $"Excel mapping for '{sourceFileName}' is ambiguous or incomplete. Regenerate Impression Excel and retry.");
            }

            throw new InvalidOperationException(
                $"No Impression Excel mapping found for source file '{sourceFileName}'.");
        }

        private static bool TryBreakAndBucketPransUsingExcel(
            string sourcePdfPath,
            string baseFolder,
            List<ExcelImpressionRow> excelRows,
            out BreakResult result,
            PdfDocument sharedSource = null,
            IList<string> sharedPageTexts = null)
        {
            _ = sharedPageTexts;

            result = new BreakResult();

            var ownSource = sharedSource == null;
            PdfDocument source = sharedSource;
            if (source == null)
                source = PdfReader.Open(sourcePdfPath, PdfDocumentOpenMode.Import);

            try
            {
                var slices = BuildPranSlicesFromExcelRows(excelRows, source.PageCount);
                if (slices.Count == 0)
                    return false;

                var orderedSlices = slices
                    .OrderBy(s => s.RowOrder)
                    .ThenBy(s => s.FirstPage)
                    .ThenBy(s => s.Pran, StringComparer.Ordinal)
                    .ToList();

                var claimedPages = new HashSet<int>();
                foreach (var slice in orderedSlices)
                {
                    foreach (var page in slice.Pages)
                    {
                        if (page <= 0 || page > source.PageCount)
                            return false;

                        if (!claimedPages.Add(page))
                            return false;
                    }
                }

                if (claimedPages.Count != source.PageCount)
                    return false;

                for (int p = 1; p <= source.PageCount; p++)
                {
                    if (!claimedPages.Contains(p))
                        return false;
                }

                var twoPageSlices = orderedSlices.Where(slice => slice.Pages.Count <= 2).ToList();
                var morePageSlices = orderedSlices.Where(slice => slice.Pages.Count > 2).ToList();

                WriteBucketCombinedSlices(
                    sourcePdfPath,
                    source,
                    baseFolder,
                    OutputFolderHelper.TwoPagesFolderName,
                    twoPageSlices,
                    "FILEBREAKER_TWO_PAGES",
                    result,
                    isTwoPageBucket: true,
                    sharedPageTexts);
                WriteBucketCombinedSlices(
                    sourcePdfPath,
                    source,
                    baseFolder,
                    OutputFolderHelper.MoreThanTwoPagesFolderName,
                    morePageSlices,
                    "FILEBREAKER_MORE_THAN_TWO_PAGES",
                    result,
                    isTwoPageBucket: false,
                    sharedPageTexts);

                return true;
            }
            finally
            {
                if (ownSource)
                    source?.Dispose();
            }
        }

        private static void WriteBucketCombinedSlices(
            string sourcePdfPath,
            PdfDocument source,
            string baseFolder,
            string bucketFolderName,
            List<PranSlice> slices,
            string suffix,
            BreakResult result,
            bool isTwoPageBucket,
            IList<string> sourcePageTexts)
        {
            if (slices == null || slices.Count == 0)
                return;

            var orderedPages = slices
                .SelectMany(slice => slice.Pages)
                .ToList();
            if (orderedPages.Count == 0)
                return;

            var destFolder = Path.Combine(baseFolder, bucketFolderName);
            var savedPath = SaveCombinedPdf(sourcePdfPath, source, destFolder, orderedPages, suffix);
            if (string.IsNullOrWhiteSpace(savedPath) || !File.Exists(savedPath))
                return;

            result.GeneratedFiles++;
            var sortOrder = isTwoPageBucket ? result.TwoPagesFiles.Count : result.MoreThanTwoPagesFiles.Count;
            var sequenceNumber = TryExtractSequenceNumberFromSourceSlice(source, orderedPages, sourcePageTexts);
            var ordered = OrderedPdfFile.FromFile(
                savedPath,
                sortOrder,
                Path.GetFileName(savedPath),
                sequenceNumber);

            if (isTwoPageBucket)
            {
                result.TwoPagesOrLess += slices.Count;
                result.TwoPagesFiles.Add(ordered);
                if (result.SampleTwoPages.Count < 12)
                {
                    result.SampleTwoPages.Add(
                        $"{Path.GetFileName(savedPath)} ({slices.Count} PRANs, {orderedPages.Count} {(orderedPages.Count == 1 ? "page" : "pages")})");
                }
            }
            else
            {
                result.MoreThanTwoPages += slices.Count;
                result.MoreThanTwoPagesFiles.Add(ordered);
                if (result.SampleMorePages.Count < 12)
                {
                    result.SampleMorePages.Add(
                        $"{Path.GetFileName(savedPath)} ({slices.Count} PRANs, {orderedPages.Count} pages)");
                }
            }
        }

        private static bool IsSplitInputFile(string filePath)
        {
            return TryParseSplitInputFile(filePath, out _, out _, out _);
        }

        private static bool IsGeneratedFileBreakerPdf(string filePath)
        {
            var fileName = Path.GetFileName(filePath ?? string.Empty);
            if (string.IsNullOrWhiteSpace(fileName))
                return false;

            return fileName.EndsWith("_FILEBREAKER_COMBINED.pdf", StringComparison.OrdinalIgnoreCase) ||
                   fileName.EndsWith("_FILEBREAKER_TWO_PAGES_COMBINED.pdf", StringComparison.OrdinalIgnoreCase) ||
                   fileName.EndsWith("_FILEBREAKER_MORE_THAN_TWO_PAGES_COMBINED.pdf", StringComparison.OrdinalIgnoreCase) ||
                   Regex.IsMatch(fileName, @"_FILEBREAKER_(?:TWO_PAGES|MORE_THAN_TWO_PAGES)_BATCH\d{3}\.pdf$", RegexOptions.IgnoreCase);
        }

        private static bool TryParseSplitInputFile(
            string filePath,
            out string batchKey,
            out string pran,
            out int pageCount)
        {
            batchKey = null;
            pran = null;
            pageCount = 0;

            var fileName = Path.GetFileNameWithoutExtension(filePath ?? string.Empty);
            if (string.IsNullOrWhiteSpace(fileName))
                return false;

            var match = SplitInputFileRegex.Match(fileName);
            if (!match.Success)
                return false;

            batchKey = match.Groups["batch"]?.Value?.Trim();
            pran = match.Groups["pran"]?.Value?.Trim();
            if (string.IsNullOrWhiteSpace(batchKey) || string.IsNullOrWhiteSpace(pran))
                return false;

            return int.TryParse(match.Groups["pages"]?.Value, out pageCount) && pageCount > 0;
        }

        private static List<SplitBatchGroup> BuildSplitBatchGroups(List<string> splitFiles)
        {
            var groups = new Dictionary<string, List<SplitInputFile>>(StringComparer.OrdinalIgnoreCase);
            foreach (var filePath in splitFiles ?? new List<string>())
            {
                if (!TryParseSplitInputFile(filePath, out var batchKey, out var pran, out var pageCount))
                    continue;

                if (!groups.TryGetValue(batchKey, out var groupFiles))
                {
                    groupFiles = new List<SplitInputFile>();
                    groups[batchKey] = groupFiles;
                }

                groupFiles.Add(new SplitInputFile
                {
                    FilePath = filePath,
                    BatchKey = batchKey,
                    Pran = pran,
                    PageCount = pageCount
                });
            }

            return groups
                .Select(kvp => new SplitBatchGroup
                {
                    BatchKey = kvp.Key,
                    Files = kvp.Value
                        .OrderBy(x => Path.GetFileName(x.FilePath), StringComparer.OrdinalIgnoreCase)
                        .ThenBy(x => x.FilePath, StringComparer.OrdinalIgnoreCase)
                        .ToList()
                })
                .OrderBy(g => Path.GetFileName(g.Files.FirstOrDefault()?.FilePath), StringComparer.OrdinalIgnoreCase)
                .ThenBy(g => g.BatchKey, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static BreakResult CombineSplitBatchGroup(
            SplitBatchGroup group,
            string baseFolder)
        {
            var result = new BreakResult();
            if (group == null || group.Files == null || group.Files.Count == 0)
                return result;

            var orderedFiles = group.Files
                .OrderBy(f => Path.GetFileName(f.FilePath), StringComparer.OrdinalIgnoreCase)
                .ThenBy(f => f.FilePath, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var twoPageFiles = orderedFiles
                .Where(f => f.PageCount <= 2)
                .Select(f => f.FilePath)
                .ToList();
            var morePagesFiles = orderedFiles
                .Where(f => f.PageCount > 2)
                .Select(f => f.FilePath)
                .ToList();

            WriteCombinedSplitBatchBucket(group.BatchKey, twoPageFiles, baseFolder, OutputFolderHelper.TwoPagesFolderName, "FILEBREAKER_TWO_PAGES", result, isTwoPageBucket: true);
            WriteCombinedSplitBatchBucket(group.BatchKey, morePagesFiles, baseFolder, OutputFolderHelper.MoreThanTwoPagesFolderName, "FILEBREAKER_MORE_THAN_TWO_PAGES", result, isTwoPageBucket: false);

            return result;
        }

        private static void WriteCombinedSplitBatchBucket(
            string batchKey,
            List<string> sourceFiles,
            string baseFolder,
            string bucketFolderName,
            string suffix,
            BreakResult result,
            bool isTwoPageBucket)
        {
            if (sourceFiles == null || sourceFiles.Count == 0)
                return;

            var outputFolder = Path.Combine(baseFolder, bucketFolderName);
            var savedPath = SaveCombinedPdfFromFiles(
                sourceFiles,
                outputFolder,
                batchKey,
                suffix,
                out var totalPages);
            if (string.IsNullOrWhiteSpace(savedPath) || !File.Exists(savedPath))
                return;

            result.GeneratedFiles++;
            var sortOrder = isTwoPageBucket ? result.TwoPagesFiles.Count : result.MoreThanTwoPagesFiles.Count;
            var ordered = OrderedPdfFile.FromFile(
                savedPath,
                sortOrder,
                Path.GetFileName(savedPath),
                TryExtractSequenceNumber(savedPath));

            if (isTwoPageBucket)
            {
                result.TwoPagesOrLess++;
                result.TwoPagesFiles.Add(ordered);
                if (result.SampleTwoPages.Count < 12)
                    result.SampleTwoPages.Add($"{Path.GetFileName(savedPath)} ({totalPages} {(totalPages == 1 ? "page" : "pages")})");
            }
            else
            {
                result.MoreThanTwoPages++;
                result.MoreThanTwoPagesFiles.Add(ordered);
                if (result.SampleMorePages.Count < 12)
                    result.SampleMorePages.Add($"{Path.GetFileName(savedPath)} ({totalPages} pages)");
            }
        }

        private static int GetPdfPageCountSafe(string pdfPath)
        {
            try
            {
                using var doc = PdfReader.Open(pdfPath, PdfDocumentOpenMode.Import);
                return doc.PageCount;
            }
            catch
            {
                return 0;
            }
        }

        private static string CopySplitPdfToBucket(
            string filePath,
            string baseFolder,
            string bucketFolderName)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                return null;

            var destDir = Path.Combine(baseFolder, bucketFolderName);
            Directory.CreateDirectory(destDir);

            var destPath = Path.Combine(destDir, Path.GetFileName(filePath));
            destPath = GetUniqueFilePath(destPath);
            File.Copy(filePath, destPath, overwrite: false);
            return destPath;
        }

        private static List<PranSlice> BuildPranSlicesFromExcelRows(List<ExcelImpressionRow> excelRows, int sourcePageCount)
        {
            var orderedRows = (excelRows ?? new List<ExcelImpressionRow>())
                .Where(r => r != null && !string.IsNullOrWhiteSpace(r.Pran))
                .OrderBy(r => r.RowOrder)
                .ToList();

            if (orderedRows.Count == 0 || sourcePageCount <= 0)
                return new List<PranSlice>();

            return LooksLikeRelativePageLayout(orderedRows)
                ? BuildPranSlicesFromRelativeRows(orderedRows, sourcePageCount)
                : BuildPranSlicesFromAbsoluteRows(orderedRows, sourcePageCount);
        }

        private static List<PranSlice> BuildPranSlicesFromAbsoluteRows(
            List<ExcelImpressionRow> orderedRows,
            int sourcePageCount)
        {
            var result = new List<PranSlice>(orderedRows.Count);
            foreach (var row in orderedRows)
            {
                var pran = row.Pran.Trim();
                var pages = (row.Pages ?? new List<int>())
                    .Where(p => p > 0 && p <= sourcePageCount)
                    .Distinct()
                    .OrderBy(p => p)
                    .ToList();
                if (pages.Count == 0)
                    continue;

                result.Add(new PranSlice
                {
                    Pran = pran,
                    FirstPage = pages[0],
                    Pages = pages,
                    RowOrder = row.RowOrder
                });
            }

            return result;
        }

        private static List<PranSlice> BuildPranSlicesFromRelativeRows(
            List<ExcelImpressionRow> orderedRows,
            int sourcePageCount)
        {
            var result = new List<PranSlice>(orderedRows.Count);
            var nextPage = 1;
            PranSlice lastSliceWithPages = null;

            foreach (var row in orderedRows)
            {
                var pran = row.Pran.Trim();
                var rowPageCount = CountRowPages(row.Pages);
                if (rowPageCount <= 0)
                    continue;

                if (nextPage > sourcePageCount)
                    break;

                var assignCount = Math.Min(rowPageCount, sourcePageCount - nextPage + 1);
                var pages = new List<int>(assignCount);
                for (int i = 0; i < assignCount; i++)
                    pages.Add(nextPage + i);

                if (pages.Count > 0)
                {
                    var slice = new PranSlice
                    {
                        Pran = pran,
                        FirstPage = pages[0],
                        Pages = pages,
                        RowOrder = row.RowOrder
                    };
                    result.Add(slice);
                    lastSliceWithPages = slice;
                }

                nextPage += assignCount;
            }

            if (nextPage <= sourcePageCount &&
                lastSliceWithPages != null)
            {
                for (int page = nextPage; page <= sourcePageCount; page++)
                    lastSliceWithPages.Pages.Add(page);
            }

            return result;
        }

        private static bool LooksLikeRelativePageLayout(List<ExcelImpressionRow> orderedRows)
        {
            var seenPages = new HashSet<int>();
            foreach (var row in orderedRows)
            {
                if (row?.Pages == null)
                    continue;

                foreach (var page in row.Pages.Where(p => p > 0).Distinct())
                {
                    if (!seenPages.Add(page))
                        return true;
                }
            }

            return false;
        }

        private static int CountRowPages(List<int> pages)
        {
            return pages == null ? 0 : pages.Where(p => p > 0).Distinct().Count();
        }

        private static void BucketWholeFile(string filePath, string baseFolder, int pageCount, BreakResult result)
        {
            var batchFolder = GetBatchFolderName(filePath);
            if (pageCount <= 2)
            {
                MoveToBucket(filePath, baseFolder, Path.Combine(OutputFolderHelper.TwoPagesFolderName, batchFolder));
                result.TwoPagesOrLess++;
                if (result.SampleTwoPages.Count < 12)
                    result.SampleTwoPages.Add($"{Path.GetFileName(filePath)} ({pageCount} {(pageCount == 1 ? "page" : "pages")})");
            }
            else
            {
                MoveToBucket(filePath, baseFolder, Path.Combine(OutputFolderHelper.MoreThanTwoPagesFolderName, batchFolder));
                result.MoreThanTwoPages++;
                if (result.SampleMorePages.Count < 12)
                    result.SampleMorePages.Add($"{Path.GetFileName(filePath)} ({pageCount} pages)");
            }

            result.GeneratedFiles++;
        }

        private static Dictionary<string, List<int>> ExtractPranPageMap(string pdfPath, out int totalPages)
        {
            using var doc = PdfReader.Open(pdfPath, PdfDocumentOpenMode.Import);
            totalPages = doc.PageCount;

            var map = new Dictionary<string, List<int>>(StringComparer.Ordinal);
            var fileNamePran = TryExtractPranFromFileName(pdfPath);
            if (!string.IsNullOrWhiteSpace(fileNamePran))
            {
                map[fileNamePran] = Enumerable.Range(1, totalPages).ToList();
                return map;
            }

            var pageCandidates = new List<List<string>>(doc.PageCount);
            var pageTexts = PdfTextExtractor.ExtractPages(
                pdfPath,
                doc.PageCount,
                pageIndex => ExtractPageText(doc.Pages[pageIndex]));

            // Critical: do NOT switch PRAN based on raw 12-digit numbers inside transaction tables.
            // We only treat a page as a new PRAN boundary when it contains a proper PRAN label/header.
            // Then we keep assigning subsequent pages to that PRAN until we find the next header.
            for (int i = 0; i < doc.PageCount; i++)
                pageCandidates.Add(ExtractPranCandidates(pageTexts[i]));

            var likelyNoisePrans = DetectLikelyNoisePrans(pageCandidates);
            var pendingPages = new List<int>();
            string activePran = null;
            var activePranHasHeader = false;

            for (int i = 0; i < doc.PageCount; i++)
            {
                var pageNumber = i + 1;
                var pageText = pageTexts != null && i < pageTexts.Count ? pageTexts[i] : string.Empty;

                // 1) Strong boundary: explicit PRAN label found on the page (header).
                if (TryExtractHeaderPran(pageText, out var headerPran))
                {
                    if (!likelyNoisePrans.Contains(headerPran))
                    {
                        activePran = headerPran;
                        activePranHasHeader = true;
                        if (!map.ContainsKey(activePran))
                            map[activePran] = new List<int>();

                        if (pendingPages.Count > 0)
                        {
                            // Do not skip early pages that appear before first PRAN marker.
                            map[activePran].AddRange(pendingPages);
                            pendingPages.Clear();
                        }
                    }
                }
                else if (string.IsNullOrWhiteSpace(activePran))
                {
                    // If we haven't found any PRAN header yet, keep pages pending.
                    pendingPages.Add(pageNumber);
                    continue;
                }
                else if (!activePranHasHeader)
                {
                    // Safety: do not keep assigning pages to an "active" PRAN that never had a header.
                    // Hold them until we find a valid header.
                    pendingPages.Add(pageNumber);
                    continue;
                }

                if (string.IsNullOrWhiteSpace(activePran))
                {
                    pendingPages.Add(pageNumber);
                    continue;
                }

                map[activePran].Add(pageNumber);
            }

            if (pendingPages.Count > 0)
            {
                if (map.Count > 0)
                {
                    var firstPran = map.Keys.First();
                    map[firstPran].InsertRange(0, pendingPages);
                }
                else
                {
                    var fallbackPran = TryExtractPran(Path.GetFileNameWithoutExtension(pdfPath));
                    if (string.IsNullOrWhiteSpace(fallbackPran))
                        fallbackPran = $"UNKNOWN_{Path.GetFileNameWithoutExtension(pdfPath)}";

                    map[fallbackPran] = new List<int>(pendingPages);
                }
            }

            var keys = map.Keys.ToList();
            var pageLimit = totalPages;
            foreach (var key in keys)
            {
                map[key] = map[key]
                    .Where(p => p > 0 && p <= pageLimit)
                    .Distinct()
                    .OrderBy(p => p)
                    .ToList();
            }

            if (doc.PageCount > 2 && map.Count <= 1)
                LogPranDetectionDiagnostics(pdfPath, pageCandidates, likelyNoisePrans, map.Keys.FirstOrDefault());

            return map;
        }

        private static bool TryExtractHeaderPran(string pageText, out string pran)
        {
            pran = null;
            if (string.IsNullOrWhiteSpace(pageText))
                return false;

            // Prefer the explicit "PRAN <digits>" pattern anywhere on the page.
            foreach (Match match in PranLabelRegex.Matches(pageText))
            {
                var candidate = NormalizePran(match.Groups[1].Value);
                if (!string.IsNullOrWhiteSpace(candidate))
                {
                    pran = candidate;
                    return true;
                }
            }

            // As a softer fallback, try the header region extraction logic (older PDFs may format differently).
            var headerOnly = ExtractHeaderRegion(pageText);
            if (!string.IsNullOrWhiteSpace(headerOnly))
            {
                foreach (Match match in PranLabelRegex.Matches(headerOnly))
                {
                    var candidate = NormalizePran(match.Groups[1].Value);
                    if (!string.IsNullOrWhiteSpace(candidate))
                    {
                        pran = candidate;
                        return true;
                    }
                }
            }

            return false;
        }

        private static string ExtractPageText(PdfSharp.Pdf.PdfPage page)
        {
            try
            {
                var content = ContentReader.ReadContent(page);
                var builder = new StringBuilder(256);
                AppendText(content, builder);
                return builder.ToString();
            }
            catch
            {
                return string.Empty;
            }
        }

        private static void AppendText(CObject cObject, StringBuilder builder)
        {
            if (cObject == null)
                return;

            if (cObject is COperator op)
            {
                if (op.OpCode.OpCodeName == OpCodeName.Tj ||
                    op.OpCode.OpCodeName == OpCodeName.TJ ||
                    op.OpCode.OpCodeName == OpCodeName.QuoteSingle ||
                    op.OpCode.OpCodeName == OpCodeName.QuoteDouble)
                {
                    if (op.Operands != null)
                    {
                        foreach (var operand in op.Operands)
                            AppendText(operand, builder);
                    }

                    builder.Append(' ');
                }
                return;
            }

            if (cObject is CSequence sequence)
            {
                foreach (var item in sequence)
                    AppendText(item, builder);
                return;
            }

            if (cObject is CArray array)
            {
                foreach (var item in array)
                    AppendText(item, builder);
                return;
            }

            if (cObject is CString str)
                builder.Append(str.Value);
        }

        private static string TryExtractPran(string input)
        {
            var candidates = ExtractPranCandidates(input);
            return candidates.Count == 0 ? null : candidates[0];
        }

        private static string TryExtractPranFromFileName(string filePath)
        {
            var fileName = Path.GetFileNameWithoutExtension(filePath ?? string.Empty);
            if (string.IsNullOrWhiteSpace(fileName))
                return null;

            if (fileName.IndexOf("RANGE", StringComparison.OrdinalIgnoreCase) >= 0)
                return null;

            var matches = PranRegex.Matches(fileName);
            return matches.Count == 1 ? matches[0].Value : null;
        }

        private static string NormalizePran(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;

            var digits = new string(value.Where(char.IsDigit).ToArray());
            return digits.Length == 12 ? digits : null;
        }

        private static List<string> ExtractPranCandidates(string input)
        {
            var candidates = new List<string>();
            if (string.IsNullOrWhiteSpace(input))
                return candidates;

            var headerOnly = ExtractHeaderRegion(input);

            void CollectFrom(string text)
            {
                if (string.IsNullOrWhiteSpace(text))
                    return;

                foreach (Match match in PranLabelRegex.Matches(text))
                {
                    var candidate = NormalizePran(match.Groups[1].Value);
                    AddUniqueCandidate(candidates, candidate);
                }

                if (candidates.Count > 0)
                    return;

                foreach (Match match in PranRegex.Matches(text))
                    AddUniqueCandidate(candidates, match.Value);

                foreach (Match match in PranGroupedRegex.Matches(text))
                {
                    var candidate = NormalizePran(match.Value);
                    AddUniqueCandidate(candidates, candidate);
                }
            }

            // Take PRAN from subscriber/header block only; ignore social/transaction banner rows.
            // Page assignment still includes later transaction pages via active-PRAN carry-forward.
            CollectFrom(headerOnly);

            // Fallback: some PDFs place the PRAN label inside/after the transaction section.
            // If header scan yields nothing, allow full-page scan so we don't mis-assign transaction pages
            // to the previous active PRAN (which can drop pages for 30-40 PRANs in a run).
            if (candidates.Count == 0)
                CollectFrom(input);
            return candidates;
        }

        private static string ExtractHeaderRegion(string source)
        {
            if (string.IsNullOrWhiteSpace(source))
                return string.Empty;

            var lines = source.Split(new[] { '\r', '\n' }, StringSplitOptions.None);
            var builder = new StringBuilder();
            var maxHeaderLines = 80;

            foreach (var rawLine in lines)
            {
                var line = rawLine ?? string.Empty;
                var upper = line.ToUpperInvariant();

                // Stop early at obvious footer/marketing blocks. Do NOT stop at TRANSACTION QUERY/DETAILS,
                // because some layouts introduce the PRAN label around that heading.
                if (upper.Contains("JOIN US THROUGH SOCIAL MEDIA"))
                {
                    break;
                }

                builder.AppendLine(line);
                if (--maxHeaderLines <= 0)
                    break;
            }

            return builder.ToString();
        }

        private static void AddUniqueCandidate(List<string> candidates, string candidate)
        {
            if (string.IsNullOrWhiteSpace(candidate))
                return;

            if (!candidates.Contains(candidate))
                candidates.Add(candidate);
        }

        private static HashSet<string> DetectLikelyNoisePrans(List<List<string>> pageCandidates)
        {
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            var pagesWithCandidates = 0;

            foreach (var page in pageCandidates)
            {
                if (page == null || page.Count == 0)
                    continue;

                pagesWithCandidates++;
                foreach (var candidate in page.Distinct())
                {
                    if (!counts.TryGetValue(candidate, out var count))
                        count = 0;
                    counts[candidate] = count + 1;
                }
            }

            var likelyNoise = new HashSet<string>(StringComparer.Ordinal);
            if (counts.Count <= 1 || pagesWithCandidates < 3)
                return likelyNoise;

            var threshold = Math.Max(3, (int)Math.Ceiling(pagesWithCandidates * 0.8));
            foreach (var kvp in counts)
            {
                if (kvp.Value >= threshold)
                    likelyNoise.Add(kvp.Key);
            }

            if (likelyNoise.Count == counts.Count)
                likelyNoise.Clear();

            return likelyNoise;
        }

        private static string ResolvePranForPage(string activePran, List<string> candidates)
        {
            if (candidates == null || candidates.Count == 0)
                return null;

            if (string.IsNullOrWhiteSpace(activePran))
                return candidates[0];

            if (candidates.Count == 1)
                return candidates[0];

            if (!string.Equals(candidates[0], activePran, StringComparison.Ordinal))
                return candidates[0];

            for (int i = 1; i < candidates.Count; i++)
            {
                if (!string.Equals(candidates[i], activePran, StringComparison.Ordinal))
                    return candidates[i];
            }

            return activePran;
        }

        private static void LogPranDetectionDiagnostics(
            string pdfPath,
            List<List<string>> pageCandidates,
            HashSet<string> likelyNoisePrans,
            string resolvedPran)
        {
            try
            {
                var builder = new StringBuilder();
                builder.AppendLine($"Single-PRAN mapping for multi-page PDF detected. File='{pdfPath}', ResolvedPran='{resolvedPran ?? "<null>"}'.");
                builder.AppendLine($"LikelyNoise={string.Join(",", likelyNoisePrans)}");

                var pageLimit = Math.Min(pageCandidates.Count, 60);
                for (int i = 0; i < pageLimit; i++)
                {
                    var candidates = pageCandidates[i] ?? new List<string>();
                    builder.AppendLine($"Page {i + 1}: {string.Join(",", candidates.Take(8))}");
                }

                LogHelper.LogWarning(LogTag, builder.ToString());
            }
            catch
            {
                // diagnostics must never interrupt file breaking
            }
        }

        private static string SaveCombinedPdf(
            string sourcePdfPath,
            PdfDocument source,
            string outputFolder,
            List<int> orderedPages,
            string suffix)
        {
            if (orderedPages == null || orderedPages.Count == 0)
                throw new InvalidOperationException("No pages available to build combined PDF.");

            Directory.CreateDirectory(outputFolder);

            var validPages = orderedPages
                .Where(pageNumber => pageNumber > 0 && pageNumber <= source.PageCount)
                .ToList();
            if (validPages.Count == 0)
                throw new InvalidOperationException("No pages available to build combined PDF.");

            var sourceName = Path.GetFileNameWithoutExtension(sourcePdfPath ?? string.Empty);
            var safeSourceName = SanitizeFileName(sourceName);
            if (string.IsNullOrWhiteSpace(safeSourceName))
                safeSourceName = "Combined";

            var safeSuffix = SanitizeFileName(suffix);
            if (string.IsNullOrWhiteSpace(safeSuffix))
                safeSuffix = "FILEBREAKER_COMBINED";

            var targetPath = Path.Combine(outputFolder, $"{safeSourceName}_{safeSuffix}.pdf");
            if (File.Exists(targetPath))
                File.Delete(targetPath);

            if (TrySaveCombinedPdfWithQpdfOrderedPages(sourcePdfPath, validPages, targetPath))
                return targetPath;

            using var combined = new PdfDocument();
            foreach (var pageNumber in validPages)
                combined.AddPage(source.Pages[pageNumber - 1]);

            combined.Save(targetPath);
            return targetPath;
        }

        /// <summary>
        /// Lossless page assembly via qpdf (faster than PdfSharp for large merges). Falls back to PdfSharp if qpdf fails.
        /// </summary>
        private static bool TrySaveCombinedPdfWithQpdfOrderedPages(
            string sourcePdfPath,
            List<int> orderedPages,
            string targetPath)
        {
            if (string.IsNullOrWhiteSpace(sourcePdfPath) ||
                !File.Exists(sourcePdfPath) ||
                orderedPages == null ||
                orderedPages.Count == 0 ||
                string.IsNullOrWhiteSpace(targetPath))
                return false;

            var qpdfPath = ResolveQpdfPath();
            if (string.IsNullOrWhiteSpace(qpdfPath))
                return false;

            var parts = orderedPages
                .Where(p => p > 0)
                .Select(p => p.ToString())
                .ToList();
            if (parts.Count == 0)
                return false;

            var pageSpec = string.Join(",", parts);
            var args = new List<string>
            {
                "--empty",
                "--pages",
                sourcePdfPath,
                pageSpec,
                "--",
                targetPath
            };

            return TryRunQpdf(qpdfPath, args, targetPath);
        }

        private static string SaveCombinedPdfFromFiles(
            List<string> sourceFiles,
            string outputFolder,
            string batchKey,
            string suffix,
            out int totalPages)
        {
            if (sourceFiles == null || sourceFiles.Count == 0)
                throw new InvalidOperationException("No source files available to build combined PDF.");

            Directory.CreateDirectory(outputFolder);
            totalPages = 0;

            using var combined = new PdfDocument();
            foreach (var filePath in sourceFiles)
            {
                if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                    continue;

                using var source = PdfReader.Open(filePath, PdfDocumentOpenMode.Import);
                for (int i = 0; i < source.PageCount; i++)
                {
                    combined.AddPage(source.Pages[i]);
                    totalPages++;
                }
            }

            if (totalPages == 0)
                throw new InvalidOperationException("No pages were available while combining split input PDFs.");

            var safeBatchKey = SanitizeFileName(batchKey);
            if (string.IsNullOrWhiteSpace(safeBatchKey))
                safeBatchKey = "Batch";

            var safeSuffix = SanitizeFileName(suffix);
            if (string.IsNullOrWhiteSpace(safeSuffix))
                safeSuffix = "FILEBREAKER_COMBINED";

            var targetPath = Path.Combine(outputFolder, $"{safeBatchKey}_{safeSuffix}.pdf");
            if (File.Exists(targetPath))
                File.Delete(targetPath);

            combined.Save(targetPath);
            return targetPath;
        }

        private static string GetUniqueFilePath(string filePath)
        {
            if (!File.Exists(filePath))
                return filePath;

            var dir = Path.GetDirectoryName(filePath) ?? string.Empty;
            var name = Path.GetFileNameWithoutExtension(filePath);
            var ext = Path.GetExtension(filePath);
            int index = 1;

            while (true)
            {
                var candidate = Path.Combine(dir, $"{name}_{index}{ext}");
                if (!File.Exists(candidate))
                    return candidate;

                index++;
            }
        }

        private static string SanitizeFileName(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return string.Empty;

            var invalid = Path.GetInvalidFileNameChars();
            var chars = value.Trim()
                .Select(ch => invalid.Contains(ch) ? '_' : ch)
                .ToArray();
            return new string(chars);
        }

        private static bool TrySaveCombinedPdfLosslessWithQpdf(
            List<OrderedPdfFile> orderedSourceFiles,
            string outputPath)
        {
            if (orderedSourceFiles == null || orderedSourceFiles.Count == 0 ||
                string.IsNullOrWhiteSpace(outputPath))
                return false;

            var qpdfPath = ResolveQpdfPath();
            if (string.IsNullOrWhiteSpace(qpdfPath))
                return false;

            var args = new List<string>
            {
                "--empty",
                "--pages"
            };

            foreach (var item in orderedSourceFiles)
            {
                if (item == null)
                    continue;

                if (item.IsSourcePageSlice)
                {
                    if (string.IsNullOrWhiteSpace(item.SourcePdfPath) || !File.Exists(item.SourcePdfPath))
                        return false;

                    var pageSpec = BuildQpdfPageSpec(item.SourcePages);
                    if (string.IsNullOrWhiteSpace(pageSpec))
                        return false;

                    args.Add(item.SourcePdfPath);
                    args.Add(pageSpec);
                }
                else
                {
                    if (string.IsNullOrWhiteSpace(item.FilePath) || !File.Exists(item.FilePath))
                        return false;

                    args.Add(item.FilePath);
                    args.Add("1-z");
                }
            }

            args.Add("--");
            args.Add(outputPath);

            return TryRunQpdf(qpdfPath, args, outputPath);
        }

        private static string BuildQpdfPageSpec(List<int> pages)
        {
            if (pages == null || pages.Count == 0)
                return null;

            var sorted = pages
                .Where(p => p > 0)
                .Distinct()
                .OrderBy(p => p)
                .ToList();
            if (sorted.Count == 0)
                return null;

            var parts = new List<string>();
            var start = sorted[0];
            var prev = sorted[0];
            for (var i = 1; i < sorted.Count; i++)
            {
                var current = sorted[i];
                if (current == prev + 1)
                {
                    prev = current;
                    continue;
                }

                parts.Add(start == prev ? start.ToString() : $"{start}-{prev}");
                start = current;
                prev = current;
            }

            parts.Add(start == prev ? start.ToString() : $"{start}-{prev}");
            return string.Join(",", parts);
        }

        private static bool TryRunQpdf(string qpdfPath, List<string> args, string outputPath)
        {
            try
            {
                var argumentLine = string.Join(" ", args.Select(QuoteProcessArg));
                if (argumentLine.Length > 30000)
                {
                    LogHelper.LogWarning(LogTag, "qpdf skipped because the command would exceed Windows command-line length.");
                    return false;
                }

                using var process = new System.Diagnostics.Process
                {
                    StartInfo = new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = qpdfPath,
                        Arguments = argumentLine,
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        CreateNoWindow = true
                    }
                };

                process.Start();
                var stdout = process.StandardOutput.ReadToEnd();
                var stderr = process.StandardError.ReadToEnd();
                if (!process.WaitForExit(10 * 60 * 1000))
                {
                    try { process.Kill(); } catch { }
                    LogHelper.LogWarning(LogTag, "qpdf timed out while assembling File Breaker PDF.");
                    return false;
                }

                if (process.ExitCode == 0 && File.Exists(outputPath) && new FileInfo(outputPath).Length > 0)
                {
                    LogHelper.LogInfo(LogTag, $"File Breaker PDF assembled losslessly with qpdf: '{Path.GetFileName(outputPath)}'.");
                    return true;
                }

                var detail = string.IsNullOrWhiteSpace(stderr) ? stdout : stderr;
                LogHelper.LogWarning(LogTag, $"qpdf assembly failed for '{Path.GetFileName(outputPath)}'. {detail}");
                return false;
            }
            catch (Exception ex)
            {
                LogHelper.LogWarning(LogTag, $"qpdf assembly skipped for '{Path.GetFileName(outputPath)}': {ex.GetBaseException().Message}");
                return false;
            }
        }

        private static string ResolveQpdfPath()
        {
            lock (QpdfResolveSync)
            {
                if (_qpdfResolved)
                    return _qpdfPath;

                _qpdfResolved = true;
                foreach (var candidate in BuildQpdfCandidates())
                {
                    if (IsExecutableAvailable(candidate, "--version"))
                    {
                        _qpdfPath = candidate;
                        return _qpdfPath;
                    }
                }

                return null;
            }
        }

        private static IEnumerable<string> BuildQpdfCandidates()
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void Add(List<string> list, string value)
            {
                if (string.IsNullOrWhiteSpace(value))
                    return;

                var trimmed = value.Trim().Trim('"');
                if (trimmed.Length == 0)
                    return;

                if (seen.Add(trimmed))
                    list.Add(trimmed);
            }

            var result = new List<string>();
            Add(result, Environment.GetEnvironmentVariable("QPDF_PATH"));
            Add(result, Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "qpdf.exe"));
            Add(result, Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "qpdf", "bin", "qpdf.exe"));
            Add(result, @"C:\Program Files\qpdf\bin\qpdf.exe");
            Add(result, @"C:\Program Files (x86)\qpdf\bin\qpdf.exe");
            Add(result, "qpdf.exe");
            return result;
        }

        private static bool IsExecutableAvailable(string pathOrName, string versionArgument)
        {
            try
            {
                using var process = new System.Diagnostics.Process
                {
                    StartInfo = new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = pathOrName,
                        Arguments = versionArgument ?? string.Empty,
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        CreateNoWindow = true
                    }
                };

                process.Start();
                if (!process.WaitForExit(5000))
                {
                    try { process.Kill(); } catch { }
                    return false;
                }

                return process.ExitCode == 0;
            }
            catch
            {
                return false;
            }
        }

        private static string QuoteProcessArg(string value)
        {
            if (string.IsNullOrEmpty(value))
                return "\"\"";

            return "\"" + value.Replace("\"", "\\\"") + "\"";
        }

        private static string GetBatchFolderName(string sourcePdfPath)
        {
            var sourceName = Path.GetFileNameWithoutExtension(sourcePdfPath ?? string.Empty);
            var safeName = SanitizeFileName(sourceName);
            return string.IsNullOrWhiteSpace(safeName) ? "Unknown_Batch" : safeName;
        }

        private static void PrepareFileBreakingWork(
            string folder,
            bool isSplitInputMode,
            List<string> splitInputFiles,
            bool hasSelectedExcel,
            string selectedExcelPath,
            List<string> allTopLevelPdfs,
            out Dictionary<string, List<ExcelImpressionRow>> excelRowsByFile,
            out List<string> files,
            out string summaryExcelPath,
            out List<SplitBatchGroup> splitBatchGroups,
            out int totalWorkItems)
        {
            excelRowsByFile = null;
            files = null;
            summaryExcelPath = null;
            splitBatchGroups = new List<SplitBatchGroup>();
            totalWorkItems = 0;

            Dictionary<string, List<ExcelImpressionRow>> loadedExcelRows = null;
            Exception cleanupError = null;
            Exception excelError = null;

            Parallel.Invoke(
                () =>
                {
                    try
                    {
                        CleanupPreviousRunPdfs(folder, !isSplitInputMode);
                    }
                    catch (Exception ex)
                    {
                        cleanupError = ex;
                    }
                },
                () =>
                {
                    if (!isSplitInputMode && hasSelectedExcel)
                    {
                        try
                        {
                            loadedExcelRows = LoadImpressionRowsByFile(selectedExcelPath);
                        }
                        catch (Exception ex)
                        {
                            excelError = ex;
                        }
                    }
                });

            excelRowsByFile = loadedExcelRows;

            if (cleanupError != null)
            {
                LogHelper.LogError(LogTag, cleanupError);
                throw new FileBreakingFlowException(
                    "Unable to clean previous output PDFs. Please close any open files and try again.",
                    MessageBoxImage.Error);
            }

            if (excelError != null)
            {
                LogHelper.LogError(LogTag, excelError);
                throw new FileBreakingFlowException(
                    "Unable to read Impression Excel. Please check the selected file.",
                    MessageBoxImage.Error);
            }

            if (hasSelectedExcel && !isSplitInputMode)
                LogHelper.LogInfo(LogTag, $"Using selected Impression Excel for file breaking: '{selectedExcelPath}'.");

            if (isSplitInputMode)
            {
                files = OrderSourceBatchFiles(splitInputFiles, null);
                splitBatchGroups = BuildSplitBatchGroups(files);
                totalWorkItems = splitBatchGroups.Count;
                summaryExcelPath = "(Split-input mode: Excel not required)";
            }
            else if (hasSelectedExcel)
            {
                if (excelRowsByFile == null || excelRowsByFile.Count == 0)
                    throw new FileBreakingFlowException(
                        "No PRAN rows found in the selected Impression Excel.",
                        MessageBoxImage.Warning);

                var mappedFileNames = new HashSet<string>(excelRowsByFile.Keys, StringComparer.OrdinalIgnoreCase);
                files = allTopLevelPdfs
                    .Where(path => mappedFileNames.Contains(Path.GetFileName(path)))
                    .ToList();
                if (files.Count == 0)
                    throw new FileBreakingFlowException(
                        "No source batch PDFs matched the selected Impression Excel.",
                        MessageBoxImage.Information);

                summaryExcelPath = selectedExcelPath;
                files = OrderSourceBatchFiles(files, excelRowsByFile);
                totalWorkItems = files.Count;
            }
            else
            {
                files = OrderSourceBatchFiles(allTopLevelPdfs, null);
                summaryExcelPath = null;
                totalWorkItems = files.Count;
            }

            if (totalWorkItems == 0)
                throw new FileBreakingFlowException(
                    "No valid batch groups were found in the selected folder.",
                    MessageBoxImage.Information);
        }

        private static void CleanupPreviousRunPdfs(string baseFolder, bool deleteLegacySplitFiles)
        {
            var delOpts = new ParallelOptions
            {
                MaxDegreeOfParallelism = Math.Max(4, Environment.ProcessorCount)
            };

            DeleteSubfolderParallel(baseFolder, OutputFolderHelper.TwoPagesFolderName, delOpts);
            DeleteSubfolderParallel(baseFolder, OutputFolderHelper.MoreThanTwoPagesFolderName, delOpts);
            DeleteSubfolderParallel(baseFolder, "Processed_Source_PDF", delOpts);

            List<string> pdfsToDelete = new List<string>();
            foreach (var filePath in Directory.EnumerateFiles(baseFolder, "*.pdf", SearchOption.TopDirectoryOnly))
            {
                var fileName = Path.GetFileName(filePath);
                if (string.IsNullOrWhiteSpace(fileName))
                    continue;

                if (fileName.EndsWith("_FILEBREAKER_COMBINED.pdf", StringComparison.OrdinalIgnoreCase) ||
                    fileName.EndsWith("_FILEBREAKER_TWO_PAGES_COMBINED.pdf", StringComparison.OrdinalIgnoreCase) ||
                    fileName.EndsWith("_FILEBREAKER_MORE_THAN_TWO_PAGES_COMBINED.pdf", StringComparison.OrdinalIgnoreCase) ||
                    Regex.IsMatch(fileName, @"_FILEBREAKER_(?:TWO_PAGES|MORE_THAN_TWO_PAGES)_BATCH\d{3}\.pdf$", RegexOptions.IgnoreCase) ||
                    (deleteLegacySplitFiles && IsLegacySplitOutputFile(fileName)))
                {
                    pdfsToDelete.Add(filePath);
                }
            }

            Parallel.ForEach(
                pdfsToDelete,
                delOpts,
                fp =>
                {
                    try
                    {
                        File.SetAttributes(fp, FileAttributes.Normal);
                        File.Delete(fp);
                    }
                    catch
                    {
                        // locked files skipped
                    }
                });
        }

        private static void DeleteSubfolderParallel(string baseFolder, string subfolderName, ParallelOptions delOpts)
        {
            if (string.IsNullOrWhiteSpace(baseFolder) || string.IsNullOrWhiteSpace(subfolderName))
                return;

            var targetFolder = Path.Combine(baseFolder, subfolderName);
            if (!Directory.Exists(targetFolder))
                return;

            List<string> nestedFiles;
            try
            {
                nestedFiles = Directory
                    .EnumerateFiles(targetFolder, "*", SearchOption.AllDirectories)
                    .ToList();
            }
            catch
            {
                try
                {
                    Directory.Delete(targetFolder, true);
                }
                catch
                {
                    // ignored
                }

                return;
            }

            Parallel.ForEach(
                nestedFiles,
                delOpts,
                f =>
                {
                    try
                    {
                        File.SetAttributes(f, FileAttributes.Normal);
                        File.Delete(f);
                    }
                    catch
                    {
                        // ignored
                    }
                });

            try
            {
                Directory.Delete(targetFolder, true);
            }
            catch
            {
                // ignored
            }
        }

        private static bool IsLegacySplitOutputFile(string fileName)
        {
            return Regex.IsMatch(fileName, @"_RANGE_.*_\d+P\.pdf$", RegexOptions.IgnoreCase) ||
                   Regex.IsMatch(fileName, @"_\d{12}_\d+P\.pdf$", RegexOptions.IgnoreCase);
        }

        private static string MoveToBucket(string filePath, string baseFolder, string bucketName)
        {
            var targetFolder = Path.Combine(baseFolder, bucketName);
            Directory.CreateDirectory(targetFolder);

            var targetPath = Path.Combine(targetFolder, Path.GetFileName(filePath));
            var sourceFolder = Path.GetDirectoryName(filePath) ?? string.Empty;

            if (string.Equals(sourceFolder, targetFolder, StringComparison.OrdinalIgnoreCase))
                return filePath;

            if (File.Exists(targetPath))
                targetPath = GetUniqueFilePath(targetPath);

            File.Move(filePath, targetPath);
            return targetPath;
        }

        private static string BuildSingleBucketPdf(
            string baseFolder,
            string bucketFolderName,
            List<OrderedPdfFile> sourceFiles,
            string outputFileNameWithoutExtension)
        {
            if (string.IsNullOrWhiteSpace(baseFolder) ||
                string.IsNullOrWhiteSpace(bucketFolderName) ||
                sourceFiles == null ||
                sourceFiles.Count == 0)
            {
                return null;
            }

            var bucketFolder = Path.Combine(baseFolder, bucketFolderName);
            Directory.CreateDirectory(bucketFolder);

            var outputFileName = $"{SanitizeFileName(outputFileNameWithoutExtension)}.pdf";
            if (string.IsNullOrWhiteSpace(outputFileName) || outputFileName == ".pdf")
                outputFileName = "Combined.pdf";

            var outputPath = Path.Combine(bucketFolder, outputFileName);
            var orderedSourceFiles = sourceFiles
                .Where(x => x != null && !string.IsNullOrWhiteSpace(x.FilePath) && File.Exists(x.FilePath))
                .OrderBy(x => x.GlobalPackageSortNumber ?? int.MaxValue)
                .ThenBy(x => x.SourceFileSortNumber ?? int.MaxValue)
                .ThenBy(x => x.SequenceNumber ?? int.MaxValue)
                .ThenBy(x => x.FirstSourcePage ?? int.MaxValue)
                .ThenBy(x => x.SortOrder)
                .ThenBy(x => x.TieBreaker ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.FilePath, StringComparer.OrdinalIgnoreCase)
                .ToList();

            using (var combined = new PdfDocument())
            {
                foreach (var sourceFile in orderedSourceFiles)
                {
                    using var source = PdfReader.Open(sourceFile.FilePath, PdfDocumentOpenMode.Import);
                    for (int i = 0; i < source.PageCount; i++)
                        combined.AddPage(source.Pages[i]);
                }

                if (combined.PageCount == 0)
                    return null;

                if (File.Exists(outputPath))
                    File.Delete(outputPath);
                combined.Save(outputPath);
            }

            foreach (var file in orderedSourceFiles
                         .Select(x => x.FilePath)
                         .Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (string.Equals(file, outputPath, StringComparison.OrdinalIgnoreCase))
                    continue;

                try
                {
                    if (File.Exists(file))
                        File.Delete(file);
                }
                catch
                {
                    // best effort cleanup; keep processing even if one file is locked
                }
            }

            return outputPath;
        }

        private string CreateSummaryReport(
            string folder,
            string mappingExcelPath,
            string generatedImpressionExcelPath,
            int sourceFiles,
            int generatedFiles,
            int twoPagesOrLess,
            int moreThanTwoPages,
            int errors,
            List<string> sampleTwoPages,
            List<string> sampleMorePages)
        {
            if (!OutputFolderHelper.TryResolveWritableFolder(folder, "store file breaker summary", out var outputFolder))
                return null;

            var fileName = $"FileBreaker_{DateTime.Now:yyyyMMdd_HHmmss}.pdf";
            var filePath = Path.Combine(outputFolder, fileName);

            using var writer = new PdfReportWriter();
            writer.AddTitle("File Breaking", "Batch PDFs and impression summary");

            writer.AddSection("Folder Details", new[]
            {
                new KeyValuePair<string, string>("Source Folder", folder),
                new KeyValuePair<string, string>("Mapping / input Excel", mappingExcelPath ?? "-"),
                new KeyValuePair<string, string>("Generated Impression Excel", generatedImpressionExcelPath ?? "-"),
                new KeyValuePair<string, string>("Description", TxtDescription.Text ?? "-"),
                new KeyValuePair<string, string>("Source PDFs", sourceFiles.ToString())
            });

            writer.AddSection("Processing Breakdown", new[]
            {
                new KeyValuePair<string, string>("Bucketed batch PDFs", generatedFiles.ToString()),
                new KeyValuePair<string, string>("Two pages or fewer (file count)", twoPagesOrLess.ToString()),
                new KeyValuePair<string, string>("More than two pages (file count)", moreThanTwoPages.ToString()),
                new KeyValuePair<string, string>("Read/Split errors", errors.ToString())
            });

            if (sampleTwoPages.Count > 0)
                writer.AddBullets("Sample Two Page Files", sampleTwoPages);

            if (sampleMorePages.Count > 0)
                writer.AddBullets("Sample More Than Two Pages", sampleMorePages);

            writer.AddSection("Report Generated", new[]
            {
                new KeyValuePair<string, string>("Generated At", DateTime.Now.ToString("dd-MMM-yyyy HH:mm:ss")),
                new KeyValuePair<string, string>("Machine", Environment.MachineName)
            });

            writer.Save(filePath);
            return filePath;
        }

        private static Dictionary<string, List<ExcelImpressionRow>> LoadImpressionRowsByFile(string excelPath)
        {
            var result = new Dictionary<string, List<ExcelImpressionRow>>(StringComparer.OrdinalIgnoreCase);

            using var document = SpreadsheetDocument.Open(excelPath, false);
            var workbookPart = document.WorkbookPart;
            var sheet = workbookPart?.Workbook?.Sheets?.Elements<Sheet>().FirstOrDefault();
            if (workbookPart == null || sheet == null)
                return result;

            var sheetId = sheet.Id?.Value;
            if (string.IsNullOrWhiteSpace(sheetId))
                return result;

            if (!(workbookPart.GetPartById(sheetId) is WorksheetPart worksheetPart))
                return result;

            var sheetData = worksheetPart.Worksheet?.GetFirstChild<SheetData>();
            if (sheetData == null)
                return result;

            var rows = sheetData.Elements<Row>().ToList();
            if (rows.Count == 0)
                return result;

            var sharedStrings = workbookPart.SharedStringTablePart;
            var headerByColumn = BuildHeaderByColumn(rows[0], sharedStrings);
            var headerByIndex = BuildHeaderByIndex(rows[0], sharedStrings);
            if (headerByColumn.Count == 0 && headerByIndex.Count == 0)
                return result;

            var rowOrder = 0;
            foreach (var row in rows.Skip(1))
            {
                string pran = null;
                string fileName = null;
                var pages = new SortedSet<int>();
                var morePages = 0;

                var cellIndex = 0;
                foreach (var cell in row.Elements<Cell>())
                {
                    var currentIndex = cellIndex++;
                    var column = GetColumnName(cell.CellReference?.Value);
                    string header = null;
                    if (!string.IsNullOrWhiteSpace(column) && headerByColumn.TryGetValue(column, out var headerByName))
                    {
                        header = headerByName;
                    }
                    else if (headerByIndex.TryGetValue(currentIndex, out var headerByPos))
                    {
                        header = headerByPos;
                    }

                    if (string.IsNullOrWhiteSpace(header))
                        continue;

                    var value = GetCellText(cell, sharedStrings).Trim();
                    if (string.IsNullOrWhiteSpace(value))
                        continue;

                    if (string.Equals(header, "PRAN", StringComparison.OrdinalIgnoreCase))
                    {
                        pran = value;
                        continue;
                    }

                    if (string.Equals(header, "Filename", StringComparison.OrdinalIgnoreCase))
                    {
                        fileName = Path.GetFileName(value);
                        continue;
                    }

                    if (string.Equals(header, "More Pages", StringComparison.OrdinalIgnoreCase))
                    {
                        if (int.TryParse(value, out var parsedMore) && parsedMore > 0)
                            morePages = parsedMore;
                        continue;
                    }

                    if (TryGetPageNumber(header, out var pageNumber) && IsPageMarker(value))
                        pages.Add(pageNumber);
                }

                if (morePages > 0)
                {
                    var startPage = pages.Count == 0 ? MaxPageColumns + 1 : pages.Max() + 1;
                    for (int i = 0; i < morePages; i++)
                        pages.Add(startPage + i);
                }

                if (string.IsNullOrWhiteSpace(pran) || string.IsNullOrWhiteSpace(fileName) || pages.Count == 0)
                    continue;

                var normalizedPran = NormalizePran(pran);
                if (!string.IsNullOrWhiteSpace(normalizedPran))
                    pran = normalizedPran;

                if (!result.TryGetValue(fileName, out var fileRows))
                {
                    fileRows = new List<ExcelImpressionRow>();
                    result[fileName] = fileRows;
                }

                fileRows.Add(new ExcelImpressionRow
                {
                    FileName = fileName,
                    Pran = pran.Trim(),
                    Pages = pages.ToList(),
                    RowOrder = rowOrder
                });

                rowOrder++;
            }

            return result;
        }

        private static Dictionary<string, string> BuildHeaderByColumn(Row headerRow, SharedStringTablePart sharedStrings)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (headerRow == null)
                return map;

            foreach (var cell in headerRow.Elements<Cell>())
            {
                var column = GetColumnName(cell.CellReference?.Value);
                if (string.IsNullOrWhiteSpace(column))
                    continue;

                var header = GetCellText(cell, sharedStrings).Trim();
                if (string.IsNullOrWhiteSpace(header))
                    continue;

                map[column] = header;
            }

            return map;
        }

        private static Dictionary<int, string> BuildHeaderByIndex(Row headerRow, SharedStringTablePart sharedStrings)
        {
            var map = new Dictionary<int, string>();
            if (headerRow == null)
                return map;

            var index = 0;
            foreach (var cell in headerRow.Elements<Cell>())
            {
                var header = GetCellText(cell, sharedStrings).Trim();
                if (!string.IsNullOrWhiteSpace(header))
                    map[index] = header;

                index++;
            }

            return map;
        }

        private static string GetCellText(Cell cell, SharedStringTablePart sharedStrings)
        {
            if (cell == null)
                return string.Empty;

            if (cell.DataType?.Value == CellValues.SharedString)
            {
                if (int.TryParse(cell.InnerText, out var sharedIndex) &&
                    sharedStrings?.SharedStringTable != null &&
                    sharedIndex >= 0 &&
                    sharedIndex < sharedStrings.SharedStringTable.Count())
                {
                    return sharedStrings.SharedStringTable.ElementAt(sharedIndex).InnerText ?? string.Empty;
                }

                return cell.InnerText ?? string.Empty;
            }

            if (cell.DataType?.Value == CellValues.InlineString)
                return cell.InlineString?.InnerText ?? cell.InnerText ?? string.Empty;

            if (cell.DataType?.Value == CellValues.Boolean)
                return string.Equals(cell.CellValue?.Text, "1", StringComparison.Ordinal) ? "1" : "0";

            return cell.CellValue?.Text ?? cell.InnerText ?? string.Empty;
        }

        private static string GetColumnName(string cellReference)
        {
            if (string.IsNullOrWhiteSpace(cellReference))
                return string.Empty;

            var letters = new string(cellReference
                .TakeWhile(char.IsLetter)
                .ToArray());

            return letters.ToUpperInvariant();
        }

        public static List<PranPageSummary> Process(System.Data.DataTable table)
        {
            if (table == null)
                throw new ArgumentNullException(nameof(table));

            if (!table.Columns.Contains("PRAN"))
                throw new ArgumentException("PRAN column not found.", nameof(table));

            int pranIndex = table.Columns["PRAN"].Ordinal;
            int morePagesIndex = table.Columns.Contains("More Pages")
                ? table.Columns["More Pages"].Ordinal
                : -1;

            var pageColumns = new List<PageColumn>(table.Columns.Count);
            for (int i = 0; i < table.Columns.Count; i++)
            {
                if (i == pranIndex)
                    continue;

                if (TryGetPageNumber(table.Columns[i].ColumnName, out int pageNumber))
                    pageColumns.Add(new PageColumn(i, pageNumber));
            }

            var pageMap = new Dictionary<string, HashSet<int>>(StringComparer.Ordinal);

            foreach (System.Data.DataRow row in table.Rows)
            {
                object pranObj = row[pranIndex];
                if (pranObj == null || pranObj == DBNull.Value)
                    continue;

                string pran = pranObj.ToString();
                if (string.IsNullOrWhiteSpace(pran))
                    continue;

                pran = pran.Trim();

                if (!pageMap.TryGetValue(pran, out var pages))
                {
                    pages = new HashSet<int>();
                    pageMap[pran] = pages;
                }

                for (int i = 0; i < pageColumns.Count; i++)
                {
                    var pc = pageColumns[i];
                    if (IsPageMarker(row[pc.ColIndex]))
                        pages.Add(pc.PageNumber);
                }

                if (morePagesIndex >= 0)
                {
                    var morePages = ParsePositiveInt(row[morePagesIndex]);
                    if (morePages > 0)
                    {
                        var startPage = pages.Count == 0 ? MaxPageColumns + 1 : pages.Max() + 1;
                        for (int i = 0; i < morePages; i++)
                            pages.Add(startPage + i);
                    }
                }
            }

            var result = new List<PranPageSummary>(pageMap.Count);

            foreach (var kvp in pageMap)
            {
                var allPages = kvp.Value;
                if (allPages.Count == 0)
                    continue;

                int min = int.MaxValue;
                int max = int.MinValue;
                var displayPages = new List<int>();

                foreach (int page in allPages)
                {
                    if (page < min) min = page;
                    if (page > max) max = page;
                    if (page <= 100) displayPages.Add(page);
                }

                displayPages.Sort();

                result.Add(new PranPageSummary
                {
                    PRAN = kvp.Key,
                    StartPage = min,
                    EndPage = max,
                    TotalPages = allPages.Count,
                    Pages = displayPages
                });
            }

            return result;
        }

        private static bool TryGetPageNumber(string columnName, out int pageNumber)
        {
            pageNumber = 0;
            if (string.IsNullOrWhiteSpace(columnName))
                return false;

            string name = columnName.Trim();
            if (!name.EndsWith(" Page", StringComparison.OrdinalIgnoreCase))
                return false;

            string numberPart = name.Substring(0, name.Length - 5).Trim();
            return int.TryParse(
                       numberPart,
                       System.Globalization.NumberStyles.Integer,
                       System.Globalization.CultureInfo.InvariantCulture,
                       out pageNumber)
                   && pageNumber > 0;
        }

        private static int ParsePositiveInt(object value)
        {
            if (value == null || value == DBNull.Value)
                return 0;

            if (value is int intVal)
                return Math.Max(0, intVal);

            var text = value.ToString()?.Trim();
            return int.TryParse(text, out var parsed) && parsed > 0 ? parsed : 0;
        }

        private static bool IsPageMarker(object value)
        {
            if (value == null || value == DBNull.Value)
                return false;

            switch (value)
            {
                case bool boolVal:
                    return boolVal;
                case byte byteVal:
                    return byteVal == 1;
                case sbyte sbyteVal:
                    return sbyteVal == 1;
                case short shortVal:
                    return shortVal == 1;
                case ushort ushortVal:
                    return ushortVal == 1;
                case int intVal:
                    return intVal == 1;
                case uint uintVal:
                    return uintVal == 1;
                case long longVal:
                    return longVal == 1;
                case ulong ulongVal:
                    return ulongVal == 1;
                case decimal decimalVal:
                    return decimalVal == 1m;
                case double doubleVal:
                    return doubleVal == 1d;
                case float floatVal:
                    return floatVal == 1f;
                case string stringVal:
                    return string.Equals(stringVal.Trim(), "1", StringComparison.Ordinal) ||
                           string.Equals(stringVal.Trim(), "TRUE", StringComparison.OrdinalIgnoreCase);
                default:
                    return false;
            }
        }

        private readonly struct PageColumn
        {
            public readonly int ColIndex;
            public readonly int PageNumber;

            public PageColumn(int colIndex, int pageNumber)
            {
                ColIndex = colIndex;
                PageNumber = pageNumber;
            }
        }

        private sealed class ExcelImpressionRow
        {
            public string FileName { get; set; }
            public string Pran { get; set; }
            public List<int> Pages { get; set; } = new List<int>();
            public int RowOrder { get; set; }
        }

        private sealed class PranSlice
        {
            public string Pran { get; set; }
            public int FirstPage { get; set; }
            public List<int> Pages { get; set; } = new List<int>();
            public int RowOrder { get; set; }
        }

        private sealed class SplitInputFile
        {
            public string FilePath { get; set; }
            public string BatchKey { get; set; }
            public string Pran { get; set; }
            public int PageCount { get; set; }
        }

        private sealed class SplitBatchGroup
        {
            public string BatchKey { get; set; }
            public List<SplitInputFile> Files { get; set; } = new List<SplitInputFile>();
        }

        private sealed class BreakResult
        {
            public int GeneratedFiles { get; set; }
            public int TwoPagesOrLess { get; set; }
            public int MoreThanTwoPages { get; set; }
            public List<string> SampleTwoPages { get; } = new List<string>();
            public List<string> SampleMorePages { get; } = new List<string>();
            public List<OrderedPdfFile> TwoPagesFiles { get; } = new List<OrderedPdfFile>();
            public List<OrderedPdfFile> MoreThanTwoPagesFiles { get; } = new List<OrderedPdfFile>();
        }

        private sealed class OrderedPdfFile
        {
            private OrderedPdfFile(
                string filePath,
                string sourcePdfPath,
                List<int> sourcePages,
                int sortOrder,
                string tieBreaker,
                int? sequenceNumber)
            {
                FilePath = filePath;
                SourcePdfPath = sourcePdfPath;
                SourcePages = sourcePages;
                SortOrder = sortOrder;
                TieBreaker = tieBreaker;
                SequenceNumber = sequenceNumber;
            }

            public static OrderedPdfFile FromFile(string filePath, int sortOrder, string tieBreaker, int? sequenceNumber) =>
                new OrderedPdfFile(filePath, null, null, sortOrder, tieBreaker, sequenceNumber);

            /// <summary>Add pages from an existing batch PDF without writing a per-PRAN file to disk.</summary>
            public static OrderedPdfFile FromSourcePages(
                string sourcePdfPath,
                List<int> pages,
                int sortOrder,
                string tieBreaker,
                int? sequenceNumber) =>
                new OrderedPdfFile(
                    null,
                    sourcePdfPath,
                    pages == null ? null : new List<int>(pages),
                    sortOrder,
                    tieBreaker,
                    sequenceNumber);

            public string FilePath { get; }
            public string SourcePdfPath { get; }
            public List<int> SourcePages { get; }

            public bool IsSourcePageSlice =>
                !string.IsNullOrWhiteSpace(SourcePdfPath) && SourcePages != null && SourcePages.Count > 0;

            public int? SourceFileSortNumber => TryExtractSourceFileSortNumber(SourcePdfPath ?? FilePath);
            public int? GlobalPackageSortNumber
            {
                get
                {
                    var sourceStart = SourceFileSortNumber;
                    if (sourceStart.HasValue && SortOrder >= 0)
                        return sourceStart.Value + SortOrder;

                    return SequenceNumber;
                }
            }

            public int? FirstSourcePage => SourcePages == null || SourcePages.Count == 0
                ? (int?)null
                : SourcePages.Where(p => p > 0).OrderBy(p => p).FirstOrDefault();
            public int SortOrder { get; }
            public string TieBreaker { get; }
            public int? SequenceNumber { get; }
        }

        private static int? TryExtractSourceFileSortNumber(string path)
        {
            if (TryExtractSourceFileRangeNumbers(path, out var rangeStart, out _))
                return rangeStart;

            return TryExtractSourceFileSortNumberLegacyFallback(path);
        }

        private static int? TryExtractSourceFileRangeEnd(string path)
        {
            return TryExtractSourceFileRangeNumbers(path, out _, out var rangeEnd)
                ? rangeEnd
                : (int?)null;
        }

        private static bool TryExtractSourceFileRangeNumbers(string path, out int rangeStart, out int rangeEnd)
        {
            rangeStart = 0;
            rangeEnd = 0;

            var name = Path.GetFileNameWithoutExtension(path ?? string.Empty);
            if (string.IsNullOrWhiteSpace(name))
                return false;

            var categoryRangeMatch = Regex.Match(
                name,
                @"(?:NONSUBSCRIBER|NONSUBSCRIBERS|SUBSCRIBER|SUBSCRIBERS|SCHEME).*?_(?<start>\d{1,9})_(?<end>\d{1,9})$",
                RegexOptions.IgnoreCase);
            if (categoryRangeMatch.Success &&
                int.TryParse(categoryRangeMatch.Groups["start"]?.Value, out rangeStart) &&
                int.TryParse(categoryRangeMatch.Groups["end"]?.Value, out rangeEnd) &&
                rangeStart > 0 &&
                rangeEnd > 0)
            {
                return true;
            }

            var rangeMatch = Regex.Match(name, @"_(?<start>\d{1,9})_(?<end>\d{1,9})$", RegexOptions.IgnoreCase);
            if (rangeMatch.Success &&
                int.TryParse(rangeMatch.Groups["start"]?.Value, out rangeStart) &&
                int.TryParse(rangeMatch.Groups["end"]?.Value, out rangeEnd) &&
                rangeStart > 0 &&
                rangeEnd > 0)
            {
                return true;
            }

            var rangeMatches = Regex.Matches(name, @"(?:^|_)(?<start>\d{1,9})_(?<end>\d{1,9})(?:$|_)")
                .Cast<Match>()
                .ToList();
            rangeMatch = rangeMatches.Count == 0 ? null : rangeMatches[rangeMatches.Count - 1];
            if (rangeMatch != null &&
                int.TryParse(rangeMatch.Groups["start"]?.Value, out rangeStart) &&
                int.TryParse(rangeMatch.Groups["end"]?.Value, out rangeEnd) &&
                rangeStart > 0 &&
                rangeEnd > 0)
            {
                return true;
            }

            return false;
        }

        private static int? TryExtractSourceFileSortNumberLegacyFallback(string path)
        {
            var name = Path.GetFileNameWithoutExtension(path ?? string.Empty);
            if (string.IsNullOrWhiteSpace(name))
                return null;

            if (TryExtractSourceFileRangeNumbers(path, out var rangeStart, out _))
                return rangeStart;

            var numbers = Regex.Matches(name, @"\d{1,9}")
                .Cast<Match>()
                .Select(m => int.TryParse(m.Value, out var n) ? n : 0)
                .Where(n => n > 0)
                .ToList();
            return numbers.Count == 0 ? (int?)null : numbers[numbers.Count - 1];
        }

        private static int? TryExtractSequenceNumberFromSourceSlice(
            PdfDocument doc,
            List<int> pages,
            IList<string> sourcePageTexts)
        {
            if (doc == null || pages == null || pages.Count == 0)
                return null;

            try
            {
                var orderedPages = pages
                    .Where(p => p > 0 && p <= doc.PageCount)
                    .Distinct()
                    .OrderBy(p => p)
                    .Take(3)
                    .ToList();
                if (orderedPages.Count == 0)
                    return null;

                foreach (var pageNumber in orderedPages)
                {
                    var text = sourcePageTexts != null && pageNumber - 1 < sourcePageTexts.Count
                        ? sourcePageTexts[pageNumber - 1]
                        : ExtractPageText(doc.Pages[pageNumber - 1]);
                    if (TryParseSequenceNumberFromText(text, out var parsed))
                        return parsed;
                }
            }
            catch
            {
                // ignore
            }

            return null;
        }

        private static int? TryExtractSequenceNumber(string pdfPath)
        {
            if (string.IsNullOrWhiteSpace(pdfPath) || !File.Exists(pdfPath))
                return null;

            try
            {
                using var doc = PdfReader.Open(pdfPath, PdfDocumentOpenMode.Import);
                if (doc.PageCount == 0)
                    return null;

                // Prefer Poppler/pdftotext when present (more reliable for Crystal PDFs).
                // Fallback to PdfSharp content-stream extraction if pdftotext is unavailable.
                var pages = PdfTextExtractor.ExtractPages(
                    pdfPath,
                    doc.PageCount,
                    pageIndex => ExtractPageText(doc.Pages[pageIndex]));

                var firstPageText = pages.Count > 0 ? pages[0] : string.Empty;
                if (TryParseSequenceNumberFromText(firstPageText, out var parsed))
                    return parsed;

                // Some PDFs place PKG/ROW marker on the second page (rare); try a couple pages.
                var limit = Math.Min(pages.Count, 3);
                for (int i = 1; i < limit; i++)
                {
                    if (TryParseSequenceNumberFromText(pages[i], out parsed))
                        return parsed;
                }

                return null;
            }
            catch
            {
                return null;
            }
        }

        private static bool TryParseSequenceNumberFromText(string text, out int number)
        {
            number = 0;
            if (string.IsNullOrWhiteSpace(text))
                return false;

            var normalized = Regex.Replace(text, @"\s+", " ");

            var match = PackageNumberNearLabelRegex.Match(normalized);
            if (match.Success &&
                int.TryParse(match.Groups["num"]?.Value, out number) &&
                number > 0)
            {
                return true;
            }

            match = SequenceNumberRegex.Match(normalized);
            if (!match.Success)
                return false;

            return int.TryParse(match.Groups["num"]?.Value, out number) && number > 0;
        }
    }

    public class PranPageSummary
    {
        public string PRAN { get; set; }
        public int StartPage { get; set; }
        public int EndPage { get; set; }
        public int TotalPages { get; set; }
        public List<int> Pages { get; set; }
    }
}
