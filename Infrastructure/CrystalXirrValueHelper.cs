using System;
using System.Data;
using System.Globalization;
using Microsoft.Data.SqlClient;

namespace NSDL_Protean_DNF.Infrastructure
{
    /// <summary>
    /// Keeps SummaryQuery.XIRR as <see cref="decimal"/> for Crystal while tolerating SQL values
    /// that arrive as formatted text (e.g. "8.06%") during adapter fill.
    /// </summary>
    internal static class CrystalXirrValueHelper
    {
        public static void AttachFillErrorHandler(SqlDataAdapter adapter, DataTable targetTable)
        {
            if (adapter == null || targetTable == null)
                return;

            var xirrColumn = FindDataColumn(targetTable, "XIRR");
            if (xirrColumn == null || !IsNumericColumnType(xirrColumn.DataType))
                return;

            adapter.FillError += (_, e) => OnAdapterFillError(e, xirrColumn);
        }

        /// <summary>
        /// Post-fill fallback only: leave numeric XIRR unchanged; parse percent/text when needed.
        /// </summary>
        public static void CoerceSummaryQueryXirrFallback(DataTable table)
        {
            if (table == null)
                return;

            var xirrColumn = FindDataColumn(table, "XIRR");
            if (xirrColumn == null || !IsNumericColumnType(xirrColumn.DataType))
                return;

            var longXirrColumn = FindDataColumn(table, "Return on investment (XIRR)");

            foreach (DataRow row in table.Rows)
            {
                if (longXirrColumn != null &&
                    !HasValue(row[xirrColumn]) &&
                    HasValue(row[longXirrColumn]))
                {
                    TryAssignParsed(row, xirrColumn, row[longXirrColumn]);
                    continue;
                }

                if (!HasValue(row[xirrColumn]))
                    continue;

                if (IsAlreadyNumeric(row[xirrColumn]))
                    continue;

                if (!TryParseDecimal(row[xirrColumn], out var parsed))
                {
                    row[xirrColumn] = DBNull.Value;
                    continue;
                }

                row[xirrColumn] = ConvertToColumnType(parsed, xirrColumn.DataType);
            }
        }

        private static void OnAdapterFillError(FillErrorEventArgs e, DataColumn xirrColumn)
        {
            if (e?.Errors == null || xirrColumn == null)
                return;

            var message = e.Errors.Message ?? string.Empty;
            if (message.IndexOf("XIRR", StringComparison.OrdinalIgnoreCase) < 0)
                return;

            if (!IsNumericColumnType(xirrColumn.DataType))
                return;

            var raw = ExtractRawFillValue(e, xirrColumn.Ordinal);
            if (!TryParseDecimal(raw, out var parsed))
                return;

            if (e.Values == null || xirrColumn.Ordinal < 0 || xirrColumn.Ordinal >= e.Values.Length)
                return;

            e.Values[xirrColumn.Ordinal] = ConvertToColumnType(parsed, xirrColumn.DataType);
            e.Continue = true;
        }

        private static object ExtractRawFillValue(FillErrorEventArgs e, int xirrOrdinal)
        {
            if (e.Values != null && xirrOrdinal >= 0 && xirrOrdinal < e.Values.Length)
            {
                var value = e.Values[xirrOrdinal];
                if (value != null && value != DBNull.Value)
                    return value;
            }

            var message = e.Errors?.Message;
            if (string.IsNullOrWhiteSpace(message))
                return null;

            var start = message.IndexOf('<');
            var end = message.IndexOf('>');
            if (start < 0 || end <= start + 1)
                return null;

            return message.Substring(start + 1, end - start - 1).Trim();
        }

        private static bool TryAssignParsed(DataRow row, DataColumn targetColumn, object raw)
        {
            if (!TryParseDecimal(raw, out var parsed))
            {
                row[targetColumn] = DBNull.Value;
                return false;
            }

            row[targetColumn] = ConvertToColumnType(parsed, targetColumn.DataType);
            return true;
        }

        private static object ConvertToColumnType(decimal parsed, Type columnType)
        {
            if (columnType == typeof(decimal))
                return parsed;
            if (columnType == typeof(double))
                return (double)parsed;
            if (columnType == typeof(float))
                return (float)parsed;

            return parsed;
        }

        private static bool IsAlreadyNumeric(object value)
        {
            return value is decimal
                || value is double
                || value is float
                || value is int
                || value is long
                || value is short
                || value is byte
                || value is uint
                || value is ulong;
        }

        private static bool IsNumericColumnType(Type type)
        {
            return type == typeof(decimal) || type == typeof(double) || type == typeof(float);
        }

        private static bool HasValue(object value)
        {
            return value != null && value != DBNull.Value &&
                   !(value is string s && string.IsNullOrWhiteSpace(s));
        }

        private static DataColumn FindDataColumn(DataTable table, string name)
        {
            if (table == null || string.IsNullOrWhiteSpace(name))
                return null;

            foreach (DataColumn column in table.Columns)
            {
                if (string.Equals(column.ColumnName, name, StringComparison.OrdinalIgnoreCase))
                    return column;
            }

            return null;
        }

        public static bool TryParseDecimal(object value, out decimal parsed)
        {
            parsed = default;
            if (value == null || value == DBNull.Value)
                return false;

            if (value is decimal d)
            {
                parsed = d;
                return true;
            }

            if (value is double dbl)
            {
                parsed = (decimal)dbl;
                return true;
            }

            if (value is float fl)
            {
                parsed = (decimal)fl;
                return true;
            }

            if (value is int || value is long || value is short || value is byte
                || value is uint || value is ulong)
            {
                parsed = Convert.ToDecimal(value, CultureInfo.InvariantCulture);
                return true;
            }

            var raw = value.ToString()?.Trim();
            if (string.IsNullOrWhiteSpace(raw))
                return false;

            var toParse = raw;
            while (true)
            {
                toParse = toParse.Trim();
                if (toParse.Length == 0)
                    return false;
                if (toParse.EndsWith("%", StringComparison.Ordinal))
                {
                    toParse = toParse.Substring(0, toParse.Length - 1).Trim();
                    continue;
                }

                if (toParse.Length >= 2 && toParse[0] == '(' && toParse[toParse.Length - 1] == ')')
                {
                    toParse = toParse.Substring(1, toParse.Length - 2).Trim();
                    continue;
                }

                break;
            }

            return decimal.TryParse(
                toParse.Replace(",", string.Empty),
                NumberStyles.Any,
                CultureInfo.InvariantCulture,
                out parsed);
        }
    }
}
