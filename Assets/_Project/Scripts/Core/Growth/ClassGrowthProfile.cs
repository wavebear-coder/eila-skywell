using System;
using ProjectJ.Core.Combat;

namespace ProjectJ.Core.Growth
{
    /// <summary>
    /// GDD §5: a class's Lv.1 combat stats plus automatic growth per level. Only the basics grow with level —
    /// 공격력, 방어력, 최대 HP, 최대 MP, 명중, 회피 (and the healer's 회복량); everything else comes from equipment.
    /// </summary>
    [Serializable]
    public struct ClassGrowthProfile
    {
        /// <summary>Stats at Lv.1 without equipment.</summary>
        public CombatStats BaseCombat;
        public float AttackPerLevel;
        public float DefensePerLevel;
        public float HealthPerLevel;
        public float BaseMana;
        public float ManaPerLevel;
        /// <summary>명중 / 회피 ratings per level (10 = 1%).</summary>
        public float AccuracyPerLevel;
        public float EvasionPerLevel;
        /// <summary>Heal multiplier at Lv.1 and its growth (샘지기 grows fastest).</summary>
        public float BaseHealPower;
        public float HealPowerPerLevel;
    }
}
