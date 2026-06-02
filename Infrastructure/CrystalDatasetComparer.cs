using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text;

namespace NSDL_Protean_DNF.Infrastructure
{
    using SystemDataSet = global::System.Data.DataSet;

    /// <summary>
    /// Production-safe comparison of two in-memory datasets built for the same Crystal report
    /// (e.g. SqlDataAdapter vs SqlDataReader fill) without mutating either input.
    /// </summary>
    internal static class CrystalDatasetComparer
    {
        public const string ValidationLogFileName = "CrystalPipelineValidation_Tier2NonSub.txt";

        public static void LogComparisonIfNeeded(
            string serviceLogFileName,
            string logTag,
            string context,
            SystemDataSet legacy,
            SystemDataSet candidate)
        {
            if (legacy == null || candidate == null)
                return;

            var result = Compare(legacy, candidate);
            var summary = FormatSummary(context, result, legacyPdfBytes: null, candidatePdfBytes: null);
            LogHelper.LogInfoToFile(serviceLogFileName, logTag, summary);
            LogHelper.LogInfoToFile(ValidationLogFileName, logTag, summary);
        }

        public static CrystalDatasetComparisonResult Compare(SystemDataSet legacy, SystemDataSet candidate)
        {
            var result = new CrystalDatasetComparisonResult { IsMatch = true };

            if (legacy == null || candidate == null)
            {
                result.IsMatch = false;
                result.Messages.Add("One of the datasets was null.");
                return result;
            }

            var legacyNames = legacy.Tables.Cast<DataTable>().Select(t => t.TableName).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
            var candidateNames = candidate.Tables.Cast<DataTable>().Select(t => t.TableName).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();

            foreach (var name in legacyNames.Union(candidateNames, StringComparer.OrdinalIgnoreCase))
            {
                var legacyTable = legacy.Tables.Contains(name) ? legacy.Tables[name] : null;
                var candidateTable = candidate.Tables.Contains(name) ? candidate.Tables[name] : null;

                if (legacyTable == null)
                {
                    result.IsMatch = false;
                    result.TableResults.Add(new TableComparisonResult
                    {
                        TableName = name,
                        LegacyRowCount = 0,
                        CandidateRowCount = candidateTable?.Rows.Count ?? 0,
                        LegacyColumnCount = 0,
                        CandidateColumnCount = candidateTable?.Columns.Count ?? 0,
                        Message = "Table present only in candidate dataset."
                    });
                    continue;
                }

                if (candidateTable == null)
                {
                    result.IsMatch = false;
                    result.TableResults.Add(new TableComparisonResult
                    {
                        TableName = name,
                        LegacyRowCount = legacyTable.Rows.Count,
                        CandidateRowCount = 0,
                        LegacyColumnCount = legacyTable.Columns.Count,
                        CandidateColumnCount = 0,
                        Message = "Table present only in legacy dataset."
                    });
                    continue;
                }

                var tr = CompareTable(legacyTable, candidateTable);
                result.TableResults.Add(tr);
                if (!tr.IsMatch)
                    result.IsMatch = false;
            }

            return result;
        }

        private static TableComparisonResult CompareTable(DataTable legacy, DataTable candidate)
        {
            var r = new TableComparisonResult
            {
                TableName = legacy.TableName,
                LegacyRowCount = legacy.Rows.Count,
                CandidateRowCount = candidate.Rows.Count,
                LegacyColumnCount = legacy.Columns.Count,
                CandidateColumnCount = candidate.Columns.Count
            };

            if (legacy.Rows.Count != candidate.Rows.Count)
            {
                r.IsMatch = false;
                r.RowDetailMessages.Add($"RowCount legacy={legacy.Rows.Count} candidate={candidate.Rows.Count}");
            }

            var legacyCols = legacy.Columns.Cast<DataColumn>().ToDictionary(c => c.ColumnName, StringComparer.OrdinalIgnoreCase);
            var candidateCols = candidate.Columns.Cast<DataColumn>().ToDictionary(c => c.ColumnName, StringComparer.OrdinalIgnoreCase);

            foreach (var kv in legacyCols)
            {
                if (!candidateCols.ContainsKey(kv.Key))
                {
                    r.IsMatch = false;
                    r.MissingInCandidate.Add(kv.Key);
                }
            }

            foreach (var kv in candidateCols)
            {
                if (!legacyCols.ContainsKey(kv.Key))
                {
                    r.IsMatch = false;
                    r.MissingInLegacy.Add(kv.Key);
                }
            }

            foreach (var colName in legacyCols.Keys.Intersect(candidateCols.Keys, StringComparer.OrdinalIgnoreCase))
            {
                var nullLegacy = CountNulls(legacy, colName);
                var nullCandidate = CountNulls(candidate, colName);
                if (nullLegacy != nullCandidate)
                {
                    r.IsMatch = false;
                    r.NullCountDifferences[colName] = (nullLegacy, nullCandidate);
                }
            }

            r.IsMatch = r.IsMatch && r.MissingInCandidate.Count == 0 && r.MissingInLegacy.Count == 0 && r.NullCountDifferences.Count == 0;
            return r;
        }

