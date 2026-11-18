using System;

namespace ProjectJ.Core.Combat
{
    public readonly struct DamageResult
    {
        public readonly int Amount;
        public readonly bool IsCritical;
        /// <summary>Portion soaked up by a shield (not included in <see cref="Amount"/>).</summary>
        public readonly int Absorbed;

        public DamageResult(int amount, bool isCritical, int absorbed = 0)
        {
            Amount = amount;
            IsCritical = isCritical;
            Absorbed = absorbed;
        }
    }

    /// <summary>
    /// GDD §6: damage = (attack × skillMultiplier) × (100 / (100 + defense)) × crit × element × variance(0.95..1.05).
    /// </summary>
    public static class DamageCalculator
    {
        public const float DefenseConstant = 100f;
        public const float VarianceMin = 0.95f;
        public const float VarianceMax = 1.05f;
        public const int MinimumDamage = 1;

        public static float DefenseFactor(float defense)
        {
            float d = Math.Max(0f, defense);
            return DefenseConstant / (DefenseConstant + d);
        }

        public static DamageResult Calculate(
            CombatStats attacker,
            CombatStats defender,
            float skillMultiplier,
            IRandomSource random,
            float elementMultiplier = 1f)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));

            bool isCritical = random.NextFloat() < attacker.CritChance;
            float variance = VarianceMin + (VarianceMax - VarianceMin) * random.NextFloat();

            float raw = attacker.Attack * Math.Max(0f, skillMultiplier)
                        * DefenseFactor(defender.Defense)
                        * (isCritical ? Math.Max(1f, attacker.CritMultiplier) : 1f)
                        * Math.Max(0f, elementMultiplier)
                        * variance;

            int amount = Math.Max(MinimumDamage, (int)Math.Round(raw, MidpointRounding.AwayFromZero));
            return new DamageResult(amount, isCritical);
        }
    }
}
