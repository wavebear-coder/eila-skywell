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

        /// <summary>
        /// Boss target with a switching margin: keeps <paramref name="current"/> (if still valid) until someone else's threat is
        /// more than <paramref name="switchRatio"/> × the current target's (1.3 = needs 30% more). Otherwise the top.
        /// </summary>
        public T PickTarget(T current, Func<T, bool> isValid, float switchRatio)
        {
            var top = Top(isValid);
            if (current == null || top == null || ReferenceEquals(top, current)) return top;
            if (isValid != null && !isValid(current)) return top;
            return this[top] > this[current] * switchRatio ? top : current;
        }

        /// <summary>Raises <paramref name="who"/> to at least <paramref name="amount"/> threat (도발).</summary>
        public void RaiseTo(T who, float amount)
        {
            if (who == null) return;
            float have = this[who];
            if (amount > have) _threat[who] = amount;
        }

        /// <summary>Highest threat value among valid candidates (0 if none).</summary>
        public float TopThreat(Func<T, bool> isValid)
        {
            var top = Top(isValid);
            return top != null ? this[top] : 0f;
        }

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
