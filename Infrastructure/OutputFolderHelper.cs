using PdfSharp.Pdf.IO;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;

namespace NSDL_Protean_DNF.Infrastructure
{
    internal static class OutputFolderHelper
    {
        public const string TwoPagesFolderName = "Two pages";
        public const string MoreThanTwoPagesFolderName = "More than Two pages";
        private static bool EnablePageBucketRouting = false;
        private static readonly string ProcessInstanceFolderName = "PID_" + Process.GetCurrentProcess().Id;
        private static readonly object OrphanCleanupSync = new object();
        private static DateTime _lastOrphanCleanupUtc = DateTime.MinValue;
        public static string BaseOutputPath => @"D:\NSDL_Protean_2026";

        public static string ApyBasePath => Path.Combine(BaseOutputPath, "APY");
        public static string ApyInlandPath => Path.Combine(ApyBasePath, "Inland");
        public static string ApyA4Path => Path.Combine(ApyBasePath, "A4");
        public static string LogPath => Path.Combine(BaseOutputPath, "Logs");
        public static string StateBasePath => Path.Combine(BaseOutputPath, "State");
        public static string StateTier1SubscribersPath => Path.Combine(StateBasePath, "Tier1Subscribers");
        public static string StateTier1NonSubscribersPath => Path.Combine(StateBasePath, "Tier1NonSubscribers");
        public static string StateTier1SchemePath => Path.Combine(StateBasePath, "Tier1Scheme");
        public static string StateTier2SubscribersPath => Path.Combine(StateBasePath, "Tier2Subscribers");
        public static string StateTier2NonSubscribersPath => Path.Combine(StateBasePath, "Tier2NonSubscribers");
        public static string StateTier2SchemePath => Path.Combine(StateBasePath, "Tier2Scheme");
        public static string CentralBasePath => Path.Combine(BaseOutputPath, "Central");
        public static string CentralTier1SubscribersPath => Path.Combine(CentralBasePath, "Tier1Subscribers");
        public static string CentralTier1NonSubscribersPath => Path.Combine(CentralBasePath, "Tier1NonSubscribers");
        public static string CentralTier1SchemePath => Path.Combine(CentralBasePath, "Tier1Scheme");
        public static string CentralTier2SubscribersPath => Path.Combine(CentralBasePath, "Tier2Subscribers");
        public static string CentralTier2NonSubscribersPath => Path.Combine(CentralBasePath, "Tier2NonSubscribers");
        public static string CentralTier2SchemePath => Path.Combine(CentralBasePath, "Tier2Scheme");
        public static string ReportsPath => Path.Combine(BaseOutputPath, "Reports");
        public static string ReportsApyPath => Path.Combine(ReportsPath, "APY");
        public static string ReportsStatePath => Path.Combine(ReportsPath, "State");
        public static string ReportsImpressionPath => Path.Combine(ReportsPath, "Impression");
        public static string ProcessTempPath => Path.Combine(BaseOutputPath, "Temp", "ProcessTemp", ProcessInstanceFolderName);
        public static string CrystalTempPath => Path.Combine(BaseOutputPath, "Temp", "CrystalTemp", ProcessInstanceFolderName);

        public static string RoutePdfByPageCount(string filePath)
        {
            if (!EnablePageBucketRouting)
                return filePath;

            var baseFolder = string.IsNullOrWhiteSpace(filePath) ? null : Path.GetDirectoryName(filePath);
            return RoutePdfByPageCount(filePath, baseFolder);
        }

        public static string RoutePdfByPageCount(string filePath, string baseFolder)
        {
            if (!EnablePageBucketRouting)
                return filePath;

            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                return filePath;

            try
            {
                var pageCount = GetPdfPageCount(filePath);
                var resolvedBase = string.IsNullOrWhiteSpace(baseFolder) ? Path.GetDirectoryName(filePath) : baseFolder;
                var targetFolder = ResolvePagedOutputFolder(resolvedBase, pageCount);

                if (string.IsNullOrWhiteSpace(targetFolder))
                    return filePath;

                var targetPath = Path.Combine(targetFolder, Path.GetFileName(filePath));
                var sourceFolder = Path.GetDirectoryName(filePath) ?? string.Empty;

                if (!string.Equals(sourceFolder, targetFolder, StringComparison.OrdinalIgnoreCase))
                {
                    if (File.Exists(targetPath))
                        File.Delete(targetPath);

                    File.Move(filePath, targetPath);
                }

                return targetPath;
            }
            catch
            {
                return filePath;
            }
        }

