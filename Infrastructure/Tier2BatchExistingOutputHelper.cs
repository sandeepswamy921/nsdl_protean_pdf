using System.IO;

namespace NSDL_Protean_DNF.Infrastructure
{
    /// <summary>
    /// Detects on-disk Tier-2 batch PDFs so resumed runs skip work already exported (mirror Tier-1 batch resume checks).
    /// </summary>
    public static class Tier2BatchExistingOutputHelper
    {
        private const long MinimumBatchPdfByteLength = 512;

        public static bool TryFindExisting(
            string outputFolder,
            long importId,
            int batchNumber,
            int batchSize,
            string tier2BatchCategoryToken,
            out string existingFile)
        {
            existingFile = null;
            if (string.IsNullOrWhiteSpace(outputFolder))
                return false;

            var expectedPath = BatchOutputFileNameHelper.BuildBatchPdfPath(
                outputFolder,
                importId,
                batchNumber,
                batchSize,
                useProtean: true,
                categoryToken: tier2BatchCategoryToken);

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

            return false;
        }

        private static bool FileLooksLikeNonEmptyPdf(string path)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                    return false;

                var len = new FileInfo(path).Length;
                if (len < MinimumBatchPdfByteLength)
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
