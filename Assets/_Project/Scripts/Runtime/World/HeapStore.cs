using System;
using System.Collections.Generic;

namespace GoldTon.World
{
    /// <summary>One dump heap on the ground: position plus the exact gold of every portion it stores.</summary>
    public sealed class HeapEntry
    {
        public float X { get; set; }

        public float Y { get; set; }

        public float Z { get; set; }

        public List<int> PortionGoldDg { get; } = new List<int>();

        public long TotalGoldDg
        {
            get
            {
                long total = 0L;
                for (int i = 0; i < PortionGoldDg.Count; i++)
                {
                    total += PortionGoldDg[i];
                }

                return total;
            }
        }
    }

    /// <summary>
    /// Data of up to 3 loose heaps (GDD 6.3): a shovel dump on the ground creates a heap, a fourth dump
    /// merges into the nearest heap. A pan or shovel can take portions back out of a heap.
    /// </summary>
    public sealed class HeapStore
    {
        private readonly List<HeapEntry> _heaps = new List<HeapEntry>();

        public HeapStore(int maxHeaps, float mergeRadiusMeters)
        {
            if (maxHeaps <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxHeaps));
            }

            MaxHeaps = maxHeaps;
            MergeRadiusMeters = Math.Max(0f, mergeRadiusMeters);
        }

        public int MaxHeaps { get; }

        public float MergeRadiusMeters { get; }

        public IReadOnlyList<HeapEntry> Heaps => _heaps;

        public int Count => _heaps.Count;

        /// <summary>
        /// Dumps gold portions at a world position. Returns the heap index the portions went into and
        /// whether they were merged into an existing heap (true when the third heap is already taken).
        /// </summary>
        public int AddDump(float x, float y, float z, long goldDg, int portions, out bool merged)
        {
            merged = false;
            if (goldDg <= 0L || portions <= 0)
            {
                return -1;
            }

            HeapEntry target = null;
            int targetIndex = -1;
            if (_heaps.Count >= MaxHeaps)
            {
                targetIndex = FindNearestIndex(x, z, out _);
                target = _heaps[targetIndex];
                merged = true;
            }
            else
            {
                target = new HeapEntry { X = x, Y = y, Z = z };
                _heaps.Add(target);
                targetIndex = _heaps.Count - 1;
            }

            // Split the dumped gold evenly into the requested number of portions; the remainder goes to the first.
            long basePortion = goldDg / portions;
            long remainder = goldDg - (basePortion * portions);
            for (int i = 0; i < portions; i++)
            {
                long value = basePortion + (i == 0 ? remainder : 0L);
                if (value > 0L)
                {
                    target.PortionGoldDg.Add((int)Math.Min(int.MaxValue, value));
                }
            }

            return targetIndex;
        }

        public bool TryTakePortion(int heapIndex, out long goldDg)
        {
            goldDg = 0L;
            if (heapIndex < 0 || heapIndex >= _heaps.Count || _heaps[heapIndex].PortionGoldDg.Count == 0)
            {
                return false;
            }

            HeapEntry heap = _heaps[heapIndex];
            int last = heap.PortionGoldDg.Count - 1;
            goldDg = heap.PortionGoldDg[last];
            heap.PortionGoldDg.RemoveAt(last);
            if (heap.PortionGoldDg.Count == 0)
            {
                _heaps.RemoveAt(heapIndex);
            }

            return true;
        }

        /// <summary>Shovel load: takes up to loadPortions portions from a heap.</summary>
        public long TakeLoad(int heapIndex, int loadPortions, out int portionsTaken)
        {
            portionsTaken = 0;
            if (heapIndex < 0 || heapIndex >= _heaps.Count || loadPortions <= 0)
            {
                return 0L;
            }

            HeapEntry heap = _heaps[heapIndex];
            long gold = 0L;
            while (portionsTaken < loadPortions && heap.PortionGoldDg.Count > 0)
            {
                int last = heap.PortionGoldDg.Count - 1;
                gold += heap.PortionGoldDg[last];
                heap.PortionGoldDg.RemoveAt(last);
                portionsTaken++;
            }

            if (heap.PortionGoldDg.Count == 0)
            {
                _heaps.RemoveAt(heapIndex);
            }

            return gold;
        }

        public void Clear()
        {
            _heaps.Clear();
        }

        /// <summary>
        /// Puts one pan portion back at its source heap position (RMB "tails"): returns to the same heap,
        /// or recreates it at the same spot if the heap was emptied by taking the portion (GDD 8.2).
        /// </summary>
        public int ReturnPortion(float x, float y, float z, long goldDg)
        {
            if (goldDg <= 0L)
            {
                return -1;
            }

            int nearest = FindNearestWithin(x, z, 0.45f);
            if (nearest >= 0)
            {
                _heaps[nearest].PortionGoldDg.Add((int)Math.Min(int.MaxValue, goldDg));
                return nearest;
            }

            if (_heaps.Count >= MaxHeaps)
            {
                nearest = FindNearestIndex(x, z, out _);
                _heaps[nearest].PortionGoldDg.Add((int)Math.Min(int.MaxValue, goldDg));
                return nearest;
            }

            var entry = new HeapEntry { X = x, Y = y, Z = z };
            entry.PortionGoldDg.Add((int)Math.Min(int.MaxValue, goldDg));
            _heaps.Add(entry);
            return _heaps.Count - 1;
        }

        private int FindNearestWithin(float x, float z, float radius)
        {
            int best = -1;
            float bestDistance = radius;
            for (int i = 0; i < _heaps.Count; i++)
            {
                float dx = _heaps[i].X - x;
                float dz = _heaps[i].Z - z;
                float d = (float)Math.Sqrt((dx * dx) + (dz * dz));
                if (d <= bestDistance)
                {
                    bestDistance = d;
                    best = i;
                }
            }

            return best;
        }

        /// <summary>Restores one saved heap (position + portion gold values).</summary>
        public int RestoreHeap(float x, float y, float z, IReadOnlyList<int> portionGolds)
        {
            if (_heaps.Count >= MaxHeaps || portionGolds == null || portionGolds.Count == 0)
            {
                return -1;
            }

            var entry = new HeapEntry { X = x, Y = y, Z = z };
            for (int i = 0; i < portionGolds.Count; i++)
            {
                if (portionGolds[i] > 0)
                {
                    entry.PortionGoldDg.Add(portionGolds[i]);
                }
            }

            if (entry.PortionGoldDg.Count == 0)
            {
                return -1;
            }

            _heaps.Add(entry);
            return _heaps.Count - 1;
        }

        private int FindNearestIndex(float x, float z, out float distance)
        {
            int best = 0;
            distance = float.MaxValue;
            for (int i = 0; i < _heaps.Count; i++)
            {
                float dx = _heaps[i].X - x;
                float dz = _heaps[i].Z - z;
                float d = (float)Math.Sqrt((dx * dx) + (dz * dz));
                if (d < distance)
                {
                    distance = d;
                    best = i;
                }
            }

            return best;
        }
    }
}
