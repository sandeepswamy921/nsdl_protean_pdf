using System;
using System.Collections.Generic;
using System.Linq;

namespace NSDL_Protean_DNF.Services
{
    internal static class Tier2CrystalTableAliases
    {
        public static Dictionary<string, string> CreateForScheme()
        {
            return Create(
                "SP_T2_SCHEME_REPORT",
                "SP_STATEMENT_DATET2_SCHEME",
                "_SCHEME");
        }

        public static Dictionary<string, string> CreateForSubscriber()
        {
            return Create(
                "SP_T2_SUBSCRIBER_REPORT",
                "SP_STATEMENT_DATET2",
                string.Empty);
        }

        public static Dictionary<string, string> CreateForNonSubscriber()
        {
            return Create(
                "SP_T2_NON_SUBSCRIBER_REPORT",
                "SP_STATEMENT_DATET2_NON",
                "_NON");
        }

        private static Dictionary<string, string> Create(
            string mainReportProcedure,
            string statementProcedure,
            string satelliteSuffix)
        {
            var aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            Register(aliases, mainReportProcedure, "ReportQuery");
            Register(aliases, statementProcedure, "StatementDate");
            Register(aliases, $"SP_FIRST_SCHEMET2{satelliteSuffix}", "FirstScheme");
            Register(aliases, $"SP_SECOND_SCHEMET2{satelliteSuffix}", "SecondScheme");
            Register(aliases, $"SP_THIRD_SCHEMET2{satelliteSuffix}", "ThirdScheme");
            Register(aliases, $"SP_FORTH_SCHEMET2{satelliteSuffix}", "ForthScheme");
            Register(aliases, $"SP_CONTRIBUTION_QUERYT2{satelliteSuffix}", "ContributionQuery");
            Register(aliases, $"SP_ACCT_MANAGEMENTT2{satelliteSuffix}", "AcctManagement");
            Register(aliases, $"SP_TRANSACTION_QUERYT2{satelliteSuffix}", "TransactionQuery");
            Register(aliases, $"SP_NOMINEE_QUERYT2{satelliteSuffix}", "NomineeQuery");
            Register(aliases, $"SP_SUMMARY_QUERYT2{satelliteSuffix}", "SummaryQuery");
            Register(aliases, "SP_SCHEME_LAYOUT", "SchemeLayout");

            // In-memory table names (push-model dataset) and Crystal canonical command names.
            foreach (var tableName in new[]
            {
                "ReportQuery",
                "StatementDate",
                "FirstScheme",
                "SecondScheme",
                "ThirdScheme",
                "ForthScheme",
                "ContributionQuery",
                "AcctManagement",
                "TransactionQuery",
                "NomineeQuery",
                "SummaryQuery",
                "SchemeLayout"
            })
            {
                Register(aliases, tableName, tableName);
            }

            return aliases;
        }

        private static void Register(Dictionary<string, string> aliases, string procedureName, string tableName)
        {
            if (string.IsNullOrWhiteSpace(procedureName) || string.IsNullOrWhiteSpace(tableName))
                return;

            foreach (var key in BuildAliasKeys(procedureName))
                aliases[key] = tableName;

            foreach (var key in BuildCanonicalAliasKeys(procedureName))
                aliases[key] = tableName;
        }

        private static IEnumerable<string> BuildAliasKeys(string procedureName)
        {
            yield return procedureName;

            // Crystal command objects often append ";1", ";2", … to the logical table name.
            yield return procedureName + ";1";
            yield return procedureName + ";2";

            if (procedureName.StartsWith("SP_", StringComparison.OrdinalIgnoreCase))
                yield return procedureName.Substring(3);

            var compact = new string(procedureName.Where(char.IsLetterOrDigit).ToArray());
            if (!string.IsNullOrWhiteSpace(compact))
            {
                yield return compact;
                yield return compact + ";1";
                yield return compact + ";2";
            }
        }

        /// <summary>
        /// Crystal often exposes command tables as canonical names (e.g. SUBSCRIBERREPORT) rather than SP_T2_*.
        /// </summary>
        private static IEnumerable<string> BuildCanonicalAliasKeys(string procedureName)
        {
            var canonical = CanonicalizeProcedureName(procedureName);
            if (string.IsNullOrWhiteSpace(canonical))
                yield break;

            yield return canonical;
            yield return canonical + ";1";
            yield return canonical + ";2";
        }

        private static string CanonicalizeProcedureName(string procedureName)
        {
            if (string.IsNullOrWhiteSpace(procedureName))
                return string.Empty;

            var compact = new string(procedureName.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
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
    }
}
