using System;
using System.Collections;
using System.Collections.Generic;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Spatial;
using ProjectJ.Core.Growth;
using ProjectJ.Core.Items;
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
        /// <summary>Character level is below the skill's UnlockLevel, or its skill book isn't learned.</summary>
        Locked,
        /// <summary>Not enough MP.</summary>
        NoMana,
    }

    /// <summary>
    /// Casts a character's skill slots (player: UI buttons or keys 1–3; companions: AI), runs the shape logic and
    /// owns the class mechanic state: combo (칼날무희), guard gauge (방벽수), stars (별자리술사), traps (추적자), wells (샘지기).
    /// </summary>
    [RequireComponent(typeof(Combatant))]
    public sealed class SkillCaster : MonoBehaviour
    {
        private float _mpRegenTimer, _naturalRegenTimer;

        /// <summary>Seconds until the next 자연 MP 재생 pulse.</summary>
        public float NaturalRegenRemaining => Mathf.Max(0f, StatFormula.ManaRegenInterval - _naturalRegenTimer);

        /// <summary>WellEmpowered skills: damage ×1.3 (and ground circles radius ×1.5) when cast in/on an own well.</summary>
        public const float WellDamageBonus = 1.3f, WellRadiusBonus = 1.5f;

        private const float DashDuration = 0.15f;
        public const int MaxTraps = 2;

        public event Action<int, CastResult> CastAttempted;
        /// <summary>A skill was cast successfully (argument: skill slot). 칼날무희 세트 효과 hooks this.</summary>
        public event Action<int> SkillCast;

        private readonly List<Combatant> _hits = new List<Combatant>();
        private readonly List<Vector3> _points = new List<Vector3>();
        private readonly List<TrapZone> _traps = new List<TrapZone>();
        private readonly List<HealingWellZone> _wells = new List<HealingWellZone>();
        private SkillData[] _skills = Array.Empty<SkillData>();
        private CooldownTimer[] _cooldowns = Array.Empty<CooldownTimer>();
        private Combatant _self;
        private ICasterHost _host;
        private PlayerProgression _progression;
        private CharacterController _body;
        private StarField _stars;

        /// <summary>Only the player's caster reads the keyboard.</summary>
        public bool ReadKeyboard = true;

        /// <summary>Skills cost MP (player). Companions cast for free.</summary>
        public bool UsesMana;
        [Tooltip("Shared delay between skills (seconds), shortened by 스킬 시전 속도. 0 = none (tests).")]
        [Min(0f)] public float GlobalCooldown;
        private float _globalReadyAt;
        public float Mana { get; private set; }
        public float MaxMana => _progression != null ? _progression.MaxMana : 50f;
        private bool _manaInit;

        /// <summary>MP cost after MP 소모 감소.</summary>
        public int ManaCost(int slot) => Valid(slot) && UsesMana
            ? Mathf.CeilToInt(_skills[slot].EffectiveManaCost * (1f - Mathf.Min(ItemStats.MaxManaCostReduction, _self != null ? _self.Stats.ManaCostReduction : 0f)))
            : 0;

        /// <summary>Delay after a skill before the next one (GlobalCooldown ÷ (1 + 스킬 시전 속도)).</summary>
        public float EffectiveGlobalCooldown => GlobalCooldown / (1f + Mathf.Max(0f, _self != null ? _self.Stats.CastSpeed : 0f));

        public void RestoreMana(float amount)
        {
            if (amount > 0f) Mana = Mathf.Min(MaxMana, Mana + amount);
        }

        public void RefillMana() => Mana = MaxMana;

        /// <summary>Test/debug hook: sets MP directly (clamped).</summary>
        public void SetMana(float value)
        {
            _manaInit = true;
            Mana = Mathf.Clamp(value, 0f, MaxMana);
        }

        public GuardGauge Guard { get; } = new GuardGauge();
        public ClassMechanic Mechanic { get; set; } = ClassMechanic.None;
        public IReadOnlyList<SkillData> Skills => _skills;
        public StarField Stars => _stars;
        public int ActiveTraps
        {
            get
            {
                _traps.RemoveAll(t => t == null || t.IsSpent);
                return _traps.Count;
            }
        }
        public int ActiveWells
        {
            get
            {
                _wells.RemoveAll(w => w == null || w.IsExpired);
                return _wells.Count;
            }
        }

        public void SetSkills(SkillData[] skills)
        {
            _skills = skills ?? Array.Empty<SkillData>();
            _cooldowns = new CooldownTimer[_skills.Length];
            for (int i = 0; i < _skills.Length; i++) _cooldowns[i] = new CooldownTimer(_skills[i] != null ? _skills[i].Cooldown : 0f);
        }

        public float CooldownFraction(int slot) => Valid(slot) ? _cooldowns[slot].RemainingFraction(Time.time) : 0f;
        public float CooldownRemaining(int slot) => Valid(slot) ? _cooldowns[slot].Remaining(Time.time) : 0f;
        public bool IsUnlocked(int slot)
        {
            if (!Valid(slot)) return false;
            if (_progression == null) _progression = GetComponent<PlayerProgression>(); // may be added after Awake
            return _progression == null || _progression.IsUnlocked(_skills[slot]);
        }

        private bool Valid(int slot) => slot >= 0 && slot < _skills.Length && _skills[slot] != null;

        private void Awake()
        {
            _self = GetComponent<Combatant>();
            _host = GetComponent<ICasterHost>();
            _progression = GetComponent<PlayerProgression>();
            _body = GetComponent<CharacterController>();
            _stars = gameObject.AddComponent<StarField>();
        }

        private void OnEnable()
        {
            _self.Damaged += OnDamaged;
            _self.Revived += RefillMana;
        }

        private void OnDisable()
        {
            _self.Damaged -= OnDamaged;
            _self.Revived -= RefillMana;
        }

        private void OnDestroy()
        {
            foreach (var t in _traps) if (t != null) t.Despawn();
            foreach (var w in _wells) if (w != null) Destroy(w.gameObject);
        }

        private void OnDamaged(DamageResult result, Combatant source)
        {
            if (Mechanic == ClassMechanic.Guard) Guard.AddFromDamage(result.Amount + result.Absorbed, _self.Stats.MaxHealth);
        }

        private void Update()
        {
            if (UsesMana)
            {
                if (_progression == null) _progression = GetComponent<PlayerProgression>();
                if (!_manaInit)
                {
                    _manaInit = true;
                    Mana = MaxMana;
                }
                if (!_self.IsDead && _progression != null)
                {
                    // 자연 재생: a fixed amount in one pulse every 30 s.
                    _naturalRegenTimer += Time.deltaTime;
                    if (_naturalRegenTimer >= StatFormula.ManaRegenInterval)
                    {
                        _naturalRegenTimer -= StatFormula.ManaRegenInterval;
                        Mana = Mathf.Min(MaxMana, Mana + _progression.ManaRegen);
                    }
                    // MP 재생 (equipment special option): every 5 s, restore that % of max MP at once.
                    if (_self.Stats.MpRegen > 0f)
                    {
                        _mpRegenTimer += Time.deltaTime;
                        if (_mpRegenTimer >= ItemStats.RegenPeriodSeconds)
                        {
                            _mpRegenTimer -= ItemStats.RegenPeriodSeconds;
                            Mana = Mathf.Min(MaxMana, Mana + MaxMana * _self.Stats.MpRegen);
                        }
                    }
                    else _mpRegenTimer = 0f;
                }
            }
            if (!ReadKeyboard) return;
            var kb = Keyboard.current;
            if (kb == null) return;
            // Keys 1–5 (J K L U I) = the five HUD skill slots (스킬 창 layout).
            if (kb.digit1Key.wasPressedThisFrame || kb.jKey.wasPressedThisFrame) CastHotbar(0);
            if (kb.digit2Key.wasPressedThisFrame || kb.kKey.wasPressedThisFrame) CastHotbar(1);
            if (kb.digit3Key.wasPressedThisFrame || kb.lKey.wasPressedThisFrame) CastHotbar(2);
            if (kb.digit4Key.wasPressedThisFrame || kb.uKey.wasPressedThisFrame) CastHotbar(3);
            if (kb.digit5Key.wasPressedThisFrame || kb.iKey.wasPressedThisFrame) CastHotbar(4);
        }

        /// <summary>Casts the skill on HUD slot <paramref name="hotbarSlot"/> (without a progression: skill index = slot).</summary>
        public CastResult CastHotbar(int hotbarSlot)
        {
            if (_progression == null) _progression = GetComponent<PlayerProgression>();
            int index = _progression != null ? _progression.HotbarSkill(hotbarSlot) : hotbarSlot;
            return index >= 0 ? TryCastByPlayer(index) : CastResult.Unavailable;
        }

        /// <summary>A successful cast the player asked for (button or key); 자동 사용 does not raise it.</summary>
        public event Action<int> ManualSkillCast;

        /// <summary><see cref="TryCast"/> from the player's own input.</summary>
        public CastResult TryCastByPlayer(int slot)
        {
            var result = TryCast(slot);
            if (result == CastResult.Success) ManualSkillCast?.Invoke(slot);
            return result;
        }

        public CastResult TryCast(int slot)
        {
            var result = Cast(slot);
            CastAttempted?.Invoke(slot, result);
            return result;
        }

        private CastResult Cast(int slot)
        {
            if (_host == null) _host = GetComponent<ICasterHost>(); // host may be added after the caster
            if (!Valid(slot) || !_self.CanAct || (_host != null && _host.IsLocked)) return CastResult.Unavailable;
            if (!IsUnlocked(slot)) return CastResult.Locked;
            var skill = _skills[slot];
            float now = Time.time;
            if (!_cooldowns[slot].IsReady(now) || now < _globalReadyAt) return CastResult.OnCooldown;
            int cost = ManaCost(slot);
            if (cost > 0 && Mana < cost) return CastResult.NoMana;

            // Aim at the current/nearest enemy if one is close; otherwise use current facing.
            var aim = AimTarget(Mathf.Max(skill.Range, skill.Radius) + 2f);
            if (aim != null)
            {
                var dir = CombatService.FlatDirection(transform.position, aim.transform.position);
                if (dir != Vector3.zero) _self.Facing = dir;
            }

            var result = Execute(skill, now);
            if (result == CastResult.Success)
            {
                if (cost > 0) Mana = Mathf.Max(0f, Mana - cost);
                _cooldowns[slot].Duration = skill.Cooldown * (1f - Mathf.Min(ItemStats.MaxCooldownReduction, _self.Stats.CooldownReduction));
                _cooldowns[slot].TryTrigger(now);
                _globalReadyAt = now + EffectiveGlobalCooldown;
                SkillCast?.Invoke(slot);
            }
            return result;
        }

        private CastResult Execute(SkillData skill, float now)
        {
            switch (skill.Shape)
            {
                case SkillShape.SingleTarget:
                {
                    var target = AimTarget(skill.Range);
                    if (target == null) return CastResult.NoTarget;
                    float mult = skill.DamageMultiplier;
                    _self.Facing = CombatService.FlatDirection(transform.position, target.transform.position);
                    _self.NotifyAttacked();
                    CombatService.ApplyStatus(skill, target, _self); // mark before the hit so it benefits
                    CombatService.Hit(_self, target, mult);
                    GroundEffect.Spawn(target.transform.position, 1.6f, skill.EffectColor, 0.45f);
                    return CastResult.Success;
                }
                case SkillShape.Circle:
                {
                    _self.NotifyAttacked();
                    HitArea(transform.position, skill.Radius, skill.DamageMultiplier, skill);
                    GroundEffect.Spawn(transform.position, skill.Radius * 2f, skill.EffectColor);
                    return CastResult.Success;
                }
                case SkillShape.Dash:
                    _self.NotifyAttacked();
                    StartCoroutine(DashRoutine(skill, now));
                    return CastResult.Success;
                case SkillShape.GroundCircle:
                {
                    Vector3 point = AimPoint(skill.Range, skill.Range);
                    _self.NotifyAttacked();
                    bool onWell = skill.WellEmpowered && IsInsideOwnWell(point);
                    float radius = skill.Radius * (onWell ? WellRadiusBonus : 1f);
                    HitArea(point, radius, skill.DamageMultiplier * (onWell ? WellDamageBonus : 1f), skill);
                    GroundEffect.Spawn(point, radius * 2f, skill.EffectColor, 0.45f);
                    if (skill.PlacesStar) _stars.Place(point, skill.Duration);
                    return CastResult.Success;
                }
                case SkillShape.Line:
                {
                    Vector3 dir = FacingOrForward();
                    Vector3 start = transform.position;
                    Vector3 end = start + dir * skill.Range;
                    _self.NotifyAttacked();
                    CollectAlongSegment(start, end, skill.Radius);
                    float lineMult = skill.DamageMultiplier * (skill.WellEmpowered && IsInsideOwnWell(start) ? WellDamageBonus : 1f);
                    foreach (var h in _hits)
                    {
                        CombatService.Hit(_self, h, lineMult);
                        CombatService.ApplyStatus(skill, h, _self);
                    }
                    GroundEffect.SpawnLine(start, end, skill.Radius * 2f, skill.EffectColor, 0.35f);
                    return CastResult.Success;
                }
                case SkillShape.ShieldSelf:
                {
                    float gauge = Guard.Consume();
                    float amount = _self.Stats.MaxHealth * (skill.DamageMultiplier + skill.BonusMultiplier * gauge);
                    _self.Shield.Add(amount, now, Mathf.Max(0.5f, skill.Duration));
                    GroundEffect.Spawn(transform.position, 2.4f, skill.EffectColor, 0.6f);
                    DamageNumberSpawner.ShowText(transform.position, $"보호막 {Mathf.RoundToInt(amount)}", skill.EffectColor, 0.9f, 0.9f);
                    return CastResult.Success;
                }
                case SkillShape.GuardRelease:
                {
                    float gauge = Guard.Consume();
                    float mult = skill.DamageMultiplier * (1f + skill.BonusMultiplier * gauge);
                    _self.NotifyAttacked();
                    HitArea(transform.position, skill.Radius, mult, skill);
                    GroundEffect.Spawn(transform.position, skill.Radius * 2f, skill.EffectColor, 0.5f);
                    if (gauge > 0.5f) GroundEffect.Spawn(transform.position, skill.Radius * 2.6f, Color.white, 0.4f);
                    return CastResult.Success;
                }
                case SkillShape.Constellation:
                    return CastConstellation(skill);
                case SkillShape.Trap:
                {
                    var aimTarget = AimTarget(skill.Range);
                    Vector3 point = aimTarget != null ? aimTarget.transform.position : transform.position + FacingOrForward() * 1.5f;
                    if (ActiveTraps >= MaxTraps)
                    {
                        _traps[0].Despawn();
                        _traps.RemoveAt(0);
                    }
                    _traps.Add(TrapZone.Place(_self, skill, point));
                    return CastResult.Success;
                }
                case SkillShape.HealingWell:
                    _wells.Add(HealingWellZone.Place(_self, skill, transform.position));
                    return CastResult.Success;
                case SkillShape.Blessing:
                {
                    float rSq = skill.Radius * skill.Radius;
                    foreach (var c in CombatantRegistry.Combatants)
                    {
                        if (c.IsDead || !_self.IsAllyOf(c)) continue;
                        if (CombatantRegistry.FlatSqrDistance(transform.position, c.transform.position) > rSq) continue;
                        CombatService.Heal(_self, c, skill.DamageMultiplier);
                        CombatService.ApplyStatus(skill, c, _self);
                    }
                    GroundEffect.Spawn(transform.position, skill.Radius * 2f, skill.EffectColor, 0.7f);
                    return CastResult.Success;
                }
                default:
                    return CastResult.Unavailable;
            }
        }

        private CastResult CastConstellation(SkillData skill)
        {
            _stars.GetPositions(_points);
            int n = _points.Count;
            if (n < 2) return CastResult.NoTarget;

            int segments = n >= 3 ? n : 1;
            var xs = new float[n];
            var zs = new float[n];
            for (int i = 0; i < n; i++)
            {
                xs[i] = _points[i].x;
                zs[i] = _points[i].z;
            }

            _self.NotifyAttacked();
            _hits.Clear();
            foreach (var c in CombatantRegistry.Combatants)
            {
                if (c.IsDead || !_self.IsEnemyOf(c) || Combatant.PvpBlocked(_self, c)) continue;
                var p = c.transform.position;
                bool onLine = false;
                for (int i = 0; i < segments && !onLine; i++)
                {
                    var a = _points[i];
                    var b = _points[(i + 1) % n];
                    onLine = Geometry2D.DistancePointToSegment(p.x, p.z, a.x, a.z, b.x, b.z) <= skill.Radius;
                }
                bool inside = Geometry2D.PointInPolygon(p.x, p.z, xs, zs, n);
                float mult = (onLine ? skill.DamageMultiplier : 0f) + (inside ? skill.BonusMultiplier : 0f);
                if (mult > 0f) CombatService.Hit(_self, c, mult);
            }

            for (int i = 0; i < segments; i++)
                GroundEffect.SpawnLine(_points[i], _points[(i + 1) % n], skill.Radius * 2f, skill.EffectColor, 0.5f);
            foreach (var p in _points) GroundEffect.Spawn(p, 1.6f, Color.white, 0.4f);
            _stars.Clear();
            return CastResult.Success;
        }

        private IEnumerator DashRoutine(SkillData skill, float castTime)
        {
            _host?.LockFor(DashDuration + 0.05f);
            Vector3 start = transform.position;
            Vector3 dir = FacingOrForward();
            float speed = skill.Range / DashDuration;
            _self.IsMoving = true;

            for (float t = 0f; t < DashDuration; t += Time.deltaTime)
            {
                _body.Move(dir * (speed * Time.deltaTime) + Vector3.down * 0.5f * Time.deltaTime);
                yield return null;
            }
            _self.IsMoving = false;

            Vector3 end = transform.position;
            CollectAlongSegment(start, end, skill.Radius);
            float mult = skill.DamageMultiplier;
            foreach (var h in _hits)
            {
                CombatService.Hit(_self, h, mult);
                CombatService.ApplyStatus(skill, h, _self);
            }
            GroundEffect.SpawnLine(start, end, skill.Radius * 2f, skill.EffectColor);
        }

        // ---------- helpers ----------

        /// <summary>The player's skills never pick another player on their own (반격 / 지정 대상 come through CurrentTarget).</summary>
        private Func<Combatant, bool> AutoSkip => _host is PlayerController pc ? pc.AutoTargetSkip : null;

        private Combatant AimTarget(float range)
        {
            var preferred = _host?.CurrentTarget;
            if (preferred != null && !preferred.IsDead && !Combatant.PvpBlocked(_self, preferred) &&
                CombatantRegistry.FlatDistance(transform.position, preferred.transform.position) <= range) return preferred;
            return CombatantRegistry.FindNearestEnemy(_self, range, AutoSkip);
        }

        /// <summary>Skill in a slot (null if empty).</summary>
        public SkillData SkillAt(int slot) => Valid(slot) ? _skills[slot] : null;

        public bool IsReady(int slot) => Valid(slot) && IsUnlocked(slot) && _cooldowns[slot].IsReady(Time.time);

        /// <summary>
        /// Ready, past the global cooldown, able to act and enough MP: <see cref="TryCast"/> would not fail on timing or cost
        /// (so automatic casters never flash buttons or raise "MP 부족").
        /// </summary>
        public bool CanCastNow(int slot) =>
            IsReady(slot) && Time.time >= _globalReadyAt && _self.CanAct && (_host == null || !_host.IsLocked) &&
            (!UsesMana || Mana >= ManaCost(slot));

        /// <summary>
        /// Shared auto-cast judgement (동료 AI and the player's 자동 AUTO): is the skill in <paramref name="slot"/> worth casting
        /// at <paramref name="target"/> now? Heal shapes (샘·축복) return false — callers decide those themselves.
        /// </summary>
        public bool IsUsefulAgainst(int slot, Combatant target)
        {
            var skill = SkillAt(slot);
            if (skill == null) return false;
            float d = target != null ? CombatantRegistry.FlatDistance(transform.position, target.transform.position) : float.MaxValue;
            switch (skill.Shape)
            {
                case SkillShape.HealingWell:
                case SkillShape.Blessing:
                    return false;
                case SkillShape.ShieldSelf:
                    return _self.HealthFraction < 0.8f || Guard.Value >= 0.8f;
                case SkillShape.GuardRelease:
                    return Guard.Value >= 0.5f && d <= skill.Radius;
                case SkillShape.Constellation:
                    return Stars.Count >= 3 || (Stars.Count >= 2 && !AnyStarSkillReady());
                case SkillShape.SingleTarget:
                    if (skill.Status == StatusKind.Mark && target != null &&
                        ReferenceEquals(target.Status.Source(StatusKind.Mark, Time.time), _self)) return false;
                    return d <= skill.Range;
                case SkillShape.Circle:
                    return d <= skill.Radius;
                case SkillShape.Dash:
                    return d <= skill.Range && d > 1f;
                case SkillShape.GroundCircle:
                case SkillShape.Trap:
                case SkillShape.Line:
                    return d <= skill.Range;
                default:
                    return false;
            }
        }

        private bool AnyStarSkillReady()
        {
            for (int slot = 0; slot < _skills.Length; slot++)
            {
                var s = SkillAt(slot);
                if (s != null && s.PlacesStar && IsReady(slot)) return true;
            }
            return false;
        }

        /// <summary>The aimed enemy's position if within range, otherwise <paramref name="fallbackDistance"/> ahead.</summary>
        private Vector3 AimPoint(float range, float fallbackDistance)
        {
            var target = AimTarget(range);
            return target != null ? target.transform.position : transform.position + FacingOrForward() * fallbackDistance;
        }

        private Vector3 FacingOrForward()
        {
            var f = _self.Facing;
            f.y = 0f;
            return f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward;
        }

        private int HitArea(Vector3 center, float radius, float mult, SkillData skill)
        {
            CombatantRegistry.FindEnemiesInRadius(_self, center, radius, _hits);
            foreach (var h in _hits)
            {
                CombatService.Hit(_self, h, mult);
                CombatService.ApplyStatus(skill, h, _self);
            }
            return _hits.Count;
        }

        private void CollectAlongSegment(Vector3 start, Vector3 end, float halfWidth)
        {
            _hits.Clear();
            foreach (var c in CombatantRegistry.Combatants)
            {
                if (c.IsDead || !_self.IsEnemyOf(c) || Combatant.PvpBlocked(_self, c)) continue;
                var p = c.transform.position;
                if (Geometry2D.DistancePointToSegment(p.x, p.z, start.x, start.z, end.x, end.z) <= halfWidth) _hits.Add(c);
            }
        }

        /// <summary>True if <paramref name="position"/> lies inside one of this caster's active healing wells.</summary>
        public bool IsInsideOwnWell(Vector3 position)
        {
            foreach (var w in _wells)
            {
                if (w == null || w.IsExpired) continue;
                var d = w.transform.position - position;
                d.y = 0f;
                if (d.sqrMagnitude <= w.Radius * w.Radius) return true;
            }
            return false;
        }
    }
}
