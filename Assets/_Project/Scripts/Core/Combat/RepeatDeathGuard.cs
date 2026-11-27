using System.Collections.Generic;

namespace ProjectJ.Core.Combat
{
    /// <summary>
    /// 연속 사망 보호: killed <see cref="PvpRules.RepeatDeathCount"/> times by the same opponent within
    /// <see cref="PvpRules.RepeatDeathWindowSeconds"/> → PvP 보호 in that hunting spot for
    /// <see cref="PvpRules.ProtectionSeconds"/>. Kept for the running session only.
    /// </summary>
    public sealed class RepeatDeathGuard
    {
        private readonly Dictionary<string, List<float>> _deaths = new Dictionary<string, List<float>>();
        private readonly Dictionary<int, float> _until = new Dictionary<int, float>();
        private float _lastEnd;

        /// <summary>Some spot may still be protected (cheap check before looking up where someone stands).</summary>
        public bool AnyActive(float now) => now < _lastEnd;

        /// <summary>
        /// A PvP death by <paramref name="opponentId"/> in the spot of <paramref name="spotLevel"/>. True when it starts
        /// the protection. A killer without an id is never counted (two unknowns are not "the same opponent").
        /// </summary>
        public bool RecordDeath(string opponentId, int spotLevel, float now)
        {
            if (opponentId == null) return false;
            if (!_deaths.TryGetValue(opponentId, out var times)) _deaths[opponentId] = times = new List<float>();
            times.RemoveAll(t => now - t >= PvpRules.RepeatDeathWindowSeconds);
            times.Add(now);
            if (times.Count < PvpRules.RepeatDeathCount) return false;
            times.Clear();
            _until[spotLevel] = _lastEnd = now + PvpRules.ProtectionSeconds;
            return true;
        }

        /// <summary>Seconds of protection left in that spot (0 = none).</summary>
        public float Remaining(int spotLevel, float now) =>
            _until.TryGetValue(spotLevel, out var until) && until > now ? until - now : 0f;
    }
}
