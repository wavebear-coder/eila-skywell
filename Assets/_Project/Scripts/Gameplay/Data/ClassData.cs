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
        /// <summary>Removed (칼날무희 연계 콤보, 2026-11): kept so the saved enum numbers of later mechanics stay the same.</summary>
        Combo,
        Guard,
        /// <summary>Removed (별자리술사 별 설치, 2026-12): kept so the saved enum numbers of later mechanics stay the same.</summary>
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

        [Tooltip("Presentation + Lv.1 combat stats without equipment.")]
        public CharacterData Body;

        [Header("Growth per level (GDD §5: automatic, no stat points)")]
        public float AttackPerLevel = 5f;
        public float DefensePerLevel = 0.3f;
        public float HealthPerLevel = 20f;
        public float BaseMana = 70f;
        public float ManaPerLevel = 7f;
        [Tooltip("명중 / 회피 rating per level (10 = 1%).")]
        public float AccuracyPerLevel = 2f;
        public float EvasionPerLevel = 2f;
        [Tooltip("회복량 multiplier at Lv.1 and per level.")]
        public float BaseHealPower = 1f;
        public float HealPowerPerLevel = 0.005f;

        [Header("Basic attack")]
        [Tooltip("Ranged basic attacks draw a tracer instead of a melee punch.")]
        public bool RangedBasicAttack;

        [Header("Skills (slot order). Unlocked by SkillData.UnlockLevel.")]
        public SkillData[] Skills;

        public ClassGrowthProfile ToProfile() => new ClassGrowthProfile
        {
            BaseCombat = Body != null ? Body.Stats : CombatStats.Default,
            AttackPerLevel = AttackPerLevel,
            DefensePerLevel = DefensePerLevel,
            HealthPerLevel = HealthPerLevel,
            BaseMana = BaseMana,
            ManaPerLevel = ManaPerLevel,
            AccuracyPerLevel = AccuracyPerLevel,
            EvasionPerLevel = EvasionPerLevel,
            BaseHealPower = BaseHealPower,
            HealPowerPerLevel = HealPowerPerLevel,
        };

        public Color Color => Body != null ? Body.PlaceholderColor : Color.white;
    }
}
