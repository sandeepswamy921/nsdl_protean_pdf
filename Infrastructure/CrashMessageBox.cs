using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;

namespace NSDL_Protean_DNF.Infrastructure
{
    /// <summary>
    /// Last-resort error UI that works even when WPF is not fully initialized or is tearing down.
    /// </summary>
    internal static class CrashMessageBox
    {
        private const int MaxUiChars = 12000;
        private const uint MbOk = 0;
        private const uint MbIconerror = 0x10;

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);

        public static void Show(string title, string body)
        {
            if (string.IsNullOrEmpty(title)) title = "Error";
            body = TruncateForUi(CollapseWhitespace(body));
            if (string.IsNullOrEmpty(body)) body = "(No message.)";

            try
            {
                // Disk first: if MessageBox path crashes (wrong thread, shutdown), the user can still read files.
                EmergencyLog.WriteFaultSnapshot(title, body, null);
            }
            catch
            {
            }

            // Native first — safest when called from a background or tearing-down process.
            try
            {
                MessageBoxW(IntPtr.Zero, body, title, MbOk | MbIconerror);
                return;
            }
            catch
            {
            }

            try
            {
                System.Windows.Forms.MessageBox.Show(
                    body,
                    title,
                    System.Windows.Forms.MessageBoxButtons.OK,
                    System.Windows.Forms.MessageBoxIcon.Error);
                return;
            }
            catch
            {
            }

            try
            {
                MessageBox.Show(body, title, MessageBoxButton.OK, MessageBoxImage.Error);
            }
            catch
            {
            }
        }

        public static void ShowException(string title, Exception ex, string extra = null)
        {
            if (ex == null)
            {
                Show(title, (extra ?? "") + "\n\n(null exception object)");
                return;
            }

            var sb = new StringBuilder(2048);
            if (!string.IsNullOrWhiteSpace(extra))
            {
                sb.AppendLine(extra.Trim());
                sb.AppendLine();
            }

            sb.AppendLine(ex.ToString());
            try
            {
                // Same text as the dialog, before UI/logging — survives failed MessageBox and failed log folder.
                EmergencyLog.WriteFaultSnapshot(title, extra, ex);
            }
            catch
            {
            }
            try
            {
                LogHelper.WriteProcessCheckpoint("CrashMessageBox", TruncateForUi(ex.ToString().Replace("\r", " ").Replace("\n", " | ")));
                LogHelper.LogError("CrashMessageBox (UI shown)", ex);
            }
            catch
            {
            }
            Show(title, sb.ToString());
        }

        private static string TruncateForUi(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            if (s.Length <= MaxUiChars) return s;
            return s.Substring(0, MaxUiChars - 80) + "\n\n[… message truncated; see apy_errors.log for full text.]";
        }

        private static string CollapseWhitespace(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            return s.Replace("\r\n", "\n");
        }
    }
}
