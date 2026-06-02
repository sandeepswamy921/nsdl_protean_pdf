using NSDL_Protean_DNF.Infrastructure;
using NSDL_Protean_DNF.Services;
using System;
using System.Collections.Generic;
using System.Windows.Controls;

namespace NSDL_Protean_DNF
{
    public partial class StateImportTierCountsPage : Page
    {
        private const string LogTag = "State Import Tier Counts";

        private readonly StateTier1SchemeCrystalService _datasetsService = new StateTier1SchemeCrystalService();
        private readonly StateImportCountsService _countsService = new StateImportCountsService();

        private List<StateImportSummary> _imports = new List<StateImportSummary>();

        public StateImportTierCountsPage()
        {
            InitializeComponent();
            LoadImports();
        }

        private void LoadImports(long? preferredImportId = null)
        {
            try
            {
                _imports = FetchImports();
                ImportCombo.ItemsSource = _imports;
                if (_imports.Count == 0)
                {
                    ImportCombo.SelectedIndex = -1;
                    LblImportMeta.Text = "No state imports available yet.";
                    ResetCounts();
                    return;
                }

                if (preferredImportId.HasValue)
                {
                    for (int i = 0; i < _imports.Count; i++)
                    {
                        if (_imports[i].ImportId == preferredImportId.Value)
                        {
                            ImportCombo.SelectedIndex = i;
                            return;
                        }
                    }
                }

                ImportCombo.SelectedIndex = 0;
            }
            catch (Exception ex)
            {
                LogHelper.LogError(LogTag, ex);
                LblImportMeta.Text = "Failed to load imports.";
                ResetCounts();
            }
        }

        private List<StateImportSummary> FetchImports()
        {
            var list = new List<StateImportSummary>();
            var datasets = _datasetsService.LoadEligibleDatasets();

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

        private void Refresh_Click(object sender, System.Windows.RoutedEventArgs e)
        {
            long? selectedId = null;
            if (ImportCombo.SelectedItem is StateImportSummary selected)
                selectedId = selected.ImportId;

            LoadImports(selectedId);

            // Force an immediate refresh of counts even if the same import stays selected.
            if (ImportCombo.SelectedItem is StateImportSummary current)
            {
                try
                {
                    StateImportCountsService.InvalidateCache(current.ImportId);
                    ImportCombo_SelectionChanged(ImportCombo, null);
                }
                catch (Exception ex)
                {
                    LogHelper.LogError(LogTag, ex);
                }
            }
        }

        private void ImportCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ImportCombo.SelectedItem is not StateImportSummary selected)
                return;

            LblImportMeta.Text = $"{selected.Description} - Imported {FormatDate(selected.TimeStamp)}";

            try
            {
                StateImportCountsService.InvalidateCache(selected.ImportId);
                var tierCounts = _countsService.GetCounts(selected.ImportId);

                var sub = tierCounts.ForCategory(StateImportCountsService.Category.Subscriber);
                var nonSub = tierCounts.ForCategory(StateImportCountsService.Category.NonSubscriber);
                var scheme = tierCounts.ForCategory(StateImportCountsService.Category.Scheme);

                LblSubT1.Text = sub.T1Raw.ToString();
                LblSubT2.Text = sub.T2Raw.ToString();
                LblSubTotal.Text = (sub.T1Raw + sub.T2Raw).ToString();

                LblNonSubT1.Text = nonSub.T1Raw.ToString();
                LblNonSubT2.Text = nonSub.T2Raw.ToString();
                LblNonSubTotal.Text = (nonSub.T1Raw + nonSub.T2Raw).ToString();

                LblSchemeT1.Text = scheme.T1Raw.ToString();
                LblSchemeT2.Text = scheme.T2Raw.ToString();
                LblSchemeTotal.Text = (scheme.T1Raw + scheme.T2Raw).ToString();

                LblTier1Total.Text = tierCounts.Tier1Total.ToString();
                LblTier2Total.Text = tierCounts.Tier2Total.ToString();
                LblFinalTotal.Text = (tierCounts.Tier1Total + tierCounts.Tier2Total).ToString();
            }
            catch (Exception ex)
            {
                LogHelper.LogError(LogTag, ex);
                ResetCounts();
            }
        }

        private void ResetCounts()
        {
            LblSubT1.Text = "0";
            LblSubT2.Text = "0";
            LblSubTotal.Text = "0";
            LblNonSubT1.Text = "0";
            LblNonSubT2.Text = "0";
            LblNonSubTotal.Text = "0";
            LblSchemeT1.Text = "0";
            LblSchemeT2.Text = "0";
            LblSchemeTotal.Text = "0";
            LblTier1Total.Text = "0";
            LblTier2Total.Text = "0";
            LblFinalTotal.Text = "0";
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

