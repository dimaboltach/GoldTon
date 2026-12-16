using System;
using System.Collections.Generic;

namespace GoldTon.Washing
{
    public enum SluiceState
    {
        Empty,
        Washing,
        Ready
    }

    /// <summary>
    /// Sequential washing cycle of the sluice: up to 5 loads, each takes 12 s.
    /// Washed loads form the ready concentrate; collecting frees only washed slots.
    /// </summary>
    public sealed class SluiceCycle
    {
        private sealed class Load
        {
            public long GoldDg;
            public float RemainingSeconds;
            public bool IsWashed;
        }

        private readonly List<Load> _loads = new List<Load>();
        private int _capacity;
        private float _washSeconds;

        public SluiceCycle(int capacity, float washSeconds)
        {
            if (capacity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity));
            }

            if (washSeconds <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(washSeconds));
            }

            _capacity = capacity;
            _washSeconds = washSeconds;
        }

        public int Capacity => _capacity;

        public float WashSeconds => _washSeconds;

        public int LoadCount => _loads.Count;

        public bool IsEmpty => _loads.Count == 0;

        public bool IsFull => _loads.Count >= _capacity;

        public bool CanAcceptLoad => !IsFull;

        public bool IsWashing => FindActiveLoad() != null;

        public SluiceState State
        {
            get
            {
                if (_loads.Count == 0)
                {
                    return SluiceState.Empty;
                }

                return IsWashing ? SluiceState.Washing : SluiceState.Ready;
            }
        }

        public long ConcentrateDg { get; private set; }

        /// <summary>Total gold of every load currently in the trough (washed concentrate + loads still washing).</summary>
        public long LoadedGoldDg
        {
            get
            {
                long total = 0L;
                for (int i = 0; i < _loads.Count; i++)
                {
                    total += _loads[i].GoldDg;
                }

                return total;
            }
        }

        /// <summary>Gold already washed and waiting in the concentrate (same as ConcentrateDg, explicit name for the HUD).</summary>
        public long WashedGoldDg => ConcentrateDg;

        /// <summary>Gold still being washed (or queued) inside the trough.</summary>
        public long UnwashedGoldDg => Math.Max(0L, LoadedGoldDg - ConcentrateDg);

        /// <summary>Number of fully washed loads still lying in the trough.</summary>
        public int WashedLoadsInTrough
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _loads.Count; i++)
                {
                    if (_loads[i].IsWashed)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        /// <summary>
        /// Total number of loads fully washed during this cycle (used by goal 3 and stats).
        /// </summary>
        public int WashedLoadsCount { get; private set; }

        /// <summary>
        /// Applies upgrade bonuses to the sluice: new capacity and wash time per load for future loads.
        /// Loads already in the trough keep their remaining time.
        /// </summary>
        public void ApplyUpgrades(int capacity, float washSeconds)
        {
            if (capacity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity));
            }

            if (washSeconds <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(washSeconds));
            }

            _capacity = Math.Max(capacity, _loads.Count);
            _washSeconds = washSeconds;
        }

        public long ActiveLoadGoldDg => FindActiveLoad()?.GoldDg ?? 0L;

        public float ActiveRemainingSeconds => FindActiveLoad()?.RemainingSeconds ?? 0f;

        public float ActiveProgress
        {
            get
            {
                Load active = FindActiveLoad();
                if (active == null)
                {
                    return 0f;
                }

                float value = _washSeconds > 0f ? 1f - (active.RemainingSeconds / _washSeconds) : 0f;
                return Math.Min(1f, Math.Max(0f, value));
            }
        }

        /// <summary>Read-only view of a load for saving.</summary>
        public void GetLoad(int index, out long goldDg, out float remainingSeconds, out bool isWashed)
        {
            if (index < 0 || index >= _loads.Count)
            {
                goldDg = 0L;
                remainingSeconds = 0f;
                isWashed = false;
                return;
            }

            Load load = _loads[index];
            goldDg = load.GoldDg;
            remainingSeconds = load.RemainingSeconds;
            isWashed = load.IsWashed;
        }

        /// <summary>Restores one saved load (order matters: loads are washed sequentially).</summary>
        public void RestoreLoad(long goldDg, float remainingSeconds, bool isWashed)
        {
            if (goldDg <= 0L || _loads.Count >= _capacity)
            {
                return;
            }

            bool washed = isWashed || remainingSeconds <= 0f;
            _loads.Add(new Load
            {
                GoldDg = goldDg,
                RemainingSeconds = washed ? 0f : Math.Min(remainingSeconds, _washSeconds),
                IsWashed = washed
            });
            if (washed)
            {
                ConcentrateDg += goldDg;
            }
        }

        public void RestoreCounters(int washedLoadsCount)
        {
            WashedLoadsCount = Math.Max(0, washedLoadsCount);
        }

        public void ClearLoads()
        {
            _loads.Clear();
            ConcentrateDg = 0L;
            WashedLoadsCount = 0;
        }

        public bool TryAddLoad(long goldDg)
        {
            if (goldDg <= 0 || IsFull)
            {
                return false;
            }

            _loads.Add(new Load
            {
                GoldDg = goldDg,
                RemainingSeconds = _washSeconds,
                IsWashed = false
            });
            return true;
        }

        /// <summary>
        /// Takes all washed concentrate and removes washed loads. Unwashed loads keep their progress.
        /// </summary>
        public bool TryCollect(out long collectedDg)
        {
            collectedDg = 0;
            for (int i = 0; i < _loads.Count; i++)
            {
                if (_loads[i].IsWashed)
                {
                    collectedDg += _loads[i].GoldDg;
                }
            }

            if (collectedDg <= 0)
            {
                return false;
            }

            _loads.RemoveAll(load => load.IsWashed);
            ConcentrateDg = 0;
            return true;
        }

        /// <summary>
        /// Advances the active load. Returns true when the visible state changed
        /// (a load finished or the whole remaining seconds changed).
        /// </summary>
        public bool Tick(float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return false;
            }

            Load active = FindActiveLoad();
            if (active == null)
            {
                return false;
            }

            int secondsBefore = (int)Math.Ceiling(active.RemainingSeconds);
            active.RemainingSeconds -= deltaTime;
            if (active.RemainingSeconds <= 0f)
            {
                active.RemainingSeconds = 0f;
                active.IsWashed = true;
                ConcentrateDg += active.GoldDg;
                WashedLoadsCount++;
                return true;
            }

            int secondsAfter = (int)Math.Ceiling(active.RemainingSeconds);
            return secondsBefore != secondsAfter;
        }

        private Load FindActiveLoad()
        {
            for (int i = 0; i < _loads.Count; i++)
            {
                if (!_loads[i].IsWashed)
                {
                    return _loads[i];
                }
            }

            return null;
        }
    }
}
