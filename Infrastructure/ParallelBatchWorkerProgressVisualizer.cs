using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace NSDL_Protean_DNF.Infrastructure
{
    public sealed class ParallelBatchWorkerProgressVisualizer
    {
        private static readonly Regex LoadingRegex = new Regex(
            @"Loading dataset for batch\s+(?<batch>\d+)\/(?<total>\d+)",
            RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        /// <summary>Matches batch SQL phase: legacy "loading DataSet", "Running report SQL …", or PRAN-list fetch.</summary>
        private static readonly Regex LoadingDatasetRegex = new Regex(
            @"Batch\s+(?<batch>\d+)\/(?<total>\d+):\s+(?:loading DataSet|Running report SQL|fetching PRAN list)",
            RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        /// <summary>
        /// Tier-1 non-subscriber pipelined export tags progress with STA partition + wave slice (global batch-number lanes are wrong).
        /// </summary>
        private static readonly Regex StaWavePartitionTagRegex = new Regex(
            @"\[Partition\s+(?<p>\d+)\/(?<pt>\d+)\s+Wave\s+(?<wv>\d+)\/(?<wvt>\d+)\s+Slice\s+(?<s>\d+)\/(?<st>\d+)\]",
            RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        private static readonly Regex CompletedRegex = new Regex(
            @"Batch\s+(?<batch>\d+)\/(?<total>\d+)\s+completed",
            RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        /// <summary>Matches pipelined export: "Batch 3/20: exporting PDF..."</summary>
        private static readonly Regex ExportingPdfRegex = new Regex(
            @"Batch\s+(?<batch>\d+)\/(?<total>\d+):\s+exporting\s+PDF",
            RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        private static readonly Regex BatchExportFailedRegex = new Regex(
            @"Batch\s+(?<batch>\d+)\/(?<total>\d+):\s+export\s+failed",
            RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        private static readonly Regex RangeLoadingDatasetRegex = new Regex(
            @"Range chunk\s+(?<batch>\d+)\/(?<total>\d+)\s+\(rows\s+\d+-\d+\):\s*(?:loading\s+DataSet|Running report SQL)",
            RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        private static readonly Regex RangeExportingPdfRegex = new Regex(
            @"Range chunk\s+(?<batch>\d+)\/(?<total>\d+).*exporting\s+PDF",
            RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        private static readonly Regex RangeCompletedRegex = new Regex(
            @"Range chunk\s+(?<batch>\d+)\/(?<total>\d+)\s+completed",
            RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        private readonly int _workerCount;
        private readonly Dictionary<int, int> _workerTotals = new Dictionary<int, int>();
        private readonly Dictionary<int, int> _workerCompleted = new Dictionary<int, int>();
        private readonly HashSet<int> _completedBatchNumbers = new HashSet<int>();
        private readonly List<ProgressBar> _workerBars = new List<ProgressBar>();
        private readonly List<TextBlock> _workerStatusLabels = new List<TextBlock>();
        private StackPanel _container;
        private int _totalBatches;
        private int _startBatchNumber;
        /// <summary>After the service reports the run finished, ignore further lane updates (avoids out-of-order BeginInvoke overwriting final state).</summary>
        private bool _runCompleteHandled;
        /// <summary>Wave index from last STA-tagged message; reset lane counters when the wave changes.</summary>
        private int _staWaveNumber = -1;
        /// <summary>
        /// Tier-1 non-subscriber pipelined batch uses <c>[Pipelined]</c> and runs SQL for arbitrary batch numbers on a pool;
        /// contiguous batch-range lanes would put batches 1–70 all on worker 1. Use round-robin lanes instead.
        /// </summary>
        private bool _useModuloBatchLanes;

        public ParallelBatchWorkerProgressVisualizer(int workerCount = 6)
        {
            _workerCount = Math.Max(1, workerCount);
        }

        /// <summary>
        /// When total batch count is not known up front, call this before <see cref="HandleProgressMessage"/>
        /// on each progress tick; the first message that contains a recognized "batch N/M" pattern initializes lanes.
        /// </summary>
        public void TryLazyInitialize(TextBlock anchorLabel, int startIndex, string message)
        {
            if (anchorLabel == null || string.IsNullOrWhiteSpace(message) || _totalBatches > 0)
                return;

            if (!TryExtractGlobalBatchTotal(message, out var total) || total <= 0)
                return;

            var moduloLanes =
                message.IndexOf("[Pipelined]", StringComparison.OrdinalIgnoreCase) >= 0;
            Initialize(anchorLabel, total, startIndex, moduloLanes);
        }

        private static bool TryExtractGlobalBatchTotal(string message, out int total)
        {
            total = 0;
            foreach (var regex in new[] { LoadingDatasetRegex, LoadingRegex, ExportingPdfRegex, CompletedRegex })
            {
                var match = regex.Match(message);
                if (match.Success &&
                    int.TryParse(match.Groups["total"].Value, out total) &&
                    total > 0)
                    return true;
            }

            return false;
        }

        public void Initialize(TextBlock anchorLabel, int totalBatches, int startIndex, bool moduloBatchLanes = false)
        {
            EnsureUi(anchorLabel);
            if (_container == null)
                return;

            _totalBatches = Math.Max(0, totalBatches);
            _startBatchNumber = Math.Max(1, startIndex + 1);
            _runCompleteHandled = false;
            _useModuloBatchLanes = moduloBatchLanes;

            _completedBatchNumbers.Clear();
            _workerTotals.Clear();
            _workerCompleted.Clear();
            _staWaveNumber = -1;

            for (var worker = 1; worker <= _workerCount; worker++)
            {
                var assigned = 0;
                for (var batchNumber = _startBatchNumber; batchNumber <= _totalBatches; batchNumber++)
                {
                    if (ResolveWorkerForBatch(batchNumber) == worker)
                        assigned++;
                }

                _workerTotals[worker] = assigned;
                _workerCompleted[worker] = 0;
                SetWorkerState(worker, 0, assigned == 0 ? "Idle (0 batches assigned)" : $"Between lane batches (0/{assigned} done)");
            }

            _container.Visibility = Visibility.Visible;
        }

        /// <summary>
        /// Tier-2 batch export emits a calibration line (<see cref="Tier2LaneProgressSignals"/>) with per-lane totals
        /// for batches that will actually execute (excluding skipped/on-disk batches). Applies it so denominators stay correct.
        /// </summary>
        public bool TryApplyTier2LaneTotalsMessage(string message)
        {
            if (!Tier2LaneProgressSignals.TryParseLaneTotalsMessage(message, out _, out var parsedTotals) ||
                _workerBars.Count == 0 ||
                _workerCount <= 0)
                return false;

            _completedBatchNumbers.Clear();
            _staWaveNumber = -1;

            for (var w = 1; w <= _workerCount; w++)
            {
                var laneTotal =
                    parsedTotals != null && w - 1 < parsedTotals.Length
                        ? Math.Max(0, parsedTotals[w - 1])
                        : 0;
                _workerTotals[w] = laneTotal;
                _workerCompleted[w] = 0;

                SetWorkerState(
                    w,
                    0,
                    laneTotal == 0
                        ? "Idle (0 batches assigned)"
                        : $"Between lane batches (0/{laneTotal} in this lane)");
            }

            return true;
        }

        public void HandleProgressMessage(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
                return;

            if (TryHandleRunCompleteMessage(message))
                return;

            if (_runCompleteHandled)
                return;

            MigrateToModuloLanesIfPipelined(message);

            if (TryHandleStaWavePartitionMessage(message))
                return;

            if (TryParseBatch(message, LoadingRegex, out var loadingBatch) ||
                TryParseBatch(message, LoadingDatasetRegex, out loadingBatch) ||
                TryParseBatch(message, RangeLoadingDatasetRegex, out loadingBatch))
            {
                if (!IsTrackedBatch(loadingBatch))
                    return;

                if (_completedBatchNumbers.Contains(loadingBatch))
                    return;

                var worker = ResolveWorkerForBatch(loadingBatch);
                var completed = GetWorkerCompleted(worker);
                var total = GetWorkerTotal(worker);
                var unitLabel = IsRangeChunkMessage(message) ? "chunk" : "batch";
                SetWorkerState(worker, completed, total == 0
                    ? "Idle (0 batches assigned)"
                    : $"SQL load {unitLabel} {loadingBatch}/{_totalBatches} ({completed}/{total} in this lane)");
                return;
            }

            if (TryParseBatch(message, ExportingPdfRegex, out var exportingBatch) ||
                TryParseBatch(message, RangeExportingPdfRegex, out exportingBatch))
            {
                if (!IsTrackedBatch(exportingBatch))
                    return;

                if (_completedBatchNumbers.Contains(exportingBatch))
                    return;

                var worker = ResolveWorkerForBatch(exportingBatch);
                var completed = GetWorkerCompleted(worker);
                var total = GetWorkerTotal(worker);
                var unitLabel = IsRangeChunkMessage(message) ? "chunk" : "batch";
                SetWorkerState(worker, completed, total == 0
                    ? "Idle (0 batches assigned)"
                    : $"Crystal PDF {unitLabel} {exportingBatch}/{_totalBatches} ({completed}/{total} in this lane)");
                return;
            }

            if (!TryParseBatch(message, CompletedRegex, out var completedBatch) &&
                !TryParseBatch(message, RangeCompletedRegex, out completedBatch))
                return;

            if (!IsTrackedBatch(completedBatch) || !_completedBatchNumbers.Add(completedBatch))
                return;

            var completedWorker = ResolveWorkerForBatch(completedBatch);
            var workerTotal = GetWorkerTotal(completedWorker);
            var done = Math.Min(workerTotal, GetWorkerCompleted(completedWorker) + 1);
            _workerCompleted[completedWorker] = done;

            var status = workerTotal == 0
                ? "Idle (0 batches assigned)"
                : done >= workerTotal
                    ? $"Completed ({done}/{workerTotal})"
                    : $"Between lane batches ({done}/{workerTotal} done — other batches may still run)";
            SetWorkerState(completedWorker, done, status);
        }

        public void Reset()
        {
            _runCompleteHandled = false;
            _completedBatchNumbers.Clear();
            _workerTotals.Clear();
            _workerCompleted.Clear();
            _totalBatches = 0;
            _startBatchNumber = 1;
            _staWaveNumber = -1;
            _useModuloBatchLanes = false;

            if (_container != null)
                _container.Visibility = Visibility.Collapsed;
        }

        private void EnsureUi(TextBlock anchorLabel)
        {
            if (_container != null || anchorLabel == null)
                return;

            var parent = anchorLabel.Parent as Panel;
            if (parent == null)
                return;

            var baseForeground = anchorLabel.Foreground ?? Brushes.DimGray;
            var mutedBrush = new SolidColorBrush(Color.FromRgb(96, 106, 122));

            _container = new StackPanel
            {
                Margin = new Thickness(0, 8, 0, 0),
                Visibility = Visibility.Collapsed
            };

            _container.Children.Add(new TextBlock
            {
                Text = $"Parallel Workers ({_workerCount})",
                FontWeight = FontWeights.SemiBold,
                FontSize = 12,
                Foreground = baseForeground,
                Margin = new Thickness(0, 0, 0, 6)
            });

            for (var worker = 1; worker <= _workerCount; worker++)
            {
                var row = new StackPanel { Margin = new Thickness(0, 0, 0, 6) };
                row.Children.Add(new TextBlock
                {
                    Text = $"Worker {worker}",
                    FontSize = 11,
                    Foreground = baseForeground
                });

                var bar = new ProgressBar
                {
                    Height = 8,
                    Minimum = 0,
                    Maximum = 100,
                    Margin = new Thickness(0, 2, 0, 2),
                    Value = 0
                };
                row.Children.Add(bar);
                _workerBars.Add(bar);

                var status = new TextBlock
                {
                    Text = "Idle",
                    FontSize = 10,
                    Foreground = mutedBrush
                };
                row.Children.Add(status);
                _workerStatusLabels.Add(status);

                _container.Children.Add(row);
            }

            parent.Children.Add(_container);
        }

        /// <summary>
        /// Handles Tier-1 non-subscriber STA wave tags. When present, overrides global batch-number lane assignment
        /// so each UI worker row reflects the real STA partition and the PDF batches in the current PRAN wave slice.
        /// </summary>
        private bool TryHandleStaWavePartitionMessage(string message)
        {
            var tagMatch = StaWavePartitionTagRegex.Match(message);
            if (!tagMatch.Success)
                return false;

            if (!int.TryParse(tagMatch.Groups["p"].Value, out var p) ||
                !int.TryParse(tagMatch.Groups["pt"].Value, out var pt) ||
                !int.TryParse(tagMatch.Groups["wv"].Value, out var wv) ||
                !int.TryParse(tagMatch.Groups["wvt"].Value, out var wvt) ||
                !int.TryParse(tagMatch.Groups["s"].Value, out var slice) ||
                !int.TryParse(tagMatch.Groups["st"].Value, out var sliceTotal))
                return true;

            if (p < 1 || p > _workerCount)
                return true;

            if (wv != _staWaveNumber)
            {
                _staWaveNumber = wv;
                for (var w = 1; w <= _workerCount; w++)
                {
                    _workerTotals[w] = 0;
                    _workerCompleted[w] = 0;
                }
            }

            _workerTotals[p] = Math.Max(GetWorkerTotal(p), sliceTotal);

            var batchesKnown = _totalBatches > 0;
            var unitLabel = IsRangeChunkMessage(message) ? "chunk" : "batch";
            var batchDenom = Math.Max(1, _totalBatches);

            int sqlBatchNo;
            if (TryParseBatch(message, LoadingRegex, out sqlBatchNo) ||
                TryParseBatch(message, LoadingDatasetRegex, out sqlBatchNo) ||
                TryParseBatch(message, RangeLoadingDatasetRegex, out sqlBatchNo))
            {
                if (batchesKnown && !IsTrackedBatch(sqlBatchNo))
                    return true;
                if (_completedBatchNumbers.Contains(sqlBatchNo))
                    return true;

                var sqlLaneDone = GetWorkerCompleted(p);
                var sqlLaneTotal = GetWorkerTotal(p);
                var sqlLineStatus = sqlLaneTotal == 0
                    ? $"SQL {unitLabel} {sqlBatchNo}/{batchDenom} (wave {wv}/{wvt}, STA {p}/{pt})"
                    : $"SQL load {unitLabel} {sqlBatchNo}/{batchDenom} — wave {wv}/{wvt} STA {p}/{pt} ({sqlLaneDone}/{sqlLaneTotal} in this wave slice)";
                SetWorkerState(p, sqlLaneDone, sqlLineStatus);
                return true;
            }

            int pdfBatchNo;
            if (TryParseBatch(message, ExportingPdfRegex, out pdfBatchNo) ||
                TryParseBatch(message, RangeExportingPdfRegex, out pdfBatchNo))
            {
                if (batchesKnown && !IsTrackedBatch(pdfBatchNo))
                    return true;
                if (_completedBatchNumbers.Contains(pdfBatchNo))
                    return true;

                var pdfLaneDone = GetWorkerCompleted(p);
                var pdfLaneTotal = GetWorkerTotal(p);
                var pdfLineStatus = pdfLaneTotal == 0
                    ? $"Crystal PDF {unitLabel} {pdfBatchNo}/{batchDenom} (wave {wv}/{wvt}, STA {p}/{pt})"
                    : $"Crystal PDF {unitLabel} {pdfBatchNo}/{batchDenom} — wave {wv}/{wvt} STA {p}/{pt} ({pdfLaneDone}/{pdfLaneTotal} in this wave slice)";
                SetWorkerState(p, pdfLaneDone, pdfLineStatus);
                return true;
            }

            if (TryParseBatch(message, BatchExportFailedRegex, out var failedBatch))
            {
                var failLaneDone = GetWorkerCompleted(p);
                SetWorkerState(
                    p,
                    failLaneDone,
                    $"Export failed {unitLabel} {failedBatch}/{batchDenom} (wave {wv}/{wvt} STA {p}/{pt}, slice {slice}/{sliceTotal})");
                return true;
            }

            int completedBatchNo;
            if (!TryParseBatch(message, CompletedRegex, out completedBatchNo) &&
                !TryParseBatch(message, RangeCompletedRegex, out completedBatchNo))
                return true;

            if (batchesKnown && !IsTrackedBatch(completedBatchNo))
                return true;
            if (!_completedBatchNumbers.Add(completedBatchNo))
                return true;

            _workerCompleted[p] = Math.Max(GetWorkerCompleted(p), slice);
            var sliceWorkerTotal = GetWorkerTotal(p);
            var sliceLaneDone = GetWorkerCompleted(p);
            var sliceLineStatus = sliceWorkerTotal == 0
                ? $"Completed ({unitLabel} {completedBatchNo}/{batchDenom}, wave {wv}/{wvt})"
                : sliceLaneDone >= sliceWorkerTotal
                    ? $"Wave slice done ({sliceLaneDone}/{sliceWorkerTotal}) — batch {completedBatchNo}/{batchDenom}"
                    : $"Between wave-slice batches ({sliceLaneDone}/{sliceWorkerTotal} in wave {wv}/{wvt})";
            SetWorkerState(p, sliceLaneDone, sliceLineStatus);
            return true;
        }

        /// <summary>
        /// Maps global batch number to a UI worker row. Pipelined Tier-1 non-subscriber uses round-robin so parallel
        /// SQL/PDF work is spread across rows; legacy paths use contiguous batch ranges.
        /// </summary>
        private int ResolveWorkerForBatch(int batchNumber)
        {
            if (batchNumber <= 0)
                return 1;

            if (_useModuloBatchLanes && _workerCount > 0)
                return ((batchNumber - 1) % _workerCount) + 1;

            return ResolveWorkerContiguousRanges(batchNumber);
        }

        private int ResolveWorkerContiguousRanges(int batchNumber)
        {
            if (batchNumber <= 0)
                return 1;

            if (_totalBatches > 0 && _workerCount > 0)
            {
                if (_totalBatches <= _workerCount)
                    return batchNumber <= _totalBatches ? batchNumber : _workerCount;

                for (var w = 1; w <= _workerCount; w++)
                {
                    var lo = (w - 1) * _totalBatches / _workerCount + 1;
                    var hi = w * _totalBatches / _workerCount;
                    if (w == _workerCount)
                        hi = _totalBatches;
                    if (batchNumber >= lo && batchNumber <= hi)
                        return w;
                }
            }

            return ((batchNumber - 1) % _workerCount) + 1;
        }

        /// <summary>
        /// Resume UI may call <see cref="Initialize"/> before any progress line; first <c>[Pipelined]</c> message then
        /// switches lane math from contiguous ranges to round-robin so worker rows match the real pool.
        /// </summary>
        private void MigrateToModuloLanesIfPipelined(string message)
        {
            if (_useModuloBatchLanes || _totalBatches <= 0 || _workerCount <= 0)
                return;
            if (message.IndexOf("[Pipelined]", StringComparison.OrdinalIgnoreCase) < 0)
                return;

            _useModuloBatchLanes = true;
            for (var w = 1; w <= _workerCount; w++)
            {
                _workerTotals[w] = 0;
                _workerCompleted[w] = 0;
            }

            for (var b = _startBatchNumber; b <= _totalBatches; b++)
            {
                var w = ((b - 1) % _workerCount) + 1;
                _workerTotals[w]++;
            }

            foreach (var b in _completedBatchNumbers)
            {
                if (b < _startBatchNumber || b > _totalBatches)
                    continue;
                var w = ((b - 1) % _workerCount) + 1;
                _workerCompleted[w]++;
            }

            for (var w = 1; w <= _workerCount; w++)
            {
                var done = GetWorkerCompleted(w);
                var tot = GetWorkerTotal(w);
                var status = tot == 0
                    ? "Idle (0 batches assigned)"
                    : done >= tot
                        ? $"Completed ({done}/{tot})"
                        : $"Between lane batches ({done}/{tot} done)";
                SetWorkerState(w, done, status);
            }
        }

        private bool IsTrackedBatch(int batchNumber)
        {
            if (_totalBatches <= 0)
                return false;

            return batchNumber >= _startBatchNumber && batchNumber <= _totalBatches;
        }

        private static bool TryParseBatch(string message, Regex regex, out int batchNumber)
        {
            batchNumber = 0;
            var match = regex.Match(message);
            if (!match.Success)
                return false;

            return int.TryParse(match.Groups["batch"].Value, out batchNumber) && batchNumber > 0;
        }

        private int GetWorkerTotal(int worker)
        {
            return _workerTotals.TryGetValue(worker, out var total) ? total : 0;
        }

        private int GetWorkerCompleted(int worker)
        {
            return _workerCompleted.TryGetValue(worker, out var completed) ? completed : 0;
        }

        private void SetWorkerState(int worker, int completed, string status)
        {
            var index = worker - 1;
            if (index < 0 || index >= _workerBars.Count || index >= _workerStatusLabels.Count)
                return;

            var total = Math.Max(0, GetWorkerTotal(worker));
            var percent = total == 0
                ? 0
                : Math.Max(0, Math.Min(100, (int)Math.Round((completed * 100.0) / total)));
            if (total > 0 && completed >= total)
                percent = 100;

            _workerBars[index].Value = percent;
            _workerStatusLabels[index].Text = status;
        }

        private static bool IsRangeChunkMessage(string message)
        {
            return message != null &&
                message.IndexOf("Range chunk", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private bool TryHandleRunCompleteMessage(string message)
        {
            if (_runCompleteHandled || _totalBatches <= 0)
                return false;

            if (message.IndexOf("All remaining batches completed", StringComparison.OrdinalIgnoreCase) < 0 &&
                message.IndexOf("All remaining batches are already exported", StringComparison.OrdinalIgnoreCase) < 0 &&
                message.IndexOf("All row-range chunks completed", StringComparison.OrdinalIgnoreCase) < 0 &&
                message.IndexOf("All row-range chunks are already exported", StringComparison.OrdinalIgnoreCase) < 0)
                return false;

            for (var b = _startBatchNumber; b <= _totalBatches; b++)
                _completedBatchNumbers.Add(b);

            for (var w = 1; w <= _workerCount; w++)
            {
                var laneTotal = GetWorkerTotal(w);
                if (laneTotal <= 0)
                    continue;
                _workerCompleted[w] = laneTotal;
                SetWorkerState(w, laneTotal, $"Completed ({laneTotal}/{laneTotal})");
            }

            _runCompleteHandled = true;
            return true;
        }
    }
}

