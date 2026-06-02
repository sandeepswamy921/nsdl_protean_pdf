using System;

using System.Collections.Concurrent;

using System.Collections.Generic;

using System.Linq;

using System.Runtime;

using System.Threading;

using System.Threading.Tasks;



namespace NSDL_Protean_DNF.Infrastructure

{

    /// <summary>

    /// Tier-2 batch PDF export: parallel SQL/DataSet builds with ordered handoff to Crystal PDF exporters.

    /// Respects the UI worker count (no silent SQL over-parallelism) and prioritizes the first batch so

    /// Crystal export starts quickly instead of waiting behind a full parallel SQL pile-up.

    /// </summary>

    internal static class StateTier2BatchExportPipeline

    {

        internal static int DefaultMaxCrystalPdfExporters =>

            Math.Min(12, Tier2CrystalExportHelper.AbsoluteMaxCrystalPdfExporters);



        internal static int AbsoluteMaxCrystalPdfExporters =>

            Tier2CrystalExportHelper.AbsoluteMaxCrystalPdfExporters;



        internal const int ReadyDatasetQueueCapacity = 2;

        internal const int SmallBatchThreshold = 100;

        internal const int MediumBatchThreshold = 250;

        internal const int LargeBatchThreshold = 500;

        internal const int SmallBatchParallelWorkerCap = 3;

        internal const int MediumBatchParallelWorkerCap = 4;

        internal const int LargeBatchParallelWorkerCap = 5;

        internal const int MaxPreparedDatasetQueueSlots = 4;

        internal const int MaxReorderBufferSlots = 3;



        internal sealed class PreparedBatch

        {

            public int Index { get; set; }

            public int BatchNumber { get; set; }

            public IReadOnlyCollection<long> SelectedPrans { get; set; }

            public global::System.Data.DataSet DataSet { get; set; }

        }



        internal static int ResolveEffectiveBatchWorkerCount(int requestedWorkerCount, int batchSize, int pendingBatchCount)

        {

            var effective = Math.Max(1, Math.Min(requestedWorkerCount, Math.Max(1, pendingBatchCount)));

            var cpuCap = Math.Max(8, Environment.ProcessorCount + 2);

            effective = Math.Min(effective, cpuCap);



            if (batchSize >= LargeBatchThreshold)

                effective = Math.Min(effective, LargeBatchParallelWorkerCap);

            else if (batchSize >= MediumBatchThreshold)

                effective = Math.Min(effective, MediumBatchParallelWorkerCap);

            else if (batchSize > 0 && batchSize <= SmallBatchThreshold)

                effective = Math.Min(effective, SmallBatchParallelWorkerCap);



            return Math.Max(1, effective);

        }



        internal static void ResolvePipelineParallelism(

            int requestedWorkerCount,

            int effectiveBatchSize,

            int totalToProcess,

            int maxCrystalPdfExporters,

            out int effectiveSqlWorkers,

            out int crystalExportWorkers,

            out int queueCapacity)

        {

            var requested = Math.Max(1, requestedWorkerCount);



            // Never silently raise SQL above what the operator chose — extra parallel T2 SP calls overwhelm SQL Server.

            effectiveSqlWorkers = ResolveEffectiveBatchWorkerCount(

                requested,

                effectiveBatchSize,

                totalToProcess);



            var exporterCapLimit = maxCrystalPdfExporters > 0

                ? Math.Max(1, Math.Min(AbsoluteMaxCrystalPdfExporters, maxCrystalPdfExporters))

                : DefaultMaxCrystalPdfExporters;



            crystalExportWorkers = Math.Max(1, Math.Min(totalToProcess, exporterCapLimit));



            if (effectiveBatchSize >= LargeBatchThreshold)

                effectiveSqlWorkers = Math.Min(effectiveSqlWorkers, Math.Max(1, crystalExportWorkers));



            var maxInFlightPrepared = Math.Max(

                ReadyDatasetQueueCapacity,

                crystalExportWorkers + 1);

            queueCapacity = Math.Min(MaxPreparedDatasetQueueSlots, maxInFlightPrepared);

        }



        internal static void Run(

            IReadOnlyList<(int Index, BatchRange Batch, IReadOnlyCollection<long> Prans)> workItems,

            int requestedWorkerCount,

            int effectiveBatchSize,

            int totalBatches,

            int startIndex,

            int maxCrystalPdfExporters,

            GenerationControl control,

            Action<int, string> progress,

            Action<int> onBatchCompleted,

            Action<string> logInfo,

            Func<(int Index, BatchRange Batch, IReadOnlyCollection<long> Prans), PreparedBatch> buildPrepared,

            Action<PreparedBatch, Action<int, int>> exportPrepared,

            IReadOnlyCollection<int> preCompletedBatchIndexes = null)

