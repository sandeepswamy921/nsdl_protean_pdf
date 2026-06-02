using Microsoft.Data.SqlClient;
using System;

namespace NSDL_Protean_DNF.Infrastructure
{
    using SystemDataSet = global::System.Data.DataSet;

    /// <summary>
    /// Tier-2 batch SQL fill: no command timeout and transient retries under parallel load.
    /// </summary>
    internal static class Tier2CrystalSqlHelper
    {
        /// <summary>Unlimited — avoids false "Execution timed out" on heavy parallel batch loads.</summary>
        internal const int BatchFillCommandTimeoutSeconds = 0;

        internal const int BatchFillTransientRetryCount = 2;

        internal static void FillDataSetTableWithRetry(
            SqlDataAdapter adapter,
            SystemDataSet dataSet,
            string table,
            string logicalProcedure,
            string resolvedProcedure,
            long importId,
            string extraContext = null)
        {
            SqlTransientRetry.Execute(
                () => CrystalSqlFill.FillDataSetTable(
                    adapter,
                    dataSet,
                    table,
                    logicalProcedure,
                    resolvedProcedure,
                    importId,
                    extraContext),
                BatchFillTransientRetryCount);
        }
    }
}
