using ProjectJ.Core.Combat;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    public enum SkillShape
    {
        /// <summary>Dash forward Range metres, hitting everything within Radius of the path.</summary>
        Dash,
        /// <summary>Hit everything within Radius around the caster.</summary>
        Circle,
        /// <summary>Hit the nearest enemy within Range. Fails (no cooldown) if none.</summary>
        SingleTarget,
        /// <summary>Hit everything within Radius of a point: the aimed enemy (≤ Range) or Range ahead.</summary>
        GroundCircle,
        /// <summary>Piercing line from the caster, Range long, Radius half-width.</summary>
        Line,
        /// <summary>방벽수: shield = MaxHealth × DamageMultiplier (+ BonusMultiplier × guard gauge, consumed).</summary>
        ShieldSelf,
        /// <summary>방벽수: Circle whose multiplier grows by BonusMultiplier × guard gauge (consumed).</summary>
        GuardRelease,
        /// <summary>별자리술사: hit along lines between placed stars (DamageMultiplier) and inside their polygon (BonusMultiplier). Needs ≥ 2 stars.</summary>
        Constellation,
        /// <summary>추적자: place a trap (Radius) at the aimed point; triggers once on the first enemy to enter.</summary>
        Trap,
        /// <summary>샘지기: place a healing zone (Radius) at the caster; heals allies inside every TickInterval.</summary>
        HealingWell,
        /// <summary>샘지기: heal allies within Radius (DamageMultiplier × Attack) and apply the on-hit status to them.</summary>
        Blessing,
    }

    public enum ComboRole
    {
        None,
        Builder,
        Finisher,
    }

    [CreateAssetMenu(menuName = "ProjectJ/Skill Data", fileName = "SkillData")]
    public sealed class SkillData : ScriptableObject
    {
        public string Id = "skill";
        public string DisplayName = "Skill";
        public SkillShape Shape = SkillShape.Circle;
        public ComboRole Combo = ComboRole.None;
        [Min(1)] public int UnlockLevel = 1;
        [Min(0f)] public float Cooldown = 5f;
        [Tooltip("MP per cast. -1 = automatic: 4 + 1.6 × cooldown (rounded).")]
        public int ManaCost = -1;
        [Tooltip("Damage multiplier (heal multiplier for heals, max-HP fraction for shields).")]
        [Min(0f)] public float DamageMultiplier = 1f;
        [Tooltip("Shape-specific extra: guard-gauge bonus, constellation area multiplier.")]
        [Min(0f)] public float BonusMultiplier;
        [Tooltip("Search/cast range or dash/line length.")]
        [Min(0f)] public float Range = 3f;
        [Tooltip("Area radius or line/dash half-width.")]
        [Min(0f)] public float Radius = 2f;

        [Header("Status applied to each target hit (allies for Blessing)")]
        public StatusKind Status = StatusKind.None;
        [Min(0f)] public float StatusDuration;
        public float StatusMagnitude;

        [Header("Placed objects (stars, traps, wells, shields)")]
        [Tooltip("Lifetime of what the skill leaves behind.")]
        [Min(0f)] public float Duration;
        [Min(0.1f)] public float TickInterval = 0.5f;
        [Tooltip("별자리술사: also place a star where it lands.")]
        public bool PlacesStar;
        [Tooltip("샘지기: stronger when used in/on one of the caster's healing wells (×1.3 damage; ground circles also ×1.5 radius).")]
        public bool WellEmpowered;

        public Color EffectColor = Color.white;

        public int EffectiveManaCost => ManaCost >= 0 ? ManaCost : Mathf.RoundToInt(4f + 1.6f * Cooldown);
    }
}
