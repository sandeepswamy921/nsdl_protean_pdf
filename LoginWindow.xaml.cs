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
using System.Windows.Shapes;
using System.Windows.Threading;


namespace NSDL_Protean_DNF
{
    public partial class LoginWindow : Window
    {
        private bool _passwordVisible = false;
        private bool _isDark = false;
        private bool _isClosed;
        private MainWindow _preloadedMainWindow;

        public LoginWindow()
        {
            InitializeComponent();
            Loaded += LoginWindow_Loaded;
            Closed += LoginWindow_Closed;
        }

        private void TogglePassword_Click(object sender, RoutedEventArgs e)
        {
            _passwordVisible = !_passwordVisible;

            if (_passwordVisible)
            {
                txtPasswordVisible.Text = txtPassword.Password;
                txtPasswordVisible.Visibility = Visibility.Visible;
                txtPassword.Visibility = Visibility.Collapsed;
                btnTogglePassword.Content = "_Hide";
                FocusVisiblePasswordBox();
            }
            else
            {
                txtPassword.Password = txtPasswordVisible.Text;
                txtPasswordVisible.Visibility = Visibility.Collapsed;
                txtPassword.Visibility = Visibility.Visible;
                btnTogglePassword.Content = "_Show";
                FocusMaskedPasswordBox();
            }
        }

        private void Login_Click(object sender, RoutedEventArgs e)
        {
            lblStatus.Text = "";
            loadingBar.Visibility = Visibility.Visible;
            btnLogin.IsEnabled = false;

            var username = txtUsername.Text.Trim();
            var password = _passwordVisible ? txtPasswordVisible.Text : txtPassword.Password;

            if (username == "admin" && password == "admin")
            {
                var main = _preloadedMainWindow ?? new MainWindow();
                _preloadedMainWindow = null;
                main.Show();
                this.Close();
                return;
            }
            else
            {
                lblStatus.Text = "Invalid credentials (try admin / admin)";
            }

            loadingBar.Visibility = Visibility.Collapsed;
            btnLogin.IsEnabled = true;
            FocusActiveCredentialInput();
        }

        private void ThemeToggle_Click(object sender, RoutedEventArgs e)
        {
            _isDark = !_isDark;

            if (_isDark)
            {
                Resources["WindowBg"] = Resources["DarkWindowBg"];
                Resources["CardBg"] = Resources["DarkCardBg"];
                Resources["InputBg"] = Resources["DarkInputBg"];
                Resources["TextColor"] = Resources["DarkText"];
                ThemeToggle.Content = "_Dark";
            }
            else
            {
                Resources["WindowBg"] = Resources["LightWindowBg"];
                Resources["CardBg"] = Resources["LightCardBg"];
                Resources["InputBg"] = Resources["LightInputBg"];
                Resources["TextColor"] = Resources["LightText"];
                ThemeToggle.Content = "_Light";
            }
        }

        private void LoginWindow_Loaded(object sender, RoutedEventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(FocusUsernameBox), DispatcherPriority.Input);
            Dispatcher.BeginInvoke(new Action(PreloadMainWindow), DispatcherPriority.ApplicationIdle);
        }

        private void LoginWindow_Closed(object sender, EventArgs e)
        {
            _isClosed = true;

            if (_preloadedMainWindow != null && !_preloadedMainWindow.IsVisible)
            {
                _preloadedMainWindow.Close();
                _preloadedMainWindow = null;
            }
        }

        private void FocusUsernameBox()
        {
            txtUsername.Focus();
            txtUsername.SelectAll();
            Keyboard.Focus(txtUsername);
        }

        private void PreloadMainWindow()
        {
            if (_isClosed || _preloadedMainWindow != null || !IsVisible)
                return;

            _preloadedMainWindow = new MainWindow();
        }

        private void FocusMaskedPasswordBox()
        {
            txtPassword.Focus();
            txtPassword.SelectAll();
            Keyboard.Focus(txtPassword);
        }

        private void FocusVisiblePasswordBox()
        {
            txtPasswordVisible.Focus();
            txtPasswordVisible.CaretIndex = txtPasswordVisible.Text?.Length ?? 0;
            Keyboard.Focus(txtPasswordVisible);
        }

        private void FocusActiveCredentialInput()
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_passwordVisible)
                {
                    FocusVisiblePasswordBox();
                    return;
                }

                FocusMaskedPasswordBox();
            }), DispatcherPriority.Input);
        }
    }
}
