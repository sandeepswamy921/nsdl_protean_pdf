using CrystalDecisions.CrystalReports.Engine;
using CrystalDecisions.Shared;
using NSDL_Protean_DNF.Infrastructure;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data;
using System.Linq;

namespace NSDL_Protean_DNF.Services
{
    using SystemDataSet = global::System.Data.DataSet;

    /// <summary>
    /// Disposes <see cref="IDataReader"/> instances created for Crystal push binding.
    /// Call <see cref="Dispose"/> only after <see cref="ReportDocument.ExportToDisk"/> (or equivalent) completes.
    /// </summary>
    internal sealed class CrystalDataReaderBindingSession : IDisposable
    {
        private readonly List<IDataReader> _readers = new List<IDataReader>();

        internal void Register(IDataReader reader)
        {
            if (reader != null)
                _readers.Add(reader);
        }

        public void Dispose()
        {
            for (var i = _readers.Count - 1; i >= 0; i--)
            {
                try
                {
                    _readers[i].Dispose();
                }
                catch
                {
                    // best-effort: Crystal may have partially released native handles
                }
            }

            _readers.Clear();
        }
    }

    /// <summary>
    /// No-op disposable for unified <c>using</c> patterns when legacy Crystal binding is used.
    /// </summary>
    internal sealed class EmptyDisposable : IDisposable
    {
        public static readonly EmptyDisposable Instance = new EmptyDisposable();

        private EmptyDisposable()
        {
        }

        public void Dispose()
        {
        }
    }

    /// <summary>
    /// Binds a push-model <see cref="SystemDataSet"/> to Crystal reports whose embedded table names
    /// differ from the in-memory table names (for example SP_T2_* vs ReportQuery).
    /// </summary>
    /// <remarks>
    /// Only the root <see cref="ReportDocument"/>'s <see cref="Database.Tables"/> are bound here.
    /// Calling <see cref="Table.SetDataSource"/> on tables inside embedded subreport definitions is not supported;
    /// instead we push the same <see cref="SystemDataSet"/> onto each <see cref="ReportDocument.OpenSubreport(string)"/>
    /// document before binding the main report (avoids subreport DB logon failures).
    /// <para/>
    /// If any <em>main</em> embedded table is left unbound after alias / canonical fallbacks, Crystal may still
    /// reach for the saved DB connection at export time. Unbound tables are logged once per report file for diagnostics.
    /// </remarks>
    internal static class CrystalPushModelBinder
    {
        private const string LogTag = "CrystalPushBinder";

        /// <summary>
        /// Reports for which we have already logged the bind summary once. Same .rpt typically re-binds
        /// thousands of times in a batch; one summary per <see cref="ReportDocument.FilePath"/> is enough
        /// to surface missing aliases without spamming the activity log.
        /// </summary>
        private static readonly ConcurrentDictionary<string, byte> SummaryLogged =
            new ConcurrentDictionary<string, byte>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Pushes the in-memory dataset onto nested subreport documents (section-embedded subs) before export.
        /// Call before <see cref="Tier2CrystalReportBinding.ApplyPushModelBind"/> when reports use deep subreport layouts.
        /// </summary>
        public static void PushInMemoryDataSetToNestedSubreports(ReportDocument report, SystemDataSet dataSet)
        {
            if (report == null || dataSet == null)
                return;

            PushDataSetToNestedSubreports(report, dataSet, 0);
        }

        public static void BindReportTables(
            ReportDocument report,
            SystemDataSet dataSet,
            IReadOnlyDictionary<string, string> tableAliases,
            bool refreshAfterBind = false)
        {
            if (report == null || dataSet == null)
                return;

            // Subreports with saved SQL otherwise trigger "Database logon failed" at export; push the same
            // in-memory dataset onto each nested subreport document before binding main tables (SAP pattern).
            PushDataSetToNestedSubreports(report, dataSet, 0);

            try
            {
                // Whole-dataset push on main after subreports (SAP-recommended order); per-table bind below fixes name mismatches.
                report.SetDataSource(dataSet);
            }
            catch
            {
                // Some templates reject full-dataset push when command names diverge; per-table bind still runs.
            }

            var summary = new BindSummary();
            BindTables(report, dataSet, tableAliases, summary, isSubreport: false, depth: 0);

            LogBindSummaryOnce(report, summary, bindKind: "DataTable");

            if (refreshAfterBind)
                report.Refresh();
        }

