using NSDL_Protean_DNF.Models;
using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

namespace NSDL_Protean_DNF.Infrastructure
{
    public sealed class PersistedMultipleProgressBannerContext
    {
        public GenerationProgressStore ProgressStore { get; init; }
        public string ProgressKey { get; init; }
        public Func<bool> IsExportRunning { get; init; }
        public Action<int, int, long, int> ShowBanner { get; init; }
        public Action HideBanner { get; init; }
        public Action ClearProgress { get; init; }
        public Action<(long ImportId, int? BatchSize)> SetResumeAcknowledged { get; init; }
        public Action<string> LogInfo { get; init; }
        public Window OwnerWindow { get; init; }
    }

    public static class StateReportExportPageSupport
    {
        public static void RestorePersistedMultipleProgressBanner(PersistedMultipleProgressBannerContext ctx)
        {
            if (ctx == null)
                throw new ArgumentNullException(nameof(ctx));

            if (ctx.IsExportRunning?.Invoke() == true)
                return;

            if (!ctx.ProgressStore.TryLoad(ctx.ProgressKey, out var savedMultiple) ||
                savedMultiple == null ||
                !string.Equals(savedMultiple.Mode, "Multiple", StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(savedMultiple.Status, "InProgress", StringComparison.OrdinalIgnoreCase) ||
                savedMultiple.Batches == null ||
                savedMultiple.Batches.Count == 0)
            {
                return;
            }

            var totalBatches = savedMultiple.Batches.Count;
            var resumeIndex = ResolveResumeStartIndex(savedMultiple, totalBatches);
            var nextBatch = Math.Min(Math.Max(1, savedMultiple.NextBatchIndex + 1), totalBatches);
            var percent = (int)Math.Round(((nextBatch - 1) * 100.0) / Math.Max(1, totalBatches));

            var resumeText =
                $"A previous batch run was {savedMultiple.Status?.ToLower() ?? "stopped"} at batch " +
                $"{Math.Min(resumeIndex + 1, totalBatches)} of {totalBatches} for Import #{savedMultiple.ImportId}.\n\n" +
                "Do you want to resume from there when you run batch generation?";

            var result = ctx.OwnerWindow != null
                ? MessageBox.Show(ctx.OwnerWindow, resumeText, "Resume Batch Generation",
                    MessageBoxButton.YesNo, MessageBoxImage.Question)
                : MessageBox.Show(resumeText, "Resume Batch Generation",
                    MessageBoxButton.YesNo, MessageBoxImage.Question);

            if (result != MessageBoxResult.Yes)
            {
                ctx.ClearProgress?.Invoke();
                ctx.HideBanner?.Invoke();
                ctx.LogInfo?.Invoke(
                    $"User declined persisted multiple-progress resume on load. ImportId={savedMultiple.ImportId}, " +
                    $"NextBatch={nextBatch}, TotalBatches={totalBatches}.");
                return;
            }

            ctx.SetResumeAcknowledged?.Invoke((savedMultiple.ImportId, savedMultiple.BatchSize));
            ctx.ShowBanner?.Invoke(percent, nextBatch, savedMultiple.ImportId, totalBatches);
            ctx.LogInfo?.Invoke(
                $"Restored persisted multiple-progress banner. ImportId={savedMultiple.ImportId}, " +
                $"NextBatch={nextBatch}, TotalBatches={totalBatches}.");
        }

        public static int ResolveResumeStartIndex(GenerationProgressState state, int totalBatches)
        {
            if (state == null)
                return 0;

            return Math.Max(0, Math.Min(state.NextBatchIndex, Math.Max(0, totalBatches)));
        }

        public static async Task<bool> TryRunWithFolderFallbackAsync(
            string preferredPath,
            string purpose,
            Func<string, Task> work,
            Action<string> logInfo = null,
            Action<string> logWarning = null)
        {
            logInfo?.Invoke($"Resolving output folder. PreferredPath='{preferredPath}', Purpose='{purpose}'.");
            if (!OutputFolderHelper.TryResolveWritableFolder(preferredPath, purpose, out var outputFolder))
            {
                logWarning?.Invoke($"Output folder resolution failed for preferred path '{preferredPath}'.");
                return false;
            }

            try
            {
                logInfo?.Invoke($"Using output folder '{outputFolder}'.");
                await work(outputFolder);
                logInfo?.Invoke($"Work completed successfully in output folder '{outputFolder}'.");
                return true;
            }
            catch (Exception ex) when (OutputFolderHelper.IsAccessDeniedException(ex))
            {
                logWarning?.Invoke($"Access denied while using '{outputFolder}'. Attempting fallback folder. Error={ex.Message}");
                if (!OutputFolderHelper.TryPickAlternateFolder(outputFolder, purpose, out var fallbackFolder))
                {
                    logWarning?.Invoke($"Fallback folder selection failed or was cancelled for purpose '{purpose}'.");
                    return false;
                }

                logInfo?.Invoke($"Using fallback folder '{fallbackFolder}'.");
                await work(fallbackFolder);
                return true;
            }
        }

        public static string FormatExportFailureMessage(Exception ex)
        {
            if (ex == null)
                return string.Empty;

            if (ex is AggregateException aggregate)
            {
                return string.Join(
                    Environment.NewLine + Environment.NewLine,
                    aggregate.Flatten().InnerExceptions.Select(
                        inner => $"{inner.GetType().Name}: {inner.GetBaseException().Message}"));
            }

            var top = (ex.Message ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(top))
                return ex.GetBaseException().Message;

            var innerBase = ex.InnerException?.GetBaseException();
            if (innerBase != null &&
                !string.IsNullOrWhiteSpace(innerBase.Message) &&
                top.IndexOf(innerBase.Message, StringComparison.Ordinal) < 0)
            {
                return top + Environment.NewLine + Environment.NewLine + innerBase.GetType().Name + ": " +
                       innerBase.Message;
            }

            return top;
        }

        public static void ShowBatchExportFailure(
            Window owner,
            string summary,
            string checkpointHint = null)
        {
            var body = "Batch generation failed:\n\n" + summary;
            if (!string.IsNullOrWhiteSpace(checkpointHint))
                body += "\n\n" + checkpointHint;

            if (owner != null)
                MessageBox.Show(owner, body, "Batch export error", MessageBoxButton.OK, MessageBoxImage.Error);
            else
                MessageBox.Show(body, "Batch export error", MessageBoxButton.OK, MessageBoxImage.Error);
        }

        public static bool ShowNoEligibleTier2Prans(Window owner, string message)
        {
            if (owner != null)
            {
                MessageBox.Show(owner, message, "No PRAN data in batch", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }

            MessageBox.Show(message, "No PRAN data in batch", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
    }
}
