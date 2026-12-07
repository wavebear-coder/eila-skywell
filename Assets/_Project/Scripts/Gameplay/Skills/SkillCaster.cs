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
        /// <summary>자동 사용: self buffs (자기 강화) are cast once an enemy is this close.</summary>
        public const float AutoBuffRange = 10f;
        public const int MaxTraps = 2;

        public event Action<int, CastResult> CastAttempted;
        /// <summary>A skill was cast successfully (argument: skill slot). 칼날무희 세트 효과 hooks this.</summary>
        public event Action<int> SkillCast;

        private readonly List<Combatant> _hits = new List<Combatant>();
        private readonly List<TrapZone> _traps = new List<TrapZone>();
        private readonly List<HealingWellZone> _wells = new List<HealingWellZone>();
        private SkillData[] _skills = Array.Empty<SkillData>();
        private CooldownTimer[] _cooldowns = Array.Empty<CooldownTimer>();
        private Combatant _self;
        private ICasterHost _host;
        private PlayerProgression _progression;
        private CharacterController _body;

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
            ? Mathf.CeilToInt(_skills[slot].EffectiveManaCost * (1f - Mathf.Min(ItemStats.MaxManaCostReduction, _self != null ? _self.Stats.ManaCostReduction : 0f))
                              * (_self != null && _self.Awakening != null ? _self.Awakening.ManaCostScale : 1f))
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
            var order = new List<int>(_skills.Length);
            for (int i = 0; i < _skills.Length; i++) if (_skills[i] != null && _skills[i].IsAwakening) order.Add(i);
            for (int i = 0; i < _skills.Length; i++) if (_skills[i] == null || !_skills[i].IsAwakening) order.Add(i);
            _autoOrder = order.ToArray();
        }

        private int[] _autoOrder = Array.Empty<int>();

        /// <summary>자동 사용 order: 각성 스킬 first, then the rest in slot order.</summary>
        public IReadOnlyList<int> AutoOrder => _autoOrder;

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

            // Read before Execute so a 쿨타임 감소 buff cast by this skill doesn't shorten its own cooldown.
            float cooldownDown = Mathf.Min(0.9f, _self.Status.Magnitude(StatusKind.CooldownDown, now));
            var passive = _self.Awakening;
            var result = Execute(passive != null ? passive.Empower(skill) : skill, now);
            if (result == CastResult.Success)
            {
                if (passive != null) passive.OnSkillCast();
                if (cost > 0) Mana = Mathf.Max(0f, Mana - cost);
                ApplySelfStatus(skill, now);
                _cooldowns[slot].Duration = skill.Cooldown * (1f - Mathf.Min(ItemStats.MaxCooldownReduction, _self.Stats.CooldownReduction)) *
                                            (1f - cooldownDown); // 각성 스킬 buff stacks on top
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
                    HealAlliesAround(transform.position, skill);
                    if (skill.FollowOwner && skill.Duration > 0f && skill.WellHeal > 0f) // 샘의 화신
                        _wells.Add(HealingWellZone.Place(_self, skill, transform.position));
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
                    HealAlliesAround(point, skill, radius);
                    GroundEffect.Spawn(point, radius * 2f, skill.EffectColor, 0.45f);
                    if (skill.StarFlash) StarFlashAt(point);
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
                    HealAlliesAlong(start, end, skill);
                    GroundEffect.SpawnLine(start, end, skill.Radius * 2f, skill.EffectColor, 0.35f);
                    if (skill.StarFlash) StartCoroutine(StarLineRoutine(start, end));
                    if (skill.EchoDelay > 0f && skill.EchoMultiplier > 0f) StartCoroutine(EchoRoutine(skill, start, end, lineMult * skill.EchoMultiplier));
                    return CastResult.Success;
                }
                case SkillShape.ShieldSelf:
                {
                    float gauge = Guard.Consume();
                    float amount = _self.Stats.MaxHealth * (skill.DamageMultiplier + skill.BonusMultiplier * gauge);
                    amount = _self.AddShield(amount, Mathf.Max(0.5f, skill.Duration));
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
                    HealAlliesAround(transform.position, skill);
                    GroundEffect.Spawn(transform.position, skill.Radius * 2f, skill.EffectColor, 0.5f);
                    if (gauge > 0.5f) GroundEffect.Spawn(transform.position, skill.Radius * 2.6f, Color.white, 0.4f);
                    return CastResult.Success;
                }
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
                case SkillShape.ChainDash:
                    _self.NotifyAttacked();
                    StartCoroutine(ChainDashRoutine(skill));
                    return CastResult.Success;
                case SkillShape.MultiFall:
                {
                    Vector3 point = AimPoint(skill.Range, skill.Range); // fixed here: enemies that walk off are missed
                    _self.NotifyAttacked();
                    StartCoroutine(MultiFallRoutine(skill, point));
                    return CastResult.Success;
                }
                case SkillShape.Blink:
                {
                    Vector3 dir = RetreatDirection(skill.Range);
                    float distance = PlanMove(dir, skill.MoveDistance);
                    if (distance < SkillMovement.MinMove) return CastResult.Unavailable; // boxed in: nothing happens, no cooldown
                    Vector3 from = transform.position;
                    SkillMovement.Place(_body, from + dir * distance);
                    if (skill.DamageMultiplier > 0f)
                    {
                        float amount = _self.Stats.MaxHealth * skill.DamageMultiplier;
                        amount = _self.AddShield(amount, Mathf.Max(0.5f, skill.Duration));
                        DamageNumberSpawner.ShowText(transform.position, $"보호막 {Mathf.RoundToInt(amount)}", skill.EffectColor, 0.9f, 0.9f);
                    }
                    GroundEffect.Spawn(from, 2f, skill.EffectColor, 0.4f);
                    GroundEffect.Spawn(transform.position, 2.4f, skill.EffectColor, 0.6f);
                    return CastResult.Success;
                }
                case SkillShape.Chain:
                {
                    var first = AimTarget(skill.Range);
                    if (first == null) return CastResult.NoTarget;
                    _self.Facing = CombatService.FlatDirection(transform.position, first.transform.position);
                    _self.NotifyAttacked();
                    var chain = new List<Combatant> { first };
                    for (int i = 0; i < skill.Count; i++)
                    {
                        var next = NearestOtherEnemy(chain[chain.Count - 1].transform.position, skill.Radius, chain);
                        if (next == null) break;
                        chain.Add(next);
                    }
                    Vector3 prev = transform.position;
                    foreach (var c in chain)
                    {
                        Vector3 at = c.transform.position;
                        CombatService.ApplyStatus(skill, c, _self);
                        CombatService.Hit(_self, c, skill.DamageMultiplier);
                        GroundEffect.SpawnLine(prev, at, 0.3f, skill.EffectColor, 0.3f);
                        GroundEffect.Spawn(at, 1.4f, skill.EffectColor, 0.4f);
                        prev = at;
                    }
                    return CastResult.Success;
                }
                case SkillShape.BackDash:
                {
                    var target = AimTarget(skill.Range);
                    if (target == null) return CastResult.NoTarget;
                    Vector3 toTarget = CombatService.FlatDirection(transform.position, target.transform.position);
                    Vector3 away = toTarget != Vector3.zero ? -toTarget : -FacingOrForward();
                    float distance = PlanMove(away, skill.MoveDistance);
                    if (toTarget != Vector3.zero) _self.Facing = toTarget;
                    _self.NotifyAttacked();
                    CombatService.ApplyStatus(skill, target, _self);
                    CombatService.Hit(_self, target, skill.DamageMultiplier);
                    GroundEffect.SpawnLine(transform.position, target.transform.position, 0.2f, skill.EffectColor, 0.2f);
                    if (distance >= SkillMovement.MinMove) StartCoroutine(MoveRoutine(away, distance)); // boxed in: shoots without retreating
                    return CastResult.Success;
                }
                case SkillShape.SingleBlast:
                {
                    var target = AimTarget(skill.Range);
                    if (target == null) return CastResult.NoTarget;
                    Vector3 point = target.transform.position;
                    _self.Facing = CombatService.FlatDirection(transform.position, point);
                    _self.NotifyAttacked();
                    CombatService.ApplyStatus(skill, target, _self);
                    CombatService.Hit(_self, target, skill.DamageMultiplier);
                    float blast = skill.BonusMultiplier > 0f ? skill.BonusMultiplier : skill.DamageMultiplier;
                    CombatantRegistry.FindEnemiesInRadius(_self, point, skill.Radius, _hits);
                    foreach (var h in _hits)
                    {
                        if (h == target) continue;
                        CombatService.Hit(_self, h, blast);
                        CombatService.ApplyStatus(skill, h, _self);
                    }
                    GroundEffect.Spawn(point, skill.Radius * 2f, skill.EffectColor, 0.45f);
                    return CastResult.Success;
                }
                case SkillShape.SelfBuff:
                    CombatService.ApplyStatus(skill, _self, _self);
                    GroundEffect.Spawn(transform.position, 2.2f, skill.EffectColor, 0.6f);
                    DamageNumberSpawner.ShowText(transform.position, skill.DisplayName, skill.EffectColor, 0.9f, 0.9f);
                    return CastResult.Success;
                default:
                    return CastResult.Unavailable;
            }
        }

        // ---------- 각성 · 스킬 확장 helpers ----------

        /// <summary>
        /// Away from the aimed enemy within <paramref name="range"/> (so 순간이동 / 후방 돌진 breaks contact), else where the
        /// character faces.
        /// </summary>
        private Vector3 RetreatDirection(float range)
        {
            var near = AimTarget(range);
            if (near != null)
            {
                var toward = CombatService.FlatDirection(transform.position, near.transform.position);
                if (toward != Vector3.zero) return -toward;
            }
            return FacingOrForward();
        }

        /// <summary>How far a skill move may go along <paramref name="direction"/> (walls · arena edge · 사냥 기준점 range).</summary>
        private float PlanMove(Vector3 direction, float wanted) =>
            SkillMovement.ClearDistance(_body, direction, wanted, p => _host == null || _host.AllowsSkillMoveTo(p));

        /// <summary>Nearest living enemy of the caster within <paramref name="radius"/> of <paramref name="center"/> that isn't in <paramref name="exclude"/>.</summary>
        private Combatant NearestOtherEnemy(Vector3 center, float radius, List<Combatant> exclude)
        {
            var found = new List<Combatant>();
            CombatantRegistry.FindEnemiesInRadius(_self, center, radius, found);
            Combatant best = null;
            float bestSq = float.MaxValue;
            foreach (var c in found)
            {
                if (exclude.Contains(c)) continue;
                float sq = CombatantRegistry.FlatSqrDistance(center, c.transform.position);
                if (sq < bestSq)
                {
                    bestSq = sq;
                    best = c;
                }
            }
            return best;
        }

        /// <summary>AllyHealFraction: allies (caster included) within the skill's area regain that share of their max HP.</summary>
        private void HealAlliesAround(Vector3 center, SkillData skill, float radius = -1f)
        {
            if (skill.AllyHealFraction <= 0f) return;
            float rSq = (radius >= 0f ? radius : skill.Radius) * (radius >= 0f ? radius : skill.Radius);
            foreach (var c in CombatantRegistry.Combatants)
            {
                if (c.IsDead || !_self.IsAllyOf(c)) continue;
                if (CombatantRegistry.FlatSqrDistance(center, c.transform.position) > rSq) continue;
                c.Heal(c.Stats.MaxHealth * skill.AllyHealFraction * CombatService.HealScale(_self), _self);
            }
        }

        /// <summary>대해일: allies standing in the wave (within Radius of the line) regain <see cref="SkillData.AllyHealFraction"/> of max HP.</summary>
        private void HealAlliesAlong(Vector3 start, Vector3 end, SkillData skill)
        {
            if (skill.AllyHealFraction <= 0f) return;
            Vector3 seg = end - start;
            seg.y = 0f;
            float lenSq = Mathf.Max(1e-4f, seg.sqrMagnitude);
            foreach (var c in CombatantRegistry.Combatants)
            {
                if (c.IsDead || !_self.IsAllyOf(c)) continue;
                Vector3 rel = c.transform.position - start;
                rel.y = 0f;
                float t = Mathf.Clamp01(Vector3.Dot(rel, seg) / lenSq);
                if ((rel - seg * t).sqrMagnitude > skill.Radius * skill.Radius) continue;
                c.Heal(c.Stats.MaxHealth * skill.AllyHealFraction * CombatService.HealScale(_self), _self);
            }
        }

        private bool AllyNeedsHeal()
        {
            foreach (var c in CombatantRegistry.Combatants)
            {
                if (c.IsDead || !_self.IsAllyOf(c)) continue;
                if (CombatantRegistry.FlatDistance(transform.position, c.transform.position) > AutoBuffRange) continue;
                if (c.HealthFraction < 0.7f) return true;
            }
            return false;
        }

        /// <summary>복합 효과: <see cref="SkillData.SelfStatus"/> on the caster after the cast (e.g. 성채 강림 피해 감소).</summary>
        private void ApplySelfStatus(SkillData skill, float now)
        {
            if (skill.SelfStatus == StatusKind.None) return;
            _self.Status.Apply(skill.SelfStatus, now, skill.SelfStatusDuration, skill.SelfStatusMagnitude, _self);
        }

        private const int StarLineCount = 4;
        private const float StarLineStagger = 0.07f;

        /// <summary>별자리술사 연출 (피해 없음): star-shaped flash.</summary>
        private static void StarFlashAt(Vector3 point) =>
            GroundEffect.Spawn(point, 1.6f, Color.white, 0.4f, PlaceholderSprites.Spark);

        /// <summary>별자리술사 성좌 잇기 연출 (피해 없음): stars light up one after another along the line.</summary>
        private IEnumerator StarLineRoutine(Vector3 start, Vector3 end)
        {
            for (int i = 1; i <= StarLineCount; i++)
            {
                StarFlashAt(Vector3.Lerp(start, end, i / (float)StarLineCount));
                yield return new WaitForSeconds(StarLineStagger);
            }
        }

        private IEnumerator DashRoutine(SkillData skill, float castTime)
        {
            yield return DashSegment(skill, FacingOrForward());
        }

        /// <summary>One dash of <see cref="SkillData.Range"/> along <paramref name="dir"/>, then the hit along the path.</summary>
        private IEnumerator DashSegment(SkillData skill, Vector3 dir)
        {
            _host?.LockFor(DashDuration + 0.05f);
            Vector3 start = transform.position;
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

        /// <summary>연속 돌진: <see cref="SkillData.Count"/> dashes, each turning to the nearest enemy first.</summary>
        private IEnumerator ChainDashRoutine(SkillData skill)
        {
            for (int i = 0; i < Mathf.Max(1, skill.Count); i++)
            {
                if (_self.IsDead || !_self.CanAct) yield break;
                var aim = AimTarget(skill.Range + skill.Radius + 2f);
                Vector3 dir = aim != null ? CombatService.FlatDirection(transform.position, aim.transform.position) : Vector3.zero;
                if (dir == Vector3.zero) dir = FacingOrForward();
                else _self.Facing = dir;
                yield return DashSegment(skill, dir);
            }
        }

        /// <summary>다단 낙하: hits on the same ground circle, first at once and the last after <see cref="SkillData.Duration"/>.</summary>
        private IEnumerator MultiFallRoutine(SkillData skill, Vector3 point)
        {
            int count = Mathf.Max(1, skill.Count);
            float interval = count > 1 ? Mathf.Max(0.05f, skill.Duration) / (count - 1) : 0f;
            for (int i = 0; i < count; i++)
            {
                if (_self.IsDead) yield break;
                HitArea(point, skill.Radius, skill.DamageMultiplier, skill);
                GroundEffect.Spawn(point, skill.Radius * 2f, skill.EffectColor, 0.4f);
                if (i < count - 1) yield return new WaitForSeconds(interval);
            }
        }

        /// <summary>잔영 베기: the same line struck again after <see cref="SkillData.EchoDelay"/>.</summary>
        private IEnumerator EchoRoutine(SkillData skill, Vector3 start, Vector3 end, float multiplier)
        {
            yield return new WaitForSeconds(skill.EchoDelay);
            if (_self.IsDead) yield break;
            CollectAlongSegment(start, end, skill.Radius);
            foreach (var h in _hits) CombatService.Hit(_self, h, multiplier);
            GroundEffect.SpawnLine(start, end, skill.Radius * 2f, skill.EffectColor, 0.3f);
        }

        /// <summary>A quick slide of <paramref name="distance"/> metres (후방 돌진); walls stop it through the CharacterController.</summary>
        private IEnumerator MoveRoutine(Vector3 dir, float distance)
        {
            _host?.LockFor(DashDuration + 0.05f);
            float speed = distance / DashDuration;
            _self.IsMoving = true;
            for (float t = 0f; t < DashDuration;)
            {
                float step = Mathf.Min(Time.deltaTime, DashDuration - t); // a long frame must not overshoot the planned distance
                if (_body != null) _body.Move(dir * (speed * step) + Vector3.down * 0.5f * step);
                t += step;
                yield return null;
            }
            _self.IsMoving = false;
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
                case SkillShape.SingleTarget:
                    if (skill.Status == StatusKind.Mark && target != null &&
                        ReferenceEquals(target.Status.Source(StatusKind.Mark, Time.time), _self)) return false;
                    return d <= skill.Range;
                case SkillShape.Circle:
                    // 회복형 원(샘의 화신 · 생명의 물결): 평타 사거리(5.5m)가 반경보다 길어 d <= Radius만 보면 거의 못 씀.
                    if (skill.WellHeal > 0f || skill.AllyHealFraction > 0f)
                        return (target != null && d <= AutoBuffRange) || AllyNeedsHeal();
                    return d <= skill.Radius;
                case SkillShape.Dash:
                    return d <= skill.Range && d > 1f;
                case SkillShape.GroundCircle:
                case SkillShape.Trap:
                case SkillShape.Line:
                case SkillShape.MultiFall:
                case SkillShape.Chain:
                case SkillShape.SingleBlast:
                    return d <= skill.Range;
                case SkillShape.ChainDash:
                    return d <= skill.Range + skill.Radius && d > 1f;
                case SkillShape.Blink:
                case SkillShape.BackDash:
                {
                    // 자동 사용: only when an enemy is close (Blink: within Range; BackDash: within Radius, and shootable within Range)
                    // and there is room to get away (walls · arena · 사냥 기준점 range).
                    if (target == null) return false;
                    if (skill.Shape == SkillShape.Blink ? d > skill.Range : d > skill.Radius || d > skill.Range) return false;
                    Vector3 away = RetreatDirection(skill.Range); // same enemy the cast will use
                    return away != Vector3.zero && PlanMove(away, skill.MoveDistance) >= SkillMovement.MinMove;
                }
                case SkillShape.SelfBuff:
                    // Fighting an enemy within reach, and the buff isn't already running.
                    return target != null && d <= AutoBuffRange && !_self.Status.Has(skill.Status, Time.time);
                default:
                    return false;
            }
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
