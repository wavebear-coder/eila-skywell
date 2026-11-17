using ProjectJ.Core.Combat;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>Applies Core damage math to scene combatants.</summary>
    public static class CombatService
    {
        private sealed class UnityRandomSource : IRandomSource
        {
            public float NextFloat()
            {
                float v = UnityEngine.Random.value; // inclusive of 1.0; contract is [0, 1)
                return v >= 1f ? 0.999999f : v;
            }
        }

        public static IRandomSource Random { get; set; } = new UnityRandomSource();

        public static DamageResult Hit(Combatant attacker, Combatant defender, float multiplier)
        {
            var result = DamageCalculator.Calculate(attacker.Stats, defender.Stats, multiplier, Random);
            defender.ReceiveDamage(result, attacker);
            return result;
        }

        public static Vector3 FlatDirection(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            d.y = 0f;
            return d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.zero;
        }
    }
}
