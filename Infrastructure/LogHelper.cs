using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;

namespace NSDL_Protean_DNF.Infrastructure
{
    internal static class LogHelper
    {
        private static readonly object Sync = new();
        private static readonly object FolderSync = new();
        private static readonly object LightCheckpointThrottleSync = new();
        private static DateTime _lightCheckpointLastDiskWriteUtc = DateTime.MinValue;
        /// <summary>Routine Crystal PDF exports call checkpoints very frequently; rewriting the same file every time serializes exporters.</summary>
        private const int LightCheckpointMinIntervalMs = 2000;

        private static int _batchPipelineFileLogSuppressionDepth;

        /// <summary>
        /// While active (paired with <see cref="EndBatchPipelineFileLogSuppression"/>), skips
        /// <see cref="LogInfoToFile"/>, <see cref="LogWarningToFile"/>, and <see cref="WriteProcessCheckpoint"/> disk I/O.
        /// <see cref="LogErrorToFile"/> and <see cref="LogError"/> still write. Used for high-volume Tier-1 non-subscriber batch PDF runs.
        /// </summary>
        public static void BeginBatchPipelineFileLogSuppression() =>
            Interlocked.Increment(ref _batchPipelineFileLogSuppressionDepth);

        public static void EndBatchPipelineFileLogSuppression()
        {
            Interlocked.Decrement(ref _batchPipelineFileLogSuppressionDepth);
        }

        private static bool IsBatchPipelineFileLogSuppressed => Volatile.Read(ref _batchPipelineFileLogSuppressionDepth) > 0;
        private const string ErrorLogFile = "apy_errors.log";
        private const string ActivityLogFile = "apy_activity.txt";
        /// <summary>
        /// Single-file “last known step” written with WriteThrough so a native Crystal crash still leaves a forensic hint on disk.
        /// </summary>
        public const string LastCheckpointFileName = "last_operation_checkpoint.txt";

        public const string ProcessTraceFileName = "process_trace.log";
        private static bool _logFolderInitialized;
        private static string _logFolder;

        /// <summary>Where <see cref="LastCheckpointFileName"/> and apy_errors.log are written; null if all candidates failed (rare).</summary>
        public static string GetResolvedLogDirectoryOrNull()
        {
            if (TryGetLogFolder(out var f) && !string.IsNullOrWhiteSpace(f))
                return f;
            return null;
        }

        public static void LogInfo(string tag, string message)
        {
            try
            {
                var entry = BuildEntry(tag, "INFO", message);
                AppendToLogs(entry, ActivityLogFile);
            }
            catch (Exception logEx)
            {
                ShowLogFailure(logEx);
            }
        }

        public static void LogWarning(string tag, string message)
        {
            try
            {
                var entry = BuildEntry(tag, "WARN", message);
                AppendToLogs(entry, ActivityLogFile);
            }
            catch (Exception logEx)
            {
                ShowLogFailure(logEx);
            }
        }

        public static void LogInfoToFile(string fileName, string tag, string message)
        {
            if (IsBatchPipelineFileLogSuppressed)
                return;
            try
            {
                var entry = BuildEntry(tag, "INFO", message);
                AppendToLogs(entry, fileName);
            }
            catch (Exception logEx)
            {
                ShowLogFailure(logEx);
            }
        }

        public static void LogWarningToFile(string fileName, string tag, string message)
        {
            if (IsBatchPipelineFileLogSuppressed)
                return;
            try
            {
                var entry = BuildEntry(tag, "WARN", message);
                AppendToLogs(entry, fileName);
            }
            catch (Exception logEx)
            {
                ShowLogFailure(logEx);
            }
        }

        public static void LogErrorToFile(string fileName, string tag, string message)
        {
            try
            {
                var entry = BuildEntry(tag, "ERROR", message);
                AppendToLogs(entry, fileName);
            }
            catch (Exception logEx)
            {
                ShowLogFailure(logEx);
            }
        }

