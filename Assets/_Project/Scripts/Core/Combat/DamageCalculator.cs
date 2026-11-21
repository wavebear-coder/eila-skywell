using System;

namespace ProjectJ.Core.Combat
{
    public readonly struct DamageResult
    {
        public readonly int Amount;
        public readonly bool IsCritical;
        /// <summary>Portion soaked up by a shield (not included in <see cref="Amount"/>).</summary>
        public readonly int Absorbed;
        /// <summary>The attack was dodged (evasion beat accuracy): no damage.</summary>
        public readonly bool IsMiss;

        public DamageResult(int amount, bool isCritical, int absorbed = 0, bool isMiss = false)
        {
            Amount = amount;
            IsCritical = isCritical;
            Absorbed = absorbed;
            IsMiss = isMiss;
        }

        public static DamageResult Miss => new DamageResult(0, false, 0, true);
    }

    /// <summary>Dodge rule: miss chance = target evasion − attacker accuracy, clamped to [0, MaxMiss].</summary>
    public static class HitChance
    {
        public const float MaxMiss = 0.75f;

        public static float MissChance(float accuracy, float evasion) => Math.Max(0f, Math.Min(MaxMiss, evasion - accuracy));

        /// <summary>Rolls only when there is a chance to miss, so a 0% matchup consumes no random numbers.</summary>
        public static bool Rolls(float accuracy, float evasion, IRandomSource random)
        {
            float chance = MissChance(accuracy, evasion);
            return chance > 0f && random.NextFloat() < chance;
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
        /// <summary>극대화: maximum damage roll × this.</summary>
        public const float MaximizeBonus = 1.2f;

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
            float elementMultiplier = 1f,
            float maximizeChance = 0f)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));

            bool isCritical = random.NextFloat() < attacker.CritChance;
            float variance = VarianceMin + (VarianceMax - VarianceMin) * random.NextFloat();
            // 극대화: rolled only when the attacker has it, so other hits keep the same random sequence.
            if (maximizeChance > 0f && random.NextFloat() < maximizeChance) variance = VarianceMax * MaximizeBonus;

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
