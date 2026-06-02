using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using Microsoft.Data.SqlClient;
using System;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace NSDL_Protean_DNF.Infrastructure
{
    /// <summary>
    /// When dbo.vw_State_T1NonSubscriberUniverse exposes rows with NULL SID,
    /// exports full universe columns for those PRANs before SQL excludes them from the snapshot.
    /// </summary>
    internal static class StateT1NonSubSidExclusionReporter
    {
        internal sealed class ExportResult
        {
            public int RowCount { get; set; }
            /// <summary>Non-null when OpenXml workbook was written successfully.</summary>
            public string ExcelPath { get; set; }
            /// <summary>Always written first so a plain-text audit exists even when Excel fails.</summary>
            public string PipeDelimitedPath { get; set; }
        }

        /// <summary>
        /// Loads universe rows that cannot populate snapshot SID: prefer <c>SID IS NULL</c>,
        /// then fall back to Tier-1 <c>PRAN_MASTER.SUBSCRIBER_CORR_PIN_CODE IS NULL</c> (same root cause as Patch 3 view).
        /// </summary>
        internal static DataTable TryLoadExcludedRows(SqlConnection cn, long importId, int commandTimeoutSeconds)
        {
            const string sqlSidNull = @"
SELECT *
FROM dbo.vw_State_T1NonSubscriberUniverse u
WHERE u.ImportId = @ImportId
  AND u.SID IS NULL;";

            const string sqlT1PinNull = @"
SELECT
    t1.ImportId,
    t1.PRAN_BI,
    t1.PRAN,
    t1.SUBSCRIBER_CORR_PIN_CODE,
    t1.TIER1_STATUS,
    t1.TIER2_STATUS,
    t1.PAO_REG_NO,
    t1.MOBILE_NUMBER,
    pc.PRAN_TYPE AS [PRAN Classification]
FROM dbo.PRAN_MASTER AS t1
LEFT JOIN dbo.ExcludedPRAN AS e
    ON e.Id = t1.PRAN_BI
INNER JOIN dbo.vw_PRAN_CLASSIFICATION AS pc
    ON pc.ImportId = t1.ImportId
   AND pc.PRAN_BI = t1.PRAN_BI
   AND pc.PRAN_TYPE = N'NON_SUBSCRIBER'
WHERE t1.ImportId = @ImportId
  AND t1.PRAN_BI IS NOT NULL
  AND NULLIF(LTRIM(RTRIM(ISNULL(t1.TIER1_STATUS, ''))), '') IS NOT NULL
  AND e.Id IS NULL
  AND (
        t1.SUBSCRIBER_CORR_PIN_CODE IS NULL
        OR (
            t1.SUBSCRIBER_CORR_PIN_CODE IS NOT NULL
            AND TRY_CONVERT(
                    BIGINT,
                    REPLACE(LTRIM(RTRIM(CONVERT(NVARCHAR(50), t1.SUBSCRIBER_CORR_PIN_CODE))), N' ', N'')
                ) IS NULL
        )
    );";

            var bySid = TryFillExcluded(cn, importId, commandTimeoutSeconds, sqlSidNull);
            if (bySid != null && bySid.Rows.Count > 0)
                return bySid;

            LogHelper.LogInfo(nameof(StateT1NonSubSidExclusionReporter),
                $"ImportId={importId}: no SID IS NULL rows from universe view; probing Tier-1 missing correspondence PIN.");

            return TryFillExcluded(cn, importId, commandTimeoutSeconds, sqlT1PinNull);
        }

        private static DataTable TryFillExcluded(
            SqlConnection cn,
            long importId,
            int commandTimeoutSeconds,
            string sql)
        {
            try
            {
                using var cmd = new SqlCommand(sql, cn)
                {
                    CommandTimeout = commandTimeoutSeconds
                };
                cmd.Parameters.Add("@ImportId", SqlDbType.BigInt).Value = importId;

                using var adapter = new SqlDataAdapter(cmd);
                var table = new DataTable();
                adapter.Fill(table);
                return table.Rows.Count == 0 ? null : table;
            }
            catch (SqlException ex)
            {
                LogHelper.LogWarning(nameof(StateT1NonSubSidExclusionReporter),
                    $"Excluded-row query failed (ImportId={importId}): {ex.Message}");
                return null;
            }
        }

        internal static ExportResult TryExportToDisk(DataTable table, long importId)
        {
            if (table == null || table.Rows.Count == 0)
                return null;

            try
            {
                Directory.CreateDirectory(OutputFolderHelper.LogPath);
                var stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
                var baseName = $"T1NonSub_NullSid_Import{importId}_{stamp}";
                var excelPath = Path.Combine(OutputFolderHelper.LogPath, baseName + ".xlsx");
                var txtPath = Path.Combine(OutputFolderHelper.LogPath, baseName + "_pipe.txt");

                // Pipe-delimited first: OpenXml failures must not block the audit file.
                WritePipeDelimited(txtPath, table);

                string excelWritten = null;
                try
                {
                    WriteExcel(excelPath, table);
                    excelWritten = excelPath;
                }
                catch (Exception ex)
                {
                    LogHelper.LogWarning(nameof(StateT1NonSubSidExclusionReporter),
                        $"Excel export failed (pipe file saved). ImportId={importId}: {ex.Message}");
                }

                return new ExportResult
                {
                    RowCount = table.Rows.Count,
                    ExcelPath = excelWritten,
                    PipeDelimitedPath = txtPath
                };
            }
            catch (Exception ex)
            {
                LogHelper.LogWarning(nameof(StateT1NonSubSidExclusionReporter),
                    $"Export failed for ImportId={importId}: {ex.Message}");
                return null;
            }
        }

        internal static string BuildPranSummaryForPopup(DataTable table, int maxList)
        {
            var col = table.Columns.Contains("PRAN_BI")
                ? table.Columns["PRAN_BI"]
                : table.Columns.Contains("PRAN")
                    ? table.Columns["PRAN"]
                    : null;

            if (col == null)
                return "(PRAN column not found — see export files)";

            var prans = table.Rows.Cast<DataRow>()
                .Select(r => FormatCell(r[col]))
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Distinct(StringComparer.Ordinal)
                .OrderBy(s => s, StringComparer.Ordinal)
                .ToList();

            if (prans.Count == 0)
                return "(no PRAN values)";

            var head = string.Join(", ", prans.Take(maxList));
            if (prans.Count > maxList)
                head += $" … (+{prans.Count - maxList} more)";
            return head;
        }

        private static void WriteExcel(string filePath, DataTable table)
        {
            using var document = SpreadsheetDocument.Create(filePath, SpreadsheetDocumentType.Workbook);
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
                Name = "NullSidRows"
            });

            var headers = table.Columns.Cast<DataColumn>().Select(c => c.ColumnName).ToList();
            sheetData.Append(BuildExcelRow(headers));

            foreach (DataRow row in table.Rows)
            {
                var cells = table.Columns.Cast<DataColumn>()
                    .Select(c => FormatCell(row[c]))
                    .ToList();
                sheetData.Append(BuildExcelRow(cells));
            }

            workbookPart.Workbook.Save();
        }

        private static Row BuildExcelRow(System.Collections.Generic.IEnumerable<string> values)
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

        private static void WritePipeDelimited(string filePath, DataTable table)
        {
            var sb = new StringBuilder();
            var cols = table.Columns.Cast<DataColumn>().ToList();
            sb.AppendLine(string.Join("|", cols.Select(c => EscapePipeHeader(c.ColumnName))));

            foreach (DataRow row in table.Rows)
            {
                var line = string.Join("|", cols.Select(c => EscapePipeField(row[c])));
                sb.AppendLine(line);
            }

            File.WriteAllText(filePath, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        }

        private static string EscapePipeHeader(string name) =>
            (name ?? string.Empty).Replace("|", " ");

        private static string EscapePipeField(object value)
        {
            var s = FormatCell(value);
            return s.Replace("|", " ").Replace("\r\n", " ").Replace("\n", " ").Replace("\r", " ");
        }

        private static string FormatCell(object value)
        {
            if (value == null || value == DBNull.Value)
                return string.Empty;

            if (value is DateTime dt)
                return dt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

            return Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
        }
    }
}
