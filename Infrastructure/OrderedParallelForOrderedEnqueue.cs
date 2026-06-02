using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace NSDL_Protean_DNF.Infrastructure
{
    /// <summary>
    /// Helpers for parallel SQL/DataSet builds with strict FIFO handoff to a downstream consumer (e.g. Crystal).
    /// Prefer <see cref="RunParallelOrderedFlush{TItem, TResult}"/> for pipelined exports: it avoids head-of-line
    /// blocking where an early list slot must finish before later results can enqueue.
    /// </summary>
    internal static class OrderedParallelForOrderedEnqueue
    {
        /// <summary>
        /// Runs <paramref name="build"/> in parallel (thread-pool, bounded degree), then calls
        /// <paramref name="enqueueInOrder"/> in ascending <paramref name="orderKey"/> order.
        /// Completed results wait in a small reorder buffer until all lower keys are ready.
        /// </summary>
        public static void RunParallelOrderedFlush<TItem, TResult>(
            IReadOnlyList<TItem> workItems,
            int maxParallelism,
            Func<TItem, int> orderKey,
            Func<TItem, TResult> build,
            Action<TResult> enqueueInOrder,
            CancellationToken token)
        {
            if (workItems == null) throw new ArgumentNullException(nameof(workItems));
            if (orderKey == null) throw new ArgumentNullException(nameof(orderKey));
            if (build == null) throw new ArgumentNullException(nameof(build));
            if (enqueueInOrder == null) throw new ArgumentNullException(nameof(enqueueInOrder));
            if (workItems.Count == 0)
                return;

            if (workItems.Count == 1 || maxParallelism <= 1)
            {
                token.ThrowIfCancellationRequested();
                enqueueInOrder(build(workItems[0]));
                return;
            }

            var orderedKeys = new int[workItems.Count];
            for (var i = 0; i < workItems.Count; i++)
                orderedKeys[i] = orderKey(workItems[i]);
            Array.Sort(orderedKeys);

            var options = new ParallelOptions
            {
                MaxDegreeOfParallelism = Math.Max(1, maxParallelism),
                CancellationToken = token
            };

            var buffer = new Dictionary<int, TResult>();
            var nextKeyPtr = 0;
            var gate = new object();

            Parallel.ForEach(workItems, options, item =>
            {
                token.ThrowIfCancellationRequested();
                var built = build(item);
                var key = orderKey(item);
                List<TResult> readyToEnqueue = null;
                lock (gate)
                {
                    buffer[key] = built;
                    while (nextKeyPtr < orderedKeys.Length &&
                           buffer.TryGetValue(orderedKeys[nextKeyPtr], out var ready))
                    {
                        buffer.Remove(orderedKeys[nextKeyPtr]);
                        (readyToEnqueue ??= new List<TResult>()).Add(ready);
                        nextKeyPtr++;
                    }
                }

                // Never call enqueueInOrder (may block on a full queue) while holding gate — that deadlocks producers.
                if (readyToEnqueue != null)
                {
                    foreach (var ready in readyToEnqueue)
                        enqueueInOrder(ready);
                }
            });
        }

        /// <summary>
        /// Like <see cref="Run"/>, but only schedules at most <paramref name="maxChunkSize"/> build tasks at a time.
        /// Avoids creating one <see cref="Task"/> per work item (e.g. 500+), which can retain huge completed
        /// payloads (DataSets) in memory until the ordered enqueue cursor reaches them.
        /// </summary>
        public static void RunInChunks<TItem, TResult>(
            IReadOnlyList<TItem> workItems,
            int maxParallelism,
            int maxChunkSize,
            Func<TItem, TResult> build,
            Action<TResult> enqueueInOrder,
            CancellationToken token)
        {
            if (workItems == null) throw new ArgumentNullException(nameof(workItems));
            if (maxChunkSize < 1)
                throw new ArgumentOutOfRangeException(nameof(maxChunkSize));

            if (workItems.Count == 0)
                return;

            if (workItems.Count <= maxChunkSize)
            {
                Run(workItems, maxParallelism, build, enqueueInOrder, token);
                return;
            }

            for (var offset = 0; offset < workItems.Count; offset += maxChunkSize)
            {
                token.ThrowIfCancellationRequested();
                var len = Math.Min(maxChunkSize, workItems.Count - offset);
                var slice = new List<TItem>(len);
                for (var i = 0; i < len; i++)
                    slice.Add(workItems[offset + i]);
                Run(slice, maxParallelism, build, enqueueInOrder, token);
            }
        }

        public static void Run<TItem, TResult>(
            IReadOnlyList<TItem> workItems,
            int maxParallelism,
            Func<TItem, TResult> build,
            Action<TResult> enqueueInOrder,
            CancellationToken token)
        {
            if (workItems == null) throw new ArgumentNullException(nameof(workItems));
            if (build == null) throw new ArgumentNullException(nameof(build));
            if (enqueueInOrder == null) throw new ArgumentNullException(nameof(enqueueInOrder));
            if (workItems.Count == 0) return;

            if (workItems.Count == 1 || maxParallelism <= 1)
            {
                token.ThrowIfCancellationRequested();
                enqueueInOrder(build(workItems[0]));
                return;
            }

            var cap = Math.Max(1, maxParallelism);
            var sem = new SemaphoreSlim(cap, cap);
            var buildTasks = new Task<TResult>[workItems.Count];
            try
            {
                for (var wi = 0; wi < workItems.Count; wi++)
                {
                    var item = workItems[wi];
                    buildTasks[wi] = Task.Run(
                        () =>
                        {
                            sem.Wait(token);
                            try
                            {
                                return build(item);
                            }
                            finally
                            {
                                try
                                {
                                    sem.Release();
                                }
                                catch (ObjectDisposedException)
                                {
                                    // If the caller bails out early (exception/cancel) and we dispose sem in finally,
                                    // tasks racing to release should not crash the process.
                                }
                            }
                        },
                        token);
                }

                for (var wi = 0; wi < buildTasks.Length; wi++)
                {
                    token.ThrowIfCancellationRequested();
                    // Strict order: wait for batch 0's result before we touch batch 1's, then enqueue 0, then 1, …
                    var result = buildTasks[wi].GetAwaiter().GetResult();
                    enqueueInOrder(result);
                }
            }
            finally
            {
                // Ensure all tasks have finished before disposing sem, even if we throw early.
                try
                {
                    var pending = new List<Task>();
                    for (var i = 0; i < buildTasks.Length; i++)
                    {
                        var t = buildTasks[i];
                        if (t != null)
                            pending.Add(t);
                    }
                    if (pending.Count > 0)
                        Task.WaitAll(pending.ToArray());
                }
                catch
                {
                }
                sem.Dispose();
            }
        }
    }
}
