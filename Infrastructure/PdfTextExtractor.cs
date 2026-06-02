using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace NSDL_Protean_DNF.Infrastructure
{
    internal static class PdfTextExtractor
    {
        private const string LogTag = "PDF Text Extractor";
        private const int TimeoutMs = 120000;
        private static readonly object Sync = new object();
        private static string _resolvedExePath;
        private static bool _pathResolved;

        public static List<string> ExtractPages(string pdfPath, int pageCount, Func<int, string> fallbackPerPage)
        {
            if (string.IsNullOrWhiteSpace(pdfPath) || pageCount <= 0)
                return new List<string>();

            if (TryExtractWithPdftotext(pdfPath, pageCount, out var pages))
                return pages;

            var fallback = new List<string>(pageCount);
            for (int i = 0; i < pageCount; i++)
                fallback.Add(fallbackPerPage?.Invoke(i) ?? string.Empty);

            return fallback;
        }

        private static bool TryExtractWithPdftotext(string pdfPath, int pageCount, out List<string> pages)
        {
            pages = null;
            var exe = ResolvePdftotextPath();
            if (string.IsNullOrWhiteSpace(exe))
                return false;

            if (TryRunAllPages(exe, pdfPath, pageCount, out pages))
                return true;

            if (TryRunPerPage(exe, pdfPath, pageCount, out pages))
                return true;

            return false;
        }

        private static bool TryRunAllPages(string exePath, string pdfPath, int pageCount, out List<string> pages)
        {
            pages = null;

            var args = $"-layout -enc UTF-8 {QuoteArg(pdfPath)} -";
            if (!TryRunProcess(exePath, args, out var output, out var error, out var exitCode))
                return false;

            if (exitCode != 0)
            {
                LogHelper.LogWarning(LogTag, $"pdftotext all-pages failed. ExitCode={exitCode}, Error='{error}'.");
                return false;
            }

            pages = SplitPages(output, pageCount);
            if (pages.Count == pageCount)
                return true;

            LogHelper.LogWarning(LogTag, $"pdftotext all-pages returned {pages.Count} pages; expected {pageCount} for '{pdfPath}'.");
            return false;
        }

        private static bool TryRunPerPage(string exePath, string pdfPath, int pageCount, out List<string> pages)
        {
            pages = new List<string>(pageCount);

            for (int page = 1; page <= pageCount; page++)
            {
                var args = $"-f {page} -l {page} -layout -enc UTF-8 {QuoteArg(pdfPath)} -";
                if (!TryRunProcess(exePath, args, out var output, out var error, out var exitCode))
                    return false;

                if (exitCode != 0)
                {
                    LogHelper.LogWarning(LogTag, $"pdftotext page {page} failed. ExitCode={exitCode}, Error='{error}'.");
                    return false;
                }

                pages.Add(output ?? string.Empty);
            }

            return pages.Count == pageCount;
        }

        private static List<string> SplitPages(string output, int pageCount)
        {
            var raw = (output ?? string.Empty).Split('\f').ToList();
            while (raw.Count > 0 && string.IsNullOrWhiteSpace(raw[raw.Count - 1]))
                raw.RemoveAt(raw.Count - 1);

            if (raw.Count > pageCount)
                raw = raw.Take(pageCount).ToList();

            return raw;
        }

        private static bool TryRunProcess(string exePath, string arguments, out string output, out string error, out int exitCode)
        {
            output = string.Empty;
            error = string.Empty;
            exitCode = -1;

            try
            {
                using var process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = exePath,
                        Arguments = arguments,
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        CreateNoWindow = true,
                        StandardOutputEncoding = Encoding.UTF8,
                        StandardErrorEncoding = Encoding.UTF8
                    }
                };

                process.Start();
                output = process.StandardOutput.ReadToEnd();
                error = process.StandardError.ReadToEnd();

                if (!process.WaitForExit(TimeoutMs))
                {
                    try { process.Kill(); } catch { }
                    error = "Timed out while running pdftotext.";
                    return false;
                }

                exitCode = process.ExitCode;
                return true;
            }
            catch (Exception ex)
            {
                LogHelper.LogWarning(LogTag, $"Failed to run pdftotext. {ex.Message}");
                return false;
            }
        }

        private static string ResolvePdftotextPath()
        {
            lock (Sync)
            {
                if (_pathResolved)
                    return _resolvedExePath;

                _pathResolved = true;

                foreach (var candidate in BuildPdftotextCandidates())
                {
                    if (IsExecutableAvailable(candidate))
                    {
                        _resolvedExePath = candidate;
                        LogHelper.LogInfo(LogTag, $"Using pdftotext at '{candidate}'.");
                        return _resolvedExePath;
                    }
                }

                LogHelper.LogWarning(
                    LogTag,
                    "pdftotext not found (set PDFTOTEXT_PATH to the full path of pdftotext.exe, or install Poppler and add it to PATH). " +
                    "Falling back to PdfSharp stream parsing — Crystal PDFs often produce wrong or incomplete PRANs on this path, " +
                    "so Report Impression / File Breaking can differ between machines.");
                return null;
            }
        }

        /// <summary>
        /// Poppler <c>pdftotext</c> extracts readable text reliably from Crystal-exported PDFs; PdfSharp does not.
        /// Order: explicit env → portable next to app → common install dirs → PATH.
        /// </summary>
        private static IEnumerable<string> BuildPdftotextCandidates()
        {
            var list = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void tryAddFile(string fullPath)
            {
                if (string.IsNullOrWhiteSpace(fullPath))
                    return;
                var p = fullPath.Trim().Trim('"');
                if (!p.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(p))
                    return;

                string dedupeKey;
                try
                {
                    dedupeKey = Path.IsPathRooted(p) ? Path.GetFullPath(p) : p;
                }
                catch
                {
                    dedupeKey = p;
                }

                if (seen.Add(dedupeKey))
                    list.Add(p);
            }

            void tryAddDirOrExe(string path)
            {
                if (string.IsNullOrWhiteSpace(path))
                    return;
                var trimmed = path.Trim().Trim('"');
                if (trimmed.Length == 0)
                    return;

                if (trimmed.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                {
                    tryAddFile(trimmed);
                    return;
                }

                tryAddFile(Path.Combine(trimmed, "pdftotext.exe"));
                tryAddFile(Path.Combine(trimmed, "Library", "bin", "pdftotext.exe"));
            }

            tryAddDirOrExe(Environment.GetEnvironmentVariable("PDFTOTEXT_PATH"));
            tryAddDirOrExe(Environment.GetEnvironmentVariable("POPPLER_HOME"));

            try
            {
                var baseDir = AppDomain.CurrentDomain.BaseDirectory;
                tryAddFile(Path.Combine(baseDir, "pdftotext.exe"));
                tryAddDirOrExe(Path.Combine(baseDir, "poppler"));
                tryAddDirOrExe(Path.Combine(baseDir, "poppler-24.08.0"));
            }
            catch
            {
                // ignore invalid base directory
            }

            tryAddFile(@"C:\poppler-24.08.0\Library\bin\pdftotext.exe");
            tryAddDirOrExe(@"C:\Program Files\poppler\Library\bin");
            tryAddDirOrExe(@"C:\Program Files (x86)\poppler\Library\bin");

            if (seen.Add("pdftotext.exe"))
                list.Add("pdftotext.exe");

            return list;
        }

        private static bool IsExecutableAvailable(string pathOrName)
        {
            try
            {
                using var process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = pathOrName,
                        Arguments = "-v",
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        CreateNoWindow = true
                    }
                };

                process.Start();
                process.WaitForExit(5000);
                return process.ExitCode == 0 || process.ExitCode == 1;
            }
            catch
            {
                return false;
            }
        }

        private static string QuoteArg(string value)
        {
            if (string.IsNullOrEmpty(value))
                return "\"\"";

            return "\"" + value.Replace("\"", "\\\"") + "\"";
        }
    }
}
