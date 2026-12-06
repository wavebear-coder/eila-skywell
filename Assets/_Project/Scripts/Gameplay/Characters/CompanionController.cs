using System;
using System.Collections.Generic;
using ProjectJ.Core.AI;
using ProjectJ.Core.Combat;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>
    /// GDD §9 AI companion. Every frame, in priority order: dodge telegraphed hazards → (healer) heal → use a useful
    /// skill → keep the role's preferred distance from the target and basic-attack.
    /// Tanks and healers stay on the boss; damage dealers kill adds first.
    /// </summary>
    [RequireComponent(typeof(CharacterController), typeof(Combatant))]
    public sealed class CompanionController : MonoBehaviour, ICasterHost
    {
        public CompanionRole Role;
        public bool RangedBasicAttack;
        public Color TracerColor = Color.white;
        /// <summary>The raid boss (main target). Falls back to the nearest enemy.</summary>
        public Func<Combatant> PrimaryTarget;
        /// <summary>Overrides everything while it returns a living target (적대 플레이어 침입: hunt the player).</summary>
        public Func<Combatant> HuntTarget;

        private readonly List<float> _hp = new List<float>();
        private readonly List<bool> _alive = new List<bool>();
        private readonly List<Combatant> _allies = new List<Combatant>();
        private CharacterController _body;
        private Combatant _self;
        private SkillCaster _caster;
        private CooldownTimer _attackTimer;
        private float _lockedUntil, _nextSkillAt;
        private bool _walkingToPatient;

        public Combatant Self => _self;
        public Combatant CurrentTarget { get; private set; }
        public bool IsLocked => Time.time < _lockedUntil;
        public void LockFor(float seconds) => _lockedUntil = Mathf.Max(_lockedUntil, Time.time + seconds);

        public static CompanionRole RoleFor(ClassId id)
        {
            switch (id)
            {
                case ClassId.Bulwark: return CompanionRole.Tank;
                case ClassId.BladeDancer: return CompanionRole.MeleeDamage;
                case ClassId.Wellkeeper: return CompanionRole.Healer;
                default: return CompanionRole.RangedDamage;
            }
        }

        private void Awake()
        {
            _body = GetComponent<CharacterController>();
            _self = GetComponent<Combatant>();
        }

        private void Start()
        {
            _caster = GetComponent<SkillCaster>();
            _attackTimer = new CooldownTimer(_self.Stats.AttackInterval);
        }

        private void Update()
        {
            if (_self.IsDead)
            {
                _self.IsMoving = false;
                CurrentTarget = null;
                return;
            }
            if (IsLocked) return;
            if (!_self.CanAct)
            {
                Stop();
                return;
            }

            // 1. Never stand in a telegraphed hazard.
            if (_self.CanMove && RaidHazard.FindEscape(transform.position, out var escape))
            {
                Move(escape, true);
                return;
            }

            CurrentTarget = ChooseTarget();

            // 2–3. Heal or use a skill (at most one cast every 0.35 s so actions read clearly).
            //     Walking to a patient is not a cast: keep walking every frame until in range.
            if (_caster != null && (Time.time >= _nextSkillAt || _walkingToPatient))
            {
                _walkingToPatient = false;
                if (TryUseSkill())
                {
                    if (!_walkingToPatient) _nextSkillAt = Time.time + 0.35f;
                    return;
                }
            }

            // 4. Position and basic attack.
            if (CurrentTarget == null)
            {
                Stop();
                return;
            }
            float distance = CombatantRegistry.FlatDistance(transform.position, CurrentTarget.transform.position);
            Vector3 toTarget = CombatService.FlatDirection(transform.position, CurrentTarget.transform.position);
            float preferred = CompanionTactics.PreferredDistance(Role, _self.Stats.AttackRange);
            if (distance > preferred && _self.CanMove)
            {
                Move(toTarget);
                if (distance > _self.Stats.AttackRange) return;
            }
            else Stop();

            if (toTarget != Vector3.zero) _self.Facing = toTarget;
            if (distance > _self.Stats.AttackRange) return;
            _attackTimer.Duration = CombatService.AttackInterval(_self);
            if (!_attackTimer.TryTrigger(Time.time)) return;
            _self.NotifyAttacked();
            if (RangedBasicAttack)
                GroundEffect.SpawnLine(transform.position, CurrentTarget.transform.position, 0.12f, TracerColor, 0.12f);
            CombatService.Hit(_self, CurrentTarget, 1f, HitKind.Basic);
        }

        private Combatant ChooseTarget()
        {
            var hunt = HuntTarget?.Invoke();
            if (hunt != null && !hunt.IsDead) return hunt;
            var boss = PrimaryTarget?.Invoke();
            if (CompanionTactics.PrefersAdds(Role))
            {
                Combatant nearestAdd = null;
                float best = float.MaxValue;
                foreach (var c in CombatantRegistry.Combatants)
                {
                    if (c.IsDead || c == boss || !_self.IsEnemyOf(c) || Combatant.PvpBlocked(_self, c)) continue;
                    float d = CombatantRegistry.FlatSqrDistance(transform.position, c.transform.position);
                    if (d < best && d < 30f * 30f)
                    {
                        best = d;
                        nearestAdd = c;
                    }
                }
                if (nearestAdd != null) return nearestAdd;
            }
            if (boss != null && !boss.IsDead) return boss;
            return CombatantRegistry.FindNearestEnemy(_self, 30f);
        }

        // ---------- skills ----------

        private bool TryUseSkill()
        {
            if (Role == CompanionRole.Healer && TryHeal()) return true;
            for (int slot = 0; slot < _caster.Skills.Count; slot++)
            {
                if (!_caster.IsReady(slot) || !_caster.IsUsefulAgainst(slot, CurrentTarget)) continue;
                if (_caster.TryCast(slot) == CastResult.Success) return true;
            }
            return false;
        }

        private bool TryHeal()
        {
            CollectAllies();
            int lowest = CompanionTactics.PickHealTarget(_hp, _alive);
            bool group = CompanionTactics.ShouldGroupHeal(_hp, _alive);
            for (int slot = 0; slot < _caster.Skills.Count; slot++)
            {
                var skill = _caster.SkillAt(slot);
                if (skill == null || !_caster.IsReady(slot)) continue;
                if (skill.Shape == SkillShape.Blessing && group && AlliesHurtWithin(skill.Radius) >= 1)
                    return _caster.TryCast(slot) == CastResult.Success;
                if (skill.Shape == SkillShape.HealingWell && lowest >= 0)
                {
                    var patient = _allies[lowest];
                    float d = CombatantRegistry.FlatDistance(transform.position, patient.transform.position);
                    if (d > skill.Radius * 0.6f)
                    {
                        if (_self.CanMove) Move(CombatService.FlatDirection(transform.position, patient.transform.position));
                        _walkingToPatient = true;
                        return true; // walking to the patient is this frame's action
                    }
                    return _caster.TryCast(slot) == CastResult.Success;
                }
            }
            return false;
        }

        private void CollectAllies()
        {
            _allies.Clear();
            _hp.Clear();
            _alive.Clear();
            foreach (var c in CombatantRegistry.Combatants)
            {
                if (!_self.IsAllyOf(c)) continue;
                _allies.Add(c);
                _hp.Add(c.HealthFraction);
                _alive.Add(!c.IsDead);
            }
        }

        private int AlliesHurtWithin(float radius)
        {
            int n = 0;
            float rSq = radius * radius;
            foreach (var c in _allies)
                if (!c.IsDead && c.HealthFraction < 0.7f &&
                    CombatantRegistry.FlatSqrDistance(transform.position, c.transform.position) <= rSq) n++;
            return n;
        }

        // ---------- movement ----------

        /// <param name="escaping">Stepping out of a hazard; otherwise a step that would walk into one waits instead.</param>
        private void Move(Vector3 direction, bool escaping = false)
        {
            if (direction == Vector3.zero || (!escaping && RaidHazard.WouldEnter(transform.position, direction)))
            {
                Stop();
                return;
            }
            _self.Facing = direction;
            _self.IsMoving = true;
            _body.SimpleMove(direction * (_self.Stats.MoveSpeed * _self.SpeedFactor));
        }

        private void Stop()
        {
            _self.IsMoving = false;
            _body.SimpleMove(Vector3.zero);
        }
    }
}
