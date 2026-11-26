using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>Live combatant list for cheap proximity queries (prototype scale: tens of units).</summary>
    public static class CombatantRegistry
    {
        private static readonly List<Combatant> All = new List<Combatant>();

        public static IReadOnlyList<Combatant> Combatants => All;

        // Domain reload may be disabled in Enter Play Mode options; clear stale entries.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => All.Clear();

        internal static void Register(Combatant c)
        {
            if (!All.Contains(c)) All.Add(c);
        }

        internal static void Unregister(Combatant c) => All.Remove(c);

        public static Combatant FindNearestEnemy(Combatant self, float maxRange = float.PositiveInfinity, Func<Combatant, bool> skip = null)
        {
            Combatant best = null;
            float bestSq = maxRange * maxRange;
            Vector3 p = self.transform.position;
            if (SafeZone.IsSafe(p)) return null; // nobody picks fights from inside town
            foreach (var c in All)
            {
                if (c.IsDead || !self.IsEnemyOf(c) || SafeZone.IsSafe(c) || Combatant.PvpBlocked(self, c)) continue;
                if (skip != null && skip(c)) continue;
                float sq = FlatSqrDistance(p, c.transform.position);
                if (sq <= bestSq)
                {
                    bestSq = sq;
                    best = c;
                }
            }
            return best;
        }

        /// <summary>Fills <paramref name="results"/> with living enemies within radius (XZ plane).</summary>
        public static void FindEnemiesInRadius(Combatant self, Vector3 center, float radius, List<Combatant> results)
        {
            results.Clear();
            float rSq = radius * radius;
            foreach (var c in All)
            {
                if (c.IsDead || !self.IsEnemyOf(c) || SafeZone.IsSafe(c) || Combatant.PvpBlocked(self, c)) continue;
                if (FlatSqrDistance(center, c.transform.position) <= rSq) results.Add(c);
            }
        }

        public static float FlatSqrDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return dx * dx + dz * dz;
        }

        public static float FlatDistance(Vector3 a, Vector3 b) => Mathf.Sqrt(FlatSqrDistance(a, b));
    }
}
