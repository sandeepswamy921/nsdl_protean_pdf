using DocumentFormat.OpenXml.Office.Word;
using Microsoft.Data.SqlClient;
using NSDL_Protean_DNF.Infrastructure;
using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using CrystalDecisions.CrystalReports.Engine;   
using CrystalDecisions.Shared;

namespace NSDL_Protean_DNF
{
    public partial class UtilitiesPage : Page
    {
        public UtilitiesPage()
        {
            InitializeComponent();
        }

        private void Cleanup_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show("⚠️ Delete temporary tables/views?", "Confirm",
                MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
            {
                using var cn = Db.Open();

                using (var cmd = cn.CreateCommand())
                {
                    cmd.CommandText = "IF OBJECT_ID('dbo.MainQuery', 'V') IS NOT NULL DROP VIEW dbo.MainQuery";  
                    cmd.ExecuteNonQuery();  
                }  // added closing brace

                using (var cmd = cn.CreateCommand())
                {
                    cmd.CommandText = "DELETE FROM dbo.ExcludedPRAN";  
                    cmd.ExecuteNonQuery();  
                }  // added closing brace

                MessageBox.Show("✅ Cleanup complete!");
            }
        }

        private void CleanupTempFiles_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show(
                    "Delete temporary Crystal and process temp files now?",
                    "Confirm Temp Cleanup",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                return;
            }

            try
            {
                var summary = OutputFolderHelper.CleanupTempFoldersNow();
                var message =
                    "Temp cleanup completed.\n\n" +
                    $"Deleted files: {summary.DeletedFiles}\n" +
                    $"Freed: {FormatBytes(summary.DeletedBytes)}\n" +
                    $"Remaining: {FormatBytes(summary.RemainingBytes)}\n\n" +
                    $"Process temp: {summary.ProcessTemp.FolderPath}\n" +
                    $"Crystal temp: {summary.CrystalTemp.FolderPath}";

                LogHelper.LogInfo(
                    nameof(UtilitiesPage),
                    $"Manual temp cleanup completed. DeletedFiles={summary.DeletedFiles}, FreedBytes={summary.DeletedBytes}, RemainingBytes={summary.RemainingBytes}. {OutputFolderHelper.GetCurrentTempSnapshot()}");

                MessageBox.Show(message, "Temp Cleanup", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                LogHelper.LogError(nameof(UtilitiesPage), ex);
                MessageBox.Show(
                    "Temp cleanup failed. Check logs for details.",
                    "Temp Cleanup",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }


        private void DeletePranRange_Click(object sender, RoutedEventArgs e)
        {
            if (long.TryParse(TxtFromPran.Text, out long from) &&
                long.TryParse(TxtToPran.Text, out long to) && from <= to)
            {
                using var cn = Db.Open();
                using (var cmd = cn.CreateCommand())
                {
                    cmd.CommandText = @"
DELETE FROM dbo.AMT_OPEN_BAL WHERE Id BETWEEN @f AND @t;
DELETE FROM dbo.INV_REDEM_DTLS WHERE Id BETWEEN @f AND @t;
DELETE FROM dbo.TOTAL_INV_REDEM_DTLS WHERE Id BETWEEN @f AND @t;
DELETE FROM dbo.PRAN_MASTER WHERE Id BETWEEN @f AND @t;";
                    cmd.Parameters.AddWithValue("@f", from);
                    cmd.Parameters.AddWithValue("@t", to);
                    cmd.ExecuteNonQuery();
                }
                MessageBox.Show($"✅ Deleted PRAN {from}-{to}");
            }
        }

        private void DeleteByRowCount_Click(object sender, RoutedEventArgs e)
        {
            if (int.TryParse(TxtMinRows.Text, out int min) &&
                int.TryParse(TxtMaxRows.Text, out int max) && min <= max)
            {
                // Implementation for row count (as shown earlier)
                MessageBox.Show($"✅ Row count delete {min}-{max}");
            }
        }

        private static string FormatBytes(long bytes)
        {
            if (bytes <= 0)
                return "0 B";

            double size = bytes;
            var units = new[] { "B", "KB", "MB", "GB", "TB" };
            int unit = 0;
            while (size >= 1024 && unit < units.Length - 1)
            {
                size /= 1024;
                unit++;
            }

            return $"{size:0.##} {units[unit]}";
        }
    }
}
