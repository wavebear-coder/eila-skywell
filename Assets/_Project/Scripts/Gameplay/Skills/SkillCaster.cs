using System;
using System.Collections;
using System.Collections.Generic;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Spatial;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectJ.Gameplay
{
    public enum CastResult
    {
        Success,
        OnCooldown,
        NoTarget,
        Unavailable,
    }

    /// <summary>
    /// Casts the player's skill slots (UI buttons or keys 1–3), runs the shape logic and feeds the combo tracker.
    /// </summary>
    [RequireComponent(typeof(Combatant), typeof(PlayerController))]
    public sealed class SkillCaster : MonoBehaviour
    {
        private const float DashDuration = 0.15f;

        public event Action<int, CastResult> CastAttempted;

        private readonly List<Combatant> _hits = new List<Combatant>();
        private SkillData[] _skills = Array.Empty<SkillData>();
        private CooldownTimer[] _cooldowns = Array.Empty<CooldownTimer>();
        private Combatant _self;
        private PlayerController _player;
        private CharacterController _body;

        public ComboTracker Combo { get; } = new ComboTracker();
        public IReadOnlyList<SkillData> Skills => _skills;

        public void SetSkills(SkillData[] skills)
        {
            _skills = skills ?? Array.Empty<SkillData>();
            _cooldowns = new CooldownTimer[_skills.Length];
            for (int i = 0; i < _skills.Length; i++) _cooldowns[i] = new CooldownTimer(_skills[i] != null ? _skills[i].Cooldown : 0f);
        }

        public float CooldownFraction(int slot) => Valid(slot) ? _cooldowns[slot].RemainingFraction(Time.time) : 0f;
        public float CooldownRemaining(int slot) => Valid(slot) ? _cooldowns[slot].Remaining(Time.time) : 0f;
        public int ComboStage => Combo.GetStage(Time.time);

        private bool Valid(int slot) => slot >= 0 && slot < _skills.Length && _skills[slot] != null;

        private void Awake()
        {
            _self = GetComponent<Combatant>();
            _player = GetComponent<PlayerController>();
            _body = GetComponent<CharacterController>();
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.digit1Key.wasPressedThisFrame || kb.jKey.wasPressedThisFrame) TryCast(0);
            if (kb.digit2Key.wasPressedThisFrame || kb.kKey.wasPressedThisFrame) TryCast(1);
            if (kb.digit3Key.wasPressedThisFrame || kb.lKey.wasPressedThisFrame) TryCast(2);
        }

        public CastResult TryCast(int slot)
        {
            var result = Cast(slot);
            CastAttempted?.Invoke(slot, result);
            return result;
        }

        private CastResult Cast(int slot)
        {
            if (!Valid(slot) || _self.IsDead || _player.IsLocked) return CastResult.Unavailable;
            var skill = _skills[slot];
            float now = Time.time;
            if (!_cooldowns[slot].IsReady(now)) return CastResult.OnCooldown;

            // Aim at the current/nearest enemy if one is close; otherwise use current facing.
            var aim = _player.CurrentTarget != null && !_player.CurrentTarget.IsDead
                ? _player.CurrentTarget
                : CombatantRegistry.FindNearestEnemy(_self, Mathf.Max(skill.Range, skill.Radius) + 2f);
            if (aim != null)
            {
                var dir = CombatService.FlatDirection(transform.position, aim.transform.position);
                if (dir != Vector3.zero) _self.Facing = dir;
            }

            switch (skill.Shape)
            {
                case SkillShape.SingleTarget:
                {
                    var target = CombatantRegistry.FindNearestEnemy(_self, skill.Range);
                    if (target == null) return CastResult.NoTarget;
                    _cooldowns[slot].TryTrigger(now);
                    float mult = skill.DamageMultiplier * (skill.Combo == ComboRole.Finisher ? Combo.ConsumeFinisher(now) : 1f);
                    _self.Facing = CombatService.FlatDirection(transform.position, target.transform.position);
                    _self.NotifyAttacked();
                    CombatService.Hit(_self, target, mult);
                    GroundEffect.Spawn(target.transform.position, 1.6f + (mult - skill.DamageMultiplier), skill.EffectColor, 0.45f);
                    RegisterCombo(skill, 1, now);
                    return CastResult.Success;
                }
                case SkillShape.Circle:
                {
                    _cooldowns[slot].TryTrigger(now);
                    _self.NotifyAttacked();
                    CombatantRegistry.FindEnemiesInRadius(_self, transform.position, skill.Radius, _hits);
                    float mult = ComboMultiplier(skill, now);
                    foreach (var h in _hits) CombatService.Hit(_self, h, mult);
                    GroundEffect.Spawn(transform.position, skill.Radius * 2f, skill.EffectColor);
                    RegisterCombo(skill, _hits.Count, now);
                    return CastResult.Success;
                }
                case SkillShape.Dash:
                {
                    _cooldowns[slot].TryTrigger(now);
                    _self.NotifyAttacked();
                    StartCoroutine(DashRoutine(skill, now));
                    return CastResult.Success;
                }
                default:
                    return CastResult.Unavailable;
            }
        }

        private IEnumerator DashRoutine(SkillData skill, float castTime)
        {
            _player.LockFor(DashDuration + 0.05f);
            Vector3 start = transform.position;
            Vector3 dir = _self.Facing.sqrMagnitude > 1e-4f ? _self.Facing.normalized : Vector3.forward;
            float speed = skill.Range / DashDuration;
            _self.IsMoving = true;

            for (float t = 0f; t < DashDuration; t += Time.deltaTime)
            {
                _body.Move(dir * (speed * Time.deltaTime) + Vector3.down * 0.5f * Time.deltaTime);
                yield return null;
            }
            _self.IsMoving = false;

            Vector3 end = transform.position;
            _hits.Clear();
            foreach (var c in CombatantRegistry.Combatants)
            {
                if (c.IsDead || !_self.IsEnemyOf(c)) continue;
                var p = c.transform.position;
                if (Geometry2D.DistancePointToSegment(p.x, p.z, start.x, start.z, end.x, end.z) <= skill.Radius) _hits.Add(c);
            }
            float mult = ComboMultiplier(skill, castTime);
            foreach (var h in _hits) CombatService.Hit(_self, h, mult);
            GroundEffect.SpawnLine(start, end, skill.Radius * 2f, skill.EffectColor);
            RegisterCombo(skill, _hits.Count, castTime);
        }

        private float ComboMultiplier(SkillData skill, float now) =>
            skill.DamageMultiplier * (skill.Combo == ComboRole.Finisher ? Combo.ConsumeFinisher(now) : 1f);

        private void RegisterCombo(SkillData skill, int hitCount, float now)
        {
            if (skill.Combo == ComboRole.Builder && hitCount > 0) Combo.RegisterBuilder(skill.Id, now);
        }
    }
}
