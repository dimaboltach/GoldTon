using System;

namespace GoldTon.World
{
    public enum FishStage
    {
        Locked = 0,
        Waiting = 1,
        Active = 2,
        Escaped = 3,
        Caught = 4
    }

    /// <summary>
    /// Plain state machine of the golden fish event (GDD 6.5, 11.3, 13.3):
    /// locked until goal 3 → waiting delay → active catch window → escaped (returns after a delay) or caught.
    /// The fish appears once per demo; a miss only returns it later.
    /// </summary>
    public sealed class FishEvent
    {
        public FishEvent(float initialDelaySeconds, float catchWindowSeconds, float returnDelaySeconds)
        {
            if (catchWindowSeconds <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(catchWindowSeconds));
            }

            InitialDelaySeconds = Math.Max(0f, initialDelaySeconds);
            CatchWindowSeconds = catchWindowSeconds;
            ReturnDelaySeconds = Math.Max(0f, returnDelaySeconds);
            Stage = FishStage.Locked;
        }

        /// <summary>Applies the "Рыбак" bonus (already calculated delays in seconds).</summary>
        public void SetDelays(float initialDelaySeconds, float returnDelaySeconds)
        {
            InitialDelaySeconds = Math.Max(0f, initialDelaySeconds);
            ReturnDelaySeconds = Math.Max(0f, returnDelaySeconds);
        }

        public event Action Appeared;

        public event Action Escaped;

        public event Action Caught;

        public FishStage Stage { get; private set; }

        /// <summary>Seconds left in the current stage (waiting delay, catch window, or return delay).</summary>
        public float TimeRemaining { get; private set; }

        public float InitialDelaySeconds { get; private set; }

        public float CatchWindowSeconds { get; }

        public float ReturnDelaySeconds { get; private set; }

        public bool IsActive => Stage == FishStage.Active;

        public bool IsCaught => Stage == FishStage.Caught;

        public float CatchProgress01 => Stage == FishStage.Active && CatchWindowSeconds > 0f ? 1f - (TimeRemaining / CatchWindowSeconds) : 0f;

        /// <summary>Called when goal 3 is completed: the fish starts its first appearance countdown.</summary>
        public void Unlock()
        {
            if (Stage != FishStage.Locked)
            {
                return;
            }

            Stage = FishStage.Waiting;
            TimeRemaining = InitialDelaySeconds;
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f || Stage == FishStage.Caught || Stage == FishStage.Locked)
            {
                return;
            }

            TimeRemaining -= deltaTime;
            if (TimeRemaining > 0f)
            {
                return;
            }

            if (Stage == FishStage.Waiting || Stage == FishStage.Escaped)
            {
                Stage = FishStage.Active;
                TimeRemaining = CatchWindowSeconds;
                Appeared?.Invoke();
            }
            else if (Stage == FishStage.Active)
            {
                Stage = FishStage.Escaped;
                TimeRemaining = ReturnDelaySeconds;
                Escaped?.Invoke();
            }
        }

        /// <summary>Player caught the fish during the active window.</summary>
        public bool TryCatch()
        {
            if (Stage != FishStage.Active)
            {
                return false;
            }

            Stage = FishStage.Caught;
            TimeRemaining = 0f;
            Caught?.Invoke();
            return true;
        }

        /// <summary>Restores a saved state; an active fish is restored as waiting briefly so it re-appears near the player.</summary>
        public void Restore(FishStage stage, float timeRemaining)
        {
            if (stage == FishStage.Caught)
            {
                Stage = FishStage.Caught;
                TimeRemaining = 0f;
                return;
            }

            if (stage == FishStage.Locked)
            {
                Stage = FishStage.Locked;
                TimeRemaining = 0f;
                return;
            }

            if (stage == FishStage.Active)
            {
                Stage = FishStage.Waiting;
                TimeRemaining = Math.Min(3f, InitialDelaySeconds);
                return;
            }

            Stage = stage;
            float max = stage == FishStage.Waiting ? Math.Max(1f, InitialDelaySeconds) : Math.Max(1f, ReturnDelaySeconds);
            TimeRemaining = Math.Max(0f, Math.Min(timeRemaining, max));
        }
    }
}
