using NSDL_Protean_DNF.Infrastructure;
using NSDL_Protean_DNF.Services;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace NSDL_Protean_DNF
{
    /// <summary>
    /// Interaction logic for ReportImpressionPage.xaml
    /// </summary>
    public partial class ReportImpressionPage : Page
    {
        private const string LogTag = "Report Impression";
        private static readonly Regex ImportIdTokenRegex = new Regex(
            @"\b(?:SUBSCRIBERS|SUBSCRIBER|NONSUBSCRIBERS|NONSUBSCRIBER)\b_(?<id>\d+)\b",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private readonly StateImportCountsService _stateCounts = new StateImportCountsService();
        private readonly CentralImportCountsService _centralCounts = new CentralImportCountsService();

        public ReportImpressionPage()
        {
            InitializeComponent();
            TxtOutputFolder.Text = OutputFolderHelper.ReportsImpressionPath;
        }

        private void BrowseSource_Click(object sender, RoutedEventArgs e)
        {
            using var dialog = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = "Select the folder with generated PDFs"
            };

            if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK &&
                !string.IsNullOrWhiteSpace(dialog.SelectedPath))
            {
                TxtSourceFolder.Text = dialog.SelectedPath;
            }
        }

        private void BrowseOutput_Click(object sender, RoutedEventArgs e)
        {
            using var dialog = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = "Select output folder for impression reports"
            };

            if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK &&
                !string.IsNullOrWhiteSpace(dialog.SelectedPath))
            {
                TxtOutputFolder.Text = dialog.SelectedPath;
            }
        }

        private async void GenerateReport_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TxtSourceFolder.Text) || !Directory.Exists(TxtSourceFolder.Text))
            {
                MessageBox.Show("Please select a valid source folder.", "Impression", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var outputFolder = ResolveOutputFolder();
            if (string.IsNullOrWhiteSpace(outputFolder))
                return;

            var includeSubfolders = ChkIncludeSubfolders.IsChecked == true;
            var searchOption = includeSubfolders ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
            string sourceFolder = (TxtSourceFolder.Text ?? string.Empty).Trim();
            string customDescription = TxtDescription.Text?.Trim();

            List<string> files;
            try
            {
                files = Directory.EnumerateFiles(sourceFolder, "*.pdf", searchOption).ToList();
            }
            catch (Exception ex)
            {
                LogHelper.LogError(LogTag, ex);
                MessageBox.Show("Unable to read PDF files from the selected folder.", "Impression", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            if (files.Count == 0)
            {
                MessageBox.Show("No PDF files were found in the selected folder.", "Impression", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var stateImportIds = new HashSet<long>();
            var centralImportIds = new HashSet<long>();
            foreach (var file in files)
            {
                if (TryExtractImportIdFromFileName(file, out var importId) && importId > 0)
                {
                    if (LooksLikeCentralFile(file))
                        centralImportIds.Add(importId);
                    else
                        stateImportIds.Add(importId);
                }
            }

            SetGenerationUiRunning(true);
            ShowGenerationProgress(0, "Preparing impression scan...");

            List<ImpressionRow> rows = null;
            var errors = 0;
            var generatedDate = DateTime.Now.ToString("dd-MM-yyyy");
            var fileName = $"Impression_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";
            var filePath = Path.Combine(outputFolder, fileName);

            try
            {
                var scanResult = await Task.Run(() =>
                {
                    var collectedRows = new ConcurrentBag<ImpressionRow>();
                    var scanErrors = 0;
                    var processed = 0;
                    var total = files.Count;
                    var parallelism = Math.Max(1, Environment.ProcessorCount);
                    ReportGenerationProgress(1, $"Scanning PDFs (0/{total})...");

                    Parallel.ForEach(
                        files,
                        new ParallelOptions { MaxDegreeOfParallelism = parallelism },
                        file =>
                        {
                            try
                            {
                                var folder = Path.GetDirectoryName(file) ?? sourceFolder;
                                var type = ImpressionReportGenerator.DeriveTypeFromFileName(file, folder);
                                var description = string.IsNullOrWhiteSpace(customDescription)
                                    ? ImpressionReportGenerator.ResolveDescriptionFromFileName(file)
                                    : customDescription;

                                if (string.IsNullOrWhiteSpace(description))
                                    description = Path.GetFileNameWithoutExtension(file);

                                foreach (var row in ImpressionReportGenerator.BuildImpressionRows(file, type, description, generatedDate))
                                    collectedRows.Add(row);
                            }
                            catch
                            {
                                Interlocked.Increment(ref scanErrors);
                            }

                            var done = Interlocked.Increment(ref processed);
                            var percent = Math.Max(1, Math.Min(90, (done * 90) / Math.Max(1, total)));
                            var currentFile = Path.GetFileName(file) ?? file;
                            ReportGenerationProgress(percent, $"Scanning PDFs ({done}/{total}): {currentFile}");
                        });

                    ReportGenerationProgress(92, "Writing Impression Excel...");
                    var rows = collectedRows.ToList();
                    ImpressionReportGenerator.WriteWorkbook(filePath, rows);
                    ReportGenerationProgress(100, "Impression Excel completed.");

                    return new { Rows = rows, Errors = scanErrors };
                });

                rows = scanResult.Rows;
                errors = scanResult.Errors;
            }
            catch (Exception ex)
            {
                LogHelper.LogError(LogTag, ex);
                MessageBox.Show("Failed to generate impression excel. Please review logs.", "Impression", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
            finally
            {
                SetGenerationUiRunning(false);
                HideGenerationProgress();
            }

            LblTotalFiles.Text = files.Count.ToString();
            LblTwoPages.Text = rows.Count.ToString();
            LblMorePages.Text = rows.Count(r => r.MoreThanHundredPages > 0).ToString();
            LblErrors.Text = errors.ToString();
            LblImportCounters.Text = BuildCountsSummary(stateImportIds, centralImportIds);

            MessageBox.Show($"Excel created:\n{filePath}", "Impression", MessageBoxButton.OK, MessageBoxImage.Information);
            LogHelper.LogInfo(LogTag, $"Impression excel generated at '{filePath}' with {rows.Count} PRAN rows.");
        }

        private void SetGenerationUiRunning(bool isRunning)
        {
            BtnGenerateExcel.IsEnabled = !isRunning;
            ChkIncludeSubfolders.IsEnabled = !isRunning;
            TxtSourceFolder.IsReadOnly = isRunning;
            TxtOutputFolder.IsReadOnly = isRunning;
            TxtDescription.IsReadOnly = isRunning;
        }

        private void ShowGenerationProgress(int percent, string message)
        {
            ImpressionProgress.Visibility = Visibility.Visible;
            LblImpressionProgress.Visibility = Visibility.Visible;
            ImpressionProgress.Value = Math.Max(0, Math.Min(100, percent));
            LblImpressionProgress.Text = message ?? string.Empty;
        }

        private void HideGenerationProgress()
        {
            ImpressionProgress.Visibility = Visibility.Collapsed;
            LblImpressionProgress.Visibility = Visibility.Collapsed;
            ImpressionProgress.Value = 0;
            LblImpressionProgress.Text = string.Empty;
        }

        private void ReportGenerationProgress(int percent, string message)
        {
            Dispatcher.BeginInvoke(new Action(() => ShowGenerationProgress(percent, message)));
        }

        private string ResolveOutputFolder()
        {
            var preferred = string.IsNullOrWhiteSpace(TxtOutputFolder.Text)
                ? OutputFolderHelper.ReportsImpressionPath
                : TxtOutputFolder.Text.Trim();

            if (OutputFolderHelper.TryResolveWritableFolder(preferred, "store impression reports", out var resolved))
                return resolved;

            return null;
        }

        private static bool TryExtractImportIdFromFileName(string filePath, out long importId)
        {
            importId = 0;
            var name = Path.GetFileNameWithoutExtension(filePath ?? string.Empty);
            if (string.IsNullOrWhiteSpace(name))
                return false;

            // Ignore range exports; they are not tied to a single import token in name.
            if (name.IndexOf("RANGE", StringComparison.OrdinalIgnoreCase) >= 0)
                return false;

            var match = ImportIdTokenRegex.Match(name);
            return match.Success && long.TryParse(match.Groups["id"]?.Value, out importId) && importId > 0;
        }

        private static bool LooksLikeCentralFile(string filePath)
        {
            var name = Path.GetFileName(filePath ?? string.Empty);
            if (string.IsNullOrWhiteSpace(name))
                return false;
            return name.StartsWith("CENTRAL_", StringComparison.OrdinalIgnoreCase) ||
                   name.IndexOf("_CENTRAL_", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private string BuildCountsSummary(HashSet<long> stateImportIds, HashSet<long> centralImportIds)
        {
            // If no import IDs can be derived from filenames, keep UI stable.
            if ((stateImportIds == null || stateImportIds.Count == 0) &&
                (centralImportIds == null || centralImportIds.Count == 0))
            {
                return "No ImportId tokens detected in file names.\n" +
                       "Expected patterns like: STATE_T1_SUBSCRIBER_<ImportId>_... or CENTRAL_T2_NONSUBSCRIBER_<ImportId>_...";
            }

            var parts = new List<string>();

            if (stateImportIds != null && stateImportIds.Count > 0)
            {
                var sum = SumCounts(stateImportIds, isCentral: false);
                parts.Add("STATE:\n" + FormatCounts(sum));
            }

            if (centralImportIds != null && centralImportIds.Count > 0)
            {
                var sum = SumCounts(centralImportIds, isCentral: true);
                parts.Add("CENTRAL:\n" + FormatCounts(sum));
            }

            return string.Join("\n\n", parts);
        }

        private StateImportCountsService.Counts SumCounts(IEnumerable<long> importIds, bool isCentral)
        {
            var t1Sub = 0; var t1Non = 0; var t1Scheme = 0;
            var t2Sub = 0; var t2Non = 0; var t2Scheme = 0;

            foreach (var id in (importIds ?? Array.Empty<long>()).Distinct().Where(x => x > 0))
            {
                try
                {
                    if (isCentral)
                    {
                        var c = _centralCounts.GetCounts(id);
                        t1Sub += c.T1Subscriber; t1Non += c.T1NonSubscriber; t1Scheme += c.T1Scheme;
                        t2Sub += c.T2Subscriber; t2Non += c.T2NonSubscriber; t2Scheme += c.T2Scheme;
                    }
                    else
                    {
                        var c = _stateCounts.GetCounts(id);
                        t1Sub += c.T1Subscriber; t1Non += c.T1NonSubscriber; t1Scheme += c.T1Scheme;
                        t2Sub += c.T2Subscriber; t2Non += c.T2NonSubscriber; t2Scheme += c.T2Scheme;
                    }
                }
                catch (Exception ex)
                {
                    LogHelper.LogWarning(LogTag, $"Import count fetch failed for ImportId={id} (Central={isCentral}). {ex.Message}");
                }
            }

            return new StateImportCountsService.Counts(t1Sub, t1Non, t1Scheme, t2Sub, t2Non, t2Scheme);
        }

        private static string FormatCounts(StateImportCountsService.Counts c)
        {
            var t1 = c.Tier1Total;
            var t2 = c.Tier2Total;
            var total = t1 + t2;

            return
                $"Tier 1  - Subscriber: {c.T1Subscriber}, Non-Subscriber: {c.T1NonSubscriber}, Scheme: {c.T1Scheme}, Total: {t1}\n" +
                $"Tier 2  - Subscriber: {c.T2Subscriber}, Non-Subscriber: {c.T2NonSubscriber}, Scheme: {c.T2Scheme}, Total: {t2}\n" +
                $"GRAND TOTAL: {total}";
        }
    }

    public sealed class ImpressionWindow : Window
    {
        public ImpressionWindow()
        {
            Title = "Impression";
            Width = 1120;
            Height = 760;
            MinWidth = 980;
            MinHeight = 620;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Content = new ReportImpressionPage();
        }
    }
}
