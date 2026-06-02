using NSDL_Protean_DNF.Models;
using NSDL_Protean_DNF.Infrastructure;
using NSDL_Protean_DNF.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace NSDL_Protean_DNF
{
    public partial class ApyDatasetSelectorWindow : Window
    {
        private List<ApyDatasetItem> _datasets;
        private TranslateTransform _openTransform;
        private bool _isSyncingSelection;
        private readonly int _tierNo;
        private readonly string _category;
        private readonly bool _loadCounts;
        private bool _isCountLoadStarted;

        public List<ApyDatasetItem> SelectedDatasets { get; private set; } = new();

        public ApyDatasetSelectorWindow(List<ApyDatasetItem> datasets, int tierNo = 0, string category = null)
        {
            InitializeComponent();

            _datasets = datasets ?? new List<ApyDatasetItem>();
            foreach (var dataset in _datasets)
            {
                if (string.IsNullOrWhiteSpace(dataset.Description))
                    dataset.Description = $"Import #{dataset.ImportId}";
            }
            _tierNo = tierNo;
            _category = category?.Trim().ToUpperInvariant();
            _loadCounts = _tierNo > 0 && !string.IsNullOrWhiteSpace(_category);

            DataContext = _datasets;

            try
            {
                _openTransform = new TranslateTransform(0, 18);
                RootCard.RenderTransformOrigin = new Point(0.5, 0.5);
                RootCard.RenderTransform = _openTransform;
            }
            catch
            {
                _openTransform = null;
            }
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

            var opacityAnimation = new DoubleAnimation
            {
                From = 0,
                To = 1,
                Duration = TimeSpan.FromMilliseconds(220),
                EasingFunction = ease
            };
            BeginAnimation(OpacityProperty, opacityAnimation);

            var slideAnimation = new DoubleAnimation
            {
                From = 18,
                To = 0,
                Duration = TimeSpan.FromMilliseconds(220),
                EasingFunction = ease
            };

            _openTransform?.BeginAnimation(TranslateTransform.YProperty, slideAnimation);

            if (_loadCounts && !_isCountLoadStarted)
            {
                _isCountLoadStarted = true;
                _ = LoadCountsAsync();
            }
        }

        private async Task LoadCountsAsync()
        {
            try
            {
                if (_datasets.Count == 0)
                    return;

                TxtCountStatus.Text = "Loading exact counts...";
                TxtCountStatus.Visibility = Visibility.Visible;

                var countsByImportId = await Task.Run(() =>
                {
                    using var cn = Db.OpenProtean();
                    return EligibleDatasetCountHelper.LoadCountsByImportId(cn, _tierNo, _category);
                });

                var updated = 0;
                foreach (var item in _datasets)
                {
                    if (!countsByImportId.TryGetValue(item.ImportId, out var count))
                        continue;

                    item.FilesImported = Math.Max(0, count);
                    updated++;
                }

                Grid.Items.Refresh();
                TxtCountStatus.Text = updated > 0
                    ? "Exact counts loaded."
                    : "Counts unavailable for selected datasets.";
            }
            catch
            {
                TxtCountStatus.Text = "Could not load counts.";
            }
        }

        private void Create_Click(object sender, RoutedEventArgs e)
        {
            var selected = _datasets
                .Where(x => x.IsSelected)
                .ToList();

            var selectedRow = (FindName("Grid") as DataGrid)?.SelectedItem as ApyDatasetItem;
            if (selected.Count == 0 && selectedRow != null)
            {
                foreach (var item in _datasets)
                    item.IsSelected = ReferenceEquals(item, selectedRow);

                selected = new List<ApyDatasetItem> { selectedRow };
            }

            if (selected.Count != 1)
            {
                MessageBox.Show(
                    selected.Count == 0
                        ? "Please select one dataset."
                        : "Please select only one dataset.",
                    "Dataset Selection",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            SelectedDatasets = selected;

            DialogResult = true;
            Close();
        }

        private void Grid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isSyncingSelection || sender is not DataGrid dataGrid || dataGrid.SelectedItem is not ApyDatasetItem selectedRow)
                return;

            _isSyncingSelection = true;
            try
            {
                foreach (var item in _datasets)
                    item.IsSelected = ReferenceEquals(item, selectedRow);

                dataGrid.Items.Refresh();
            }
            finally
            {
                _isSyncingSelection = false;
            }
        }

        private void Grid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (sender is not DataGrid dataGrid || dataGrid.SelectedItem is not ApyDatasetItem)
                return;

            Create_Click(sender, new RoutedEventArgs());
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
