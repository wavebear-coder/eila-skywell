using System;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Items;

namespace ProjectJ.Core.Growth
{
    /// <summary>
    /// GDD §5: level → combat stats. No stat points: each class grows 공격력 / 방어력 / 최대 HP / 최대 MP / 명중 / 회피
    /// by fixed amounts per level, then equipment (<see cref="StatBonus"/>) is applied on top.
    /// </summary>
    public static class StatFormula
    {
        public const float MaxCritChance = 0.6f;

        public static CombatStats Derive(in ClassGrowthProfile profile, int level)
        {
            int steps = Math.Max(0, level - 1);
            var s = profile.BaseCombat;
            s.Attack += profile.AttackPerLevel * steps;
            s.Defense += profile.DefensePerLevel * steps;
            s.MaxHealth += profile.HealthPerLevel * steps;
            s.Accuracy += StatRatings.Accuracy(profile.AccuracyPerLevel * steps);
            s.Evasion += StatRatings.Evasion(profile.EvasionPerLevel * steps);
            return s;
        }

        /// <summary>Growth + equipment.</summary>
        public static CombatStats Derive(in ClassGrowthProfile profile, int level, StatBonus equipment) =>
            equipment.ApplyTo(Derive(profile, level));

        /// <summary>MP pool: class base + per level + equipment 최대 MP.</summary>
        public static float MaxMana(in ClassGrowthProfile profile, int level, StatBonus equipment = default) =>
            Math.Max(1f, profile.BaseMana + profile.ManaPerLevel * Math.Max(0, level - 1) + equipment[ItemStat.MaxMana]);

        /// <summary>자연 회복 (HP 자연 회복량 · MP 자연 재생) comes in one pulse every this many seconds.</summary>
        public const float NaturalRegenInterval = 15f;

        /// <summary>자연 MP 재생 pulse period (= <see cref="NaturalRegenInterval"/>).</summary>
        public const float ManaRegenInterval = NaturalRegenInterval;

        /// <summary>
        /// 자연 MP 재생 per pulse (every <see cref="ManaRegenInterval"/> s): a fixed amount by level, 30 + 5 per level.
        /// No % of max MP here — percentage MP regen only comes from the MP 재생 equipment option.
        /// </summary>
        public static float ManaRegen(int level) => 30f + 5f * Math.Max(0, level - 1);

        /// <summary>Heal multiplier: class base + per level + 회복량 증가 %.</summary>
        public static float HealPower(in ClassGrowthProfile profile, int level, StatBonus equipment = default) =>
            Math.Max(0f, profile.BaseHealPower + profile.HealPowerPerLevel * Math.Max(0, level - 1)) + equipment[ItemStat.HealPowerPct] / 100f;
    }
}
