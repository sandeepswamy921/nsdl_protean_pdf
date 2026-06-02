using System;
using System.Collections.Concurrent;
using System.Data;
using System.Linq;
using Microsoft.Data.SqlClient;

namespace NSDL_Protean_DNF.Infrastructure
{
    /// <summary>
    /// Caches whether Tier-1 main report procedures expose @StartRow/@EndRow (global sort row slice).
    /// </summary>
    internal static class Tier1ReportRowWindowParamSupport
    {
        private static readonly ConcurrentDictionary<string, bool> Cache =
            new ConcurrentDictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        public static bool ProcedureHasRowWindowParameters(SqlConnection connection, string resolvedProcedureName)
        {
            if (connection == null)
                throw new ArgumentNullException(nameof(connection));
            if (string.IsNullOrWhiteSpace(resolvedProcedureName))
                return false;

            // Only cache positive results so a later SQL deploy can add @StartRow/@EndRow without restarting the app.
            if (Cache.TryGetValue(resolvedProcedureName, out var cachedPositive) && cachedPositive)
                return true;

            using (var derive = new SqlCommand(resolvedProcedureName, connection)
            {
                CommandType = CommandType.StoredProcedure
            })
            {
                CrystalSqlFill.DeriveParametersWithCheckpoint(derive, resolvedProcedureName);
                var parameters = derive.Parameters.Cast<SqlParameter>().ToList();
                var hasStart = parameters.Any(p =>
                    p.Direction != ParameterDirection.ReturnValue &&
                    string.Equals(p.ParameterName, "@StartRow", StringComparison.OrdinalIgnoreCase));
                var hasEnd = parameters.Any(p =>
                    p.Direction != ParameterDirection.ReturnValue &&
                    string.Equals(p.ParameterName, "@EndRow", StringComparison.OrdinalIgnoreCase));
                var ok = hasStart && hasEnd;
                if (ok)
                    Cache[resolvedProcedureName] = true;

                return ok;
            }
        }
    }
}
