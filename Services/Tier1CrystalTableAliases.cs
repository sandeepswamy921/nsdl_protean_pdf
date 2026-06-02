using System;
using System.Collections.Generic;
using System.Linq;

namespace NSDL_Protean_DNF.Services
{
    /// <summary>
    /// Maps embedded Crystal table / command identifiers in State Tier-1 non-subscriber reports to in-memory
    /// <see cref="System.Data.DataTable"/> names (same pattern as <see cref="Tier2CrystalTableAliases"/>).
    /// </summary>
    internal static class Tier1CrystalTableAliases
    {
        public static Dictionary<string, string> CreateForNonSubscriber()
        {
            var aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            Register(aliases, "SP_T1_NON_SUBSCRIBER_REPORT", "ReportQuery");
            Register(aliases, "SP_STATEMENT_DATE_NON", "StatementDate");
            Register(aliases, "SP_FIRST_SCHEME_NON", "FirstScheme");
            Register(aliases, "SP_SECOND_SCHEME_NON", "SecondScheme");
            Register(aliases, "SP_THIRD_SCHEME_NON", "ThirdScheme");
            Register(aliases, "SP_FORTH_SCHEME_NON", "ForthScheme");
            Register(aliases, "SP_CONTRIBUTION_QUERY_NON", "ContributionQuery");
            Register(aliases, "SP_ACCT_MANAGEMENT_NON", "AcctManagement");
            Register(aliases, "SP_TRANSACTION_QUERY_NON", "TransactionQuery");
            Register(aliases, "SP_NOMINEE_QUERY_NON", "NomineeQuery");
            Register(aliases, "SP_SUMMARY_QUERY_NON", "SummaryQuery");
            return aliases;
        }

        private static void Register(Dictionary<string, string> aliases, string procedureName, string tableName)
        {
            if (string.IsNullOrWhiteSpace(procedureName) || string.IsNullOrWhiteSpace(tableName))
                return;

            foreach (var key in BuildAliasKeys(procedureName))
                aliases[key] = tableName;
        }

        private static IEnumerable<string> BuildAliasKeys(string procedureName)
        {
            yield return procedureName;

            if (procedureName.StartsWith("SP_", StringComparison.OrdinalIgnoreCase))
                yield return procedureName.Substring(3);

            var compact = new string(procedureName.Where(char.IsLetterOrDigit).ToArray());
            if (!string.IsNullOrWhiteSpace(compact))
                yield return compact;
        }
    }
}
