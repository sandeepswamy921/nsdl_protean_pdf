using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using NSDL_Protean_DNF.Services;

namespace NSDL_Protean_DNF.Infrastructure
{
    internal static class PdfBatchSplitter
    {
        private const string LogTag = "PDF Batch Splitter";

        // Matches "PRAN ... 123456789012" across common label variants.
        private static readonly Regex PranRegex = new Regex(
            @"\bPRAN\b[^\d]{0,25}(?<pran>\d{8,16})\b",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public static IReadOnlyList<string> SplitPdfIntoBatchFiles(
            string sourcePdfPath,
            IReadOnlyList<IReadOnlyCollection<long>> batchPranSets,
            IReadOnlyList<long> orderedPrans,
            Func<int, string> buildBatchOutputPath,
            int maxDegreeOfParallelism,
            Action<int, string> progress,
            Action<int, string, IReadOnlyCollection<long>> onBatchCompleted)
        {
            if (string.IsNullOrWhiteSpace(sourcePdfPath))
                throw new ArgumentNullException(nameof(sourcePdfPath));
            if (!File.Exists(sourcePdfPath))
                throw new FileNotFoundException("Source PDF not found.", sourcePdfPath);
            if (batchPranSets == null)
                throw new ArgumentNullException(nameof(batchPranSets));
            if (buildBatchOutputPath == null)
                throw new ArgumentNullException(nameof(buildBatchOutputPath));

            var effectiveWorkers = Math.Max(1, maxDegreeOfParallelism);
            var totalBatches = batchPranSets.Count;
            if (totalBatches == 0)
                return Array.Empty<string>();

            progress?.Invoke(75, $"Analyzing full PDF ({Path.GetFileName(sourcePdfPath)})...");

            var pageGroups = BuildPranPageGroups(sourcePdfPath, orderedPrans);
            if (pageGroups.Count == 0)
                LogHelper.LogWarning(LogTag, $"No PRAN page groups could be resolved for '{sourcePdfPath}'. Splitting will fall back to PRAN order only.");

            // Fast lookup: PRAN -> pages (0-based indices)
            var pagesByPran = new Dictionary<long, List<int>>();
            foreach (var group in pageGroups)
            {
                if (!pagesByPran.TryGetValue(group.Pran, out var list))
                {
                    list = new List<int>();
                    pagesByPran[group.Pran] = list;
                }
                list.AddRange(group.PageIndexes);
            }

            var results = new string[totalBatches];
            var completed = 0;

            void WriteBatch(int batchIndex)
            {
                var batchNumber = batchIndex + 1;
                var batchPrans = batchPranSets[batchIndex] ?? Array.Empty<long>();
                var outPath = buildBatchOutputPath(batchNumber);

                progress?.Invoke(
                    80 + ((batchNumber - 1) * 15 / Math.Max(1, totalBatches)),
                    $"Writing batch {batchNumber}/{totalBatches}...");

                var pageIndexes = ResolvePagesForBatch(batchPrans, pagesByPran);
                WritePdfPages(sourcePdfPath, pageIndexes, outPath);

                outPath = OutputFolderHelper.RoutePdfByPageCount(outPath);
                results[batchIndex] = outPath;

                var done = Interlocked.Increment(ref completed);
                progress?.Invoke(80 + (done * 20 / Math.Max(1, totalBatches)), $"Batch {batchNumber}/{totalBatches} completed.");
                onBatchCompleted?.Invoke(batchIndex + 1, outPath, batchPrans);
            }

            if (totalBatches <= 1 || effectiveWorkers <= 1)
            {
                for (var i = 0; i < totalBatches; i++)
                    WriteBatch(i);
            }
            else
            {
                var options = new ParallelOptions { MaxDegreeOfParallelism = effectiveWorkers };
                Parallel.For(0, totalBatches, options, WriteBatch);
            }

            return results.ToList();
        }

        private static List<(long Pran, List<int> PageIndexes)> BuildPranPageGroups(string pdfPath, IReadOnlyList<long> expectedPrans)
        {
            using var source = PdfReader.Open(pdfPath, PdfDocumentOpenMode.Import);
            var pageCount = source.PageCount;
            var expectedSet = expectedPrans == null
                ? new HashSet<long>()
                : new HashSet<long>(expectedPrans.Where(p => p > 0));

            // Extract text (prefer poppler pdftotext if installed).
            var pagesText = PdfTextExtractor.ExtractPages(
                pdfPath,
                pageCount,
                fallbackPerPage: _ => string.Empty);

            var groups = new List<(long Pran, List<int> PageIndexes)>();
            long currentPran = 0;

            for (var i = 0; i < pageCount; i++)
            {
                var text = i < pagesText.Count ? pagesText[i] : string.Empty;
                var pran = TryResolvePranFromText(text, expectedSet);

                if (pran.HasValue && pran.Value > 0)
                    currentPran = pran.Value;

                if (currentPran <= 0)
                    continue;

                if (groups.Count == 0 || groups[groups.Count - 1].Pran != currentPran)
                    groups.Add((currentPran, new List<int>()));

                groups[groups.Count - 1].PageIndexes.Add(i);
            }

            LogHelper.LogInfo(
                LogTag,
                $"BuildPranPageGroups resolved {groups.Count} PRAN groups from {pageCount} pages for '{Path.GetFileName(pdfPath)}'.");

            return groups;
        }

        private static long? TryResolvePranFromText(string text, HashSet<long> expectedPrans)
        {
            if (string.IsNullOrWhiteSpace(text))
                return null;

            var match = PranRegex.Match(text);
            if (match.Success)
            {
                var raw = match.Groups["pran"]?.Value;
                if (long.TryParse(raw, out var pran) && pran > 0)
                {
                    if (expectedPrans == null || expectedPrans.Count == 0 || expectedPrans.Contains(pran))
                        return pran;
                }
            }

            // Fallback: if the page contains one of the expected PRANs as a whole token.
            // Keep it cheap: only do this when expected set is small-ish.
            if (expectedPrans != null && expectedPrans.Count > 0 && expectedPrans.Count <= 5000)
            {
                foreach (var pran in expectedPrans)
                {
                    if (text.IndexOf(pran.ToString(), StringComparison.Ordinal) >= 0)
                        return pran;
                }
            }

            return null;
        }

        private static List<int> ResolvePagesForBatch(IReadOnlyCollection<long> batchPrans, Dictionary<long, List<int>> pagesByPran)
        {
            var pages = new List<int>();
            if (batchPrans == null || batchPrans.Count == 0)
                return pages;

            foreach (var pran in batchPrans)
            {
                if (pran <= 0)
                    continue;

                if (pagesByPran.TryGetValue(pran, out var pranPages) && pranPages != null && pranPages.Count > 0)
                    pages.AddRange(pranPages);
            }

            pages.Sort();
            return pages.Distinct().ToList();
        }

        private static void WritePdfPages(string sourcePdfPath, IReadOnlyList<int> pageIndexes, string outputPath)
        {
            if (string.IsNullOrWhiteSpace(outputPath))
                throw new ArgumentNullException(nameof(outputPath));

            Directory.CreateDirectory(Path.GetDirectoryName(outputPath) ?? string.Empty);

            using var input = PdfReader.Open(sourcePdfPath, PdfDocumentOpenMode.Import);
            using var output = new PdfDocument();

            if (pageIndexes != null && pageIndexes.Count > 0)
            {
                foreach (var index in pageIndexes)
                {
                    if (index < 0 || index >= input.PageCount)
                        continue;

                    output.AddPage(input.Pages[index]);
                }
            }

            output.Save(outputPath);
        }
    }
}

