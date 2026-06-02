using Microsoft.Win32;
using NSDL_Protean_DNF.Infrastructure;
using NSDL_Protean_DNF.Services;
using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace NSDL_Protean_DNF
{
    public partial class StateExcludePranPage : Page
    {
        private const int MaxImportFeedItems = 400;

        private readonly ExcludedPranService _service = new ExcludedPranService(Db.OpenProtean, "State Exclude PRAN");
        private readonly ObservableCollection<string> _importPranFeed = new ObservableCollection<string>();
        private bool _isImportRunning;

        public StateExcludePranPage()
        {
            InitializeComponent();
            LstImportPrans.ItemsSource = _importPranFeed;
            ResetImportProgressUi();
            LoadExcluded();
            BtnExclude.IsEnabled = false;
            BtnInclude.IsEnabled = false;
        }

        private void LoadExcluded()
        {
            try
            {
                GridExcluded.ItemsSource = _service.LoadExcluded().DefaultView;
            }
            catch (Exception ex)
            {
                SetStatus("Could not load excluded PRAN list.", Brushes.IndianRed);
                MessageBox.Show($"Failed to load excluded PRAN list.\n\n{ex.Message}", "Exclude PRAN", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void Search_Click(object sender, RoutedEventArgs e)
        {
            if (!TryReadPran(out var pran))
            {
                MessageBox.Show("Enter a valid PRAN / Id.", "Exclude PRAN", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var exists = _service.ExistsInSource(pran);
            if (!exists)
            {
                SetStatus("PRAN not found in source tables.", Brushes.IndianRed);
                BtnExclude.IsEnabled = false;
                BtnInclude.IsEnabled = false;
                return;
            }

            if (_service.IsAlreadyExcluded(pran))
            {
                SetStatus("PRAN already excluded.", Brushes.DarkOrange);
                BtnExclude.IsEnabled = false;
                BtnInclude.IsEnabled = true;
                return;
            }

            SetStatus("PRAN found and ready to exclude.", ResolveBrush("SuccessBrush", Brushes.ForestGreen));
            BtnExclude.IsEnabled = true;
            BtnInclude.IsEnabled = false;
        }

        private void Exclude_Click(object sender, RoutedEventArgs e)
        {
            if (!TryReadPran(out var pran))
            {
                MessageBox.Show("Enter a valid PRAN / Id.", "Exclude PRAN", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            try
            {
                _service.Exclude(pran, "Manually excluded");
                LoadExcluded();
                SetStatus("PRAN excluded successfully.", ResolveBrush("SuccessBrush", Brushes.ForestGreen));
                BtnExclude.IsEnabled = false;
                BtnInclude.IsEnabled = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to exclude PRAN.\n\n{ex.Message}", "Exclude PRAN", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void Include_Click(object sender, RoutedEventArgs e)
        {
            if (!TryReadPran(out var pran))
            {
                MessageBox.Show("Enter a valid PRAN / Id.", "Exclude PRAN", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            try
            {
                var removed = _service.Include(pran);
                LoadExcluded();

                if (removed)
                {
                    SetStatus("PRAN included back.", ResolveBrush("SuccessBrush", Brushes.ForestGreen));
                    BtnExclude.IsEnabled = true;
                    BtnInclude.IsEnabled = false;
                }
                else
                {
                    SetStatus("PRAN was not in excluded list.", Brushes.DarkOrange);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to include PRAN.\n\n{ex.Message}", "Exclude PRAN", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BrowseExcel_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Filter = "Excel Files (*.xlsx;*.xlsm)|*.xlsx;*.xlsm|All Files (*.*)|*.*",
                CheckFileExists = true,
                Multiselect = false
            };

            if (dialog.ShowDialog() == true)
                TxtExcelPath.Text = dialog.FileName;
        }

        private async void ImportExcel_Click(object sender, RoutedEventArgs e)
        {
            if (_isImportRunning)
                return;

            if (string.IsNullOrWhiteSpace(TxtExcelPath.Text))
            {
                MessageBox.Show("Select an Excel file first.", "Exclude PRAN", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string excelPath = (TxtExcelPath.Text ?? string.Empty).Trim().ToString();
            LogHelper.LogInfoToFile("ExcludedPranImport.txt", "State Exclude PRAN UI", $"Excel import triggered. File='{excelPath}'.");

            try
            {
                _isImportRunning = true;
                SetImportUiBusy(true);
                ResetImportProgressUi();
                SetStatus("Import started...", ResolveBrush("TextMutedBrush", Brushes.Gray));

                var import = await Task.Run(() =>
                    _service.ImportFromExcel(
                        excelPath,
                        progress => Dispatcher.BeginInvoke(new Action(() => UpdateImportProgressUi(progress)))));

                LoadExcluded();

                var summary = $"Inserted: {import.Inserted}\nUpdated: {import.Updated}\nSkipped: {import.Skipped}\nErrors: {import.Errors}";
                var details = import.Messages.Count == 0
                    ? string.Empty
                    : "\n\nDetails:\n" + string.Join("\n", import.Messages.Take(8));

                SetStatus($"Excel import completed. {summary.Replace(Environment.NewLine, " | ")}", ResolveBrush("SuccessBrush", Brushes.ForestGreen));
                MessageBox.Show(summary + details, "Exclude PRAN - Excel Import", MessageBoxButton.OK, MessageBoxImage.Information);

                if (import.Errors > 0 || import.Skipped > 0)
                {
                    LogHelper.LogWarningToFile(
                        "ExcludedPranImport.txt",
                        "State Exclude PRAN UI",
                        $"Excel import completed with issues. {summary.Replace(Environment.NewLine, ", ")}");
                }
                else
                {
                    LogHelper.LogInfoToFile(
                        "ExcludedPranImport.txt",
                        "State Exclude PRAN UI",
                        $"Excel import completed successfully. {summary.Replace(Environment.NewLine, ", ")}");
                }
            }
            catch (Exception ex)
            {
                SetStatus("Excel import failed.", Brushes.IndianRed);
                LogHelper.LogErrorToFile(
                    "ExcludedPranImport.txt",
                    "State Exclude PRAN UI",
                    $"Excel import failed for '{excelPath}'.{Environment.NewLine}{ex}");
                MessageBox.Show($"Excel import failed.\n\n{ex.Message}", "Exclude PRAN", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                _isImportRunning = false;
                SetImportUiBusy(false);
            }
        }

        private async void TxtPran_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (!TryReadPran(out var pran))
            {
                SetStatus("Type PRAN to validate, or import from Excel.", ResolveBrush("TextMutedBrush", Brushes.Gray));
                BtnExclude.IsEnabled = false;
                BtnInclude.IsEnabled = false;
                return;
            }

            await Task.Delay(260);
            if (!TryReadPran(out var current) || current != pran)
                return;

            try
            {
                if (!_service.ExistsInSource(pran))
                {
                    SetStatus("PRAN not found in source tables.", Brushes.IndianRed);
                    BtnExclude.IsEnabled = false;
                    BtnInclude.IsEnabled = false;
                    return;
                }

                if (_service.IsAlreadyExcluded(pran))
                {
                    SetStatus("PRAN already excluded.", Brushes.DarkOrange);
                    BtnExclude.IsEnabled = false;
                    BtnInclude.IsEnabled = true;
                    return;
                }

                SetStatus("PRAN found and ready to exclude.", ResolveBrush("SuccessBrush", Brushes.ForestGreen));
                BtnExclude.IsEnabled = true;
                BtnInclude.IsEnabled = false;
            }
            catch (Exception)
            {
                SetStatus("Unable to validate PRAN right now.", Brushes.IndianRed);
                BtnExclude.IsEnabled = false;
                BtnInclude.IsEnabled = false;
            }
        }

        private bool TryReadPran(out long pran)
        {
            pran = 0;
            var raw = TxtPran.Text?.Trim();
            if (string.IsNullOrWhiteSpace(raw))
                return false;

            if (long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out pran))
                return true;

            if (decimal.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out var decimalValue))
            {
                pran = Convert.ToInt64(decimal.Truncate(decimalValue));
                return true;
            }

            return false;
        }

        private void SetStatus(string text, Brush brush)
        {
            LblPranStatus.Text = text;
            LblPranStatus.Foreground = brush;
        }

        private Brush ResolveBrush(string resourceKey, Brush fallback)
        {
            return TryFindResource(resourceKey) as Brush ?? fallback;
        }

        private void SetImportUiBusy(bool busy)
        {
            BtnBrowseExcel.IsEnabled = !busy;
            BtnImportExcel.IsEnabled = !busy;
            TxtExcelPath.IsEnabled = !busy;
            TxtPran.IsEnabled = !busy;
        }

        private void ResetImportProgressUi()
        {
            ImportProgressBar.Value = 0;
            LblImportProgress.Text = "0 / 0 (0%)";
            LblImportCounters.Text = "Inserted: 0 | Updated: 0 | Skipped: 0 | Errors: 0";
            _importPranFeed.Clear();
        }

        private void UpdateImportProgressUi(ExcludedPranImportProgress progress)
        {
            if (progress == null)
                return;

            var total = Math.Max(0, progress.TotalRows);
            var processed = Math.Max(0, progress.ProcessedRows);
            var percent = total <= 0 ? 0 : (processed * 100.0) / total;

            ImportProgressBar.Value = Math.Max(0, Math.Min(100, percent));
            LblImportProgress.Text = $"{processed} / {total} ({percent:0.0}%)";
            LblImportCounters.Text =
                $"Inserted: {progress.Inserted} | Updated: {progress.Updated} | Skipped: {progress.Skipped} | Errors: {progress.Errors}";

            var key = progress.CurrentPran.HasValue
                ? progress.CurrentPran.Value.ToString(CultureInfo.InvariantCulture)
                : $"Row {progress.CurrentRowNumber}";
            var status = string.IsNullOrWhiteSpace(progress.CurrentStatus) ? "Processing" : progress.CurrentStatus;
            _importPranFeed.Insert(0, $"{key} - {status}");

            while (_importPranFeed.Count > MaxImportFeedItems)
                _importPranFeed.RemoveAt(_importPranFeed.Count - 1);
        }
    }
}
