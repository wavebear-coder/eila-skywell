using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>샘지기: heals every ally (owner included) standing inside Radius each TickInterval, for Duration.</summary>
    public sealed class HealingWellZone : MonoBehaviour
    {
        private Combatant _owner;
        private SkillData _skill;
        private float _nextTick, _expiresAt;
        private SpriteRenderer _view;
        private Color _color;

        public bool IsExpired => Time.time >= _expiresAt;
        public float Radius => _skill != null ? _skill.Radius : 0f;

        public static HealingWellZone Place(Combatant owner, SkillData skill, Vector3 position)
        {
            var go = new GameObject($"Well ({skill.Id})");
            go.transform.position = new Vector3(position.x, 0f, position.z);
            var well = go.AddComponent<HealingWellZone>();
            well._owner = owner;
            well._skill = skill;
            well._nextTick = Time.time; // first pulse immediately
            well._expiresAt = Time.time + Mathf.Max(0.5f, skill.Duration);
            well._color = skill.EffectColor;
            well._follow = skill.FollowOwner;
            well._view = GroundDecal.Disc(go.transform, go.transform.position, skill.Radius * 2f, well._color);
            return well;
        }

        private bool _follow;

        private void Update()
        {
            if (_owner == null || IsExpired)
            {
                Destroy(gameObject);
                return;
            }
            // 따라다니는 샘: stays under its owner.
            if (_follow) transform.position = new Vector3(_owner.transform.position.x, 0f, _owner.transform.position.z);

            float pulse = 0.25f + 0.1f * Mathf.Sin(Time.time * 6f);
            _view.color = new Color(_color.r, _color.g, _color.b, pulse);

            if (Time.time < _nextTick) return;
            _nextTick += _skill.TickInterval;
            float rSq = _skill.Radius * _skill.Radius;
            foreach (var c in CombatantRegistry.Combatants)
            {
                if (c.IsDead || !_owner.IsAllyOf(c)) continue;
                if (CombatantRegistry.FlatSqrDistance(transform.position, c.transform.position) <= rSq)
                    CombatService.Heal(_owner, c, _skill.Shape == SkillShape.HealingWell ? _skill.DamageMultiplier : _skill.WellHeal);
            }
        }
    }
}
