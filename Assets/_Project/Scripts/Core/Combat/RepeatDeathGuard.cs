using System.Collections.Generic;

namespace ProjectJ.Core.Combat
{
    /// <summary>
    /// 연속 사망 보호: killed <see cref="PvpRules.RepeatDeathCount"/> times by the same opponent within
    /// <see cref="PvpRules.RepeatDeathWindowSeconds"/> → the player and that opponent can't attack each other for
    /// <see cref="PvpRules.ProtectionSeconds"/>, wherever they are. No cooldown before it can start again. Kept for the
    /// running session only.
    /// </summary>
    public sealed class RepeatDeathGuard
    {
        private readonly Dictionary<string, List<float>> _deaths = new Dictionary<string, List<float>>();
        private readonly Dictionary<string, float> _until = new Dictionary<string, float>();
        private float _lastEnd;

        /// <summary>Some opponent may still be blocked (cheap check).</summary>
        public bool AnyActive(float now) => now < _lastEnd;

        /// <summary>
        /// A PvP death by <paramref name="opponentId"/>. True when it starts the protection. A killer without an id is
        /// never counted (two unknowns are not "the same opponent").
        /// </summary>
        public bool RecordDeath(string opponentId, float now)
        {
            if (opponentId == null) return false;
            if (!_deaths.TryGetValue(opponentId, out var times)) _deaths[opponentId] = times = new List<float>();
            times.RemoveAll(t => now - t >= PvpRules.RepeatDeathWindowSeconds);
            times.Add(now);
            if (times.Count < PvpRules.RepeatDeathCount) return false;
            times.Clear();
            _until[opponentId] = _lastEnd = now + PvpRules.ProtectionSeconds;
            return true;
        }

        /// <summary>Seconds of protection left against that opponent (0 = none).</summary>
        public float Remaining(string opponentId, float now) =>
            opponentId != null && _until.TryGetValue(opponentId, out var until) && until > now ? until - now : 0f;
    }
}
