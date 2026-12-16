using System;

namespace GoldTon.Progression
{
    /// <summary>
    /// Runtime timers of the three crown skills (slot 0 = Q "Забойный азарт", slot 1 = F "Золотой глаз",
    /// slot 2 = R "Второе дыхание") and of the golden fish fever. Durations come from BalanceConfig and
    /// are already extended by the "Выдержка" passive when passed in. Cooldowns start on activation.
    /// </summary>
    public sealed class ActiveSkills
    {
        public const int CrownCount = 3;
        public const int SlotSpeed = 0;
        public const int SlotSense = 1;
        public const int SlotBreath = 2;

        private readonly float[] _activeRemaining = new float[CrownCount];
        private readonly float[] _cooldownRemaining = new float[CrownCount];
        private readonly int[] _lastDisplayedSeconds = { -1, -1, -1 };
        private float _feverRemaining;
        private int _lastFeverSeconds = -1;

        public float FeverRemaining => _feverRemaining;

        public bool IsFeverActive => _feverRemaining > 0f;

        public bool IsActive(int slot)
        {
            return slot >= 0 && slot < CrownCount && _activeRemaining[slot] > 0f;
        }

        public float ActiveRemaining(int slot)
        {
            return slot >= 0 && slot < CrownCount ? _activeRemaining[slot] : 0f;
        }

        public float CooldownRemaining(int slot)
        {
            return slot >= 0 && slot < CrownCount ? _cooldownRemaining[slot] : 0f;
        }

        /// <summary>Additive speed bonus (bp) for tool actions and pan/sluice washing while crowns are active.</summary>
        public int ToolSpeedBonusBp { get; private set; }

        /// <summary>Additive movement bonus (bp) while "Второе дыхание" is active.</summary>
        public int MovementBonusBp { get; private set; }

        public bool HasWaterImmunity => IsActive(SlotBreath);

        public bool HasRichSense => IsActive(SlotSense);

        /// <summary>
        /// Starts a crown skill when it is learned, not active and off cooldown.
        /// </summary>
        public bool TryActivate(int slot, bool isLearned, float durationSeconds, float cooldownSeconds)
        {
            if (!isLearned || slot < 0 || slot >= CrownCount || durationSeconds <= 0f || cooldownSeconds <= 0f)
            {
                return false;
            }

            if (_activeRemaining[slot] > 0f || _cooldownRemaining[slot] > 0f)
            {
                return false;
            }

            _activeRemaining[slot] = durationSeconds;
            _cooldownRemaining[slot] = cooldownSeconds;
            Recalculate();
            return true;
        }

        public void StartFever(float durationSeconds)
        {
            if (durationSeconds <= 0f)
            {
                return;
            }

            _feverRemaining = Math.Max(_feverRemaining, durationSeconds);
        }

        /// <summary>
        /// Clears transient timers (fever, active skills and cooldowns are not persisted, GDD 14.2).
        /// </summary>
        public void ResetTransient()
        {
            for (int i = 0; i < CrownCount; i++)
            {
                _activeRemaining[i] = 0f;
                _cooldownRemaining[i] = 0f;
                _lastDisplayedSeconds[i] = -1;
            }

            _feverRemaining = 0f;
            _lastFeverSeconds = -1;
            Recalculate();
        }

        /// <summary>
        /// Advances timers. Returns true when a displayed countdown second changed or an effect started/ended,
        /// so the HUD can refresh its timer line from an event instead of polling.
        /// </summary>
        public bool Tick(float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return false;
            }

            bool changed = false;
            for (int i = 0; i < CrownCount; i++)
            {
                if (_activeRemaining[i] > 0f)
                {
                    _activeRemaining[i] = Math.Max(0f, _activeRemaining[i] - deltaTime);
                    if (_activeRemaining[i] <= 0.001f)
                    {
                        _activeRemaining[i] = 0f;
                        changed = true;
                    }
                }

                if (_cooldownRemaining[i] > 0f)
                {
                    _cooldownRemaining[i] = Math.Max(0f, _cooldownRemaining[i] - deltaTime);
                    if (_cooldownRemaining[i] <= 0.001f)
                    {
                        _cooldownRemaining[i] = 0f;
                    }
                }

                int displayed = _activeRemaining[i] > 0f ? CeilSeconds(_activeRemaining[i]) : 0;
                if (displayed != _lastDisplayedSeconds[i])
                {
                    _lastDisplayedSeconds[i] = displayed;
                    if (displayed > 0 || changed)
                    {
                        changed = true;
                    }
                }
            }

            if (_feverRemaining > 0f)
            {
                _feverRemaining = Math.Max(0f, _feverRemaining - deltaTime);
                if (_feverRemaining <= 0.001f)
                {
                    _feverRemaining = 0f;
                    changed = true;
                }
            }

            int feverDisplayed = _feverRemaining > 0f ? CeilSeconds(_feverRemaining) : 0;
            if (feverDisplayed != _lastFeverSeconds)
            {
                _lastFeverSeconds = feverDisplayed;
                if (feverDisplayed > 0)
                {
                    changed = true;
                }
            }

            Recalculate();
            return changed;
        }

        public static int CeilSeconds(float seconds)
        {
            return Math.Max(0, (int)Math.Ceiling(seconds));
        }

        /// <summary>
        /// Bonus values passed by the caller (from BalanceConfig) for active tool/movement effects.
        /// </summary>
        public void ConfigureBonuses(int toolSpeedBp, int movementBp)
        {
            _speedBonusBp = Math.Max(0, toolSpeedBp);
            _breathBonusBp = Math.Max(0, movementBp);
            Recalculate();
        }

        private int _speedBonusBp;
        private int _breathBonusBp;

        private void Recalculate()
        {
            int tool = 0;
            int movement = 0;
            if (_activeRemaining[SlotSpeed] > 0f)
            {
                tool += _speedBonusBp;
            }

            if (_activeRemaining[SlotBreath] > 0f)
            {
                tool += _breathBonusBp;
                movement += _breathBonusBp;
            }

            ToolSpeedBonusBp = tool;
            MovementBonusBp = movement;
        }
    }
}
