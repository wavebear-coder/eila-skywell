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
