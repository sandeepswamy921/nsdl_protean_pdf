using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace NSDL_Protean_DNF.Infrastructure
{
    public static class BatchOutputFileNameHelper
    {
        private static readonly object CacheSync = new object();
        private static readonly Dictionary<string, string> DescriptionCache =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        private static readonly Regex WhitespaceRegex = new Regex(@"\s+", RegexOptions.Compiled);
        private static readonly Regex DuplicateUnderscoreRegex = new Regex(@"_+", RegexOptions.Compiled);

        public static string BuildBatchPdfPath(
            string outputFolder,
            long importId,
            int batchNumber,
            int batchSize,
            bool useProtean,
            string categoryToken = null)
        {
            var safeDescription = GetSafeImportDescription(importId, useProtean);
            var normalizedCategory = NormalizeToken(categoryToken, fallback: null, uppercase: true);

            var effectiveBatchNumber = Math.Max(1, batchNumber);
            var effectiveBatchSize = Math.Max(1, batchSize);
            var fromIndex = ((effectiveBatchNumber - 1) * effectiveBatchSize) + 1;
            var toIndex = fromIndex + effectiveBatchSize - 1;

            var fileName = string.IsNullOrWhiteSpace(normalizedCategory)
                ? $"{safeDescription}_{fromIndex}_{toIndex}.pdf"
                : $"{safeDescription}_{normalizedCategory}_{fromIndex}_{toIndex}.pdf";

            return Path.Combine(outputFolder, fileName);
        }

        public static string BuildFileStem(long importId, bool useProtean, string categoryToken)
        {
            var safeDescription = GetSafeImportDescription(importId, useProtean);
            var normalizedCategory = NormalizeToken(categoryToken, fallback: null, uppercase: true);
            return string.IsNullOrWhiteSpace(normalizedCategory)
                ? safeDescription
                : $"{safeDescription}_{normalizedCategory}";
        }

        private static string GetSafeImportDescription(long importId, bool useProtean)
        {
            if (importId <= 0)
                return "IMPORT";

            var cacheKey = $"{(useProtean ? "PROTEAN" : "DEFAULT")}:{importId}";
            lock (CacheSync)
            {
                if (DescriptionCache.TryGetValue(cacheKey, out var cached) && !string.IsNullOrWhiteSpace(cached))
                    return cached;
            }

            var description = NormalizeToken(
                LoadImportDescription(importId, useProtean),
                fallback: $"IMPORT_{importId}",
                uppercase: false);

            lock (CacheSync)
            {
                DescriptionCache[cacheKey] = description;
            }

            return description;
        }

        private static string LoadImportDescription(long importId, bool useProtean)
        {
            try
            {
                using var cn = useProtean ? Db.OpenProtean() : Db.Open();
                // ImportHistory schema differs by DB:
                // - Default/APY DB: (Id, Description, ...)
                // - Protean DB: (ImportId, Remarks, ...)
                // Prefer the Protean shape when useProtean=true.
                using var cmd = useProtean
                    ? new SqlCommand(
                        @"SELECT TOP (1) Remarks
                          FROM ImportHistory
                          WHERE ImportId = @ImportId", cn)
                    : new SqlCommand(
                        @"SELECT TOP (1) Description
                          FROM ImportHistory
                          WHERE Id = @ImportId", cn);
                cmd.CommandType = CommandType.Text;
                cmd.Parameters.Add("@ImportId", SqlDbType.BigInt).Value = importId;

                var value = cmd.ExecuteScalar();
                return value == null || value == DBNull.Value
                    ? null
                    : value.ToString();
            }
            catch (Exception ex)
            {
                LogHelper.LogWarning("BatchFileName", $"Unable to load import description for ImportId={importId}. {ex.Message}");
                return null;
            }
        }

        private static string NormalizeToken(string raw, string fallback, bool uppercase)
        {
            var token = string.IsNullOrWhiteSpace(raw) ? fallback : raw.Trim();
            if (string.IsNullOrWhiteSpace(token))
                token = "IMPORT";

            token = WhitespaceRegex.Replace(token, "_");
            token = new string(token.Select(NormalizeChar).ToArray());
            token = DuplicateUnderscoreRegex.Replace(token, "_").Trim('_');

            if (string.IsNullOrWhiteSpace(token))
                token = fallback ?? "IMPORT";

            if (token.Length > 80)
                token = token.Substring(0, 80).Trim('_');

            if (uppercase)
                token = token.ToUpperInvariant();

            return token;
        }

        private static char NormalizeChar(char ch)
        {
            if (char.IsLetterOrDigit(ch) || ch == '_' || ch == '-')
                return ch;

            if (Path.GetInvalidFileNameChars().Contains(ch))
                return '_';

            return '_';
        }
    }
}

