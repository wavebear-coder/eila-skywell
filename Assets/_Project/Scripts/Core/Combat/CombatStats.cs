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