        {

            if (workItems == null) throw new ArgumentNullException(nameof(workItems));

            if (buildPrepared == null) throw new ArgumentNullException(nameof(buildPrepared));

            if (exportPrepared == null) throw new ArgumentNullException(nameof(exportPrepared));



            var totalToProcess = workItems.Count;

            if (totalToProcess == 0)

                return;



            ResolvePipelineParallelism(

                requestedWorkerCount,

                effectiveBatchSize,

                totalToProcess,

                maxCrystalPdfExporters,

                out var effectiveSqlWorkers,

                out var crystalExportWorkers,

                out var queueCapacity);



            logInfo?.Invoke(

                $"Tier-2 batch pipeline: requestedWorkers={requestedWorkerCount}, SQLWorkers={effectiveSqlWorkers}, " +

                $"CrystalExporters={crystalExportWorkers}, QueueCapacity={queueCapacity}.");



            var completedCount = 0;

            var completedIndexes = new HashSet<int>();

            if (preCompletedBatchIndexes != null)

            {

                foreach (var idx in preCompletedBatchIndexes)

                    completedIndexes.Add(idx);

            }



            var contiguousNextIndex = startIndex;

            while (completedIndexes.Contains(contiguousNextIndex))

                contiguousNextIndex++;



            onBatchCompleted?.Invoke(contiguousNextIndex);

            var completionSync = new object();



            void MarkBatchCompleted(int completedBatchIndex, int completedBatchNumber)

            {

                var completedNow = Interlocked.Increment(ref completedCount);

                int nextResumeIndex;

                lock (completionSync)

                {

                    completedIndexes.Add(completedBatchIndex);

                    while (completedIndexes.Contains(contiguousNextIndex))

                        contiguousNextIndex++;

                    nextResumeIndex = contiguousNextIndex;

                }



                onBatchCompleted?.Invoke(nextResumeIndex);

                var percent = 5 + ((completedNow * 95) / Math.Max(1, totalToProcess));

                progress?.Invoke(

                    Math.Min(100, percent),

                    $"Batch {completedBatchNumber}/{totalBatches} completed ({completedNow}/{totalToProcess})");

            }



            void EnqueuePreparedBatch(PreparedBatch prepared, BlockingCollection<PreparedBatch> queue, CancellationToken token)

            {

                try

                {

                    queue.Add(prepared, token);

                }

                catch

                {

                    Tier2BatchExportMemoryHelper.DisposePreparedDataSet(prepared.DataSet);

                    throw;

                }

            }



            GCLatencyMode previousGcLatency;

            Tier2BatchExportMemoryHelper.EnterSustainedLowLatencyScope(out previousGcLatency);



            try

            {

                TryRaiseThreadPoolMinimum(effectiveSqlWorkers, crystalExportWorkers, logInfo);

            }

            catch

            {

            }



            using var readyQueue = new BlockingCollection<PreparedBatch>(queueCapacity);

            using var pipelineCts = CancellationTokenSource.CreateLinkedTokenSource(control?.Token ?? CancellationToken.None);

            var pipelineToken = pipelineCts.Token;

            Exception producerFailure = null;



            void RunProducer()

            {

                try

                {

                    var orderedWork = workItems.OrderBy(w => w.Index).ToList();

                    var parallelWork = orderedWork;



                    if (orderedWork.Count > 1 && effectiveSqlWorkers > 1)

                    {

                        var head = orderedWork[0];

                        var headBatchNumber = head.Index + 1;

                        logInfo?.Invoke(

                            $"Tier-2 pipeline: priority SQL for batch {headBatchNumber} before parallel load of remaining {orderedWork.Count - 1} batch(es).");

                        progress?.Invoke(

                            9,

                            $"Loading dataset for batch {headBatchNumber}/{totalBatches} (priority first batch)...");

                        var headPrepared = buildPrepared(head);

                        EnqueuePreparedBatch(headPrepared, readyQueue, pipelineToken);

                        parallelWork = orderedWork.Skip(1).ToList();

                    }



                    if (parallelWork.Count == 0)

                        return;



                    if (parallelWork.Count <= 1 || effectiveSqlWorkers <= 1)

                    {

                        foreach (var item in parallelWork)

                        {

                            var prepared = buildPrepared(item);

                            EnqueuePreparedBatch(prepared, readyQueue, pipelineToken);

                        }

                    }

                    else

                    {

                        var chunkSize = Math.Max(

                            effectiveSqlWorkers,

                            Math.Min(MaxReorderBufferSlots, effectiveSqlWorkers + 1));

                        logInfo?.Invoke(

                            "Tier-2 pipelined producer: parallel SQL with ordered flush. " +

                            $"SQL parallelism={effectiveSqlWorkers}, chunkSize={chunkSize}, pending={parallelWork.Count}.");



                        for (var offset = 0; offset < parallelWork.Count; offset += chunkSize)

                        {

                            pipelineToken.ThrowIfCancellationRequested();

                            var len = Math.Min(chunkSize, parallelWork.Count - offset);

                            var slice = new List<(int Index, BatchRange Batch, IReadOnlyCollection<long> Prans)>(len);

                            for (var i = 0; i < len; i++)

                                slice.Add(parallelWork[offset + i]);



                            OrderedParallelForOrderedEnqueue.RunParallelOrderedFlush(

                                slice,

                                effectiveSqlWorkers,

                                item => item.Index,

                                buildPrepared,

                                p => EnqueuePreparedBatch(p, readyQueue, pipelineToken),

                                pipelineToken);

                        }

                    }

                }

                catch (AggregateException ex)

                {

                    var flattened = ex.Flatten();

                    producerFailure = flattened.InnerExceptions

                        .FirstOrDefault(inner => !(inner is OperationCanceledException))

                        ?? new OperationCanceledException(pipelineToken);

                }

                catch (Exception ex)

                {

                    producerFailure = ex;

                }

                finally

                {

                    readyQueue.CompleteAdding();

                }

            }



            if (effectiveSqlWorkers > 1 && crystalExportWorkers > 1)

            {

                progress?.Invoke(

                    8,

                    $"Starting {effectiveSqlWorkers} SQL workers and {crystalExportWorkers} Crystal exporters (first batch prioritized)...");

            }

            else if (effectiveSqlWorkers > 1)

            {

                progress?.Invoke(

                    8,

                    $"Starting {effectiveSqlWorkers} SQL workers with {crystalExportWorkers} Crystal exporter...");

            }

            else

            {

                progress?.Invoke(8, "Starting single SQL worker...");

            }



            var producerTask = Task.Run((Action)RunProducer, pipelineToken);



            try

            {

                var exporterFailures = new ConcurrentQueue<Exception>();

                var exportThreads = new List<Thread>(crystalExportWorkers);

                for (var w = 0; w < crystalExportWorkers; w++)

                {

                    var workerIndex = w + 1;

                    var t = new Thread(() =>

                    {

                        try

                        {

                            var lastHeartbeatUtc = DateTime.UtcNow;

                            while (true)

                            {

                                control?.WaitIfPaused();

                                control?.ThrowIfCanceled();



                                if (readyQueue.TryTake(out var prepared, 1000, pipelineToken))

                                {

                                    logInfo?.Invoke($"Tier-2 Crystal exporter #{workerIndex}: exporting batch {prepared.BatchNumber}...");

                                    try

                                    {

                                        exportPrepared(prepared, MarkBatchCompleted);

                                    }

                                    finally

                                    {

                                        Tier2BatchExportMemoryHelper.DisposePreparedDataSet(prepared.DataSet);

                                        prepared.DataSet = null;

                                        Tier2BatchExportMemoryHelper.TryReleaseAfterBatchExport();

                                    }



                                    lastHeartbeatUtc = DateTime.UtcNow;

                                    continue;

                                }



                                if (readyQueue.IsCompleted)

                                    break;



                                if ((DateTime.UtcNow - lastHeartbeatUtc).TotalSeconds >= 20)

                                {

                                    var done = Volatile.Read(ref completedCount);

                                    var heartbeatPercent = Math.Min(95, 6 + ((done * 89) / Math.Max(1, totalToProcess)));

                                    progress?.Invoke(

                                        heartbeatPercent,

                                        $"Waiting for SQL / export... completed {done}/{totalToProcess} batch(es).");

                                    lastHeartbeatUtc = DateTime.UtcNow;

                                }

                            }

                        }

                        catch (Exception ex)

                        {

                            exporterFailures.Enqueue(ex);

                        }

                    })

                    {

                        Name = $"Tier2CrystalExporterSTA#{workerIndex}",

                        IsBackground = false

                    };

                    t.SetApartmentState(ApartmentState.STA);

                    exportThreads.Add(t);

                    t.Start();

                }



                producerTask.GetAwaiter().GetResult();

                foreach (var t in exportThreads)

                    t.Join();



                if (!exporterFailures.IsEmpty)

                    throw new AggregateException(exporterFailures);

                if (producerFailure != null)

                    throw producerFailure;

            }

            catch

            {

                pipelineCts.Cancel();

                throw;

            }

            finally

            {

                while (readyQueue.TryTake(out var leftover))

                    Tier2BatchExportMemoryHelper.DisposePreparedDataSet(leftover.DataSet);



                Tier2BatchExportMemoryHelper.RestoreGcLatencyMode(previousGcLatency);

            }



            progress?.Invoke(100, $"All remaining batches completed ({totalToProcess}/{totalToProcess}).");

            logInfo?.Invoke(

                $"Tier-2 batch pipeline finished. Processed={totalToProcess}, SQLWorkers={effectiveSqlWorkers}, " +

                $"CrystalExporters={crystalExportWorkers}.");

        }



        private static void TryRaiseThreadPoolMinimum(int effectiveSqlWorkers, int crystalExportWorkers, Action<string> logInfo)

        {

            ThreadPool.GetMinThreads(out var currentMinWorkerThreads, out var currentMinIoThreads);

            var targetMinWorkerThreads = Math.Max(

                currentMinWorkerThreads,

                effectiveSqlWorkers + crystalExportWorkers + 8);

            if (targetMinWorkerThreads > currentMinWorkerThreads &&

                ThreadPool.SetMinThreads(targetMinWorkerThreads, currentMinIoThreads))

            {

                logInfo?.Invoke(

                    $"Tier-2 batch pipeline: raised ThreadPool minimum worker threads " +

                    $"{currentMinWorkerThreads} -> {targetMinWorkerThreads}.");

            }

        }

    }

}


