using NSDL_Protean_DNF.Infrastructure;
using NSDL_Protean_DNF.Services;
using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace NSDL_Protean_DNF
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        public App()
        {
            // Register before App.InitializeComponent/OnStartup so early failures are still reported.
            RegisterGlobalExceptionHandlers();
        }

        private void RegisterGlobalExceptionHandlers()
        {
            DispatcherUnhandledException -= OnDispatcherUnhandledException;
            DispatcherUnhandledException += OnDispatcherUnhandledException;
            AppDomain.CurrentDomain.UnhandledException -= OnAppDomainUnhandledException;
            AppDomain.CurrentDomain.UnhandledException += OnAppDomainUnhandledException;
            TaskScheduler.UnobservedTaskException -= OnUnobservedTaskException;
            TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            LogHelper.WriteProcessCheckpoint("Startup", "Global exception hooks already registered; continuing startup.");
            {
                var logDir = LogHelper.GetResolvedLogDirectoryOrNull();
                var emergency = string.Join(" | ", EmergencyLog.GetFatalFilePaths());
                LogHelper.LogInfo(
                    "Startup",
                    "Log/checkpoint directory: " + (logDir ?? "(not resolved; using emergency log paths)") + ". FatalError mirror files: " + emergency);
            }

            // Headless worker mode (used for out-of-proc Crystal exports to enable safe parallelism).
            // If activated, run the task and exit without starting the full WPF UI.
            if (TryRunHeadlessWorker(e.Args))
            {
                Shutdown(0);
                return;
            }

            PdfSharpFontBootstrapper.Ensure();
            OutputFolderHelper.PrepareProcessTemp();
            LogHelper.LogInfo("Startup", "Process temp prepared. " + OutputFolderHelper.GetCurrentTempSnapshot());
            LogCrystalDatasetModeAtStartup();

            try
            {
                ExcludedPranService.EnsureSchema(Db.Open, "Startup ExcludedPRAN APY");
                ExcludedPranService.EnsureSchema(Db.OpenProtean, "Startup ExcludedPRAN Protean");
                StateGlobalSortIndexSchemaService.EnsureSchema(Db.OpenProtean, "Startup State Global Sort");
                LogHelper.LogInfo("Startup", "ExcludedPRAN and State global-sort schema checks completed.");
            }
            catch (System.Exception ex)
            {
                // Keep app startup resilient; generation flows can still proceed where schema already matches.
                LogHelper.LogError("Startup", ex);
            }

            base.OnStartup(e);
        }

        private static void LogCrystalDatasetModeAtStartup()
        {
            try
            {
                if (global::NSDL_Protean_DNF.Properties.Settings.Default.UseLegacyDataSetMode)
                {
                    LogHelper.LogWarning(
                        "Startup",
                        "UseLegacyDataSetMode=True — Crystal batch export uses the slower full-DataSet path. " +
                        "Set <UseLegacyDataSetMode> to False under <applicationSettings><NSDL_Protean_DNF.Properties.Settings> " +
                        "in the deployed file next to the EXE (for example NSDL Protean.exe.config), then restart.");
                }
                else
                {
                    LogHelper.LogInfo(
                        "Startup",
                        "UseLegacyDataSetMode=False — fast push-bind Crystal path (see App.config applicationSettings).");
                }
            }
            catch (Exception ex)
            {
                LogHelper.LogWarning("Startup", "Could not read UseLegacyDataSetMode setting: " + ex.GetBaseException().Message);
            }
        }

        private static bool TryRunHeadlessWorker(string[] args)
        {
            if (args == null || args.Length == 0)
                return false;

            try
            {
                // Example:
                //   --worker-state-t1-range --importId 123 --fromRow 1 --toRow 500 --outputFolder "D:\Out"
                if (args.Any(a => string.Equals(a, "--worker-state-t1-nonsub-range", StringComparison.OrdinalIgnoreCase)))
                {
                    var importId = GetLongArg(args, "--importId");
                    var fromRow = (int)GetLongArg(args, "--fromRow");
                    var toRow = (int)GetLongArg(args, "--toRow");
                    var outputFolder = GetStringArg(args, "--outputFolder");
                    var chunkSize = (int)GetLongArg(args, "--chunkSize");
                    var workerCount = (int)GetLongArg(args, "--workers");
                    var maxExporters = (int)GetLongArg(args, "--maxExporters");

                    if (importId <= 0 || fromRow <= 0 || toRow < fromRow || string.IsNullOrWhiteSpace(outputFolder))
                        throw new ArgumentException(
                            "Worker arguments invalid. Required: --importId --fromRow --toRow --outputFolder. " +
                            "Optional: --chunkSize --workers --maxExporters.");

                    if (chunkSize <= 0)
                        chunkSize = 3000;

                    if (workerCount <= 0)
                        workerCount = 12;
                    if (maxExporters <= 0)
                        maxExporters = 4;

                    LogHelper.WriteProcessCheckpoint(
                        "Worker",
                        $"StateT1NonSubRange starting. ImportId={importId}, FromRow={fromRow}, ToRow={toRow}, " +
                        $"ChunkSize={chunkSize}, Workers={workerCount}, MaxExporters={maxExporters}, OutputFolder='{outputFolder}'.");

                    var service = new StateTier1NonSubscribersCrystalService();
                    service.GenerateRowRangePdf(
                        importId,
                        outputFolder,
                        fromRow,
                        toRow,
                        chunkSize,
                        progress: null,
                        control: null,
                        workerCount,
                        maxExporters);

                    LogHelper.WriteProcessCheckpoint(
                        "Worker",
                        $"StateT1NonSubRange completed. ImportId={importId}, FromRow={fromRow}, ToRow={toRow}.");
                    Environment.ExitCode = 0;
                    return true;
                }

                if (args.Any(a => string.Equals(a, "--worker-state-t1-range", StringComparison.OrdinalIgnoreCase)))
                {
                    var importId = GetLongArg(args, "--importId");
                    var fromRow = (int)GetLongArg(args, "--fromRow");
                    var toRow = (int)GetLongArg(args, "--toRow");
                    var outputFolder = GetStringArg(args, "--outputFolder");

                    if (importId <= 0 || fromRow <= 0 || toRow <= 0 || string.IsNullOrWhiteSpace(outputFolder))
                        throw new ArgumentException("Worker arguments invalid. Required: --importId --fromRow --toRow --outputFolder.");

                    LogHelper.WriteProcessCheckpoint(
                        "Worker",
                        $"StateT1Range starting. ImportId={importId}, FromRow={fromRow}, ToRow={toRow}, OutputFolder='{outputFolder}'.");

                    var service = new StateTier1SchemeCrystalService();
                    service.GenerateRangeSinglePdf(importId, fromRow, toRow, outputFolder, progress: null);

                    LogHelper.WriteProcessCheckpoint(
                        "Worker",
                        $"StateT1Range completed. ImportId={importId}, FromRow={fromRow}, ToRow={toRow}.");
                    Environment.ExitCode = 0;
                    return true;
                }

                if (args.Any(a => string.Equals(a, "--worker-state-t1-scheme-batch", StringComparison.OrdinalIgnoreCase)))
                {
                    var importId = GetLongArg(args, "--importId");
                    var batchNumber = (int)GetLongArg(args, "--batchNumber");
                    var batchSize = (int)GetLongArg(args, "--batchSize");
                    var startRow = (int)GetLongArg(args, "--startRow");
                    var endRow = (int)GetLongArg(args, "--endRow");
                    var outputFolder = GetStringArg(args, "--outputFolder");

                    if (importId <= 0 || batchNumber <= 0 || batchSize <= 0 || startRow <= 0 || endRow <= 0 || string.IsNullOrWhiteSpace(outputFolder))
                        throw new ArgumentException("Worker arguments invalid for scheme batch export.");

                    LogHelper.WriteProcessCheckpoint(
                        "Worker",
                        $"StateT1SchemeBatch starting. ImportId={importId}, Batch={batchNumber}, Rows={startRow}-{endRow}, OutputFolder='{outputFolder}'.");

                    var service = new StateTier1SchemeCrystalService();
                    service.ExportSingleBatchPdf(importId, batchNumber, batchSize, startRow, endRow, outputFolder);

                    LogHelper.WriteProcessCheckpoint(
                        "Worker",
                        $"StateT1SchemeBatch completed. ImportId={importId}, Batch={batchNumber}, Rows={startRow}-{endRow}.");
                    Environment.ExitCode = 0;
                    return true;
                }

                return false;
            }
            catch (Exception ex)
            {
                LogHelper.WriteProcessCheckpoint("Worker.Error", $"{ex.GetType().Name}: {ex.Message}");
                LogHelper.LogError("Worker", ex);
                Environment.ExitCode = 2;
                return true; // Worker mode was requested, even if it failed.
            }
        }

        private static string GetStringArg(string[] args, string key)
        {
            for (var i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], key, StringComparison.OrdinalIgnoreCase))
                    return args[i + 1];
            }
            return null;
        }

        private static long GetLongArg(string[] args, string key)
        {
            var raw = GetStringArg(args, key);
            if (string.IsNullOrWhiteSpace(raw))
                return 0;

            return long.TryParse(raw.Trim(), out var value) ? value : 0;
        }

        private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            LogHelper.WriteProcessCheckpoint(
                "Dispatcher.Unhandled",
                $"{e.Exception.GetType().FullName}: {e.Exception.Message}");
            LogHelper.LogError("Unhandled Dispatcher", e.Exception);
            e.Handled = true;

            string hint = null;
            try
            {
                hint = LogHelper.BuildLastCheckpointUserHint();
            }
            catch
            {
            }

            var preface = "The app caught an unexpected error on the UI thread and will try to keep running. You can try resuming; progress may be preserved."
                + (string.IsNullOrWhiteSpace(hint) ? "" : "\n\n" + hint);
            CrashMessageBox.ShowException("Unexpected Error (UI thread)", e.Exception, preface);
        }

        private static void OnAppDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            var terminating = e.IsTerminating ? "TERMINATING " : string.Empty;
            if (e.ExceptionObject is Exception ex)
            {
                LogHelper.WriteProcessCheckpoint(
                    "AppDomain.Unhandled",
                    $"{terminating}exception: {ex.GetType().FullName}: {ex.Message}");
                LogHelper.LogError("Unhandled AppDomain", ex);

                string hint = null;
                try
                {
                    hint = LogHelper.BuildLastCheckpointUserHint();
                }
                catch
                {
                }

                var preface = e.IsTerminating
                    ? "A fatal unhandled error is closing the application. Details below. Also check apy_errors.log in the app log folder."
                    : "A thread threw an unhandled exception. The process may still continue, but the operation on that thread failed. Details below.";
                if (!string.IsNullOrWhiteSpace(hint))
                    preface += "\n\n" + hint;

                var title = e.IsTerminating ? "Fatal error" : "Background thread error";
                CrashMessageBox.ShowException(title, ex, preface);
                return;
            }

            var msg = "Unhandled non-exception error object: " + (e.ExceptionObject?.ToString() ?? "(null)");
            LogHelper.WriteProcessCheckpoint("AppDomain.Unhandled", terminating + msg);
            LogHelper.LogErrorToFile("apy_errors.log", "Unhandled AppDomain", msg);
            CrashMessageBox.Show("Unhandled AppDomain (non-Exception object)", msg);
        }

        private static void OnUnobservedTaskException(object sender, UnobservedTaskExceptionEventArgs e)
        {
            LogHelper.LogError("Unhandled Task (unobserved)", e.Exception);
            e.SetObserved();
            CrashMessageBox.ShowException(
                "Unobserved task error",
                e.Exception,
                "A background Task failed after it completed (unobserved exception). Details below. Check apy_errors.log for the full log.");
        }
    }

}
