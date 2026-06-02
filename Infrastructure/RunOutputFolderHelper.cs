using System;
using System.IO;

namespace NSDL_Protean_DNF.Infrastructure
{
    internal static class RunOutputFolderHelper
    {
        public static string ResolvePerImportSubfolder(string designatedBaseFolder, long importId, bool useProtean)
        {
            if (string.IsNullOrWhiteSpace(designatedBaseFolder))
                throw new ArgumentNullException(nameof(designatedBaseFolder));

            Directory.CreateDirectory(designatedBaseFolder);

            var stem = BatchOutputFileNameHelper.BuildFileStem(importId, useProtean, categoryToken: null);
            if (string.IsNullOrWhiteSpace(stem))
                stem = "IMPORT";

            // Keep the description visible while ensuring uniqueness across repeated/duplicate descriptions.
            var folderName = $"{stem}_IMPORT_{Math.Max(0, importId)}";
            var fullPath = Path.Combine(designatedBaseFolder, folderName);
            Directory.CreateDirectory(fullPath);
            return fullPath;
        }
    }
}

