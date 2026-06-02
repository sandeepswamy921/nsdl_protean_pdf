using System;
using System.Collections.Generic;

namespace NSDL_Protean_DNF.Infrastructure
{
    /// <summary>
    /// For large Tier-1 imports, loads consecutive PRAN lists from SQL in fixed row windows
    /// (global sort / RowNo order, typically 5,000 rows per window),
    /// then serves smaller PDF batch slices (e.g. 250 PRANs) from the cached window to limit round-trips and memory.
    /// </summary>
    public sealed class Tier1PranFeedChunkLoader
    {
        private readonly int _totalRecords;
        private readonly int _feedChunkRows;
        private readonly Func<int, int, List<long>> _fetchPransForRowWindow;
        private readonly object _sync = new object();
        private readonly Dictionary<int, List<long>> _windowsByFeedBaseRow = new Dictionary<int, List<long>>();

        public Tier1PranFeedChunkLoader(
            int totalRecords,
            Func<int, int, List<long>> fetchPransForRowWindow,
            int feedChunkRows)
        {
            _totalRecords = totalRecords;
            _fetchPransForRowWindow = fetchPransForRowWindow ?? throw new ArgumentNullException(nameof(fetchPransForRowWindow));
            _feedChunkRows = Math.Max(1, feedChunkRows);
        }

        /// <summary>
        /// Returns up to <paramref name="pdfBatchSize"/> PRANs starting at global RowNo <paramref name="batchStartRow"/> (1-based).
        /// The final PDF batch can be smaller than the configured batch size.
        /// </summary>
        public List<long> GetPransForPdfBatch(int batchStartRow, int pdfBatchSize)
        {
            if (batchStartRow < 1)
                throw new ArgumentOutOfRangeException(nameof(batchStartRow));
            if (pdfBatchSize < 1)
                throw new ArgumentOutOfRangeException(nameof(pdfBatchSize));
            if (batchStartRow > _totalRecords)
                return new List<long>();

            var requestedCount = Math.Min(pdfBatchSize, _totalRecords - batchStartRow + 1);
            if (requestedCount <= 0)
                return new List<long>();

            var feedBase = ((batchStartRow - 1) / _feedChunkRows) * _feedChunkRows + 1;

            List<long> window;
            lock (_sync)
            {
                if (_windowsByFeedBaseRow.TryGetValue(feedBase, out window))
                    return SliceFromWindow(window, batchStartRow, feedBase, requestedCount, _totalRecords);
            }

            var len = Math.Min(_feedChunkRows, _totalRecords - feedBase + 1);
            if (len < 1)
                return new List<long>();

            // Fetch outside the lock so different row windows can load in parallel; same-window races may duplicate SQL briefly.
            var fetched = _fetchPransForRowWindow(feedBase, len) ?? new List<long>();

            lock (_sync)
            {
                if (!_windowsByFeedBaseRow.TryGetValue(feedBase, out window))
                {
                    _windowsByFeedBaseRow[feedBase] = fetched;
                    window = fetched;
                }

                return SliceFromWindow(window, batchStartRow, feedBase, requestedCount, _totalRecords);
            }
        }

        private static List<long> SliceFromWindow(
            List<long> window,
            int batchStartRow,
            int feedBase,
            int requestedCount,
            int totalRecords)
        {
            var offset = batchStartRow - feedBase;
            if (offset < 0 || offset >= window.Count)
                throw new InvalidOperationException(
                    $"PRAN feed window misaligned. BatchStartRow={batchStartRow}, FeedBase={feedBase}, WindowCount={window.Count}.");

            if (offset + requestedCount > window.Count)
                throw new InvalidOperationException(
                    $"PRAN batch extends past cached feed window. BatchStartRow={batchStartRow}, RequestedCount={requestedCount}, " +
                    $"FeedBase={feedBase}, WindowCount={window.Count}, TotalRecords={totalRecords}.");

            return window.GetRange(offset, requestedCount);
        }
    }
}
