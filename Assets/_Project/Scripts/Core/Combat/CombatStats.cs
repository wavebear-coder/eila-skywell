using System;

namespace ProjectJ.Core.Combat
{
    /// <summary>Raw combat numbers for a character. Plain data; tuned via CharacterData assets.</summary>
    [Serializable]
    public struct CombatStats
    {
        public float MaxHealth;
        public float Attack;
        public float Defense;
        /// <summary>0..1 probability of a critical hit.</summary>
        public float CritChance;
        /// <summary>Damage multiplier on critical hit (e.g. 1.5).</summary>
        public float CritMultiplier;
        public float MoveSpeed;
        public float AttackRange;
        /// <summary>Seconds between basic attacks.</summary>
        public float AttackInterval;
        /// <summary>명중 as a 0..1 fraction (cancels the target's evasion).</summary>
        public float Accuracy;
        /// <summary>회피 as a 0..1 fraction (chance attacks miss, before the attacker's accuracy).</summary>
        public float Evasion;
        /// <summary>스킬 피해 bonus (0.05 = +5%).</summary>
        public float SkillDamage;
        /// <summary>일반 공격 피해 bonus (0.05 = +5%).</summary>
        public float BasicAttackDamage;
        /// <summary>재사용 대기시간 감소 (fraction, capped).</summary>
        public float CooldownReduction;
        /// <summary>받는 피해 감소 (fraction, capped).</summary>
        public float DamageReduction;
        /// <summary>흡혈: fraction of basic-attack damage healed.</summary>
        public float Lifesteal;
        /// <summary>HP 재생: fraction of max HP restored once every RegenPeriodSeconds (5 s).</summary>
        public float HpRegen;
        /// <summary>MP 재생: fraction of max MP restored once every RegenPeriodSeconds (5 s).</summary>
        public float MpRegen;

        // ---- 세부 능력치 (GDD §5.2). Probabilities / percents are fractions (0.05 = 5%). ----
        public float BasicAttackPower;
        public float SkillAttackPower;
        /// <summary>피해량 증가 (all hits).</summary>
        public float DamageBonus;
        /// <summary>Extra damage on targets that are stunned, rooted or slowed.</summary>
        public float StatusTargetDamage;
        public float BossDamage;
        /// <summary>관통: flat defense ignored (after % ignore).</summary>
        public float Penetration;
        public float BasicArmorIgnore;
        public float SkillArmorIgnore;
        /// <summary>Extra 명중 for basic attacks / skills (added to <see cref="Accuracy"/>).</summary>
        public float BasicAccuracy;
        public float SkillAccuracy;
        /// <summary>Extra crit chance for basic attacks / skills (added to <see cref="CritChance"/>).</summary>
        public float BasicCritChance;
        public float SkillCritChance;
        /// <summary>극대화 chance: the damage roll is forced to its maximum and gains +20%.</summary>
        public float Maximize;
        /// <summary>스킬 시전 속도: shortens the delay between skills.</summary>
        public float CastSpeed;
        /// <summary>상태이상 적중률: cancels the target's 상태이상 저항.</summary>
        public float StatusHit;

        public float BasicDefense;
        public float SkillDefense;
        public float BasicDamageReduction;
        public float SkillDamageReduction;
        public float BasicEvasion;
        public float SkillEvasion;
        /// <summary>치명타 저항 (lowers the attacker's crit chance).</summary>
        public float CritResist;
        public float BasicCritResist;
        public float SkillCritResist;
        /// <summary>Lowers the attacker's crit multiplier (never below ×1).</summary>
        public float CritDamageReduction;
        /// <summary>Chance to shrug off 기절·속박·둔화 (minus the attacker's 상태이상 적중률).</summary>
        public float StatusResist;
        public float StatusDurationReduction;

        // ---- 코스튬 옵션 ----
        /// <summary>Flat defense ignored by basic attacks / skills (on top of 관통).</summary>
        public float BasicPenetration;
        public float SkillPenetration;
        /// <summary>일반 / 스킬 공격력 증가율: multiplies (공격력 + kind power) on that kind of hit.</summary>
        public float BasicPowerBonus;
        public float SkillPowerBonus;
        /// <summary>일반 / 스킬 방어력 증가율: multiplies (방어력 + kind defense) against that kind of hit.</summary>
        public float BasicDefenseBonus;
        public float SkillDefenseBonus;
        /// <summary>일반 / 스킬 공격력 무시: lowers the attacker's attack power against you (before defense).</summary>
        public float BasicAttackIgnore;
        public float SkillAttackIgnore;
        /// <summary>공격력 무시율: share of the attacker's attack power ignored on every hit against you.</summary>
        public float AttackIgnore;
        /// <summary>PvP 공격력 / 방어력 (fractions): damage dealt to / taken from players only (<see cref="PvpRules.DamageScale"/>).</summary>
        public float PvpAttack;
        public float PvpDefense;
        /// <summary>Flat HP added to every HP potion.</summary>
        public float PotionHealFlat;
        /// <summary>Flat HP / MP restored every natural-regen pulse (15 s).</summary>
        public float HpRegenFlat;
        public float MpRegenFlat;

        public float HealingReceived;
        public float PotionHeal;
        public float ManaCostReduction;
        public float ExpGain;
        public float GoldGain;
        public float DropRate;

        public static CombatStats Default => new CombatStats
        {
            MaxHealth = 100f,
            Attack = 10f,
            Defense = 0f,
            CritChance = 0.1f,
            CritMultiplier = 1.5f,
            MoveSpeed = 4f,
            AttackRange = 1.5f,
            AttackInterval = 1f,
        };
    }
}
