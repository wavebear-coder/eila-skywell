using ProjectJ.Core.Combat;
using ProjectJ.Core.Growth;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>GDD §4. Order matches the class-select panel.</summary>
    public enum ClassId
    {
        Bulwark,      // 방벽수
        BladeDancer,  // 칼날무희
        Astromancer,  // 별자리술사
        Tracker,      // 추적자
        Wellkeeper,   // 샘지기
    }

    /// <summary>Which class mechanic the HUD shows next to the skills.</summary>
    public enum ClassMechanic
    {
        None,
        Combo,
        Guard,
        Stars,
        Traps,
        Wells,
    }

    [CreateAssetMenu(menuName = "ProjectJ/Class Data", fileName = "ClassData")]
    public sealed class ClassData : ScriptableObject
    {
        public ClassId Id;
        public string DisplayName = "Class";
        [Tooltip("Short role label for the class-select panel.")]
        public string Role = "";
        public ClassMechanic Mechanic;

        [Tooltip("Presentation + base (naked) combat stats. Primary stats are added on top.")]
        public CharacterData Body;

        [Header("Growth")]
        public PrimaryStats BasePrimary;
        public PrimaryStats GrowthPerLevel;
        public float AttackPerStrength;
        public float AttackPerAgility;
        public float AttackPerIntelligence;
        [Tooltip("Attack per 정신 (샘지기).")]
        public float AttackPerSpirit;
        public float HealthPerLevel = 15f;

        [Header("Basic attack")]
        [Tooltip("Ranged basic attacks draw a tracer instead of a melee punch.")]
        public bool RangedBasicAttack;

        [Header("Skills (slot order). Unlocked by SkillData.UnlockLevel.")]
        public SkillData[] Skills;

        public ClassGrowthProfile ToProfile() => new ClassGrowthProfile
        {
            BaseCombat = Body != null ? Body.Stats : CombatStats.Default,
            BasePrimary = BasePrimary,
            GrowthPerLevel = GrowthPerLevel,
            AttackPerStrength = AttackPerStrength,
            AttackPerAgility = AttackPerAgility,
            AttackPerIntelligence = AttackPerIntelligence,
            AttackPerSpirit = AttackPerSpirit,
            HealthPerLevel = HealthPerLevel,
        };

        public Color Color => Body != null ? Body.PlaceholderColor : Color.white;
    }
}
