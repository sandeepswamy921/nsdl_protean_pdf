using NSDL_Protean_DNF.Infrastructure;
using NSDL_Protean_DNF.Services;
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace NSDL_Protean_DNF
{
    /// <summary>
    /// Interaction logic for ReportStatePage.xaml
    /// </summary>
    public partial class ReportStatePage : Page
    {
        private const string LogTag = "Report State";
        private readonly StateTier1SchemeCrystalService _service = new StateTier1SchemeCrystalService();
        private readonly StateImportCountsService _countsService = new StateImportCountsService();
        private List<StateImportSummary> _imports = new List<StateImportSummary>();

        public ReportStatePage()
        {
            InitializeComponent();
            TxtOutputFolder.Text = OutputFolderHelper.ReportsStatePath;
            LoadImports();
        }

        private void LoadImports()
        {
            try
            {
                _imports = FetchImports();
                ImportCombo.ItemsSource = _imports;
                if (_imports.Count > 0)
                    ImportCombo.SelectedIndex = 0;
                else
                    LblImportMeta.Text = "No state imports available yet.";
            }
            catch (Exception ex)
            {
                LogHelper.LogError(LogTag, ex);
                MessageBox.Show("Failed to load state imports. Please try again.", "State Reports", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private List<StateImportSummary> FetchImports()
        {
            var list = new List<StateImportSummary>();
            var datasets = _service.LoadEligibleDatasets();

            foreach (var item in datasets)
            {
                list.Add(new StateImportSummary
                {
                    ImportId = item.ImportId,
                    Description = string.IsNullOrWhiteSpace(item.Description) ? $"Import #{item.ImportId}" : item.Description,
                    TimeStamp = item.TimeStamp
                });
            }

            return list;
        }

        private void ImportCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ImportCombo.SelectedItem is not StateImportSummary selected)
                return;

            LblImportMeta.Text = $"{selected.Description} - Imported {FormatDate(selected.TimeStamp)}";

            try
            {
                var counts = _service.GetSubscriberDocumentCounts(selected.ImportId);
                selected.Tier1Count = counts.T1;
                selected.Tier2Count = counts.T2;
                selected.Tier2TaxCount = counts.T3;
                selected.UpsCount = counts.T4;
                selected.TotalCount = counts.Total;

                LblTier1Count.Text = selected.Tier1Count.ToString();
                LblTier2Count.Text = selected.Tier2Count.ToString();
                LblTier2TaxCount.Text = selected.Tier2TaxCount.ToString();
                LblUpsCount.Text = selected.UpsCount.ToString();
                LblTotalCount.Text = selected.TotalCount.ToString();

                var tierCounts = _countsService.GetCounts(selected.ImportId);

                var sub = tierCounts.ForCategory(StateImportCountsService.Category.Subscriber);
                var nonSub = tierCounts.ForCategory(StateImportCountsService.Category.NonSubscriber);
                var scheme = tierCounts.ForCategory(StateImportCountsService.Category.Scheme);

                LblSubT1.Text = sub.Tier1Display.ToString();
                LblSubT2.Text = sub.Tier2Display.ToString();
                LblSubTotal.Text = sub.TotalDisplay.ToString();

                LblNonSubT1.Text = nonSub.Tier1Display.ToString();
                LblNonSubT2.Text = nonSub.Tier2Display.ToString();
                LblNonSubTotal.Text = nonSub.TotalDisplay.ToString();

                LblSchemeT1.Text = scheme.Tier1Display.ToString();
                LblSchemeT2.Text = scheme.Tier2Display.ToString();
                LblSchemeTotal.Text = scheme.TotalDisplay.ToString();

                LblTier1Total.Text = tierCounts.Tier1Total.ToString();
                LblTier2Total.Text = tierCounts.Tier2Total.ToString();
                LblFinalTotal.Text = (tierCounts.Tier1Total + tierCounts.Tier2Total).ToString();
            }
            catch (Exception ex)
            {
                LogHelper.LogError(LogTag, ex);
                MessageBox.Show("Failed to load tier counts for the selected import.", "State Reports", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void BrowseOutput_Click(object sender, RoutedEventArgs e)
        {
            using var dialog = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = "Select output folder for state reports"
            };

            if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK &&
                !string.IsNullOrWhiteSpace(dialog.SelectedPath))
            {
                TxtOutputFolder.Text = dialog.SelectedPath;
            }
        }

        private void GenerateReport_Click(object sender, RoutedEventArgs e)
        {
            if (ImportCombo.SelectedItem is not StateImportSummary selected)
            {
                MessageBox.Show("Please select an import batch.", "State Reports", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var outputFolder = ResolveOutputFolder();
            if (string.IsNullOrWhiteSpace(outputFolder))
                return;

            var fileName = $"State_Report_{selected.ImportId}_{DateTime.Now:yyyyMMdd_HHmmss}.pdf";
            var filePath = Path.Combine(outputFolder, fileName);

            try
            {
                using var writer = new PdfReportWriter();
                writer.AddTitle("State Government Schemes Report", $"Import #{selected.ImportId}");
                writer.AddSection("Import Details", new[]
                {
                    new KeyValuePair<string, string>("Description", selected.Description),
                    new KeyValuePair<string, string>("Imported On", FormatDate(selected.TimeStamp))
                });
                writer.AddSection("Active PRAN Counts", new[]
                {
                    new KeyValuePair<string, string>("Tier 1 Active", selected.Tier1Count.ToString()),
                    new KeyValuePair<string, string>("Tier 2 Active", selected.Tier2Count.ToString()),
                    new KeyValuePair<string, string>("Tier 2 Tax Saver", selected.Tier2TaxCount.ToString()),
                    new KeyValuePair<string, string>("UPS Active", selected.UpsCount.ToString()),
                    new KeyValuePair<string, string>("Total PRANs", selected.TotalCount.ToString())
                });
                writer.AddSection("Report Generated", new[]
                {
                    new KeyValuePair<string, string>("Generated At", DateTime.Now.ToString("dd-MMM-yyyy HH:mm:ss")),
                    new KeyValuePair<string, string>("Machine", Environment.MachineName)
                });

                writer.Save(filePath);

                MessageBox.Show($"Report created:\n{filePath}", "State Reports", MessageBoxButton.OK, MessageBoxImage.Information);
                LogHelper.LogInfo(LogTag, $"State report generated at '{filePath}'.");
            }
            catch (Exception ex)
            {
                LogHelper.LogError(LogTag, ex);
                MessageBox.Show("Failed to generate report. Please review logs.", "State Reports", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private string ResolveOutputFolder()
        {
            var preferred = string.IsNullOrWhiteSpace(TxtOutputFolder.Text)
                ? OutputFolderHelper.ReportsStatePath
                : TxtOutputFolder.Text.Trim();

            if (OutputFolderHelper.TryResolveWritableFolder(preferred, "store state reports", out var resolved))
                return resolved;

            return null;
        }

        private static string FormatDate(DateTime timestamp)
        {
            if (timestamp == DateTime.MinValue)
                return "Unknown";

            return timestamp.ToString("dd-MMM-yyyy HH:mm:ss");
        }

        private sealed class StateImportSummary
        {
            public long ImportId { get; set; }
            public string Description { get; set; }
            public DateTime TimeStamp { get; set; }
            public int Tier1Count { get; set; }
            public int Tier2Count { get; set; }
            public int Tier2TaxCount { get; set; }
            public int UpsCount { get; set; }
            public int TotalCount { get; set; }

            public string DisplayName
            {
                get
                {
                    var date = TimeStamp == DateTime.MinValue ? "Unknown date" : TimeStamp.ToString("dd-MMM-yyyy");
                    return $"{ImportId} - {Description} ({date})";
                }
            }
        }
    }
}
