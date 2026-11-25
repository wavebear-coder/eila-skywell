using System;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Growth;

namespace ProjectJ.Core.Items
{
    /// <summary>Summed equipment stats, applied on top of the growth formula.</summary>
    public struct StatBonus
    {
        private float[] _values;

        public float this[ItemStat stat] => _values == null ? 0f : _values[(int)stat];

        public void Add(ItemStat stat, float value)
        {
            if (_values == null) _values = new float[ItemStats.Count];
            _values[(int)stat] += value;
        }

        /// <summary>Applies every equipment stat. Ratings convert at 10 = 1%; "…Pct" stats are percents.</summary>
        public CombatStats ApplyTo(CombatStats s)
        {
            var v = this;
            float P(ItemStat stat) => v[stat] / 100f;
            float R(ItemStat stat) => StatRatings.Fraction(v[stat]);

            // 공격
            s.Attack = (s.Attack + this[ItemStat.Attack]) * (1f + P(ItemStat.AttackPct));
            s.BasicPowerBonus += P(ItemStat.BasicAttackPowerPct);
            s.SkillPowerBonus += P(ItemStat.SkillAttackPowerPct);
            s.BasicPenetration += this[ItemStat.BasicPenetration];
            s.SkillPenetration += this[ItemStat.SkillPenetration];
            s.BasicAttackPower += this[ItemStat.BasicAttackPower];
            s.SkillAttackPower += this[ItemStat.SkillAttackPower];
            s.DamageBonus += P(ItemStat.DamagePct);
            s.BasicAttackDamage += P(ItemStat.BasicAttackDamagePct);
            s.SkillDamage += P(ItemStat.SkillDamagePct);
            s.StatusTargetDamage += P(ItemStat.StatusTargetDamagePct);
            s.BossDamage += P(ItemStat.BossDamagePct);
            s.Penetration += this[ItemStat.Penetration];
            s.BasicArmorIgnore = Math.Min(ItemStats.MaxArmorIgnore, s.BasicArmorIgnore + P(ItemStat.BasicArmorIgnorePct) + P(ItemStat.ArmorIgnorePct));
            s.SkillArmorIgnore = Math.Min(ItemStats.MaxArmorIgnore, s.SkillArmorIgnore + P(ItemStat.SkillArmorIgnorePct) + P(ItemStat.ArmorIgnorePct));
            s.Accuracy += StatRatings.Accuracy(this[ItemStat.Accuracy]) + P(ItemStat.HitRatePct);
            s.BasicAccuracy += R(ItemStat.BasicAccuracy) + P(ItemStat.BasicHitRatePct);
            s.SkillAccuracy += R(ItemStat.SkillAccuracy) + P(ItemStat.SkillHitRatePct);
            s.CritChance = Math.Min(StatFormula.MaxCritChance, s.CritChance + StatRatings.CritChance(this[ItemStat.Crit]) + P(ItemStat.CritRatePct));
            s.BasicCritChance += R(ItemStat.BasicCrit) + P(ItemStat.BasicCritRatePct);
            s.SkillCritChance += R(ItemStat.SkillCrit) + P(ItemStat.SkillCritRatePct);
            s.CritMultiplier += P(ItemStat.CritDamagePct);
            s.Maximize += P(ItemStat.MaximizePct);
            s.AttackInterval /= 1f + Math.Max(0f, P(ItemStat.AttackSpeedPct));
            s.CastSpeed += P(ItemStat.CastSpeedPct);
            s.StatusHit += P(ItemStat.StatusHitPct);

            // 방어
            s.Defense = (s.Defense + this[ItemStat.Defense]) * (1f + P(ItemStat.DefensePct));
            s.BasicDefenseBonus += P(ItemStat.BasicDefensePct);
            s.SkillDefenseBonus += P(ItemStat.SkillDefensePct);
            s.BasicAttackIgnore += this[ItemStat.BasicAttackIgnore];
            s.SkillAttackIgnore += this[ItemStat.SkillAttackIgnore];
            s.AttackIgnore = Math.Min(ItemStats.MaxAttackIgnore, s.AttackIgnore + P(ItemStat.AttackIgnorePct));
            s.PvpAttack += P(ItemStat.PvpAttackPct);
            s.PvpDefense += P(ItemStat.PvpDefensePct);
            s.BasicDefense += this[ItemStat.BasicDefense];
            s.SkillDefense += this[ItemStat.SkillDefense];
            s.DamageReduction = Math.Min(ItemStats.MaxDamageReduction, s.DamageReduction + P(ItemStat.DamageReductionPct));
            s.BasicDamageReduction += P(ItemStat.BasicDamageReductionPct);
            s.SkillDamageReduction += P(ItemStat.SkillDamageReductionPct);
            s.Evasion += StatRatings.Evasion(this[ItemStat.Evasion]) + P(ItemStat.EvasionRatePct);
            s.BasicEvasion += R(ItemStat.BasicEvasion) + P(ItemStat.BasicEvasionRatePct);
            s.SkillEvasion += R(ItemStat.SkillEvasion) + P(ItemStat.SkillEvasionRatePct);
            s.CritResist += R(ItemStat.CritResist);
            s.BasicCritResist += R(ItemStat.BasicCritResist);
            s.SkillCritResist += R(ItemStat.SkillCritResist);
            s.CritDamageReduction += P(ItemStat.CritDamageReductionPct);
            s.StatusResist += P(ItemStat.StatusResistPct);
            s.StatusDurationReduction = Math.Min(ItemStats.MaxStatusDurationReduction, s.StatusDurationReduction + P(ItemStat.StatusDurationReductionPct));

            // 보조
            s.MaxHealth = (s.MaxHealth + this[ItemStat.MaxHealth]) * (1f + P(ItemStat.MaxHealthPct));
            s.HpRegen += P(ItemStat.HpRegenPct);
            s.MpRegen += P(ItemStat.MpRegen);
            s.HealingReceived += P(ItemStat.HealingReceivedPct);
            s.PotionHeal += P(ItemStat.PotionHealPct);
            s.PotionHealFlat += this[ItemStat.PotionHealFlat];
            s.HpRegenFlat += this[ItemStat.HpRegenFlat];
            s.MpRegenFlat += this[ItemStat.MpRegenFlat];
            s.ManaCostReduction = Math.Min(ItemStats.MaxManaCostReduction, s.ManaCostReduction + P(ItemStat.ManaCostReductionPct));
            s.CooldownReduction = Math.Min(ItemStats.MaxCooldownReduction, s.CooldownReduction + P(ItemStat.CooldownReductionPct));
            s.MoveSpeed = (s.MoveSpeed + Math.Max(0f, StatRatings.MoveSpeed(this[ItemStat.MoveSpeed]))) * (1f + P(ItemStat.MoveSpeedPct));
            s.Lifesteal += P(ItemStat.LifestealPct);
            s.ExpGain += P(ItemStat.ExpGainPct);
            s.GoldGain += P(ItemStat.GoldGainPct);
            s.DropRate += P(ItemStat.DropRatePct);
            return s;
        }
    }
}