        private static int CountNulls(DataTable table, string columnName)
        {
            if (table?.Rows == null || table.Rows.Count == 0)
                return 0;

            if (!table.Columns.Contains(columnName))
                return 0;

            var count = 0;
            foreach (DataRow row in table.Rows)
            {
                var v = row[columnName];
                if (v == null || v == DBNull.Value)
                    count++;
            }

            return count;
        }

        private static string FormatSummary(
            string context,
            CrystalDatasetComparisonResult result,
            long? legacyPdfBytes,
            long? candidatePdfBytes)
        {
            var sb = new StringBuilder(512);
            sb.Append("[CrystalDatasetCompare] Context=").Append(context).Append("; Match=").Append(result.IsMatch);

            if (legacyPdfBytes.HasValue || candidatePdfBytes.HasValue)
            {
                sb.Append("; PdfBytesLegacy=").Append(legacyPdfBytes?.ToString() ?? "(n/a)");
                sb.Append("; PdfBytesCandidate=").Append(candidatePdfBytes?.ToString() ?? "(n/a)");
            }

            sb.AppendLine();

            foreach (var tr in result.TableResults.OrderBy(t => t.TableName, StringComparer.OrdinalIgnoreCase))
            {
                sb.Append("  Table=").Append(tr.TableName);
                sb.Append("; RowsLegacy=").Append(tr.LegacyRowCount.ToString(CultureInfo.InvariantCulture));
                sb.Append("; RowsCandidate=").Append(tr.CandidateRowCount.ToString(CultureInfo.InvariantCulture));
                sb.Append("; ColsLegacy=").Append(tr.LegacyColumnCount.ToString(CultureInfo.InvariantCulture));
                sb.Append("; ColsCandidate=").Append(tr.CandidateColumnCount.ToString(CultureInfo.InvariantCulture));
                sb.Append("; Match=").Append(tr.IsMatch);
                if (!string.IsNullOrEmpty(tr.Message))
                    sb.Append("; ").Append(tr.Message);

                if (tr.MissingInCandidate.Count > 0)
                    sb.Append("; MissingInCandidate=").Append(string.Join(",", tr.MissingInCandidate));
                if (tr.MissingInLegacy.Count > 0)
                    sb.Append("; MissingInLegacy=").Append(string.Join(",", tr.MissingInLegacy));
                if (tr.NullCountDifferences.Count > 0)
                {
                    sb.Append("; NullCountDiffs=");
                    sb.Append(string.Join(
                        "|",
                        tr.NullCountDifferences.Select(kv => $"{kv.Key}:L{kv.Value.Legacy}C{kv.Value.Candidate}")));
                }

                foreach (var detail in tr.RowDetailMessages)
                    sb.Append("; ").Append(detail);

                sb.AppendLine();
            }

            foreach (var m in result.Messages)
                sb.AppendLine("  " + m);

            return sb.ToString().TrimEnd();
        }
    }

    internal sealed class CrystalDatasetComparisonResult
    {
        public bool IsMatch { get; set; }
        public List<TableComparisonResult> TableResults { get; } = new List<TableComparisonResult>();
        public List<string> Messages { get; } = new List<string>();
    }

    internal sealed class TableComparisonResult
    {
        public string TableName { get; set; }
        public int LegacyRowCount { get; set; }
        public int CandidateRowCount { get; set; }
        public bool IsMatch { get; set; } = true;
        public string Message { get; set; }
        public List<string> MissingInCandidate { get; } = new List<string>();
        public List<string> MissingInLegacy { get; } = new List<string>();
        public Dictionary<string, (int Legacy, int Candidate)> NullCountDifferences { get; } =
            new Dictionary<string, (int Legacy, int Candidate)>(StringComparer.OrdinalIgnoreCase);
        public int LegacyColumnCount { get; set; }
        public int CandidateColumnCount { get; set; }
        public List<string> RowDetailMessages { get; } = new List<string>();
    }
}
