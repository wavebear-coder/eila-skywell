using System;
using System.Collections.Generic;

namespace ProjectJ.Core.AI
{
    /// <summary>Per-attacker threat for a boss. The highest-threat living candidate is the boss's target.</summary>
    public sealed class ThreatTable<T> where T : class
    {
        private readonly Dictionary<T, float> _threat = new Dictionary<T, float>();

        public float this[T who] => who != null && _threat.TryGetValue(who, out var t) ? t : 0f;

        public void Add(T who, float amount)
        {
            if (who == null || amount <= 0f) return;
            _threat[who] = this[who] + amount;
        }

        public void Remove(T who)
        {
            if (who != null) _threat.Remove(who);
        }

        public void Clear() => _threat.Clear();

        /// <summary>Highest threat among candidates accepted by <paramref name="isValid"/>; null if none has threat.</summary>
        public T Top(Func<T, bool> isValid)
        {
            T best = null;
            float bestThreat = 0f;
            foreach (var pair in _threat)
            {
                if (pair.Value <= bestThreat || (isValid != null && !isValid(pair.Key))) continue;
                best = pair.Key;
                bestThreat = pair.Value;
            }
            return best;
        }
    }
}
