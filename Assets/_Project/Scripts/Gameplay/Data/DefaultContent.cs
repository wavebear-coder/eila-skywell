using ProjectJ.Core.Combat;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>
    /// Phase 1 default tuning. Single source of truth for both the editor scene builder (saved as assets)
    /// and runtime fallbacks (tests, missing references).
    /// </summary>
    public static class DefaultContent
    {
        public static CharacterData CreateBladeDancer()
        {
            var d = ScriptableObject.CreateInstance<CharacterData>();
            d.name = "BladeDancer";
            d.DisplayName = "칼날무희";
            d.Stats = new CombatStats
            {
                MaxHealth = 320f, Attack = 28f, Defense = 10f, CritChance = 0.15f, CritMultiplier = 1.6f,
                MoveSpeed = 4.75f, AttackRange = 1.6f, AttackInterval = 0.7f,
            };
            d.PlaceholderColor = new Color(0.86f, 0.32f, 0.38f);
            d.Scale = 1f;
            return d;
        }

        public static CharacterData CreateMossBlob()
        {
            var d = ScriptableObject.CreateInstance<CharacterData>();
            d.name = "MossBlob";
            d.DisplayName = "이끼방울";
            d.Stats = new CombatStats
            {
                MaxHealth = 120f, Attack = 9f, Defense = 5f, CritChance = 0.05f, CritMultiplier = 1.5f,
                MoveSpeed = 2.85f, AttackRange = 1.3f, AttackInterval = 1.4f,
            };
            d.AggroRange = 6f;
            d.LeashRange = 12f;
            d.PlaceholderColor = new Color(0.42f, 0.72f, 0.36f);
            d.Scale = 0.8f;
            return d;
        }

        public static SkillData[] CreateBladeDancerSkills() => new[]
        {
            Skill("bd_gale_slash", "질풍베기", SkillShape.Dash, ComboRole.Builder, cooldown: 4f, mult: 1.4f, range: 4f, radius: 1.2f,
                new Color(0.55f, 0.85f, 1f)),
            Skill("bd_whirl_dance", "회오리춤", SkillShape.Circle, ComboRole.Builder, cooldown: 6f, mult: 1.1f, range: 0f, radius: 2.5f,
                new Color(1f, 0.8f, 0.35f)),
            Skill("bd_falling_petal", "낙화일섬", SkillShape.SingleTarget, ComboRole.Finisher, cooldown: 8f, mult: 2.2f, range: 3f, radius: 0f,
                new Color(1f, 0.45f, 0.6f)),
        };

        private static SkillData Skill(string id, string displayName, SkillShape shape, ComboRole combo,
            float cooldown, float mult, float range, float radius, Color color)
        {
            var s = ScriptableObject.CreateInstance<SkillData>();
            s.name = id;
            s.Id = id;
            s.DisplayName = displayName;
            s.Shape = shape;
            s.Combo = combo;
            s.Cooldown = cooldown;
            s.DamageMultiplier = mult;
            s.Range = range;
            s.Radius = radius;
            s.EffectColor = color;
            return s;
        }
    }
}