        public static void LogError(string tag, Exception ex)
        {
            try
            {
                var entry = BuildEntry(tag, "ERROR", ex.ToString());
                AppendToLogs(entry, ErrorLogFile, ActivityLogFile);
            }
            catch (Exception logEx)
            {
                ShowLogFailure(logEx);
            }
        }

        public static void LogCrystalRuntimeInfo(string tag)
        {
            try
            {
                var entry = BuildCrystalRuntimeEntry(tag);
                AppendToLogs(entry, ErrorLogFile, ActivityLogFile);
            }
            catch (Exception logEx)
            {
                ShowLogFailure(logEx);
            }
        }

        /// <summary>
        /// Builds a short user-facing message describing where to find <see cref="LastCheckpointFileName"/> for crash diagnosis.
        /// </summary>
        public static string BuildLastCheckpointUserHint()
        {
            try
            {
                if (TryGetCheckpointFilePath(out var path) && !string.IsNullOrWhiteSpace(path) && File.Exists(path))
                {
                    var text = File.ReadAllText(path).Trim();
                    if (text.Length > 600)
                        text = text.Substring(0, 597) + "...";
                    return $"Last checkpoint file:{Environment.NewLine}{path}{Environment.NewLine}{text}";
                }

                if (!TryGetLogFolder(out var logFolder) || string.IsNullOrWhiteSpace(logFolder))
                {
                    return "Log folder autodetection had no file yet. Check " + EmergencyLog.FatalLastErrorFileName
                        + " next to the .exe, under %LocalAppData%\\NSDL_Protean\\, and in %TEMP%. "
                        + "If the app dies with no new file, it is often a native (Crystal) crash — use Windows Event Viewer → Application (errors for this .exe).";
                }

                return
                    $"No {LastCheckpointFileName} found in {logFolder} yet. If the app closes instantly, look for {EmergencyLog.FatalLastErrorFileName} next to the .exe, or a native fault in Event Viewer.";
            }
            catch (Exception ex)
            {
                return "Could not read checkpoint file: " + ex.Message;
            }
        }

        /// <summary>
        /// Writes a forensic checkpoint. For routine Crystal export steps, only <see cref="LastCheckpointFileName"/> is
        /// updated (throttled to every few seconds so parallel PDF exporters do not serialize on one file);
        /// WriteThrough <see cref="ProcessTraceFileName"/> / mirror writes are skipped. Load/bind/error paths still perform full durable I/O.
        /// </summary>
        public static void WriteProcessCheckpoint(string tag, string message)
        {
            if (IsBatchPipelineFileLogSuppressed)
                return;
            try
            {
                var proc = Process.GetCurrentProcess();
                var memMb = proc.WorkingSet64 / (1024 * 1024);
                var line =
                    $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{tag}] {message} | " +
                    $"PID={proc.Id}, x64={Environment.Is64BitProcess}, WS_MB≈{memMb}{Environment.NewLine}";

                var omitExpensiveIo = ShouldOmitExpensiveCheckpointIo(tag, message);
                if (omitExpensiveIo && !ConsumeLightCheckpointDiskWriteSlot())
                    return;

                if (TryGetLogFolder(out var logFolder) && !string.IsNullOrWhiteSpace(logFolder))
                {
                    var checkpointPath = Path.Combine(logFolder, LastCheckpointFileName);
                    File.WriteAllText(checkpointPath, line, Encoding.UTF8);

                    if (!omitExpensiveIo)
                    {
                        var tracePath = Path.Combine(logFolder, ProcessTraceFileName);
                        lock (Sync)
                        {
                            using var fs = new FileStream(
                                tracePath,
                                FileMode.Append,
                                FileAccess.Write,
                                FileShare.ReadWrite,
                                4096,
                                FileOptions.WriteThrough);
                            using var sw = new StreamWriter(fs, Encoding.UTF8);
                            sw.Write(line);
                            sw.Flush();
                            fs.Flush(true);
                        }
                    }
                }

                if (!omitExpensiveIo)
                    WriteCheckpointMirror(line);
            }
            catch
            {
                // never throw from diagnostics
            }
        }