        /// <summary>
        /// Binds each Crystal <see cref="Table"/> using <see cref="Table.SetDataSource(System.Data.IDataReader)"/>.
        /// Uses <see cref="DataTable.CreateDataReader"/> over already-normalized <see cref="DataTable"/> instances.
        /// Crystal is invoked with <see cref="IDataReader"/> as required by the engine API; the reader is backed by
        /// the same normalized row store used for push-model exports (field-level parity with <see cref="BindReportTables"/>).
        /// </summary>
        /// <remarks>
        /// Dispose the returned session only after export completes so the engine is not left with disposed readers.
        /// </remarks>
        public static CrystalDataReaderBindingSession BindReportTablesWithDataReaders(
            ReportDocument report,
            SystemDataSet dataSet,
            IReadOnlyDictionary<string, string> tableAliases,
            bool refreshAfterBind = false)
        {
            if (report == null)
                throw new ArgumentNullException(nameof(report));
            if (dataSet == null)
                throw new ArgumentNullException(nameof(dataSet));

            PushDataSetToNestedSubreports(report, dataSet, 0);

            try
            {
                report.SetDataSource(dataSet);
            }
            catch
            {
            }

            var session = new CrystalDataReaderBindingSession();
            var summary = new BindSummary();
            BindTablesWithReaders(report, dataSet, tableAliases, session, summary, isSubreport: false, depth: 0);

            LogBindSummaryOnce(report, summary, bindKind: "IDataReader");

            if (refreshAfterBind)
                report.Refresh();

            return session;
        }

        /// <summary>
        /// Pushes <paramref name="dataSet"/> onto every nested subreport so embedded DB commands are not executed.
        /// Inner subreports are processed before their parent subreport document (recommended for field retention).
        /// </summary>
        private static void PushDataSetToNestedSubreports(ReportDocument report, SystemDataSet dataSet, int depth)
        {
            if (report == null || dataSet == null || depth > 16)
                return;

            try
            {
                foreach (Section section in report.ReportDefinition.Sections)
                {
                    foreach (ReportObject ro in section.ReportObjects)
                    {
                        if (ro.Kind != ReportObjectKind.SubreportObject)
                            continue;

                        var sub = (SubreportObject)ro;
                        if (string.IsNullOrWhiteSpace(sub.SubreportName))
                            continue;

                        ReportDocument subDoc = null;
                        try
                        {
                            subDoc = report.OpenSubreport(sub.SubreportName);
                        }
                        catch
                        {
                            continue;
                        }

                        if (subDoc == null)
                            continue;

                        try
                        {
                            PushDataSetToNestedSubreports(subDoc, dataSet, depth + 1);
                            subDoc.SetDataSource(dataSet);
                        }
                        catch
                        {
                            // Some subreports are not push-bound (different schema); ignore.
                        }
                    }
                }
            }
            catch
            {
            }
        }

        private static void BindTablesWithReaders(
            ReportDocument report,
            SystemDataSet dataSet,
            IReadOnlyDictionary<string, string> tableAliases,
            CrystalDataReaderBindingSession session,
            BindSummary summary,
            bool isSubreport,
            int depth)
        {
            foreach (Table table in report.Database.Tables)
            {
                var tableName = table.Name;
                var match = FindMatchingTable(dataSet, tableName, tableAliases);
                if (match == null)
                {
                    summary.RecordUnbound(report, tableName, isSubreport, depth);
                    continue;
                }

                var reader = match.CreateDataReader();
                session.Register(reader);
                // IDataReader is required; DataTableReader also implements IEnumerable and would pick the wrong overload.
                table.SetDataSource((System.Data.IDataReader)reader);
                summary.RecordBound(report, tableName, match.TableName, isSubreport, depth);
            }
        }

        private static void BindTables(
            ReportDocument report,
            SystemDataSet dataSet,
            IReadOnlyDictionary<string, string> tableAliases,
            BindSummary summary,
            bool isSubreport,
            int depth)
        {
            foreach (Table table in report.Database.Tables)
            {
                var tableName = table.Name;
                var match = FindMatchingTable(dataSet, tableName, tableAliases);
                if (match == null)
                {
                    summary.RecordUnbound(report, tableName, isSubreport, depth);
                    continue;
                }

                table.SetDataSource(match);
                summary.RecordBound(report, tableName, match.TableName, isSubreport, depth);
            }
        }

