using System;
using ProjectJ.Core.Combat;

namespace ProjectJ.Core.Growth
{
    /// <summary>
    /// Everything about a class that the stat formula needs. Base combat stats are the "naked" values before
    /// primary stats; primaries start at <see cref="BasePrimary"/> and grow by <see cref="GrowthPerLevel"/>.
    /// </summary>
    [Serializable]
    public struct ClassGrowthProfile
    {
        public CombatStats BaseCombat;
        public PrimaryStats BasePrimary;
        public PrimaryStats GrowthPerLevel;
        public float AttackPerStrength;
        public float AttackPerAgility;
        public float AttackPerIntelligence;
        /// <summary>샘지기: 정신 also raises attack (healing and damage grow from one stat).</summary>
        public float AttackPerSpirit;
        public float HealthPerLevel;
    }
}
