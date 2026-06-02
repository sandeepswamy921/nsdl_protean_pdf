using Microsoft.Data.SqlClient;
using NSDL_Protean_DNF.Infrastructure;
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace NSDL_Protean_DNF
{
    /// <summary>
    /// Interaction logic for ReportApyPage.xaml
    /// </summary>
    public partial class ReportApyPage : Page
    {
        private const string LogTag = "Report APY";
        private List<ApyImportSummary> _imports = new List<ApyImportSummary>();

        public ReportApyPage()
        {
            InitializeComponent();
            TxtOutputFolder.Text = OutputFolderHelper.ReportsApyPath;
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
                    LblImportMeta.Text = "No imports available yet.";
            }
            catch (Exception ex)
            {
                LogHelper.LogError(LogTag, ex);
                MessageBox.Show("Failed to load APY imports. Please try again.", "APY Reports", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private List<ApyImportSummary> FetchImports()
        {
            var list = new List<ApyImportSummary>();

            using var cn = Db.Open();
            using var cmd = new SqlCommand(@"
SELECT 
    ih.Id,
    ih.Description,
    ih.TimeStamp,
    ISNULL(pm.InlandFiles,0) AS InlandCount,
    ISNULL(pa.A4Files,0) AS A4Count
FROM ImportHistory ih
LEFT JOIN
(
    SELECT ImportId, COUNT(*) InlandFiles
    FROM PRAN_MASTER
    GROUP BY ImportId
) pm ON ih.Id = pm.ImportId
LEFT JOIN
(
    SELECT ImportId, COUNT(*) A4Files
    FROM PRAN_MASTER_A4
    GROUP BY ImportId
) pa ON ih.Id = pa.ImportId
ORDER BY ih.Id DESC", cn);

            using var rdr = cmd.ExecuteReader();
            while (rdr.Read())
            {
                var importId = rdr.GetInt64(0);
                var description = rdr.IsDBNull(1) ? $"Import #{importId}" : rdr.GetString(1);
                var timestamp = rdr.IsDBNull(2) ? DateTime.MinValue : rdr.GetDateTime(2);

                list.Add(new ApyImportSummary
                {
                    ImportId = importId,
                    Description = description,
                    TimeStamp = timestamp,
                    InlandCount = rdr.IsDBNull(3) ? 0 : rdr.GetInt32(3),
                    A4Count = rdr.IsDBNull(4) ? 0 : rdr.GetInt32(4)
                });
            }

            return list;
        }

        private void ImportCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ImportCombo.SelectedItem is not ApyImportSummary selected)
                return;

            LblImportMeta.Text = $"{selected.Description} - Imported {FormatDate(selected.TimeStamp)}";
            LblInlandCount.Text = selected.InlandCount.ToString();
            LblA4Count.Text = selected.A4Count.ToString();
            LblTotalCount.Text = selected.TotalCount.ToString();
        }

        private void BrowseOutput_Click(object sender, RoutedEventArgs e)
        {
            using var dialog = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = "Select output folder for APY reports"
            };

            if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK &&
                !string.IsNullOrWhiteSpace(dialog.SelectedPath))
            {
                TxtOutputFolder.Text = dialog.SelectedPath;
            }
        }

        private void GenerateReport_Click(object sender, RoutedEventArgs e)
        {
            if (ImportCombo.SelectedItem is not ApyImportSummary selected)
            {
                MessageBox.Show("Please select an import batch.", "APY Reports", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var outputFolder = ResolveOutputFolder();
            if (string.IsNullOrWhiteSpace(outputFolder))
                return;

            var fileName = $"APY_Report_{selected.ImportId}_{DateTime.Now:yyyyMMdd_HHmmss}.pdf";
            var filePath = Path.Combine(outputFolder, fileName);

            try
            {
                using var writer = new PdfReportWriter();
                writer.AddTitle("Atal Pension Yojana Report", $"Import #{selected.ImportId}");
                writer.AddSection("Import Details", new[]
                {
                    new KeyValuePair<string, string>("Description", selected.Description),
                    new KeyValuePair<string, string>("Imported On", FormatDate(selected.TimeStamp))
                });
                writer.AddSection("PRAN Counts", new[]
                {
                    new KeyValuePair<string, string>("Inland PRANs", selected.InlandCount.ToString()),
                    new KeyValuePair<string, string>("A4 PRANs", selected.A4Count.ToString()),
                    new KeyValuePair<string, string>("Total PRANs", selected.TotalCount.ToString())
                });
                writer.AddSection("Report Generated", new[]
                {
                    new KeyValuePair<string, string>("Generated At", DateTime.Now.ToString("dd-MMM-yyyy HH:mm:ss")),
                    new KeyValuePair<string, string>("Machine", Environment.MachineName)
                });

                writer.Save(filePath);

                MessageBox.Show($"Report created:\n{filePath}", "APY Reports", MessageBoxButton.OK, MessageBoxImage.Information);
                LogHelper.LogInfo(LogTag, $"APY report generated at '{filePath}'.");
            }
            catch (Exception ex)
            {
                LogHelper.LogError(LogTag, ex);
                MessageBox.Show("Failed to generate report. Please review logs.", "APY Reports", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private string ResolveOutputFolder()
        {
            var preferred = string.IsNullOrWhiteSpace(TxtOutputFolder.Text)
                ? OutputFolderHelper.ReportsApyPath
                : TxtOutputFolder.Text.Trim();

            if (OutputFolderHelper.TryResolveWritableFolder(preferred, "store APY reports", out var resolved))
                return resolved;

            return null;
        }

        private static string FormatDate(DateTime timestamp)
        {
            if (timestamp == DateTime.MinValue)
                return "Unknown";

            return timestamp.ToString("dd-MMM-yyyy HH:mm:ss");
        }

        private sealed class ApyImportSummary
        {
            public long ImportId { get; set; }
            public string Description { get; set; }
            public DateTime TimeStamp { get; set; }
            public int InlandCount { get; set; }
            public int A4Count { get; set; }
            public int TotalCount => InlandCount + A4Count;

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
