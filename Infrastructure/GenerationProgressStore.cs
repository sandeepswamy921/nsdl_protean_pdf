using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading;

namespace NSDL_Protean_DNF.Infrastructure
{
    public sealed class GenerationControl
    {
        private readonly ManualResetEventSlim _pauseEvent = new(true);
        private readonly CancellationTokenSource _cts = new();

        public bool IsPaused => !_pauseEvent.IsSet;
        public bool IsCancellationRequested => _cts.IsCancellationRequested;
        public CancellationToken Token => _cts.Token;

        public void Pause()
        {
            _pauseEvent.Reset();
        }

        public void Resume()
        {
            _pauseEvent.Set();
        }

        public void Cancel()
        {
            _cts.Cancel();
            _pauseEvent.Set();
        }

        public void WaitIfPaused()
        {
            _pauseEvent.Wait(_cts.Token);
        }

        public void ThrowIfCanceled()
        {
            _cts.Token.ThrowIfCancellationRequested();
        }
    }

    public sealed class BatchRange
    {
        public long StartPran { get; set; }
        public long EndPran { get; set; }
    }

    public sealed class BatchPlan
    {
        public List<BatchRange> Batches { get; set; } = new();
        public int TotalRecords { get; set; }
        public List<IReadOnlyCollection<long>> BatchPranSets { get; set; } = new();
        public bool StreamRowWindowsOnly { get; set; }
    }

    public sealed class GenerationProgressState
    {
        public string PageKey { get; set; }
        public string Mode { get; set; }
        public string Status { get; set; }
        public long ImportId { get; set; }
        public long? Pran { get; set; }
        public int? BatchSize { get; set; }
        public int? FromRow { get; set; }
        public int? ToRow { get; set; }
        public int NextBatchIndex { get; set; }
        /// <summary>Eligible PRAN count for the import (used with streamed large-import batch plans).</summary>
        public int TotalEligibleRecords { get; set; }
        public bool StreamRowWindowsOnly { get; set; }
        public List<BatchRange> Batches { get; set; } = new();
        public List<long> GeneratedPrans { get; set; } = new();
        public List<string> GeneratedFiles { get; set; } = new();
        public string LastGeneratedFileName { get; set; }
        public string OutputFolder { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public sealed class GenerationProgressStore
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true
        };

        private readonly object _sync = new();
        private readonly string _filePath;

        public GenerationProgressStore()
        {
            if (!OutputFolderHelper.TryResolveWritableFolder(
                    OutputFolderHelper.LogPath,
                    "store generator progress",
                    out var logFolder))
            {
                return;
            }

            _filePath = Path.Combine(logFolder, "generator-progress.json");
        }

        public bool TryLoad(string key, out GenerationProgressState state)
        {
            state = null;
            if (string.IsNullOrWhiteSpace(_filePath))
            {
                return false;
            }

            lock (_sync)
            {
                var map = LoadAllUnsafe();
                if (map.TryGetValue(key, out var loaded))
                {
                    state = loaded;
                    return true;
                }
            }

            return false;
        }

        public void Save(string key, GenerationProgressState state)
        {
            if (string.IsNullOrWhiteSpace(_filePath) || string.IsNullOrWhiteSpace(key) || state == null)
            {
                return;
            }

            lock (_sync)
            {
                var map = LoadAllUnsafe();
                map[key] = state;
                WriteAllUnsafe(map);
            }
        }

        public void Clear(string key)
        {
            if (string.IsNullOrWhiteSpace(_filePath) || string.IsNullOrWhiteSpace(key))
            {
                return;
            }

            lock (_sync)
            {
                var map = LoadAllUnsafe();
                if (!map.Remove(key))
                {
                    return;
                }

                WriteAllUnsafe(map);
            }
        }

        private Dictionary<string, GenerationProgressState> LoadAllUnsafe()
        {
            try
            {
                if (!File.Exists(_filePath))
                {
                    return new Dictionary<string, GenerationProgressState>(StringComparer.OrdinalIgnoreCase);
                }

                var json = File.ReadAllText(_filePath);
                if (string.IsNullOrWhiteSpace(json))
                {
                    return new Dictionary<string, GenerationProgressState>(StringComparer.OrdinalIgnoreCase);
                }

                var map = JsonSerializer.Deserialize<Dictionary<string, GenerationProgressState>>(json, JsonOptions);
                if (map == null)
                    return new Dictionary<string, GenerationProgressState>(StringComparer.OrdinalIgnoreCase);

                return new Dictionary<string, GenerationProgressState>(map, StringComparer.OrdinalIgnoreCase);
            }
            catch (Exception ex)
            {
                LogHelper.LogWarning("GenerationProgressStore", $"Failed to load progress store: {ex.Message}");
                return new Dictionary<string, GenerationProgressState>(StringComparer.OrdinalIgnoreCase);
            }
        }

        private void WriteAllUnsafe(Dictionary<string, GenerationProgressState> map)
        {
            try
            {
                var json = JsonSerializer.Serialize(map, JsonOptions);
                File.WriteAllText(_filePath, json);
            }
            catch (Exception ex)
            {
                LogHelper.LogWarning("GenerationProgressStore", $"Failed to write progress store: {ex.Message}");
            }
        }
    }
}
