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
        /// <summary>Removed (별자리술사 별 설치, 2026-12; 성좌 잇기 is a plain <see cref="Line"/> now): kept so the saved enum numbers of later shapes stay the same. Casting it does nothing.</summary>
        Constellation,
        /// <summary>추적자: place a trap (Radius) at the aimed point; triggers once on the first enemy to enter.</summary>
        Trap,
        /// <summary>샘지기: place a healing zone (Radius) at the caster; heals allies inside every TickInterval.</summary>
        HealingWell,
        /// <summary>샘지기: heal allies within Radius (DamageMultiplier × Attack) and apply the on-hit status to them.</summary>
        Blessing,
        /// <summary>연속 돌진: Count dashes of Range metres in a row, each re-aimed at the nearest enemy and hitting for DamageMultiplier.</summary>
        ChainDash,
        /// <summary>다단 낙하: Count hits of DamageMultiplier on a ground circle (Radius) fixed at the cast point, spread evenly over Duration.</summary>
        MultiFall,
        /// <summary>순간이동: instantly MoveDistance metres away from the nearest enemy within Range (facing when none; Range is also the 자동 사용 trigger distance), stopping at walls / arena edge / 사냥 기준점 range; shield = max HP × DamageMultiplier for Duration.</summary>
        Blink,
        /// <summary>연쇄: hit the aimed enemy (≤ Range), then jump to the nearest other enemy within Radius of the last one, Count more times; DamageMultiplier each.</summary>
        Chain,
        /// <summary>후방 돌진: shoot the aimed enemy (≤ Range) for DamageMultiplier, then retreat MoveDistance metres directly away from it (same limits as <see cref="Blink"/>). Radius = 자동 사용 trigger distance (enemy this close).</summary>
        BackDash,
        /// <summary>단일 + 폭발: hit the aimed enemy (≤ Range) for DamageMultiplier, then everyone else within Radius of it for BonusMultiplier (DamageMultiplier when 0).</summary>
        SingleBlast,
        /// <summary>자기 강화: applies Status (StatusDuration, StatusMagnitude) to the caster only.</summary>
        SelfBuff,
    }

    [CreateAssetMenu(menuName = "ProjectJ/Skill Data", fileName = "SkillData")]
    public sealed class SkillData : ScriptableObject
    {
        public string Id = "skill";
        public string DisplayName = "Skill";
        public SkillShape Shape = SkillShape.Circle;
        [Min(1)] public int UnlockLevel = 1;
        [Min(0f)] public float Cooldown = 5f;
        [Tooltip("MP per cast. -1 = automatic: 4 + 1.6 × cooldown (rounded).")]
        public int ManaCost = -1;
        [Tooltip("Damage multiplier (heal multiplier for heals, max-HP fraction for shields).")]
        [Min(0f)] public float DamageMultiplier = 1f;
        [Tooltip("Shape-specific extra: guard-gauge bonus.")]
        [Min(0f)] public float BonusMultiplier;
        [Tooltip("Search/cast range or dash/line length.")]
        [Min(0f)] public float Range = 3f;
        [Tooltip("Area radius or line/dash half-width.")]
        [Min(0f)] public float Radius = 2f;

        [Header("Status applied to each target hit (allies for Blessing)")]
        public StatusKind Status = StatusKind.None;
        [Min(0f)] public float StatusDuration;
        public float StatusMagnitude;

        [Header("Placed objects (traps, wells, shields)")]
        [Tooltip("Lifetime of what the skill leaves behind.")]
        [Min(0f)] public float Duration;
        [Min(0.1f)] public float TickInterval = 0.5f;
        [Tooltip("별자리술사 연출: star-shaped flash where a ground circle lands, or stars lighting up in turn along a line. No gameplay effect.")]
        public bool StarFlash;
        [Tooltip("샘지기: stronger when used in/on one of the caster's healing wells (×1.3 damage; ground circles also ×1.5 radius).")]
        public bool WellEmpowered;

        [Header("확장 (각성 · 스킬 확장 ②)")]
        [Tooltip("ChainDash: dashes. MultiFall: hits. Chain: extra targets.")]
        [Min(1)] public int Count = 1;
        [Tooltip("Blink / BackDash: metres moved.")]
        [Min(0f)] public float MoveDistance;
        [Tooltip("Line: seconds until the same line is struck again (0 = no echo).")]
        [Min(0f)] public float EchoDelay;
        [Tooltip("Line: the echo hit's share of DamageMultiplier.")]
        [Min(0f)] public float EchoMultiplier;
        [Tooltip("Circle / GroundCircle / GuardRelease: allies within Radius regain this share of their max HP.")]
        [Min(0f)] public float AllyHealFraction;
        [Tooltip("HealingWell: the well follows the caster instead of staying where it was cast.")]
        public bool FollowOwner;

        [Header("각성 스킬 · 복합 효과 (각성 · 스킬 확장 ③)")]
        [Tooltip("0 = 일반 스킬(스킬서). 1 / 2 = 각성 1차 / 2차 스킬: 스킬서 없음, 저장된 각성 단계가 이 값 이상일 때만 사용.")]
        [Range(0, 2)] public int AwakeningStage;
        [Tooltip("Applied to the caster after a successful cast (on top of Status, which hits the targets). StatusKind.None = nothing.")]
        public StatusKind SelfStatus = StatusKind.None;
        [Min(0f)] public float SelfStatusDuration;
        public float SelfStatusMagnitude;
        [Tooltip("Circle with FollowOwner + Duration: also leaves a 따라다니는 샘 that heals this multiplier of the caster's attack every TickInterval.")]
        [Min(0f)] public float WellHeal;

        public Color EffectColor = Color.white;

        public bool IsAwakening => AwakeningStage > 0;

        public int EffectiveManaCost => ManaCost >= 0 ? ManaCost : Mathf.RoundToInt(4f + 1.6f * Cooldown);
    }
}
