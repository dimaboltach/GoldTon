using System;

namespace GoldTon.Progression
{
    /// <summary>
    /// Runtime timers of the three crown skills: slot 0 = Q "Забойный азарт" (tool speed),
    /// slot 1 = F "Золотой глаз" (treasure sense), slot 2 = R "Второе дыхание" (tool speed + movement).
    /// Cooldowns start on activation; timers are transient and not saved.
    /// </summary>
    public sealed class ActiveSkills
    {
        public const int CrownCount = 3;
        public const int SlotSpeed = 0;
        public const int SlotSense = 1;
        public const int SlotBreath = 2;
        public const int BossDelaySeconds = 60;

        private readonly float[] _activeRemaining = new float[CrownCount];
        private readonly float[] _cooldownRemaining = new float[CrownCount];
        private readonly int[] _lastDisplayedSeconds = { -1, -1, -1 };
        private int _speedBonusBp;
        private int _breathBonusBp;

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

        public int ToolSpeedBonusBp { get; private set; }

        public int MovementBonusBp { get; private set; }

        public bool HasRichSense => IsActive(SlotSense);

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

        public void ResetTransient()
        {
            for (int i = 0; i < CrownCount; i++)
            {
                _activeRemaining[i] = 0f;
                _cooldownRemaining[i] = 0f;
                _lastDisplayedSeconds[i] = -1;
            }

            Recalculate();
        }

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

            if (changed)
            {
                Recalculate();
            }

            return changed;
        }

        public static int CeilSeconds(float seconds)
        {
            return Math.Max(0, (int)Math.Ceiling(seconds));
        }

        public void ConfigureBonuses(int toolSpeedBp, int movementBp)
        {
            _speedBonusBp = Math.Max(0, toolSpeedBp);
            _breathBonusBp = Math.Max(0, movementBp);
            Recalculate();
        }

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
