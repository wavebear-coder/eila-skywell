using System.Collections.Generic;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>추적자: arms shortly after placement, springs on the first enemy inside Radius, hitting all enemies in it.</summary>
    public sealed class TrapZone : MonoBehaviour
    {
        private const float ArmDelay = 0.3f;
        private readonly List<Combatant> _hits = new List<Combatant>();
        private Combatant _owner;
        private SkillData _skill;
        private float _armedAt, _expiresAt;
        private SpriteRenderer _view;

        public bool IsSpent { get; private set; }

        public static TrapZone Place(Combatant owner, SkillData skill, Vector3 position)
        {
            var go = new GameObject($"Trap ({skill.Id})");
            go.transform.position = new Vector3(position.x, 0f, position.z);
            var trap = go.AddComponent<TrapZone>();
            trap._owner = owner;
            trap._skill = skill;
            trap._armedAt = Time.time + ArmDelay;
            trap._expiresAt = Time.time + Mathf.Max(0.5f, skill.Duration);
            var c = skill.EffectColor;
            trap._view = GroundDecal.Disc(go.transform, go.transform.position, skill.Radius * 2f, new Color(c.r, c.g, c.b, 0.35f), PlaceholderSprites.Ring);
            return trap;
        }

        private void Update()
        {
            if (IsSpent) return;
            if (_owner == null || Time.time >= _expiresAt)
            {
                Despawn();
                return;
            }
            if (Time.time < _armedAt) return;

            CombatantRegistry.FindEnemiesInRadius(_owner, transform.position, _skill.Radius, _hits);
            if (_hits.Count == 0) return;
            foreach (var h in _hits)
            {
                CombatService.Hit(_owner, h, _skill.DamageMultiplier);
                CombatService.ApplyStatus(_skill, h, _owner);
            }
            GroundEffect.Spawn(transform.position, _skill.Radius * 2.2f, _skill.EffectColor, 0.5f);
            Despawn();
        }

        public void Despawn()
        {
            IsSpent = true;
            Destroy(gameObject);
        }
    }
}
