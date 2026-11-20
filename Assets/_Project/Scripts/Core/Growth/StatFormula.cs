using System;
using ProjectJ.Core.Combat;

namespace ProjectJ.Core.Growth
{
    /// <summary>
    /// Primary stats + level → combat stats. Shared rules (per point):
    /// 체력 +10 HP, +0.4 방어 · 행운 +0.4% 치명 · 민첩 +0.5% 공속 · 정신 +2% 회복량.
    /// Attack scaling per primary is class-specific (profile weights).
    /// </summary>
    public static class StatFormula
    {
        public const float HealthPerVitality = 10f;
        public const float DefensePerVitality = 0.4f;
        public const float CritPerLuck = 0.004f;
        public const float MaxCritChance = 0.6f;
        public const float AttackSpeedPerAgility = 0.005f;
        public const float AttackPerLevel = 1f;
        public const float HealPowerPerSpirit = 0.02f;

        /// <summary>Primary stats a character has at a level: base + floor(growth × (level − 1)) + allocated points.</summary>
        public static PrimaryStats PrimaryAt(in ClassGrowthProfile profile, int level, PrimaryStats allocated)
        {
            int steps = Math.Max(0, level - 1);
            return (profile.BasePrimary + profile.GrowthPerLevel * steps).Floor() + allocated.Floor();
        }

        public static CombatStats Derive(in ClassGrowthProfile profile, int level, PrimaryStats primary)
        {
            var b = profile.BaseCombat;
            int steps = Math.Max(0, level - 1);
            var s = b;
            s.MaxHealth = b.MaxHealth + primary.Vitality * HealthPerVitality + profile.HealthPerLevel * steps;
            s.Attack = b.Attack
                       + primary.Strength * profile.AttackPerStrength
                       + primary.Agility * profile.AttackPerAgility
                       + primary.Intelligence * profile.AttackPerIntelligence
                       + primary.Spirit * profile.AttackPerSpirit
                       + AttackPerLevel * steps;
            s.Defense = b.Defense + primary.Vitality * DefensePerVitality;
            s.CritChance = Math.Min(MaxCritChance, b.CritChance + primary.Luck * CritPerLuck);
            s.AttackInterval = b.AttackInterval / (1f + Math.Max(0f, primary.Agility) * AttackSpeedPerAgility);
            return s;
        }

        /// <summary>Growth + equipment: item primary stats feed the formula, then flat/percent item stats are added.</summary>
        public static CombatStats Derive(in ClassGrowthProfile profile, int level, PrimaryStats primary, Items.StatBonus equipment) =>
            equipment.ApplyTo(Derive(profile, level, primary + equipment.Primary));

        /// <summary>Multiplier applied to heals cast by the character.</summary>
        /// <summary>MP pool: 50 + 6/level + 4/지능 + 3/정신.</summary>
        public static float MaxMana(int level, PrimaryStats primary) =>
            50f + 6f * Math.Max(0, level - 1) + 4f * Math.Max(0f, primary.Intelligence) + 3f * Math.Max(0f, primary.Spirit);

        /// <summary>MP per second: 1.5 + 1% of max + 0.15/정신.</summary>
        public static float ManaRegen(float maxMana, PrimaryStats primary) =>
            1.5f + maxMana * 0.01f + 0.15f * Math.Max(0f, primary.Spirit);

        public static float HealPower(PrimaryStats primary) => 1f + Math.Max(0f, primary.Spirit) * HealPowerPerSpirit;
    }
}
