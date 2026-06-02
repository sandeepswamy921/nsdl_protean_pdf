using System;
using System.Data;
using Microsoft.Data.SqlClient;

namespace NSDL_Protean_DNF.Infrastructure
{
    using SystemDataSet = global::System.Data.DataSet;

    /// <summary>
    /// Wraps <see cref="SqlDataAdapter.Fill(DataSet, string)"/> and
    /// <see cref="SqlCommandBuilder.DeriveParameters(SqlCommand)"/> so <see cref="SqlException"/>
    /// is written to checkpoint and emergency log before rethrow, linking SQL failures to
    /// follow-on native Crystal crashes (e.g. 0xC0000005).
    /// </summary>
    internal static class CrystalSqlFill
    {
        /// <summary>
        /// <see cref="SqlCommandBuilder.DeriveParameters"/> can throw before the first
        /// <c>DataAdapter.Fill</c>; log that path for the same reason as
        /// <see cref="FillDataSetTable"/>.
        /// </summary>
        public static void DeriveParametersWithCheckpoint(
            SqlCommand deriveCommand,
            string resolvedProcedureName,
            string extraContext = null)
        {
            if (deriveCommand == null)
                throw new ArgumentNullException(nameof(deriveCommand));

            try
            {
                SqlCommandBuilder.DeriveParameters(deriveCommand);
            }
            catch (SqlException ex)
            {
                var oneLine = BuildOneLineDerive(ex, resolvedProcedureName, extraContext);
                try
                {
                    LogHelper.WriteProcessCheckpoint("SQL.DeriveParameters.Failed", oneLine);
                }
                catch
                {
                }

                try
                {
                    LogHelper.LogError("Crystal SQL DeriveParameters", ex);
                }
                catch
                {
                }

                try
                {
                    EmergencyLog.AppendLine("SQL DeriveParameters failed: " + oneLine, "SQL.Derive");
                }
                catch
                {
                }

                throw;
            }
        }

        public static void FillDataSetTable(
            SqlDataAdapter da,
            SystemDataSet ds,
            string table,
            string logicalProcedure,
            string resolvedProcedure,
            long importId,
            string extraContext = null)
        {
            if (da != null && ds != null && !string.IsNullOrWhiteSpace(table) && ds.Tables.Contains(table))
                CrystalXirrValueHelper.AttachFillErrorHandler(da, ds.Tables[table]);

            try
            {
                da.Fill(ds, table);
            }
            catch (SqlException ex)
            {
                var oneLine = BuildOneLine(
                    ex,
                    table,
                    logicalProcedure,
                    resolvedProcedure,
                    importId,
                    extraContext);
                try
                {
                    LogHelper.WriteProcessCheckpoint("SQL.Fill.Failed", oneLine);
                }
                catch
                {
                    // best-effort
                }

                try
                {
                    LogHelper.LogError("Crystal SQL Fill", ex);
                }
                catch
                {
                }

                try
                {
                    EmergencyLog.AppendLine("SQL Fill failed: " + oneLine, "SQL.Fill");
                }
                catch
                {
                }

                throw;
            }
        }

        /// <summary>
        /// Loads a single result set into an existing <see cref="DataTable"/> using <see cref="SqlDataReader"/>
        /// (sequential access). Intended as a faster alternative to <see cref="SqlDataAdapter.Fill(DataSet, string)"/>
        /// when the dataset schema is pre-created to match Crystal Reports.
        /// </summary>
        public static void FillDataSetTableFromReader(
            SqlCommand cmd,
            SystemDataSet ds,
            string table,
            string logicalProcedure,
            string resolvedProcedure,
            long importId,
            int maxTransientRetries,
            string extraContext = null)
        {
            if (cmd == null)
                throw new ArgumentNullException(nameof(cmd));
            if (ds == null)
                throw new ArgumentNullException(nameof(ds));
            if (string.IsNullOrWhiteSpace(table))
                throw new ArgumentException("Table name is required.", nameof(table));
            if (!ds.Tables.Contains(table))
                throw new ArgumentException($"The dataset does not contain table '{table}'.", nameof(table));

            var targetTable = ds.Tables[table];

            void LoadOnce()
            {
                using (var reader = cmd.ExecuteReader(CommandBehavior.SequentialAccess | CommandBehavior.SingleResult))
                {
                    targetTable.BeginLoadData();
                    try
                    {
                        targetTable.Clear();
                        targetTable.Load(reader, LoadOption.OverwriteChanges);
                    }
                    finally
                    {
                        targetTable.EndLoadData();
                    }
                }
            }

            try
            {
                SqlTransientRetry.Execute(LoadOnce, maxTransientRetries);
            }
            catch (SqlException ex)
            {
                var oneLine = BuildOneLine(
                    ex,
                    table,
                    logicalProcedure,
                    resolvedProcedure,
                    importId,
                    extraContext);
                try
                {
                    LogHelper.WriteProcessCheckpoint("SQL.FillReader.Failed", oneLine);
                }
                catch
                {
                }

                try
                {
                    LogHelper.LogError("Crystal SQL Fill (reader)", ex);
                }
                catch
                {
                }

                try
                {
                    EmergencyLog.AppendLine("SQL FillReader failed: " + oneLine, "SQL.FillReader");
                }
                catch
                {
                }

                throw;
            }
        }

        private static string BuildOneLine(
            SqlException ex,
            string table,
            string logicalProcedure,
            string resolvedProcedure,
            long importId,
            string extraContext)
        {
            var msg = (ex.Message ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ');
            if (msg.Length > 400)
            {
                msg = msg.Substring(0, 397) + "...";
            }

            var line =
                "Table=" + table
                + ", Logical='" + (logicalProcedure ?? string.Empty) + "'"
                + ", Resolved='" + (resolvedProcedure ?? string.Empty) + "'"
                + ", ImportId=" + importId
                + ", SqlError=" + ex.Number
                + ", State=" + ex.State
                + ", Class=" + ex.Class
                + ", Line=" + ex.LineNumber
                + ", ServerProc='" + (ex.Procedure ?? string.Empty) + "'"
                + ", ServerMsg='" + msg + "'";
            if (!string.IsNullOrWhiteSpace(extraContext))
            {
                line += " | " + extraContext.Trim();
            }

            return line;
        }

        private static string BuildOneLineDerive(SqlException ex, string resolvedProcedure, string extraContext)
        {
            var msg = (ex.Message ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ');
            if (msg.Length > 400)
            {
                msg = msg.Substring(0, 397) + "...";
            }

            var line =
                "Resolved='" + (resolvedProcedure ?? string.Empty) + "'"
                + ", SqlError=" + ex.Number
                + ", State=" + ex.State
                + ", Class=" + ex.Class
                + ", Line=" + ex.LineNumber
                + ", ServerProc='" + (ex.Procedure ?? string.Empty) + "'"
                + ", ServerMsg='" + msg + "'";
            if (!string.IsNullOrWhiteSpace(extraContext))
            {
                line += " | " + extraContext.Trim();
            }

            return line;
        }
    }
}
