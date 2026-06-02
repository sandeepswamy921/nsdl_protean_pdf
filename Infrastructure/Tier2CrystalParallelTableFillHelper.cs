using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data;
using System.Threading.Tasks;

namespace NSDL_Protean_DNF.Infrastructure
{
    using SystemDataSet = global::System.Data.DataSet;

    /// <summary>
    /// Runs Tier-2 report stored procedures in parallel (one connection per table) for faster batch SQL loads.
    /// </summary>
    internal static class Tier2CrystalParallelTableFillHelper
    {
        internal sealed class TableFillSpec
        {
            public string Procedure { get; set; }
            public string Table { get; set; }
            public bool Required { get; set; }
        }

        internal delegate void FillOneTableDelegate(
            SystemDataSet workDataSet,
            Microsoft.Data.SqlClient.SqlConnection connection,
            TableFillSpec spec,
            long importId,
            long? pran,
            long? startPran,
            long? endPran,
            int? startRow,
            int? endRow);

        internal static void FillAllTablesParallel(
            SystemDataSet targetDataSet,
            SystemDataSet structureTemplate,
            IReadOnlyList<TableFillSpec> specs,
            FillOneTableDelegate fillOne,
            long importId,
            long? pran,
            long? startPran,
            long? endPran,
            int? startRow,
            int? endRow,
            int maxParallelConnections = 4)
        {
            if (targetDataSet == null)
                throw new ArgumentNullException(nameof(targetDataSet));
            if (structureTemplate == null)
                throw new ArgumentNullException(nameof(structureTemplate));
            if (specs == null || specs.Count == 0)
                return;
            if (fillOne == null)
                throw new ArgumentNullException(nameof(fillOne));

            if (specs.Count == 1)
            {
                using var cn = Db.OpenProtean();
                fillOne(targetDataSet, cn, specs[0], importId, pran, startPran, endPran, startRow, endRow);
                return;
            }

            var parallelDegree = Math.Max(
                2,
                Math.Min(maxParallelConnections, Math.Min(specs.Count, 6)));
            var filledTables = new ConcurrentDictionary<string, DataTable>(StringComparer.OrdinalIgnoreCase);

            Parallel.ForEach(
                specs,
                new ParallelOptions { MaxDegreeOfParallelism = parallelDegree },
                spec =>
                {
                    using var cn = Db.OpenProtean();
                    var workDataSet = new SystemDataSet();
                    workDataSet.Tables.Add(structureTemplate.Tables[spec.Table].Clone());
                    fillOne(workDataSet, cn, spec, importId, pran, startPran, endPran, startRow, endRow);
                    filledTables[spec.Table] = workDataSet.Tables[spec.Table];
                });

            foreach (var spec in specs)
            {
                if (!filledTables.TryGetValue(spec.Table, out var sourceTable) || sourceTable == null)
                    continue;
                if (!targetDataSet.Tables.Contains(spec.Table))
                    continue;

                var destination = targetDataSet.Tables[spec.Table];
                destination.BeginLoadData();
                try
                {
                    destination.Clear();
                    foreach (DataRow row in sourceTable.Rows)
                        destination.ImportRow(row);
                }
                finally
                {
                    destination.EndLoadData();
                }
            }
        }
    }
}
