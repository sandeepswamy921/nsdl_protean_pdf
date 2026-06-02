using System;
using System.IO;
using System.Text.RegularExpressions;

namespace NSDL_Protean_DNF.Infrastructure
{
    /// <summary>
    /// Resolves PRAN_MASTER import tier from file path (T1/T2 folder) and supplies SQL fragments for tier-keyed storage.
    /// </summary>
    internal static class PranMasterTierImportHelper
    {
        public const string Tier1 = "T1";
        public const string Tier2 = "T2";

        private static readonly Regex Tier2PathRegex = new(
            @"(?:^|[\\/])(?:tier[\s_\-\.]*2|t[\s_\-\.]*2|tier2)(?:[\\/]|$)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly Regex Tier1PathRegex = new(
            @"(?:^|[\\/])(?:tier[\s_\-\.]*1|t[\s_\-\.]*1|tier1)(?:[\\/]|$)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        /// <summary>
        /// Infers T1 vs T2 from parent folder names in the import path (e.g. ...\Tier 2\PRAN_MASTER.del).
        /// Defaults to T1 when ambiguous so legacy single-folder imports keep working.
        /// </summary>
        public static string ResolveTierTypeFromImportPath(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                return Tier1;

            var normalized = filePath.Replace('\\', '/');
            if (Tier2PathRegex.IsMatch(normalized))
                return Tier2;
            if (Tier1PathRegex.IsMatch(normalized))
                return Tier1;

            return Tier1;
        }

        public static string NormalizeTierType(string tierType)
        {
            if (string.IsNullOrWhiteSpace(tierType))
                return Tier1;

            var t = tierType.Trim().ToUpperInvariant();
            if (t == "2" || t.StartsWith("T2", StringComparison.Ordinal))
                return Tier2;
            if (t == "1" || t.StartsWith("T1", StringComparison.Ordinal))
                return Tier1;

            return Tier1;
        }
    }
}
