using UnityEngine;

namespace ProjectJ.Gameplay
{
    public enum SkillShape
    {
        /// <summary>Dash forward, hitting everything along the path.</summary>
        Dash,
        /// <summary>Hit everything within Radius around the caster.</summary>
        Circle,
        /// <summary>Hit the nearest enemy within Range. Fails (no cooldown) if none.</summary>
        SingleTarget,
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
        [Min(0f)] public float Cooldown = 5f;
        [Min(0f)] public float DamageMultiplier = 1f;
        [Tooltip("SingleTarget: search range. Dash: dash distance.")]
        [Min(0f)] public float Range = 3f;
        [Tooltip("Circle: radius. Dash: hit width (half).")]
        [Min(0f)] public float Radius = 2f;
        public Color EffectColor = Color.white;
    }
}
