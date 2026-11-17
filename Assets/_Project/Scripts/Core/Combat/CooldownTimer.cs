using System;

namespace ProjectJ.Core.Combat
{
    /// <summary>Time-injected cooldown. Pass the current game time (seconds) to every call.</summary>
    public sealed class CooldownTimer
    {
        private float _readyAt = float.NegativeInfinity;

        public float Duration { get; set; }

        public CooldownTimer(float duration)
        {
            Duration = Math.Max(0f, duration);
        }

        public bool IsReady(float now) => now >= _readyAt;

        public float Remaining(float now) => Math.Max(0f, _readyAt - now);

        /// <summary>0 = ready, 1 = just started.</summary>
        public float RemainingFraction(float now) => Duration <= 0f ? 0f : Remaining(now) / Duration;

        /// <summary>Starts the cooldown if ready. Returns false (and does nothing) if still cooling down.</summary>
        public bool TryTrigger(float now)
        {
            if (!IsReady(now)) return false;
            _readyAt = now + Duration;
            return true;
        }

        public void Reset() => _readyAt = float.NegativeInfinity;
    }
}
