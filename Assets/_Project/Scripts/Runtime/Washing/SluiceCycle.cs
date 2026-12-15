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
        private readonly int _capacity;
        private readonly float _washSeconds;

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

                return 1f - (active.RemainingSeconds / _washSeconds);
            }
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
