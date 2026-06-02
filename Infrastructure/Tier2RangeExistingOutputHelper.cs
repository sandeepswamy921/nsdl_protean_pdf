using System;
using System.IO;

namespace NSDL_Protean_DNF.Infrastructure
{
    /// <summary>
    /// Detects existing Tier-2 row-range chunk PDFs for resume/skip (mirrors Tier-1 range chunk naming).
    /// </summary>
    internal static class Tier2RangeExistingOutputHelper
    {
        private const long MinimumPdfByteLength = 512;

        public static bool TryFindExisting(
            string outputFolder,
            long importId,
            int fromRow,
            int toRow,
            string categoryToken,
            out string existingFile)
        {
            existingFile = null;
            if (string.IsNullOrWhiteSpace(outputFolder) || fromRow <= 0 || toRow < fromRow)
                return false;

            var stem = BatchOutputFileNameHelper.BuildFileStem(importId, useProtean: true, categoryToken: categoryToken);
            var suffix = $"_RANGE_{fromRow}_{toRow}.pdf";
            var expectedPath = Path.Combine(outputFolder, stem + suffix);
            var fileName = Path.GetFileName(expectedPath);
            if (string.IsNullOrWhiteSpace(fileName))
                return false;

            var candidates = new[]
            {
                expectedPath,
                Path.Combine(outputFolder, OutputFolderHelper.TwoPagesFolderName, fileName),
                Path.Combine(outputFolder, OutputFolderHelper.MoreThanTwoPagesFolderName, fileName)
            };

            foreach (var candidate in candidates)
            {
                if (!FileLooksLikeNonEmptyPdf(candidate))
                    continue;

                existingFile = candidate;
                return true;
            }

            var searchRoots = new[]
            {
                outputFolder,
                Path.Combine(outputFolder, OutputFolderHelper.TwoPagesFolderName),
                Path.Combine(outputFolder, OutputFolderHelper.MoreThanTwoPagesFolderName)
            };

            foreach (var root in searchRoots)
            {
                if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
                    continue;

                try
                {
                    foreach (var path in Directory.EnumerateFiles(root, $"*{suffix}", SearchOption.TopDirectoryOnly))
                    {
                        if (!FileLooksLikeNonEmptyPdf(path))
                            continue;

                        existingFile = path;
                        return true;
                    }
                }
                catch
                {
                    // ignore enumeration failures
                }
            }

            return false;
        }

        private static bool FileLooksLikeNonEmptyPdf(string path)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                    return false;

                if (new FileInfo(path).Length < MinimumPdfByteLength)
                    return false;

                var hdr = new byte[5];
                using (var fs = File.OpenRead(path))
                {
                    if (fs.Read(hdr, 0, 5) < 5)
                        return false;
                }

                return hdr[0] == (byte)'%' && hdr[1] == (byte)'P' && hdr[2] == (byte)'D' && hdr[3] == (byte)'F';
            }
            catch
            {
                return false;
            }
        }
    }
}
