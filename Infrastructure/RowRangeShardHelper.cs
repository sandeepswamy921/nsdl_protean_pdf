using System;
using System.Collections.Generic;

namespace NSDL_Protean_DNF.Infrastructure
{
    public readonly struct RowRangeShard
    {
        public RowRangeShard(int fromRow, int toRow)
        {
            FromRow = fromRow;
            ToRow = toRow;
        }

        public int FromRow { get; }
        public int ToRow { get; }
        public int RowCount => Math.Max(0, ToRow - FromRow + 1);
    }

    /// <summary>
    /// Splits the global eligible row universe into disjoint windows for parallel EXE runs.
    /// </summary>
    public static class RowRangeShardHelper
    {
        public static IReadOnlyList<RowRangeShard> ComputeFixedWidthShards(int totalRows, int shardWidth)
        {
            if (totalRows <= 0)
                return Array.Empty<RowRangeShard>();

            var width = Math.Max(1, shardWidth);
            var shards = new List<RowRangeShard>();
            for (var start = 1; start <= totalRows; start += width)
            {
                var end = Math.Min(start + width - 1, totalRows);
                shards.Add(new RowRangeShard(start, end));
            }

            return shards;
        }

        public static IReadOnlyList<RowRangeShard> ComputeShardCount(int totalRows, int shardCount)
        {
            if (totalRows <= 0 || shardCount <= 0)
                return Array.Empty<RowRangeShard>();

            var count = Math.Max(1, shardCount);
            var width = (int)Math.Ceiling(totalRows / (double)count);
            return ComputeFixedWidthShards(totalRows, width);
        }
    }
}
