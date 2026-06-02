using Microsoft.Data.SqlClient;
using NSDL_Protean_DNF.Models;
using System;

namespace NSDL_Protean_DNF.Services
{
    /// <summary>
    /// Maps <c>ImportHistory</c> result sets to <see cref="ApyDatasetItem"/> for dataset selector UIs.
    /// </summary>
    internal static class ImportHistoryApyDatasetHelper
    {
        /// <summary>Protean: columns ImportId, Remarks, ImportCompleted (indices 0..2).</summary>
        public static ApyDatasetItem FromProteanTopRow(SqlDataReader rdr, int iImportId = 0, int iRemarks = 1, int iCompleted = 2)
        {
            var importId = rdr.GetInt64(iImportId);
            string desc;
            if (rdr.IsDBNull(iRemarks))
            {
                desc = $"Import #{importId}";
            }
            else
            {
                desc = rdr.GetString(iRemarks);
                if (string.IsNullOrWhiteSpace(desc))
                    desc = $"Import #{importId}";
                else
                    desc = desc.Trim();
            }

            var timeStamp = rdr.IsDBNull(iCompleted) ? DateTime.MinValue : rdr.GetDateTime(iCompleted);

            return new ApyDatasetItem
            {
                ImportId = importId,
                Description = desc,
                TimeStamp = timeStamp,
                FilesImported = 0,
                IsSelected = false
            };
        }
    }
}