        public static void PrepareProcessTemp()
        {
            var resolved = EnsureTempFolder(ProcessTempPath, "store temporary files");
            if (string.IsNullOrWhiteSpace(resolved))
                return;

            Environment.SetEnvironmentVariable("TEMP", resolved, EnvironmentVariableTarget.Process);
            Environment.SetEnvironmentVariable("TMP", resolved, EnvironmentVariableTarget.Process);
        }

        public static void PrepareCrystalTemp()
        {
            var resolved = EnsureTempFolder(CrystalTempPath, "store Crystal temp files");
            if (string.IsNullOrWhiteSpace(resolved))
                return;

            Environment.SetEnvironmentVariable("TEMP", resolved, EnvironmentVariableTarget.Process);
            Environment.SetEnvironmentVariable("TMP", resolved, EnvironmentVariableTarget.Process);
        }

        public static TempCleanupSummary CleanupTempFoldersNow()
        {
            var processSummary = CleanupTempFolder(ProcessTempPath);
            var crystalSummary = CleanupTempFolder(CrystalTempPath);

            return new TempCleanupSummary
            {
                ProcessTemp = processSummary,
                CrystalTemp = crystalSummary,
                DeletedFiles = processSummary.DeletedFiles + crystalSummary.DeletedFiles,
                DeletedBytes = processSummary.DeletedBytes + crystalSummary.DeletedBytes,
                RemainingBytes = processSummary.RemainingBytes + crystalSummary.RemainingBytes
            };
        }

        /// <summary>
        /// Deletes temp folders created by older app instances (PID_*), when that PID is no longer running.
        /// This prevents accumulation when multiple EXEs are run concurrently over time.
        /// Conservative rules:
        /// - Never touch the current process PID folder.
        /// - Only delete other PID folders if the process is not running, OR the folder is older than a safety age.
        /// - Ignore all failures (locks/permissions).
        /// </summary>
        public static void TryCleanupOrphanPidTempFolders()
        {
            // Throttle: one cleanup attempt per ~2 minutes per process.
            var nowUtc = DateTime.UtcNow;
            lock (OrphanCleanupSync)
            {
                if ((nowUtc - _lastOrphanCleanupUtc).TotalSeconds < 120)
                    return;
                _lastOrphanCleanupUtc = nowUtc;
            }

            try
            {
                var currentPid = Process.GetCurrentProcess().Id;
                var processRoot = Path.Combine(BaseOutputPath, "Temp", "ProcessTemp");
                var crystalRoot = Path.Combine(BaseOutputPath, "Temp", "CrystalTemp");
                var safetyAge = TimeSpan.FromHours(36); // extra buffer for long-running jobs

                CleanupOrphanPidFoldersUnder(processRoot, currentPid, safetyAge);
                CleanupOrphanPidFoldersUnder(crystalRoot, currentPid, safetyAge);
            }
            catch
            {
                // ignore cleanup failures; never break generation flows
            }
        }

        private static void CleanupOrphanPidFoldersUnder(string rootFolder, int currentPid, TimeSpan safetyAge)
        {
            if (string.IsNullOrWhiteSpace(rootFolder) || !Directory.Exists(rootFolder))
                return;

            foreach (var dir in Directory.EnumerateDirectories(rootFolder, "PID_*", SearchOption.TopDirectoryOnly))
            {
                try
                {
                    var name = Path.GetFileName(dir) ?? string.Empty;
                    if (!TryParsePidFolder(name, out var pid))
                        continue;
                    if (pid == currentPid)
                        continue;

                    var lastWriteUtc = SafeGetLastWriteTimeUtc(dir);
                    var isOld = lastWriteUtc != DateTime.MinValue && (DateTime.UtcNow - lastWriteUtc) >= safetyAge;
                    var isRunning = IsProcessRunning(pid);

                    // Only delete if not running (normal case), or very old (crash/edge cases).
                    if (isRunning && !isOld)
                        continue;

                    TryDeleteDirectoryRecursive(dir);
                }
                catch
                {
                    // ignore per-folder failures
                }
            }
        }

