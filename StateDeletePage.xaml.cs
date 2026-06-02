using NSDL_Protean_DNF.Services;
using NSDL_Protean_DNF.Infrastructure;
using NSDL_Protean_DNF.Models;
using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace NSDL_Protean_DNF
{
    public partial class StateDeletePage : Page
    {
        public StateDeletePage()
        {
            InitializeComponent();
        }

        private async void DeleteAll_Click(object sender, RoutedEventArgs e)
        {
            BtnDeleteAll.IsEnabled = false;
            LblStatus.Text = "Loading datasets...";

            ApyDatasetItem selected = null;
            try
            {
                var datasets = await Task.Run(() =>
                {
                    var service = new StateTier1SubscribersCrystalService();
                    return service.LoadEligibleDatasets();
                });

                if (datasets == null || datasets.Count == 0)
                {
                    MessageBox.Show("No datasets found in ImportHistory.", "Delete Dataset", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var selector = new ApyDatasetSelectorWindow(datasets);
                var ownerWindow = Window.GetWindow(this);
                if (ownerWindow != null)
                    selector.Owner = ownerWindow;
                else
                    selector.WindowStartupLocation = WindowStartupLocation.CenterScreen;

                if (selector.ShowDialog() != true)
                    return;

                selected = selector.SelectedDatasets.FirstOrDefault();
                if (selected == null)
                {
                    MessageBox.Show("No dataset selected.", "Delete Dataset", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Unable to load datasets:\n" + ex.Message, "Delete Dataset", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            var confirm = MessageBox.Show(
                $"This will permanently delete State dataset:\n\n{selected.Description} (Import #{selected.ImportId})\n\nContinue?",
                "Confirm Delete Dataset",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (confirm != MessageBoxResult.Yes)
                return;

            LblStatus.Text = $"Deleting Import #{selected.ImportId}...";

            try
            {
                var importId = selected.ImportId;
                await Task.Run(() => StateDataPurgeService.DeleteStateImport(importId));
                LblStatus.Text = $"Completed at {DateTime.Now:yyyy-MM-dd HH:mm:ss}.";
                MessageBox.Show("Dataset deleted successfully.", "Done", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                LblStatus.Text = "Delete failed.";
                MessageBox.Show(
                    "Delete failed:\n" + ex.Message,
                    "Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            finally
            {
                BtnDeleteAll.IsEnabled = true;
            }
        }

        private async void CleanupPidTemp_Click(object sender, RoutedEventArgs e)
        {
            BtnCleanupPidTemp.IsEnabled = false;
            LblStatus.Text = "Cleaning old PID temp folders...";

            try
            {
                await Task.Run(() => OutputFolderHelper.TryCleanupOrphanPidTempFolders());
                LblStatus.Text = $"PID temp cleanup completed at {DateTime.Now:yyyy-MM-dd HH:mm:ss}.";
                MessageBox.Show(
                    "Old PID temp folders cleanup completed.",
                    "Done",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                LblStatus.Text = "PID temp cleanup failed.";
                MessageBox.Show(
                    "PID temp cleanup failed:\n" + ex.Message,
                    "Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            finally
            {
                BtnCleanupPidTemp.IsEnabled = true;
            }
        }
    }
}
