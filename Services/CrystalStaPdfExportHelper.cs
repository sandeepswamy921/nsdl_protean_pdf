using CrystalDecisions.CrystalReports.Engine;
using CrystalDecisions.Shared;
using NSDL_Protean_DNF.Infrastructure;
using System;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Threading;

namespace NSDL_Protean_DNF.Services
{
    using SystemDataSet = global::System.Data.DataSet;

    internal static class CrystalStaPdfExportHelper
    {
        public static string ExportRangeReportToPdf(
            string reportPath,
            SystemDataSet dataSet,
            string fileName,
            string contextLabel,
            Action<ReportDocument, SystemDataSet> bindReportTables)
        {
            if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA)
                return ExportCrystalToDiskWithRetries(reportPath, dataSet, fileName, contextLabel, bindReportTables);

            ExceptionDispatchInfo captured = null;
            string resultPath = null;
            using var done = new ManualResetEventSlim(false);
            var exportThread = new Thread(() =>
            {
                try
                {
                    resultPath = ExportCrystalToDiskWithRetries(reportPath, dataSet, fileName, contextLabel, bindReportTables);
                }
                catch (Exception ex)
                {
                    captured = ExceptionDispatchInfo.Capture(ex);
                }
                finally
                {
                    done.Set();
                }
            })
            {
                Name = "CrystalTier2RangePdfExportSTA",
                IsBackground = false
            };
            exportThread.SetApartmentState(ApartmentState.STA);
            exportThread.Start();
            done.Wait();
            captured?.Throw();
            return resultPath;
        }

        private static string ExportCrystalToDiskWithRetries(
            string reportPath,
            SystemDataSet dataSet,
            string fileName,
            string contextLabel,
            Action<ReportDocument, SystemDataSet> bindReportTables)
        {
            const int maxAttempts = 3;
            for (var attempt = 1; attempt <= maxAttempts; attempt++)
            {
                ReportDocument report = null;
                try
                {
                    LogHelper.WriteProcessCheckpoint(
                        "Crystal",
                        $"{contextLabel} attempt {attempt}/{maxAttempts}: new ReportDocument, load '{reportPath}'");
                    report = new ReportDocument();
                    report.Load(reportPath);
                    bindReportTables(report, dataSet);
                    report.PrintOptions.NoPrinter = true;
                    report.PrintOptions.PaperOrientation = PaperOrientation.Portrait;
                    report.ReportOptions.EnableSaveDataWithReport = false;
                    report.ReportOptions.EnableUseDummyData = false;

                    LogHelper.WriteProcessCheckpoint("Crystal", $"{contextLabel}: Export -> '{fileName}'");
                    TryDeleteFile(fileName);
                    ExportPdfToDisk(report, fileName);

                    if (!File.Exists(fileName) || new FileInfo(fileName).Length < 1024)
                        throw new InvalidOperationException("Crystal wrote a PDF that is missing or too small to be valid.");

                    return fileName;
                }
                catch (Exception ex) when (attempt < maxAttempts && !IsNonRetriableCrystalExportAttempt(ex))
                {
                    LogHelper.LogWarning(
                        "Crystal",
                        $"{contextLabel}: export attempt {attempt}/{maxAttempts} failed: {ex.GetBaseException().Message}");
                    TryDeleteFile(fileName);
                    Thread.Sleep(800 * attempt);
                }
                finally
                {
                    if (report != null)
                    {
                        try { report.Close(); } catch { }
                        try { report.Dispose(); } catch { }
                    }
                }
            }

            throw new InvalidOperationException(
                $"{contextLabel}: Crystal PDF export failed after {maxAttempts} attempts. Output path was '{fileName}'.");
        }

        private static void ExportPdfToDisk(ReportDocument report, string fileName)
        {
            var exportOptions = report.ExportOptions;
            exportOptions.ExportDestinationType = ExportDestinationType.DiskFile;
            exportOptions.ExportFormatType = ExportFormatType.PortableDocFormat;
            exportOptions.DestinationOptions = new DiskFileDestinationOptions { DiskFileName = fileName };
            exportOptions.FormatOptions = new PdfRtfWordFormatOptions { UsePageRange = false };
            report.Export();
        }

        private static bool IsNonRetriableCrystalExportAttempt(Exception ex) =>
            ex is CrystalExportHardFailException || ex is OperationCanceledException;

        private static void TryDeleteFile(string path)
        {
            try
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
            catch
            {
            }
        }
    }
}
