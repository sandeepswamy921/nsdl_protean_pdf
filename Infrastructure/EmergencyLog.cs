using System;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace NSDL_Protean_DNF.Infrastructure
{
    /// <summary>
    /// Writes to fixed locations that do not depend on D:\NSDL_Protean_2026 or the interactive folder picker.
    /// Used so native crashes and logging failures still leave a trace.
    /// </summary>
    internal static class EmergencyLog
    {
        public const string FatalLastErrorFileName = "NSDL_Protean_FATAL_LAST_ERROR.txt";

        /// <summary>
        /// Overwrites the same file in several places with full error text; uses write-through I/O.
        /// Safe to call from any thread. Never throws to callers.
        /// </summary>
        public static void WriteFaultSnapshot(string title, string body, Exception ex = null)
        {
            var sb = new StringBuilder(4096);
            sb.Append('=', 72).AppendLine();
            sb.AppendLine(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff"));
            sb.AppendLine(title ?? "Error");
            sb.Append('=', 72).AppendLine();
            if (!string.IsNullOrWhiteSpace(body))
            {
                sb.AppendLine(body.Trim());
                sb.AppendLine();
            }
            if (ex != null)
            {
                sb.AppendLine("--- Exception ---");
                sb.AppendLine(ex.ToString());
                sb.AppendLine();
            }
            try
            {
                sb.AppendLine("--- Process ---");
                sb.AppendLine("BaseDirectory: " + (AppDomain.CurrentDomain.BaseDirectory ?? "(null)"));
                var p = Process.GetCurrentProcess();
                sb.AppendLine("PID: " + p.Id + ", 64bit: " + Environment.Is64BitProcess);
            }
            catch
            {
            }
            var text = sb.ToString();
            foreach (var path in GetFatalFilePaths())
            {
                try
                {
                    var dir = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(dir))
                        Directory.CreateDirectory(dir);
                    WriteThrough(path, text);
                }
                catch
                {
                }
            }
        }

        public static void AppendLine(string oneLine, string tag = "Emergency")
        {
            if (string.IsNullOrEmpty(oneLine)) return;
            var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{tag}] {oneLine}{Environment.NewLine}";
            foreach (var path in GetAppendFilePaths())
            {
                try
                {
                    var dir = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(dir))
                        Directory.CreateDirectory(dir);
                    File.AppendAllText(path, line, Encoding.UTF8);
                }
                catch
                {
                }
            }
        }

        public static string[] GetFatalFilePaths()
        {
            try
            {
                var local = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "NSDL_Protean",
                    FatalLastErrorFileName);
                var exe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory ?? ".", FatalLastErrorFileName);
                var temp = Path.Combine(Path.GetTempPath(), FatalLastErrorFileName);
                return new[] { exe, local, temp };
            }
            catch
            {
                return Array.Empty<string>();
            }
        }

        private static string[] GetAppendFilePaths()
        {
            return new[]
            {
                Path.Combine(Path.GetTempPath(), "nsdl_protean_emergency.log"),
                Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "NSDL_Protean",
                    "emergency_append.log")
            };
        }

        private static void WriteThrough(string fullPath, string text)
        {
            var bytes = Encoding.UTF8.GetBytes(text);
            using var fs = new FileStream(
                fullPath,
                FileMode.Create,
                FileAccess.Write,
                FileShare.Read,
                4096,
                FileOptions.WriteThrough);
            fs.Write(bytes, 0, bytes.Length);
            fs.Flush(true);
        }
    }
}
