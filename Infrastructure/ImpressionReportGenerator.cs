using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using PdfSharp.Pdf.Content;
using PdfSharp.Pdf.Content.Objects;
using PdfSharp.Pdf.IO;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace NSDL_Protean_DNF.Infrastructure
{
    public sealed class ImpressionRow
    {
        public string FileName { get; set; }
        public string Pran { get; set; }
        public string Type { get; set; }
        public string Description { get; set; }
        public string GeneratedDate { get; set; }
        public int RowOrder { get; set; }
        public int TotalPages { get; set; }
        public int MoreThanHundredPages { get; set; }
        public bool[] PageFlags { get; set; }
    }

    /// <summary>
    /// Shared impression Excel generation (PRAN × page grid) used by Report Impression and File Breaking.
    /// </summary>
    public static class ImpressionReportGenerator
    {
        private const string LogTag = "Report Impression";
        public const int MaxPageColumns = 100;

        private static readonly Regex PranRegex = new Regex(@"\b\d{12}\b", RegexOptions.Compiled);
        private static readonly Regex PranLabelRegex = new Regex(
            @"\bPRAN\b[^0-9]{0,120}((?:\d[\s\-/]{0,2}){12})",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex PranGroupedRegex = new Regex(@"(?:\d[\s\-/]{0,2}){12}", RegexOptions.Compiled);

        private enum ImportDb
        {
            None,
            Apy,
            Protean
        }

        private static readonly ConcurrentDictionary<string, string> ImportDescriptionCache =
            new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public static string ResolveDescriptionFromFileName(string filePath)
        {
            if (!TryGetImportIdFromFileName(filePath, out var importId, out var importDb))
                return null;

            var cacheKey = $"{importDb}:{importId}";
            return ImportDescriptionCache.GetOrAdd(cacheKey, _ => LoadImportDescription(importId, importDb));
        }

        private static string LoadImportDescription(long importId, ImportDb importDb)
        {
            try
            {
                using var cn = importDb == ImportDb.Apy ? Db.Open() : Db.OpenProtean();
                using var cmd = cn.CreateCommand();

                cmd.CommandText = importDb == ImportDb.Apy
                    ? "SELECT Description FROM ImportHistory WHERE Id = @id"
                    : "SELECT Remarks FROM ImportHistory WHERE ImportId = @id";
                cmd.Parameters.AddWithValue("@id", importId);

                var result = cmd.ExecuteScalar();
                return result?.ToString();
            }
            catch
            {
                return null;
            }
        }

        public static string DeriveTypeFromFileName(string filePath, string folder)
        {
            var name = Path.GetFileNameWithoutExtension(filePath ?? string.Empty);
            if (string.IsNullOrWhiteSpace(name))
                return GuessTypeFromFolder(folder) ?? string.Empty;

            var upper = name.ToUpperInvariant();

            if (StartsWithAny(upper, "STATE_T1_SCHEME_SUBSCRIBER", "STATE_T1_SCHEME_SUBSCRIBERS") ||
                ContainsAny(upper, "_T1_SCHEME_SUBSCRIBER", "_T1_SCHEME_SUBSCRIBERS"))
                return "State T1 Scheme Subscribers";
            if (StartsWithAny(upper, "STATE_T1_NONSUBSCRIBER", "STATE_T1_NONSUBSCRIBERS") ||
                ContainsAny(upper, "_T1_NONSUBSCRIBER", "_T1_NONSUBSCRIBERS"))
                return "State T1 Non-Subscribers";
            if (StartsWithAny(upper, "STATE_T1_SUBSCRIBER", "STATE_T1_SUBSCRIBERS") ||
                ContainsAny(upper, "_T1_SUBSCRIBER", "_T1_SUBSCRIBERS"))
                return "State T1 Subscribers";
            if (StartsWithAny(upper, "STATE_T2_SCHEME_SUBSCRIBER", "STATE_T2_SCHEME_SUBSCRIBERS") ||
                ContainsAny(upper, "_T2_SCHEME_SUBSCRIBER", "_T2_SCHEME_SUBSCRIBERS"))
                return "State T2 Scheme Subscribers";
            if (StartsWithAny(upper, "STATE_T2_NONSUBSCRIBER", "STATE_T2_NONSUBSCRIBERS") ||
                ContainsAny(upper, "_T2_NONSUBSCRIBER", "_T2_NONSUBSCRIBERS"))
                return "State T2 Non-Subscribers";
            if (StartsWithAny(upper, "STATE_T2_SUBSCRIBER", "STATE_T2_SUBSCRIBERS") ||
                ContainsAny(upper, "_T2_SUBSCRIBER", "_T2_SUBSCRIBERS"))
                return "State T2 Subscribers";

            if (StartsWithAny(upper, "CENTRAL_T1_SCHEME_SUBSCRIBER", "CENTRAL_T1_SCHEME_SUBSCRIBERS"))
                return "Central T1 Scheme Subscribers";
            if (StartsWithAny(upper, "CENTRAL_T1_NONSUBSCRIBER", "CENTRAL_T1_NONSUBSCRIBERS"))
                return "Central T1 Non-Subscribers";
            if (StartsWithAny(upper, "CENTRAL_T1_SUBSCRIBER", "CENTRAL_T1_SUBSCRIBERS"))
                return "Central T1 Subscribers";
            if (StartsWithAny(upper, "CENTRAL_T2_SCHEME_SUBSCRIBER", "CENTRAL_T2_SCHEME_SUBSCRIBERS"))
                return "Central T2 Scheme Subscribers";
            if (StartsWithAny(upper, "CENTRAL_T2_NONSUBSCRIBER", "CENTRAL_T2_NONSUBSCRIBERS"))
                return "Central T2 Non-Subscribers";
            if (StartsWithAny(upper, "CENTRAL_T2_SUBSCRIBER", "CENTRAL_T2_SUBSCRIBERS"))
                return "Central T2 Subscribers";

            if (upper.StartsWith("APY_", StringComparison.OrdinalIgnoreCase))
                return GuessApyVariantFromFolder(folder) ?? "APY";

            return GuessTypeFromFolder(folder) ?? name;
        }

        public static List<ImpressionRow> BuildImpressionRows(
            string pdfPath,
            string type,
            string description,
            string generatedDate)
        {
            using var doc = PdfReader.Open(pdfPath, PdfDocumentOpenMode.Import);
            if (!string.IsNullOrWhiteSpace(TryExtractPranFromFileName(pdfPath)))
            {
                return BuildImpressionRowsFromExtracted(
                    pdfPath,
                    doc.PageCount,
                    null,
                    type,
                    description,
                    generatedDate);
            }

            var pageTexts = PdfTextExtractor.ExtractPages(
                pdfPath,
                doc.PageCount,
                pageIndex => ExtractPageText(doc.Pages[pageIndex]));

            return BuildImpressionRowsFromExtracted(
                pdfPath,
                doc.PageCount,
                pageTexts,
                type,
                description,
                generatedDate);
        }

        public static List<ImpressionRow> BuildImpressionRowsFromExtracted(
            string pdfPath,
            int pageCount,
            IReadOnlyList<string> pageTexts,
            string type,
            string description,
            string generatedDate)
        {
            if (pageCount <= 0)
                return new List<ImpressionRow>();

            var pageMap = new Dictionary<string, List<int>>(StringComparer.Ordinal);
            var fileNamePran = TryExtractPranFromFileName(pdfPath);
            if (!string.IsNullOrWhiteSpace(fileNamePran))
            {
                var allPages = Enumerable.Range(1, pageCount).ToList();
                return new List<ImpressionRow>
                {
                    BuildRow(pdfPath, fileNamePran, allPages, type, description, generatedDate, 0)
                };
            }

            var pageCandidates = new List<List<string>>(pageCount);
            for (int i = 0; i < pageCount; i++)
            {
                var pageText = pageTexts != null && i < pageTexts.Count ? pageTexts[i] : string.Empty;
                pageCandidates.Add(ExtractPranCandidates(pageText));
            }

            var likelyNoisePrans = DetectLikelyNoisePrans(pageCandidates);
            var pendingPages = new List<int>();
            string activePran = null;

            for (int i = 0; i < pageCount; i++)
            {
                var pageNumber = i + 1;
                var candidates = pageCandidates[i];
                var filtered = candidates.Where(c => !likelyNoisePrans.Contains(c)).ToList();
                if (filtered.Count == 0)
                    filtered = candidates;

                var detectedPran = ResolvePranForPage(activePran, filtered);

                if (!string.IsNullOrWhiteSpace(detectedPran))
                {
                    activePran = detectedPran;
                    if (!pageMap.ContainsKey(activePran))
                        pageMap[activePran] = new List<int>();

                    if (pendingPages.Count > 0)
                    {
                        pageMap[activePran].AddRange(pendingPages);
                        pendingPages.Clear();
                    }
                }

                if (string.IsNullOrWhiteSpace(activePran))
                {
                    pendingPages.Add(pageNumber);
                    continue;
                }

                pageMap[activePran].Add(pageNumber);
            }

            if (pendingPages.Count > 0)
            {
                if (pageMap.Count > 0)
                {
                    var firstPran = pageMap.Keys.First();
                    pageMap[firstPran].InsertRange(0, pendingPages);
                }
                else
                {
                    var fallbackPran = TryExtractPran(Path.GetFileNameWithoutExtension(pdfPath));
                    if (string.IsNullOrWhiteSpace(fallbackPran))
                        fallbackPran = $"UNKNOWN_{Path.GetFileNameWithoutExtension(pdfPath)}";

                    pageMap[fallbackPran] = new List<int>(pendingPages);
                }
            }

            if (pageMap.Count == 0)
            {
                var fallbackPran = TryExtractPran(Path.GetFileNameWithoutExtension(pdfPath));
                if (string.IsNullOrWhiteSpace(fallbackPran))
                    fallbackPran = $"UNKNOWN_{Path.GetFileNameWithoutExtension(pdfPath)}";

                pageMap[fallbackPran] = Enumerable.Range(1, pageCount).ToList();
            }

            var keys = pageMap.Keys.ToList();
            foreach (var key in keys)
            {
                pageMap[key] = pageMap[key]
                    .Where(p => p > 0 && p <= pageCount)
                    .Distinct()
                    .OrderBy(p => p)
                    .ToList();
            }

            if (pageCount > 2 && pageMap.Count <= 1)
                LogPranDetectionDiagnostics(pdfPath, pageCandidates, likelyNoisePrans, pageMap.Keys.FirstOrDefault());

            var orderedEntries = pageMap
                .Where(kvp => kvp.Value != null && kvp.Value.Count > 0)
                .Select(kvp =>
                {
                    var sorted = kvp.Value
                        .Where(p => p > 0 && p <= pageCount)
                        .Distinct()
                        .OrderBy(p => p)
                        .ToList();
                    return new { Pran = kvp.Key, Pages = sorted };
                })
                .Where(x => x.Pages.Count > 0)
                .OrderBy(x => x.Pages[0])
                .ThenBy(x => x.Pran, StringComparer.Ordinal)
                .ToList();

            var rows = new List<ImpressionRow>(orderedEntries.Count);
            for (int i = 0; i < orderedEntries.Count; i++)
            {
                var entry = orderedEntries[i];
                rows.Add(BuildRow(pdfPath, entry.Pran, entry.Pages, type, description, generatedDate, i));
            }

            return rows;
        }

        public static void WriteWorkbook(string filePath, List<ImpressionRow> rows)
        {
            using var document = SpreadsheetDocument.Create(
                filePath,
                SpreadsheetDocumentType.Workbook);
            var workbookPart = document.AddWorkbookPart();
            workbookPart.Workbook = new Workbook();

            var worksheetPart = workbookPart.AddNewPart<WorksheetPart>();
            var sheetData = new SheetData();
            worksheetPart.Worksheet = new Worksheet(sheetData);

            var sheets = workbookPart.Workbook.AppendChild(new Sheets());
            sheets.Append(new Sheet
            {
                Id = workbookPart.GetIdOfPart(worksheetPart),
                SheetId = 1,
                Name = "Impression"
            });

            var header = new List<string>
            {
                "PRAN",
                "Type",
                "Description",
                "Filename",
                "Generated Date"
            };

            for (int page = 1; page <= MaxPageColumns; page++)
                header.Add($"{page} Page");

            header.Add("More Pages");

            sheetData.Append(BuildExcelRow(header));

            foreach (var row in rows
                         .OrderBy(r => r.FileName, StringComparer.OrdinalIgnoreCase)
                         .ThenBy(r => r.RowOrder)
                         .ThenBy(r => r.Pran, StringComparer.Ordinal))
            {
                var values = new List<string>
                {
                    row.Pran,
                    row.Type,
                    row.Description,
                    row.FileName,
                    row.GeneratedDate
                };

                for (int i = 0; i < MaxPageColumns; i++)
                    values.Add(row.PageFlags[i] ? "1" : string.Empty);

                values.Add(row.MoreThanHundredPages.ToString());

                sheetData.Append(BuildExcelRow(values));
            }

            workbookPart.Workbook.Save();
        }

        /// <summary>
        /// Finds impression workbooks under subfolders of <paramref name="rootFolder"/> (not in the root itself).
        /// </summary>
        public static List<string> FindImpressionExcelInSubfolders(string rootFolder)
        {
            if (string.IsNullOrWhiteSpace(rootFolder) || !Directory.Exists(rootFolder))
                return new List<string>();

            var rootFullPath = Path.GetFullPath(rootFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            return Directory
                .EnumerateFiles(rootFullPath, "Impression*.xlsx", SearchOption.AllDirectories)
                .Where(path => !IsTempExcelFile(path))
                .Where(path => !IsCombinedImpressionOutputFile(path))
                .Where(path => !string.Equals(
                    Path.GetDirectoryName(path) ?? string.Empty,
                    rootFullPath,
                    StringComparison.OrdinalIgnoreCase))
                .OrderBy(path => GetRelativePathSafe(rootFullPath, path), StringComparer.OrdinalIgnoreCase)
                .ThenBy(path => path, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        /// <summary>
        /// Loads impression data rows from a workbook produced by <see cref="WriteWorkbook"/>.
        /// </summary>
        public static List<ImpressionRow> LoadImpressionRowsFromWorkbook(string excelPath, string sourceFolderLabel = null)
        {
            if (string.IsNullOrWhiteSpace(excelPath) || !File.Exists(excelPath))
                return new List<ImpressionRow>();

            using var document = SpreadsheetDocument.Open(excelPath, false);
            var workbookPart = document.WorkbookPart;
            var sheet = workbookPart?.Workbook?.Sheets?.Elements<Sheet>().FirstOrDefault();
            if (workbookPart == null || sheet == null)
                return new List<ImpressionRow>();

            var sheetId = sheet.Id?.Value;
            if (string.IsNullOrWhiteSpace(sheetId))
                return new List<ImpressionRow>();

            if (!(workbookPart.GetPartById(sheetId) is WorksheetPart worksheetPart))
                return new List<ImpressionRow>();

            var sheetData = worksheetPart.Worksheet?.GetFirstChild<SheetData>();
            if (sheetData == null)
                return new List<ImpressionRow>();

            var sheetRows = sheetData.Elements<Row>().ToList();
            if (sheetRows.Count == 0)
                return new List<ImpressionRow>();

            var sharedStrings = workbookPart.SharedStringTablePart;
            var headerByColumn = BuildHeaderByColumn(sheetRows[0], sharedStrings);
            var headerByIndex = BuildHeaderByIndex(sheetRows[0], sharedStrings);
            if (headerByColumn.Count == 0 && headerByIndex.Count == 0)
                return new List<ImpressionRow>();

            var result = new List<ImpressionRow>();
            var rowOrder = 0;
            foreach (var row in sheetRows.Skip(1))
            {
                string pran = null;
                string fileName = null;
                string type = null;
                string description = null;
                string generatedDate = null;
                var pages = new SortedSet<int>();
                var morePages = 0;

                var cellIndex = 0;
                foreach (var cell in row.Elements<Cell>())
                {
                    var currentIndex = cellIndex++;
                    var column = GetColumnName(cell.CellReference?.Value);
                    string header = null;
                    if (!string.IsNullOrWhiteSpace(column) && headerByColumn.TryGetValue(column, out var headerByName))
                        header = headerByName;
                    else if (headerByIndex.TryGetValue(currentIndex, out var headerByPos))
                        header = headerByPos;

                    if (string.IsNullOrWhiteSpace(header))
                        continue;

                    var value = GetCellText(cell, sharedStrings).Trim();
                    if (string.IsNullOrWhiteSpace(value))
                        continue;

                    if (string.Equals(header, "PRAN", StringComparison.OrdinalIgnoreCase))
                    {
                        pran = value;
                        continue;
                    }

                    if (string.Equals(header, "Type", StringComparison.OrdinalIgnoreCase))
                    {
                        type = value;
                        continue;
                    }

                    if (string.Equals(header, "Description", StringComparison.OrdinalIgnoreCase))
                    {
                        description = value;
                        continue;
                    }

                    if (string.Equals(header, "Generated Date", StringComparison.OrdinalIgnoreCase))
                    {
                        generatedDate = value;
                        continue;
                    }

                    if (string.Equals(header, "Filename", StringComparison.OrdinalIgnoreCase))
                    {
                        fileName = Path.GetFileName(value);
                        continue;
                    }

                    if (string.Equals(header, "More Pages", StringComparison.OrdinalIgnoreCase))
                    {
                        if (int.TryParse(value, out var parsedMore) && parsedMore > 0)
                            morePages = parsedMore;
                        continue;
                    }

                    if (TryGetPageNumber(header, out var pageNumber) && IsPageMarker(value))
                        pages.Add(pageNumber);
                }

                if (morePages > 0)
                {
                    var startPage = pages.Count == 0 ? MaxPageColumns + 1 : pages.Max() + 1;
                    for (int i = 0; i < morePages; i++)
                        pages.Add(startPage + i);
                }

                if (string.IsNullOrWhiteSpace(pran) || string.IsNullOrWhiteSpace(fileName) || pages.Count == 0)
                    continue;

                var normalizedPran = NormalizePran(pran);
                if (!string.IsNullOrWhiteSpace(normalizedPran))
                    pran = normalizedPran;

                if (!string.IsNullOrWhiteSpace(sourceFolderLabel))
                {
                    description = string.IsNullOrWhiteSpace(description)
                        ? sourceFolderLabel
                        : $"{sourceFolderLabel} | {description}";
                }

                result.Add(CreateImpressionRowFromPages(
                    fileName,
                    pran.Trim(),
                    type,
                    description,
                    generatedDate,
                    pages,
                    rowOrder++));

            }

            return result;
        }

        /// <summary>
        /// Merges multiple impression workbooks into one file (rows stacked in source order).
        /// </summary>
        public static string CombineImpressionWorkbooks(
            IReadOnlyList<string> sourcePaths,
            string outputPath,
            Action<int, int, string> progress = null)
        {
            if (sourcePaths == null || sourcePaths.Count == 0)
                throw new ArgumentException("At least one impression workbook is required.", nameof(sourcePaths));

            if (string.IsNullOrWhiteSpace(outputPath))
                throw new ArgumentException("Output path is required.", nameof(outputPath));

            var combinedRows = new List<ImpressionRow>();
            var total = sourcePaths.Count;
            for (int i = 0; i < total; i++)
            {
                var sourcePath = sourcePaths[i];
                progress?.Invoke(i, total, Path.GetFileName(sourcePath) ?? sourcePath);

                if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
                    continue;

                var folderLabel = Path.GetFileName(Path.GetDirectoryName(sourcePath) ?? string.Empty);
                var rows = LoadImpressionRowsFromWorkbook(sourcePath, folderLabel);
                if (rows == null || rows.Count == 0)
                    continue;

                combinedRows.AddRange(rows);
            }

            if (combinedRows.Count == 0)
                return null;

            for (int i = 0; i < combinedRows.Count; i++)
                combinedRows[i].RowOrder = i;

            var outputDirectory = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrWhiteSpace(outputDirectory))
                Directory.CreateDirectory(outputDirectory);

            WriteWorkbook(outputPath, combinedRows);
            progress?.Invoke(total, total, "Completed");
            return outputPath;
        }

        private static ImpressionRow CreateImpressionRowFromPages(
            string fileName,
            string pran,
            string type,
            string description,
            string generatedDate,
            IEnumerable<int> pages,
            int rowOrder)
        {
            var sortedPages = (pages ?? Enumerable.Empty<int>())
                .Where(p => p > 0)
                .Distinct()
                .OrderBy(p => p)
                .ToList();

            var pageFlags = new bool[MaxPageColumns];
            foreach (var page in sortedPages)
            {
                if (page >= 1 && page <= MaxPageColumns)
                    pageFlags[page - 1] = true;
            }

            var totalPages = sortedPages.Count;
            return new ImpressionRow
            {
                FileName = fileName ?? string.Empty,
                Pran = pran ?? string.Empty,
                Type = type ?? string.Empty,
                Description = description ?? string.Empty,
                GeneratedDate = generatedDate ?? string.Empty,
                RowOrder = rowOrder,
                TotalPages = totalPages,
                MoreThanHundredPages = Math.Max(0, totalPages - MaxPageColumns),
                PageFlags = pageFlags
            };
        }

        private static bool IsTempExcelFile(string path)
        {
            var name = Path.GetFileName(path);
            return !string.IsNullOrWhiteSpace(name) &&
                   name.StartsWith("~$", StringComparison.Ordinal);
        }

        private static bool IsCombinedImpressionOutputFile(string path)
        {
            var name = Path.GetFileNameWithoutExtension(path) ?? string.Empty;
            return name.StartsWith("Impression_Combined_", StringComparison.OrdinalIgnoreCase);
        }

        private static string GetRelativePathSafe(string basePath, string fullPath)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(basePath) || string.IsNullOrWhiteSpace(fullPath))
                    return fullPath ?? string.Empty;

                var baseFull = Path.GetFullPath(basePath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar);
                var fileFull = Path.GetFullPath(fullPath);
                var baseUri = new Uri(baseFull);
                var fileUri = new Uri(fileFull);
                var relative = baseUri.MakeRelativeUri(fileUri).ToString();
                return Uri.UnescapeDataString(relative.Replace('/', Path.DirectorySeparatorChar));
            }
            catch
            {
                return fullPath ?? string.Empty;
            }
        }

        private static Dictionary<string, string> BuildHeaderByColumn(Row headerRow, SharedStringTablePart sharedStrings)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (headerRow == null)
                return map;

            foreach (var cell in headerRow.Elements<Cell>())
            {
                var column = GetColumnName(cell.CellReference?.Value);
                if (string.IsNullOrWhiteSpace(column))
                    continue;

                var header = GetCellText(cell, sharedStrings).Trim();
                if (string.IsNullOrWhiteSpace(header))
                    continue;

                map[column] = header;
            }

            return map;
        }

        private static Dictionary<int, string> BuildHeaderByIndex(Row headerRow, SharedStringTablePart sharedStrings)
        {
            var map = new Dictionary<int, string>();
            if (headerRow == null)
                return map;

            var index = 0;
            foreach (var cell in headerRow.Elements<Cell>())
            {
                var header = GetCellText(cell, sharedStrings).Trim();
                if (!string.IsNullOrWhiteSpace(header))
                    map[index] = header;

                index++;
            }

            return map;
        }

        private static string GetCellText(Cell cell, SharedStringTablePart sharedStrings)
        {
            if (cell == null)
                return string.Empty;

            if (cell.DataType?.Value == CellValues.SharedString)
            {
                if (int.TryParse(cell.InnerText, out var sharedIndex) &&
                    sharedStrings?.SharedStringTable != null &&
                    sharedIndex >= 0 &&
                    sharedIndex < sharedStrings.SharedStringTable.Count())
                {
                    return sharedStrings.SharedStringTable.ElementAt(sharedIndex).InnerText ?? string.Empty;
                }

                return cell.InnerText ?? string.Empty;
            }

            if (cell.DataType?.Value == CellValues.InlineString)
                return cell.InlineString?.InnerText ?? cell.InnerText ?? string.Empty;

            if (cell.DataType?.Value == CellValues.Boolean)
                return string.Equals(cell.CellValue?.Text, "1", StringComparison.Ordinal) ? "1" : "0";

            return cell.CellValue?.Text ?? cell.InnerText ?? string.Empty;
        }

        private static string GetColumnName(string cellReference)
        {
            if (string.IsNullOrWhiteSpace(cellReference))
                return string.Empty;

            var letters = new string(cellReference
                .TakeWhile(char.IsLetter)
                .ToArray());

            return letters.ToUpperInvariant();
        }

        private static bool TryGetPageNumber(string columnName, out int pageNumber)
        {
            pageNumber = 0;
            if (string.IsNullOrWhiteSpace(columnName))
                return false;

            string name = columnName.Trim();
            if (!name.EndsWith(" Page", StringComparison.OrdinalIgnoreCase))
                return false;

            string numberPart = name.Substring(0, name.Length - 5).Trim();
            return int.TryParse(
                       numberPart,
                       System.Globalization.NumberStyles.Integer,
                       System.Globalization.CultureInfo.InvariantCulture,
                       out pageNumber)
                   && pageNumber > 0;
        }

        private static bool IsPageMarker(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return false;

            return string.Equals(value.Trim(), "1", StringComparison.Ordinal) ||
                   string.Equals(value.Trim(), "TRUE", StringComparison.OrdinalIgnoreCase);
        }

        private static bool TryGetImportIdFromFileName(string filePath, out long importId, out ImportDb importDb)
        {
            importId = 0;
            importDb = ImportDb.None;

            var name = Path.GetFileNameWithoutExtension(filePath ?? string.Empty);
            if (string.IsNullOrWhiteSpace(name))
                return false;

            var tokens = name.Split(new[] { '_' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length < 3)
                return false;

            if (tokens.Length >= 3 &&
                string.Equals(tokens[0], "APY", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(tokens[1], "IMPORT", StringComparison.OrdinalIgnoreCase) &&
                long.TryParse(tokens[2], out importId))
            {
                importDb = ImportDb.Apy;
                return true;
            }

            if (tokens.Any(t => string.Equals(t, "RANGE", StringComparison.OrdinalIgnoreCase)))
                return false;

            for (int i = 0; i < tokens.Length - 1; i++)
            {
                if (string.Equals(tokens[i], "SUBSCRIBERS", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(tokens[i], "NONSUBSCRIBERS", StringComparison.OrdinalIgnoreCase))
                {
                    if (long.TryParse(tokens[i + 1], out importId))
                    {
                        importDb = ImportDb.Protean;
                        return true;
                    }
                }
            }

            return false;
        }

        private static string GuessTypeFromFolder(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder))
                return null;

            if (ContainsPath(folder, Path.Combine("State", "Tier1Subscribers")))
                return "State T1 Subscribers";
            if (ContainsPath(folder, Path.Combine("State", "Tier1NonSubscribers")))
                return "State T1 Non-Subscribers";
            if (ContainsPath(folder, Path.Combine("State", "Tier1Scheme")))
                return "State T1 Scheme Subscribers";
            if (ContainsPath(folder, Path.Combine("State", "Tier2Subscribers")))
                return "State T2 Subscribers";
            if (ContainsPath(folder, Path.Combine("State", "Tier2NonSubscribers")))
                return "State T2 Non-Subscribers";
            if (ContainsPath(folder, Path.Combine("State", "Tier2Scheme")))
                return "State T2 Scheme Subscribers";

            if (ContainsPath(folder, Path.Combine("Central", "Tier1Subscribers")))
                return "Central T1 Subscribers";
            if (ContainsPath(folder, Path.Combine("Central", "Tier1NonSubscribers")))
                return "Central T1 Non-Subscribers";
            if (ContainsPath(folder, Path.Combine("Central", "Tier1Scheme")))
                return "Central T1 Scheme Subscribers";
            if (ContainsPath(folder, Path.Combine("Central", "Tier2Subscribers")))
                return "Central T2 Subscribers";
            if (ContainsPath(folder, Path.Combine("Central", "Tier2NonSubscribers")))
                return "Central T2 Non-Subscribers";
            if (ContainsPath(folder, Path.Combine("Central", "Tier2Scheme")))
                return "Central T2 Scheme Subscribers";

            return GuessApyVariantFromFolder(folder);
        }

        private static string GuessApyVariantFromFolder(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder))
                return null;

            if (ContainsPath(folder, Path.Combine("APY", "A4")))
                return "APY A4";
            if (ContainsPath(folder, Path.Combine("APY", "Inland")))
                return "APY Inland";
            if (ContainsPath(folder, "APY"))
                return "APY";

            return null;
        }

        private static bool ContainsPath(string fullPath, string fragment)
        {
            if (string.IsNullOrWhiteSpace(fullPath) || string.IsNullOrWhiteSpace(fragment))
                return false;

            return fullPath.IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool StartsWithAny(string value, params string[] prefixes)
        {
            if (string.IsNullOrWhiteSpace(value) || prefixes == null)
                return false;

            foreach (var prefix in prefixes)
            {
                if (value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        private static bool ContainsAny(string value, params string[] fragments)
        {
            if (string.IsNullOrWhiteSpace(value) || fragments == null)
                return false;

            foreach (var fragment in fragments)
            {
                if (string.IsNullOrWhiteSpace(fragment))
                    continue;

                if (value.IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }

            return false;
        }

        private static ImpressionRow BuildRow(
            string filePath,
            string pran,
            List<int> pages,
            string type,
            string description,
            string generatedDate,
            int rowOrder)
        {
            var sortedPages = (pages ?? new List<int>())
                .Where(p => p > 0)
                .Distinct()
                .OrderBy(p => p)
                .ToList();

            var totalPages = sortedPages.Count;
            var pageFlags = new bool[MaxPageColumns];
            var visiblePages = Math.Min(totalPages, MaxPageColumns);
            for (int i = 0; i < visiblePages; i++)
                pageFlags[i] = true;

            return new ImpressionRow
            {
                FileName = Path.GetFileName(filePath),
                Pran = pran,
                Type = type ?? string.Empty,
                Description = description ?? string.Empty,
                GeneratedDate = generatedDate ?? string.Empty,
                RowOrder = rowOrder,
                TotalPages = totalPages,
                MoreThanHundredPages = Math.Max(0, totalPages - MaxPageColumns),
                PageFlags = pageFlags
            };
        }

        private static Row BuildExcelRow(IEnumerable<string> values)
        {
            var row = new Row();
            foreach (var value in values)
            {
                row.Append(new Cell
                {
                    DataType = CellValues.String,
                    CellValue = new CellValue(value ?? string.Empty)
                });
            }

            return row;
        }

        private static string ExtractPageText(PdfSharp.Pdf.PdfPage page)
        {
            try
            {
                var content = ContentReader.ReadContent(page);
                var builder = new StringBuilder(256);
                AppendText(content, builder);
                return builder.ToString();
            }
            catch
            {
                return string.Empty;
            }
        }

        private static void AppendText(CObject cObject, StringBuilder builder)
        {
            if (cObject == null)
                return;

            if (cObject is COperator op)
            {
                if (op.OpCode.OpCodeName == OpCodeName.Tj ||
                    op.OpCode.OpCodeName == OpCodeName.TJ ||
                    op.OpCode.OpCodeName == OpCodeName.QuoteSingle ||
                    op.OpCode.OpCodeName == OpCodeName.QuoteDouble)
                {
                    if (op.Operands != null)
                    {
                        foreach (var operand in op.Operands)
                            AppendText(operand, builder);
                    }

                    builder.Append(' ');
                }
                return;
            }

            if (cObject is CSequence sequence)
            {
                foreach (var item in sequence)
                    AppendText(item, builder);
                return;
            }

            if (cObject is CArray array)
            {
                foreach (var item in array)
                    AppendText(item, builder);
                return;
            }

            if (cObject is CString str)
                builder.Append(str.Value);
        }

        private static string TryExtractPran(string source)
        {
            var candidates = ExtractPranCandidates(source);
            return candidates.Count == 0 ? null : candidates[0];
        }

        private static string TryExtractPranFromFileName(string filePath)
        {
            var fileName = Path.GetFileNameWithoutExtension(filePath ?? string.Empty);
            if (string.IsNullOrWhiteSpace(fileName))
                return null;

            if (fileName.IndexOf("RANGE", StringComparison.OrdinalIgnoreCase) >= 0)
                return null;

            var matches = PranRegex.Matches(fileName);
            return matches.Count == 1 ? matches[0].Value : null;
        }

        private static string NormalizePran(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;

            var digits = new string(value.Where(char.IsDigit).ToArray());
            return digits.Length == 12 ? digits : null;
        }

        private static List<string> ExtractPranCandidates(string source)
        {
            var candidates = new List<string>();
            if (string.IsNullOrWhiteSpace(source))
                return candidates;

            // Heuristic: prefer PRANs from the subscriber/header block (like PRAN + PKG row)
            // and ignore footer/transaction/social-media banners where the same PRAN can re-appear.
            var headerOnly = ExtractHeaderRegion(source);

            void CollectFrom(string text)
            {
                if (string.IsNullOrWhiteSpace(text))
                    return;

                foreach (Match match in PranLabelRegex.Matches(text))
                {
                    var candidate = NormalizePran(match.Groups[1].Value);
                    AddUniqueCandidate(candidates, candidate);
                }

                if (candidates.Count > 0)
                    return;

                foreach (Match match in PranRegex.Matches(text))
                    AddUniqueCandidate(candidates, match.Value);

                foreach (Match match in PranGroupedRegex.Matches(text))
                {
                    var candidate = NormalizePran(match.Value);
                    AddUniqueCandidate(candidates, candidate);
                }
            }

            // Take PRAN from subscriber/header region only.
            // Page assignment still includes later transaction pages via active-PRAN carry-forward.
            CollectFrom(headerOnly);
            return candidates;
        }

        private static string ExtractHeaderRegion(string source)
        {
            if (string.IsNullOrWhiteSpace(source))
                return string.Empty;

            var lines = source.Split(new[] { '\r', '\n' }, StringSplitOptions.None);
            var builder = new StringBuilder();
            var maxHeaderLines = 80;

            foreach (var rawLine in lines)
            {
                var line = rawLine ?? string.Empty;
                var upper = line.ToUpperInvariant();

                // Stop once we enter obvious footer/transaction banners.
                if (upper.Contains("JOIN US THROUGH SOCIAL MEDIA") ||
                    upper.Contains("TRANSACTION DETAILS") ||
                    upper.Contains("TRANSACTION QUERY"))
                {
                    break;
                }

                builder.AppendLine(line);
                if (--maxHeaderLines <= 0)
                    break;
            }

            return builder.ToString();
        }

        private static void AddUniqueCandidate(List<string> candidates, string candidate)
        {
            if (string.IsNullOrWhiteSpace(candidate))
                return;

            if (!candidates.Contains(candidate))
                candidates.Add(candidate);
        }

        private static HashSet<string> DetectLikelyNoisePrans(List<List<string>> pageCandidates)
        {
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            var pagesWithCandidates = 0;

            foreach (var page in pageCandidates)
            {
                if (page == null || page.Count == 0)
                    continue;

                pagesWithCandidates++;
                foreach (var candidate in page.Distinct())
                {
                    if (!counts.TryGetValue(candidate, out var count))
                        count = 0;
                    counts[candidate] = count + 1;
                }
            }

            var likelyNoise = new HashSet<string>(StringComparer.Ordinal);
            if (counts.Count <= 1 || pagesWithCandidates < 3)
                return likelyNoise;

            var threshold = Math.Max(3, (int)Math.Ceiling(pagesWithCandidates * 0.8));
            foreach (var kvp in counts)
            {
                if (kvp.Value >= threshold)
                    likelyNoise.Add(kvp.Key);
            }

            if (likelyNoise.Count == counts.Count)
                likelyNoise.Clear();

            return likelyNoise;
        }

        private static string ResolvePranForPage(string activePran, List<string> candidates)
        {
            if (candidates == null || candidates.Count == 0)
                return null;

            if (string.IsNullOrWhiteSpace(activePran))
                return candidates[0];

            if (candidates.Count == 1)
                return candidates[0];

            if (!string.Equals(candidates[0], activePran, StringComparison.Ordinal))
                return candidates[0];

            for (int i = 1; i < candidates.Count; i++)
            {
                if (!string.Equals(candidates[i], activePran, StringComparison.Ordinal))
                    return candidates[i];
            }

            return activePran;
        }

        private static void LogPranDetectionDiagnostics(
            string pdfPath,
            List<List<string>> pageCandidates,
            HashSet<string> likelyNoisePrans,
            string resolvedPran)
        {
            try
            {
                var builder = new StringBuilder();
                builder.AppendLine($"Single-PRAN mapping for multi-page PDF detected. File='{pdfPath}', ResolvedPran='{resolvedPran ?? "<null>"}'.");
                builder.AppendLine($"LikelyNoise={string.Join(",", likelyNoisePrans)}");

                var pageLimit = Math.Min(pageCandidates.Count, 60);
                for (int i = 0; i < pageLimit; i++)
                {
                    var candidates = pageCandidates[i] ?? new List<string>();
                    builder.AppendLine($"Page {i + 1}: {string.Join(",", candidates.Take(8))}");
                }

                LogHelper.LogWarning(LogTag, builder.ToString());
            }
            catch
            {
            }
        }
    }
}
