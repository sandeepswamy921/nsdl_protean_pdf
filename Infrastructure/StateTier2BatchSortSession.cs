using NSDL_Protean_DNF.Services;

namespace NSDL_Protean_DNF.Infrastructure
{
    /// <summary>
    /// Avoids repeating sort-index rebuild checks on every batch SQL load during a single export run.
    /// </summary>
    internal static class StateTier2BatchSortSession
    {
        private static long _preparedImportId;
        private static StateTier2SortCategory? _preparedCategory;

        internal static void PrepareForBatchExport(long importId, StateTier2SortCategory category)
        {
            if (importId <= 0)
                return;

            StateTier2GlobalSortHelper.EnsureSortIndexFresh(importId, category);
            _preparedImportId = importId;
            _preparedCategory = category;
        }

        internal static void EnsureForDatasetLoad(long importId, StateTier2SortCategory category)
        {
            if (importId <= 0)
                return;

            if (_preparedImportId == importId && _preparedCategory == category)
                return;

            StateTier2GlobalSortHelper.EnsureSortIndexFresh(importId, category);
            _preparedImportId = importId;
            _preparedCategory = category;
        }

        internal static void Reset()
        {
            _preparedImportId = 0;
            _preparedCategory = null;
        }
    }
}