        private static DataTable FindMatchingTable(
            SystemDataSet dataSet,
            string tableName,
            IReadOnlyDictionary<string, string> tableAliases)
        {
            var clean = NormalizeTableIdentifier(tableName);

            if (tableAliases != null && tableAliases.TryGetValue(clean, out var alias))
            {
                var aliasMatch = dataSet.Tables
                    .Cast<DataTable>()
                    .FirstOrDefault(t => string.Equals(t.TableName, alias, StringComparison.OrdinalIgnoreCase));
                if (aliasMatch != null)
                    return aliasMatch;
            }

            var directMatch = dataSet.Tables
                .Cast<DataTable>()
                .FirstOrDefault(t => string.Equals(
                    NormalizeTableIdentifier(t.TableName),
                    clean,
                    StringComparison.OrdinalIgnoreCase));
            if (directMatch != null)
                return directMatch;

            var compactRequested = CompactIdentifier(clean);
            if (tableAliases != null && tableAliases.TryGetValue(compactRequested, out var compactAlias))
            {
                var compactAliasMatch = dataSet.Tables
                    .Cast<DataTable>()
                    .FirstOrDefault(t => string.Equals(t.TableName, compactAlias, StringComparison.OrdinalIgnoreCase));
                if (compactAliasMatch != null)
                    return compactAliasMatch;
            }

            var compactMatch = dataSet.Tables
                .Cast<DataTable>()
                .FirstOrDefault(t => string.Equals(
                    CompactIdentifier(t.TableName),
                    compactRequested,
                    StringComparison.OrdinalIgnoreCase));
            if (compactMatch != null)
                return compactMatch;

            var canonicalRequested = CanonicalIdentifier(clean);
            if (tableAliases != null && tableAliases.TryGetValue(canonicalRequested, out var canonicalAlias))
            {
                var canonicalAliasMatch = dataSet.Tables
                    .Cast<DataTable>()
                    .FirstOrDefault(t => string.Equals(t.TableName, canonicalAlias, StringComparison.OrdinalIgnoreCase));
                if (canonicalAliasMatch != null)
                    return canonicalAliasMatch;
            }

            return dataSet.Tables
                .Cast<DataTable>()
                .FirstOrDefault(t => string.Equals(
                    CanonicalIdentifier(t.TableName),
                    canonicalRequested,
                    StringComparison.OrdinalIgnoreCase));
        }

        private static string NormalizeTableIdentifier(string tableName)
        {
            if (string.IsNullOrWhiteSpace(tableName))
                return string.Empty;

            var clean = tableName.Trim();
            if (clean.Contains(";"))
                clean = clean.Split(';')[0];
            if (clean.Contains("."))
                clean = clean.Split('.').Last();

            return clean.Trim('[', ']', ' ');
        }

        private static string CompactIdentifier(string tableName)
        {
            if (string.IsNullOrWhiteSpace(tableName))
                return string.Empty;

            var chars = NormalizeTableIdentifier(tableName)
                .Where(char.IsLetterOrDigit)
                .ToArray();

            return new string(chars);
        }

        private static string CanonicalIdentifier(string tableName)
        {
            if (string.IsNullOrWhiteSpace(tableName))
                return string.Empty;

            var compact = CompactIdentifier(tableName).ToUpperInvariant();

            if (compact.StartsWith("USP", StringComparison.Ordinal))
                compact = compact.Substring(3);
            else if (compact.StartsWith("SP", StringComparison.Ordinal))
                compact = compact.Substring(2);

            var suffixes = new[] { "TIER1", "TIER2", "TIER3", "TIER4", "T1", "T2", "T3", "T4" };
            foreach (var suffix in suffixes)
            {
                if (compact.EndsWith(suffix, StringComparison.Ordinal))
                {
                    compact = compact.Substring(0, compact.Length - suffix.Length);
                    break;
                }
            }

            return compact;
        }

        /// <summary>
        /// Per-report bind audit. Surfaces "table X in subreport Y was never bound" — the situation that causes
        /// Crystal to fall back to the saved DB connection and produce the "incorrect log on parameters" error at export time.
        /// </summary>
        private sealed class BindSummary
        {
            private readonly List<UnboundEntry> _unbound = new List<UnboundEntry>();
            private int _boundCount;

            internal void RecordBound(ReportDocument report, string crystalTableName, string dataTableName, bool isSubreport, int depth)
            {
                _boundCount++;
            }

            internal void RecordUnbound(ReportDocument report, string crystalTableName, bool isSubreport, int depth)
            {
                _unbound.Add(new UnboundEntry
                {
                    CrystalTableName = crystalTableName ?? string.Empty,
                    OwnerReportName = SafeReportName(report),
                    IsSubreport = isSubreport,
                    Depth = depth,
                });
            }

            internal int BoundCount => _boundCount;

            internal IReadOnlyList<UnboundEntry> Unbound => _unbound;
        }