        /// <returns>True if this call should perform the single-file checkpoint write (rate-limited for light paths).</returns>
        private static bool ConsumeLightCheckpointDiskWriteSlot()
        {
            lock (LightCheckpointThrottleSync)
            {
                var now = DateTime.UtcNow;
                if ((now - _lightCheckpointLastDiskWriteUtc).TotalMilliseconds < LightCheckpointMinIntervalMs)
                    return false;
                _lightCheckpointLastDiskWriteUtc = now;
                return true;
            }
        }

        /// <summary>
        /// Routine Crystal export checkpoints fire on every PDF; write-through trace + mirror are omitted so long runs
        /// are not dominated by synchronous disk flushes.
        /// </summary>
        private static bool ShouldOmitExpensiveCheckpointIo(string tag, string message)
        {
            if (string.IsNullOrEmpty(tag) || message == null)
                return false;

            if (!string.Equals(tag, "Crystal", StringComparison.Ordinal))
                return false;

            return message.IndexOf("Export (cached) ->", StringComparison.Ordinal) >= 0 ||
                   message.IndexOf("Export (cached) →", StringComparison.Ordinal) >= 0 ||
                   message.IndexOf("ExportToDisk ->", StringComparison.Ordinal) >= 0 ||
                   message.IndexOf("ExportToDisk →", StringComparison.Ordinal) >= 0 ||
                   message.IndexOf("ExportToDisk returned OK", StringComparison.Ordinal) >= 0 ||
                   message.IndexOf(": Export ->", StringComparison.Ordinal) >= 0 ||
                   message.IndexOf(": Export →", StringComparison.Ordinal) >= 0 ||
                   message.IndexOf("Export returned OK", StringComparison.Ordinal) >= 0;
        }

