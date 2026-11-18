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
        public float HealthPerLevel;
    }
}