        private struct UnboundEntry
        {
            public string CrystalTableName;
            public string OwnerReportName;
            public bool IsSubreport;
            public int Depth;
        }

        private static void LogBindSummaryOnce(ReportDocument report, BindSummary summary, string bindKind)
        {
            var key = BuildSummaryKey(report, bindKind);
            if (!SummaryLogged.TryAdd(key, 0))
                return;

            try
            {
                if (summary.Unbound.Count == 0)
                {
                    LogHelper.LogInfo(
                        LogTag,
                        $"Push bind ok ({bindKind}). Report='{SafeReportName(report)}', BoundTables={summary.BoundCount}.");
                    return;
                }

                var details = string.Join(
                    "; ",
                    summary.Unbound.Select(u =>
                        $"[{(u.IsSubreport ? "Subreport" : "Main")} depth={u.Depth} owner='{u.OwnerReportName}'] {u.CrystalTableName}"));

                LogHelper.LogWarning(
                    LogTag,
                    $"Push bind has unbound tables ({bindKind}); these will reach for the .rpt's saved DB connection at export " +
                    $"and can throw 'incorrect log on parameters'. Add them to the alias map. " +
                    $"Report='{SafeReportName(report)}', BoundTables={summary.BoundCount}, UnboundCount={summary.Unbound.Count}. " +
                    $"Unbound={details}.");
            }
            catch
            {
                // logging must never break the push-model bind path
            }
        }

        private static string BuildSummaryKey(ReportDocument report, string bindKind)
        {
            return string.Concat(SafeReportName(report), "|", bindKind ?? string.Empty);
        }

        private static string SafeReportName(ReportDocument report)
        {
            if (report == null)
                return "(null)";
            try
            {
                if (!string.IsNullOrWhiteSpace(report.FilePath))
                    return System.IO.Path.GetFileName(report.FilePath);
            }
            catch
            {
                // some Crystal builds throw when FilePath is read on subreports; fall through to Name
            }
            try
            {
                return string.IsNullOrWhiteSpace(report.Name) ? "(unnamed)" : report.Name;
            }
            catch
            {
                return "(unknown)";
            }
        }

        /// <summary>
        /// Clears saved SQL logon on the main report and nested subreports so export does not reach for the .rpt connection.
        /// Call after push-model table binding, immediately before <see cref="ReportDocument.ExportToDisk"/>.
        /// </summary>
        public static void SuppressEmbeddedDatabaseLogon(ReportDocument report)
        {
            if (report == null)
                return;

            SuppressEmbeddedDatabaseLogon(report, 0, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        }

        private static void SuppressEmbeddedDatabaseLogon(
            ReportDocument report,
            int depth,
            HashSet<string> visitedSubreportNames)
        {
            if (report == null || depth > 16)
                return;

            try
            {
                report.SetDatabaseLogon(string.Empty, string.Empty, string.Empty, string.Empty);
            }
            catch
            {
            }

            try
            {
                for (var i = 0; i < report.DataSourceConnections.Count; i++)
                {
                    try
                    {
                        report.DataSourceConnections[i].SetLogon(string.Empty, string.Empty);
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }

            try
            {
                foreach (Table table in report.Database.Tables)
                {
                    try
                    {
                        var logon = table.LogOnInfo;
                        logon.ConnectionInfo.UserID = string.Empty;
                        logon.ConnectionInfo.Password = string.Empty;
                        logon.ConnectionInfo.ServerName = string.Empty;
                        logon.ConnectionInfo.DatabaseName = string.Empty;
                        table.ApplyLogOnInfo(logon);
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }

            try
            {
                foreach (ReportDocument sub in report.Subreports)
                    SuppressEmbeddedDatabaseLogon(sub, depth + 1, visitedSubreportNames);
            }
            catch
            {
            }

            try
            {
                foreach (Section section in report.ReportDefinition.Sections)
                {
                    foreach (ReportObject reportObject in section.ReportObjects)
                    {
                        if (reportObject.Kind != ReportObjectKind.SubreportObject)
                            continue;

                        var subreportName = ((SubreportObject)reportObject).SubreportName;
                        if (string.IsNullOrWhiteSpace(subreportName) ||
                            !visitedSubreportNames.Add(subreportName))
                        {
                            continue;
                        }

                        try
                        {
                            var subDocument = report.OpenSubreport(subreportName);
                            if (subDocument != null)
                                SuppressEmbeddedDatabaseLogon(subDocument, depth + 1, visitedSubreportNames);
                        }
                        catch
                        {
                        }
                    }
                }
            }
            catch
            {
            }
        }
    }
}