        private static void WriteCheckpointMirror(string line)
        {
            try
            {
                var local = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "NSDL_Protean",
                    LastCheckpointFileName);
                var dir = Path.GetDirectoryName(local);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);
                var bytes = Encoding.UTF8.GetBytes(line);
                using (var fs = new FileStream(
                    local,
                    FileMode.Create,
                    FileAccess.Write,
                    FileShare.Read,
                    4096,
                    FileOptions.WriteThrough))
                {
                    fs.Write(bytes, 0, bytes.Length);
                    fs.Flush(true);
                }
            }
            catch
            {
            }
        }

        private static void ShowLogFailure(Exception ex)
        {
            try
            {
                var msg = "Failed to write error log:\n" + ex.Message;

                if (Application.Current?.Dispatcher == null)
                {
                    MessageBox.Show(msg, "Log Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                if (Application.Current.Dispatcher.CheckAccess())
                {
                    MessageBox.Show(msg, "Log Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
                else
                {
                    Application.Current.Dispatcher.Invoke(() =>
                        MessageBox.Show(msg, "Log Error", MessageBoxButton.OK, MessageBoxImage.Warning));
                }
            }
            catch
            {
                // avoid throwing from logger
            }
        }

        private static string BuildCrystalRuntimeEntry(string tag)
        {
            var now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            var baseDir = AppDomain.CurrentDomain.BaseDirectory ?? "(null)";
            var bin = Environment.Is64BitProcess ? "x64" : "x86";

            var engine = FindAssemblyInfo("CrystalDecisions.CrystalReports.Engine");
            var dataDef = FindAssemblyInfo("CrystalDecisions.ReportAppServer.DataDefModel");

            return
                $"{now} [{tag}] Crystal runtime info\n" +
                $"  BaseDirectory: {baseDir}\n" +
                $"  ProcessBitness: {bin}\n" +
                $"  Engine: {engine}\n" +
                $"  DataDefModel: {dataDef}\n";
        }

        private static string BuildEntry(string tag, string level, string message)
        {
            return $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [{level}] [{tag}] {message}{Environment.NewLine}";
        }

        private static void AppendToLogs(string entry, params string[] fileNames)
        {
            if (!TryGetLogFolder(out var logFolder) || string.IsNullOrWhiteSpace(logFolder))
            {
                try
                {
                    EmergencyLog.AppendLine(entry.Replace(Environment.NewLine, " | ").Trim(), "log-fallback");
                }
                catch
                {
                }
                return;
            }

            lock (Sync)
            {
                try
                {
                    foreach (var fileName in fileNames.Where(name => !string.IsNullOrWhiteSpace(name)).Distinct())
                    {
                        var filePath = Path.Combine(logFolder, fileName);
                        File.AppendAllText(filePath, entry);
                    }
                }
                catch
                {
                    try
                    {
                        EmergencyLog.AppendLine(entry.Replace(Environment.NewLine, " | ").Trim(), "log-fallback");
                    }
                    catch
                    {
                    }
                }
            }
        }

        /// <summary>
        /// Picks the first existing checkpoint file from known locations.
        /// </summary>
        private static bool TryGetCheckpointFilePath(out string path)
        {
            path = null;
            try
            {
                if (TryGetLogFolder(out var logFolder) && !string.IsNullOrWhiteSpace(logFolder))
                {
                    var p = Path.Combine(logFolder, LastCheckpointFileName);
                    if (File.Exists(p)) { path = p; return true; }
                }
            }
            catch
            {
            }

            try
            {
                var local = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "NSDL_Protean",
                    LastCheckpointFileName);
                if (File.Exists(local)) { path = local; return true; }
            }
            catch
            {
            }

            try
            {
                var ne = Path.Combine(AppDomain.CurrentDomain.BaseDirectory ?? ".", LastCheckpointFileName);
                if (File.Exists(ne)) { path = ne; return true; }
            }
            catch
            {
            }

            return false;
        }

        private static bool TryGetLogFolder(out string logFolder)
        {
            lock (FolderSync)
            {
                if (!_logFolderInitialized)
                {
                    _logFolderInitialized = true;
                    _logFolder = ResolveWritableLogRootNoUserPrompt();
                }

                logFolder = _logFolder;
                return !string.IsNullOrWhiteSpace(logFolder);
            }
        }

        /// <summary>
        /// Picks a log directory without the interactive "pick another folder" path so logging never fails silently.
        /// Tries the configured output drive first, then LocalAppData, then next to the .exe, then %TEMP%.
        /// </summary>
        private static string ResolveWritableLogRootNoUserPrompt()
        {
            var candidates = new[]
            {
                OutputFolderHelper.LogPath,
                Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "NSDL_Protean",
                    "Logs"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory ?? ".", "Logs"),
                Path.Combine(Path.GetTempPath(), "NSDL_Protean_Logs")
            };
            foreach (var c in candidates)
            {
                if (TryCreateWritableTest(c, out var resolved))
                    return resolved;
            }
            return null;
        }

        private static bool TryCreateWritableTest(string path, out string resolved)
        {
            resolved = null;
            if (string.IsNullOrWhiteSpace(path))
                return false;
            try
            {
                Directory.CreateDirectory(path);
                var test = Path.Combine(path, "._w_" + Process.GetCurrentProcess().Id + ".tmp");
                File.WriteAllText(test, "1", Encoding.UTF8);
                File.Delete(test);
                resolved = path;
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static string FindAssemblyInfo(string simpleName)
        {
            var asm = AppDomain.CurrentDomain
                .GetAssemblies()
                .FirstOrDefault(a => string.Equals(a.GetName().Name, simpleName, StringComparison.OrdinalIgnoreCase));

            if (asm == null)
                return "Not loaded";

            var name = asm.GetName();
            var location = "(dynamic)";
            try
            {
                location = asm.Location;
            }
            catch
            {
                // ignore
            }

            return $"{name.Name}, Version={name.Version}, Location={location}";
        }
    }
}
