using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Collections.Generic;
using System.Linq;
using System;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace NSDL_Protean_DNF
{
    public partial class MainWindow : Window
    {
        private static readonly Duration PageTransitionDuration = new Duration(TimeSpan.FromMilliseconds(130));
        private readonly Dictionary<string, Page> _pageCache = new Dictionary<string, Page>(StringComparer.OrdinalIgnoreCase);
        private Button _activeMenuButton;

        public MainWindow()
        {
            InitializeComponent();
            ShowDashboard(); // load home on startup
        }

        private void Logout_Click(object sender, RoutedEventArgs e)
        {
            Application.Current.Shutdown();
        }

        private void ShowDashboard()
        {
            HomeDashboard.Visibility = Visibility.Visible;
            MainFrame.Visibility = Visibility.Collapsed;

            HomeDashboard.Opacity = 0;
            var fadeIn = new DoubleAnimation(1, new Duration(TimeSpan.FromMilliseconds(180)))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            HomeDashboard.BeginAnimation(UIElement.OpacityProperty, fadeIn, HandoffBehavior.SnapshotAndReplace);
        }

        private void ShowPage(string cacheKey, Func<Page> pageFactory)
        {
            if (pageFactory == null)
                return;

            if (!_pageCache.TryGetValue(cacheKey ?? string.Empty, out var page) || page == null)
            {
                page = pageFactory();
                if (!string.IsNullOrWhiteSpace(cacheKey) && page != null)
                    _pageCache[cacheKey] = page;
            }

            ShowPage(page);
        }

        private void ShowPage(object page)
        {
            if (page == null)
                return;

            HomeDashboard.Visibility = Visibility.Collapsed;
            MainFrame.Visibility = Visibility.Visible;

            if (!ReferenceEquals(MainFrame.Content, page))
            {
                MainFrame.Opacity = 0;
                MainFrame.Content = page;
            }

            AnimateFrameIn();
            FocusFirstInput(page);
        }

        private void AnimateFrameIn()
        {
            var easing = new CubicEase { EasingMode = EasingMode.EaseOut };

            var fade = new DoubleAnimation(1, PageTransitionDuration)
            {
                EasingFunction = easing
            };
            MainFrame.BeginAnimation(UIElement.OpacityProperty, fade, HandoffBehavior.SnapshotAndReplace);

        }

        private void FocusFirstInput(object page)
        {
            var root = page as DependencyObject;
            if (root == null)
                return;

            if (root is FrameworkElement fe && !fe.IsLoaded)
            {
                RoutedEventHandler loadedHandler = null;
                loadedHandler = (_, __) =>
                {
                    fe.Loaded -= loadedHandler;
                    FocusFirstInput(fe);
                };
                fe.Loaded += loadedHandler;
                return;
            }

            Dispatcher.BeginInvoke(new Action(() =>
            {
                var firstTextBox = FindVisualChildren<TextBox>(root)
                    .FirstOrDefault(tb => tb.IsVisible && tb.IsEnabled && tb.Focusable && !tb.IsReadOnly);
                if (firstTextBox != null)
                {
                    firstTextBox.Focus();
                    firstTextBox.CaretIndex = firstTextBox.Text?.Length ?? 0;
                    Keyboard.Focus(firstTextBox);
                    return;
                }

                var firstPasswordBox = FindVisualChildren<PasswordBox>(root)
                    .FirstOrDefault(pb => pb.IsVisible && pb.IsEnabled && pb.Focusable);
                if (firstPasswordBox != null)
                {
                    firstPasswordBox.Focus();
                    firstPasswordBox.SelectAll();
                    Keyboard.Focus(firstPasswordBox);
                }
            }), DispatcherPriority.Input);
        }

        private void SetActiveMenu(object sender)
        {
            if (_activeMenuButton != null)
                _activeMenuButton.Tag = null;

            if (sender is Button btn)
            {
                btn.Tag = "Active";
                _activeMenuButton = btn;
            }
        }

        private static IEnumerable<T> FindVisualChildren<T>(DependencyObject depObj) where T : DependencyObject
        {
            if (depObj == null) yield break;

            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(depObj); i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(depObj, i);
                if (child is T t)
                    yield return t;

                foreach (T childOfChild in FindVisualChildren<T>(child))
                    yield return childOfChild;
            }
        }

        // Dashboard
        private void NavDashboard(object sender, RoutedEventArgs e)
        {
            ShowDashboard();
            SetActiveMenu(sender);
        }

        // APY
        private void NavAPY(object sender, RoutedEventArgs e)
        {
            ShowPage("ApyImport", () => new ApyImportPage());
            SetActiveMenu(sender);
        }

        private void NavApyExcludePran(object sender, RoutedEventArgs e)
        {
            ShowPage("ApyExcludePran", () => new ApyExcludePranPage());
            SetActiveMenu(sender);
        }

        private void NavApyDeleteData(object sender, RoutedEventArgs e)
        {
            ShowPage("ApyDelete", () => new ApyDeletePage());
            SetActiveMenu(sender);
        }

        private void NavApyInlandLetter(object sender, RoutedEventArgs e)
        {
            ShowPage("ApyInland", () => new ApyHandLetterPage());
            SetActiveMenu(sender);
        }

        private void NavApyA4(object sender, RoutedEventArgs e)
        {
            ShowPage("ApyA4", () => new ApyA4PaperPage());
            SetActiveMenu(sender);
        }

        // State Govt
        private void NavStateImport(object sender, RoutedEventArgs e)
        {
            ShowPage("StateImport", () => new StateImportPage());
            SetActiveMenu(sender);
        }

        private void NavStateExcludePran(object sender, RoutedEventArgs e)
        {
            ShowPage("StateExcludePran", () => new StateExcludePranPage());
            SetActiveMenu(sender);
        }

        private void NavStateDeleteData(object sender, RoutedEventArgs e)
        {
            ShowPage("StateDelete", () => new StateDeletePage());
            SetActiveMenu(sender);
        }

        private void NavStateImportTierCounts(object sender, RoutedEventArgs e)
        {
            ShowPage("StateImportTierCounts", () => new StateImportTierCountsPage());
            SetActiveMenu(sender);
        }

        private void NavStateTier1Subs(object sender, RoutedEventArgs e)
        {
            ShowPage("StateTier1Subs", () => new StateTier1SubscriberPage());
            SetActiveMenu(sender);
        }

        private void NavStateTier1NonSubs(object sender, RoutedEventArgs e)
        {
            ShowPage("StateTier1NonSubs", () => new StateTier1NonSubscriberPage());
            SetActiveMenu(sender);
        }

        private void NavStateTier1Scheme(object sender, RoutedEventArgs e)
        {
            ShowPage("StateTier1Scheme", () => new StateTier1SchemeSubscriberPage());
            SetActiveMenu(sender);
        }

        private void NavStateTier2Subs(object sender, RoutedEventArgs e)
        {
            ShowPage("StateTier2Subs", () => new StateTier2SubscriberPage());
            SetActiveMenu(sender);
        }

        private void NavStateTier2NonSubs(object sender, RoutedEventArgs e)
        {
            ShowPage("StateTier2NonSubs", () => new StateTier2NonSubscriberPage());
            SetActiveMenu(sender);
        }

        private void NavStateTier2Scheme(object sender, RoutedEventArgs e)
        {
            ShowPage("StateTier2Scheme", () => new StateTier2SchemeSubscriberPage());
            SetActiveMenu(sender);
        }

        // Central Govt
        private void NavCentralTier1Subs(object sender, RoutedEventArgs e)
        {
            ShowPage("CentralTier1Subs", () => new CentralTier1SubscriberPage());
            SetActiveMenu(sender);
        }

        private void NavCentralTier1NonSubs(object sender, RoutedEventArgs e)
        {
            ShowPage("CentralTier1NonSubs", () => new CentralTier1NonSubscriberPage());
            SetActiveMenu(sender);
        }

        private void NavCentralTier1Scheme(object sender, RoutedEventArgs e)
        {
            ShowPage("CentralTier1Scheme", () => new CentralTier1SchemeSubscriberPage());
            SetActiveMenu(sender);
        }

        private void NavCentralTier2Subs(object sender, RoutedEventArgs e)
        {
            ShowPage("CentralTier2Subs", () => new CentralTier2SubscriberPage());
            SetActiveMenu(sender);
        }

        private void NavCentralTier2NonSubs(object sender, RoutedEventArgs e)
        {
            ShowPage("CentralTier2NonSubs", () => new CentralTier2NonSubscriberPage());
            SetActiveMenu(sender);
        }

        private void NavCentralTier2Scheme(object sender, RoutedEventArgs e)
        {
            ShowPage("CentralTier2Scheme", () => new CentralTier2SchemeSubscriberPage());
            SetActiveMenu(sender);
        }

        private void OpenImpressionWindow()
        {
            OpenFileBreakingWindow();
        }

        private void OpenFileBreakingWindow()
        {
            var win = new ImpressionFileBreakerWindow { Owner = this };
            win.ShowDialog();
        }

        // Impression + File Breaking selector
        private void OpenImpressionAndFileBreaking(object sender, RoutedEventArgs e)
        {
            OpenFileBreakingWindow();
            SetActiveMenu(sender);
        }

        // Backward-compatible handler if any old XAML still references this name.
        private void OpenImpressionFileBreaker(object sender, RoutedEventArgs e)
        {
            OpenImpressionAndFileBreaking(sender, e);
        }

        private void OpenUtilitiesPage(object sender, RoutedEventArgs e)
        {
            ShowPage("Utilities", () => new UtilitiesPage());
            SetActiveMenu(sender);
        }

        // Reports
        private void NavReportApy(object sender, RoutedEventArgs e)
        {
            ShowPage("ReportApy", () => new ReportApyPage());
            SetActiveMenu(sender);
        }

        private void NavReportState(object sender, RoutedEventArgs e)
        {
            ShowPage("ReportState", () => new ReportStatePage());
            SetActiveMenu(sender);
        }

        private void NavReportImpression(object sender, RoutedEventArgs e)
        {
            OpenFileBreakingWindow();
            SetActiveMenu(sender);
        }
    }

    internal sealed class ImpressionFileBreakingSelectorWindow : Window
    {
        public ImpressionFileBreakingSelectorWindow(
            Window owner,
            System.Action openImpression,
            System.Action openFileBreaking)
        {
            Owner = owner;
            Title = "Impression and File Breaking";
            Width = 700;
            Height = 360;
            MinWidth = 660;
            MinHeight = 340;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ResizeMode = ResizeMode.NoResize;
            Background = new SolidColorBrush(Color.FromRgb(245, 248, 252));

            var root = new Grid { Margin = new Thickness(24) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var titlePanel = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            var title = new TextBlock
            {
                Text = "Choose the window",
                FontSize = 32,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(13, 38, 59))
            };
            var subtitle = new TextBlock
            {
                Text = "Select where you want to continue",
                FontSize = 15,
                Margin = new Thickness(0, 6, 0, 0),
                Foreground = new SolidColorBrush(Color.FromRgb(75, 100, 120))
            };
            titlePanel.Children.Add(title);
            titlePanel.Children.Add(subtitle);
            Grid.SetRow(titlePanel, 0);
            root.Children.Add(titlePanel);

            var buttons = new Grid
            {
                Margin = new Thickness(0, 8, 0, 14)
            };
            buttons.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            buttons.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetRow(buttons, 1);
            root.Children.Add(buttons);

            var impressionButton = new Button
            {
                Content = "Impression",
                Margin = new Thickness(0, 0, 10, 0),
                Height = 128,
                FontSize = 24,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                Background = new SolidColorBrush(Color.FromRgb(17, 125, 187)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(14, 109, 163)),
                BorderThickness = new Thickness(1)
            };
            impressionButton.Click += (_, __) =>
            {
                openImpression?.Invoke();
                DialogResult = true;
                Close();
            };
            Grid.SetColumn(impressionButton, 0);

            var fileBreakingButton = new Button
            {
                Content = "File Breaking",
                Margin = new Thickness(10, 0, 0, 0),
                Height = 128,
                FontSize = 24,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                Background = new SolidColorBrush(Color.FromRgb(17, 125, 187)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(14, 109, 163)),
                BorderThickness = new Thickness(1)
            };
            fileBreakingButton.Click += (_, __) =>
            {
                openFileBreaking?.Invoke();
                DialogResult = true;
                Close();
            };
            Grid.SetColumn(fileBreakingButton, 1);

            buttons.Children.Add(impressionButton);
            buttons.Children.Add(fileBreakingButton);

            var closeButton = new Button
            {
                Content = "Close",
                Width = 120,
                Height = 40,
                FontSize = 17,
                HorizontalAlignment = HorizontalAlignment.Right,
                Foreground = Brushes.White,
                Background = new SolidColorBrush(Color.FromRgb(17, 125, 187)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(14, 109, 163)),
                BorderThickness = new Thickness(1)
            };
            closeButton.Click += (_, __) =>
            {
                DialogResult = false;
                Close();
            };
            Grid.SetRow(closeButton, 2);
            root.Children.Add(closeButton);

            Content = root;
        }
    }
}