        private static bool TryParsePidFolder(string folderName, out int pid)
        {
            pid = 0;
            if (string.IsNullOrWhiteSpace(folderName))
                return false;
            if (!folderName.StartsWith("PID_", StringComparison.OrdinalIgnoreCase))
                return false;

            var suffix = folderName.Substring(4);
            return int.TryParse(suffix, out pid) && pid > 0;
        }

        private static bool IsProcessRunning(int pid)
        {
            try
            {
                var p = Process.GetProcessById(pid);
                return p != null && !p.HasExited;
            }
            catch
            {
                return false;
            }
        }

        private static DateTime SafeGetLastWriteTimeUtc(string path)
        {
            try
            {
                return Directory.GetLastWriteTimeUtc(path);
            }
            catch
            {
                return DateTime.MinValue;
            }
        }

        private static void TryDeleteDirectoryRecursive(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
                return;

            try
            {
                // Best effort: clear readonly attributes so deletions succeed more often.
                foreach (var file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
                {
                    try
                    {
                        var attr = File.GetAttributes(file);
                        if ((attr & FileAttributes.ReadOnly) != 0)
                            File.SetAttributes(file, attr & ~FileAttributes.ReadOnly);
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }

            try
            {
                Directory.Delete(path, recursive: true);
            }
            catch
            {
                // ignore (can be locked by antivirus/Crystal/etc.)
            }
        }

        public static string GetCurrentTempSnapshot()
        {
            var temp = Environment.GetEnvironmentVariable("TEMP") ?? "(unset)";
            var tmp = Environment.GetEnvironmentVariable("TMP") ?? "(unset)";
            var processSize = GetDirectorySizeSafe(ProcessTempPath);
            var crystalSize = GetDirectorySizeSafe(CrystalTempPath);

            return
                $"TEMP='{temp}', TMP='{tmp}', " +
                $"ProcessTemp='{ProcessTempPath}' ({FormatBytes(processSize)}), " +
                $"CrystalTemp='{CrystalTempPath}' ({FormatBytes(crystalSize)})";
        }

        public static bool TryResolveWritableFolder(string preferredPath, string purpose, out string resolvedPath)
        {
            if (TryCreate(preferredPath))
            {
                resolvedPath = preferredPath;
                return true;
            }

            return TryPickAlternateFolder(preferredPath, purpose, out resolvedPath);
        }

        public static bool TryPickAlternateFolder(string failedPath, string purpose, out string resolvedPath)
        {
            var message =
                "Folder access is denied:\n" +
                failedPath +
                "\n\nDo you want to generate this into another folder?";

            var result = MessageBox.Show(
                message,
                "Folder Access Denied",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (result != MessageBoxResult.Yes)
            {
                resolvedPath = failedPath;
                return false;
            }

            using var dialog = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = $"Select a folder to {purpose}"
            };

            if (dialog.ShowDialog() != System.Windows.Forms.DialogResult.OK ||
                string.IsNullOrWhiteSpace(dialog.SelectedPath))
            {
                resolvedPath = failedPath;
                return false;
            }

            if (!TryCreate(dialog.SelectedPath))
            {
                MessageBox.Show(
                    "Folder access is denied for the selected folder.",
                    "Folder Access Denied",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);

                resolvedPath = failedPath;
                return false;
            }

            resolvedPath = dialog.SelectedPath;
            return true;
        }

        public static bool IsAccessDeniedException(Exception ex)
        {
            if (ex is UnauthorizedAccessException)
                return true;

            if (ex is IOException io)
                return IsAccessDeniedHResult(io.HResult);

            return false;
        }

        private static bool TryCreate(string path)
        {
            try
            {
                Directory.CreateDirectory(path);
                return true;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
            catch (IOException ex) when (IsAccessDeniedHResult(ex.HResult))
            {
                return false;
            }
        }

        private static bool IsAccessDeniedHResult(int hresult)
        {
            const int AccessDenied = 5;
            return (hresult & 0xFFFF) == AccessDenied;
        }

        private static string EnsureTempFolder(string preferredPath, string purpose)
        {
            if (TryResolveWritableFolder(preferredPath, purpose, out var resolved))
            {
                return resolved;
            }

            return null;
        }

        private static TempFolderSummary CleanupTempFolder(string path)
        {
            var summary = new TempFolderSummary
            {
                FolderPath = path,
                DeletedFiles = 0,
                DeletedBytes = 0,
                RemainingBytes = 0
            };

            if (string.IsNullOrWhiteSpace(path))
                return summary;

            if (!Directory.Exists(path))
                return summary;

            try
            {
                foreach (var file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
                {
                    try
                    {
                        var info = new FileInfo(file);
                        summary.DeletedBytes += info.Length;
                        info.Delete();
                        summary.DeletedFiles++;
                    }
                    catch
                    {
                        // ignore individual file delete failures
                    }
                }

                summary.RemainingBytes = GetDirectorySizeSafe(path);
                TryDeleteEmptyDirectories(path);
            }
            catch
            {
                summary.RemainingBytes = GetDirectorySizeSafe(path);
            }

            return summary;
        }

        private static void TryDeleteEmptyDirectories(string rootPath)
        {
            try
            {
                foreach (var directory in Directory.EnumerateDirectories(rootPath, "*", SearchOption.AllDirectories))
                {
                    try
                    {
                        if (Directory.EnumerateFileSystemEntries(directory).Any())
                            continue;

                        Directory.Delete(directory, false);
                    }
                    catch
                    {
                        // ignore cleanup failures
                    }
                }
            }
            catch
            {
                // ignore directory traversal failures
            }
        }

        private static long GetDirectorySizeSafe(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
                return 0;

            long size = 0;
            try
            {
                foreach (var file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
                {
                    try
                    {
                        size += new FileInfo(file).Length;
                    }
                    catch
                    {
                        // ignore file stat failures
                    }
                }
            }
            catch
            {
                return size;
            }

            return size;
        }

        private static string FormatBytes(long bytes)
        {
            if (bytes <= 0)
                return "0 B";

            double size = bytes;
            var units = new[] { "B", "KB", "MB", "GB", "TB" };
            var unit = 0;
            while (size >= 1024 && unit < units.Length - 1)
            {
                size /= 1024;
                unit++;
            }

            return $"{size:0.##} {units[unit]}";
        }

        private static string ResolvePagedOutputFolder(string baseFolder, int pageCount)
        {
            var folderName = pageCount <= 2 ? TwoPagesFolderName : MoreThanTwoPagesFolderName;
            var resolvedBase = baseFolder ?? string.Empty;
            var targetFolder = Path.Combine(resolvedBase, folderName);

            if (!string.IsNullOrWhiteSpace(targetFolder))
                Directory.CreateDirectory(targetFolder);

            return targetFolder;
        }

        private static int GetPdfPageCount(string filePath)
        {
            using var doc = PdfReader.Open(filePath, PdfDocumentOpenMode.Import);
            return doc.PageCount;
        }

        internal sealed class TempFolderSummary
        {
            public string FolderPath { get; set; }
            public int DeletedFiles { get; set; }
            public long DeletedBytes { get; set; }
            public long RemainingBytes { get; set; }
        }

        internal sealed class TempCleanupSummary
        {
            public int DeletedFiles { get; set; }
            public long DeletedBytes { get; set; }
            public long RemainingBytes { get; set; }
            public TempFolderSummary ProcessTemp { get; set; }
            public TempFolderSummary CrystalTemp { get; set; }
        }
    }
}
