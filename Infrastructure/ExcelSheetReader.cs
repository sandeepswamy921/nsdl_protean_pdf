using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace NSDL_Protean_DNF.Infrastructure
{
    public sealed class ExcelSheetData
    {
        public List<string> Headers { get; } = new List<string>();
        public List<Dictionary<string, string>> Rows { get; } = new List<Dictionary<string, string>>();
    }

    public static class ExcelSheetReader
    {
        public static ExcelSheetData ReadFirstSheet(string excelPath)
        {
            if (string.IsNullOrWhiteSpace(excelPath))
                throw new ArgumentException("Excel file path is required.", nameof(excelPath));

            if (!File.Exists(excelPath))
                throw new FileNotFoundException("Excel file not found.", excelPath);

            var result = new ExcelSheetData();

            using var document = SpreadsheetDocument.Open(excelPath, false);
            var workbookPart = document.WorkbookPart;
            var sheet = workbookPart?.Workbook?.Sheets?.Elements<Sheet>().FirstOrDefault();
            if (workbookPart == null || sheet == null)
                return result;

            var sheetId = sheet.Id?.Value;
            if (string.IsNullOrWhiteSpace(sheetId))
                return result;

            if (!(workbookPart.GetPartById(sheetId) is WorksheetPart worksheetPart))
                return result;

            var sheetData = worksheetPart.Worksheet?.GetFirstChild<SheetData>();
            if (sheetData == null)
                return result;

            var rows = sheetData.Elements<Row>().ToList();
            if (rows.Count == 0)
                return result;

            var sharedStrings = workbookPart.SharedStringTablePart;

            var headerIndexMap = BuildHeaderIndexMap(rows[0], sharedStrings);
            if (headerIndexMap.Count == 0)
                return result;

            result.Headers.AddRange(headerIndexMap
                .OrderBy(pair => pair.Key)
                .Select(pair => pair.Value));

            foreach (var row in rows.Skip(1))
            {
                var rowCellsByIndex = BuildCellValueMap(row, sharedStrings);
                if (rowCellsByIndex.Count == 0)
                    continue;

                var rowData = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                var hasAnyValue = false;

                foreach (var header in headerIndexMap)
                {
                    rowCellsByIndex.TryGetValue(header.Key, out var value);
                    value = (value ?? string.Empty).Trim();
                    rowData[header.Value] = value;
                    if (!string.IsNullOrWhiteSpace(value))
                        hasAnyValue = true;
                }

                if (hasAnyValue)
                    result.Rows.Add(rowData);
            }

            return result;
        }

        private static SortedDictionary<int, string> BuildHeaderIndexMap(Row headerRow, SharedStringTablePart sharedStrings)
        {
            var map = new SortedDictionary<int, string>();
            if (headerRow == null)
                return map;

            foreach (var cell in headerRow.Elements<Cell>())
            {
                var index = GetColumnIndex(cell.CellReference?.Value);
                if (index < 0)
                    continue;

                var header = GetCellText(cell, sharedStrings).Trim();
                if (string.IsNullOrWhiteSpace(header))
                    continue;

                map[index] = header;
            }

            return map;
        }

        private static Dictionary<int, string> BuildCellValueMap(Row row, SharedStringTablePart sharedStrings)
        {
            var map = new Dictionary<int, string>();
            if (row == null)
                return map;

            foreach (var cell in row.Elements<Cell>())
            {
                var index = GetColumnIndex(cell.CellReference?.Value);
                if (index < 0)
                    continue;

                map[index] = GetCellText(cell, sharedStrings);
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

        private static int GetColumnIndex(string cellReference)
        {
            if (string.IsNullOrWhiteSpace(cellReference))
                return -1;

            var letters = new string(cellReference.TakeWhile(char.IsLetter).ToArray());
            if (string.IsNullOrWhiteSpace(letters))
                return -1;

            var index = 0;
            foreach (var ch in letters.ToUpperInvariant())
            {
                index = (index * 26) + (ch - 'A' + 1);
            }

            return index - 1;
        }
    }
}
