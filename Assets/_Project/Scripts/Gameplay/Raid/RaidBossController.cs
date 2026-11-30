using System;
using System.Collections.Generic;
using ProjectJ.Core.AI;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Raid;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>
    /// 균열군주 모르겐 (GDD §9). Targets the highest-threat party member (방벽수 deals ×<see cref="TankThreatMultiplier"/>
    /// threat) and only switches when someone has <see cref="SwitchRatio"/>× the current target's threat. 도발 forces the
    /// taunter as target for its duration and lifts the taunter to <see cref="TauntThreatRatio"/>× the top threat.
    /// P1: basic attacks + telegraphed 균열 강타 on the target · P2: + lingering 균열 장판 under party members and
    /// 분열체 adds · P3: faster attacks + unavoidable 파멸 파동, enrage after 60 s.
    /// </summary>
    [RequireComponent(typeof(CharacterController), typeof(Combatant))]
    public sealed class RaidBossController : MonoBehaviour
    {
        public const float TankThreatMultiplier = 6f;
        /// <summary>A new target needs this × the current target's threat (30% more) — no ping-pong between tank and DPS.</summary>
        public const float SwitchRatio = 1.3f;
        /// <summary>도발 puts the taunter at this × the highest threat, so the boss stays after the taunt ends.</summary>
        public const float TauntThreatRatio = 1.3f;
        /// <summary>방벽수 starts the fight with this much threat.</summary>
        public const float TankOpeningThreat = 2000f;
        /// <summary>Opening threat as a share of the boss's max HP (raid gear scales with the boss, so a flat seed gets out-damaged).</summary>
        public const float TankOpeningThreatHpShare = 0.01f;

        /// <summary>방벽수 opening threat for <paramref name="boss"/>: 1% of its max HP, at least <see cref="TankOpeningThreat"/>.</summary>
        public static float OpeningThreatFor(Combatant boss) =>
            boss == null ? TankOpeningThreat : Mathf.Max(TankOpeningThreat, boss.Stats.MaxHealth * TankOpeningThreatHpShare);

        public CharacterData AddData;
        /// <summary>This boss's own pattern (<see cref="RaidCatalog"/>); None = 모르겐.</summary>
        public RaidSpecial Special;
        public Vector3 ArenaCenter;
        public float ArenaRadius = 16f;
        public int MaxAdds = 4;
        /// <summary>Who the 3페이즈 파멸 파동 kills outright (<see cref="RaidController"/>: the under-powered player). Null = nobody.</summary>
        public Func<Combatant, bool> PulseExecutes;

        /// <summary>
        /// 회피 패턴 피해 (share of the victim's 최대 HP, see <see cref="RaidHazard.DealsMaxHealth"/>): standing in them on
        /// 자동 전투 gets a geared player killed; stepping out costs nothing. Lingering pools are per 0.5 s tick.
        /// </summary>
        public const float SlamHp = 0.4f, PoolTickHp = 0.08f, IceFallHp = 0.3f, ChargeHp = 0.5f, MistTickHp = 0.08f, CollapseHp = 0.45f;
        /// <summary>심연 붕괴 warning: long enough for the slowest class to cross the arena into the safe circle.</summary>
        public const float CollapseWarn = 3.5f;

        [Header("Pattern timings (s)")]
        public float SlamEvery = 9f;
        public float PoolsEvery = 14f;
        /// <summary>장판 under up to this many members per cast (the whole party of 5).</summary>
        public const int PoolsPerCast = 5;
        /// <summary>Members farther than this from the boss draw a second 내려찍기 (원거리 견제).</summary>
        public const float RangedCheckDistance = 6f;
        public float AddsEvery = 25f;
        public float PulseEvery = 10f;

        /// <summary>(message, colour) for HUD announcements.</summary>
        public event Action<string, Color> Announce;
        public event Action<BossPhase> PhaseChanged;

        private readonly ThreatTable<Combatant> _threat = new ThreatTable<Combatant>();
        private readonly List<Combatant> _adds = new List<Combatant>();
        private readonly List<Combatant> _party = new List<Combatant>();
        private CharacterController _body;
        private Combatant _self;
        private CooldownTimer _attackTimer;
        private float _nextSlam, _nextPools, _nextAdds, _nextPulse, _phaseThreeSince, _castingUntil;
        private float _nextSpecial = float.MaxValue, _chargeAt = -1f;
        private Vector3 _chargeTo;

        private string BossName => _self != null && _self.Data != null ? _self.Data.DisplayName : "보스";
        private bool _enrageAnnounced;

        public BossPhase Phase { get; private set; } = BossPhase.One;
        public Combatant Target { get; private set; }
        public IReadOnlyList<Combatant> Adds => _adds;
        public bool IsEnraged => BossPhaseRules.IsEnraged(Phase, Time.time - _phaseThreeSince);
        public float ThreatOf(Combatant c) => _threat[c];

        private float DamageMultiplier => IsEnraged ? BossPhaseRules.EnrageDamageMultiplier : 1f;

        private void Awake()
        {
            _body = GetComponent<CharacterController>();
            _self = GetComponent<Combatant>();
        }

        private void OnEnable() => _self.Damaged += OnDamaged;
        private void OnDisable() => _self.Damaged -= OnDamaged;

        private void Start()
        {
            _attackTimer = new CooldownTimer(_self.Stats.AttackInterval);
            float now = Time.time;
            _nextSlam = now + 5f;
            _nextPools = _nextAdds = _nextPulse = float.MaxValue;
            _nextSpecial = Special == RaidSpecial.None ? float.MaxValue : now + SpecialFirstDelay(Special);
        }

        private void OnDestroy()
        {
            foreach (var add in _adds) if (add != null) Destroy(add.gameObject);
        }

        /// <summary>Gives the tank a head start on threat so it holds the boss from the first second.</summary>
        public void SeedThreat(Combatant who, float amount) => _threat.Add(who, amount);

        private void OnDamaged(DamageResult result, Combatant source)
        {
            if (source == null) return;
            var progression = source.GetComponent<PlayerProgression>();
            float mult = progression != null && progression.Class != null && progression.Class.Id == ClassId.Bulwark ? TankThreatMultiplier : 1f;
            _threat.Add(source, (result.Amount + result.Absorbed) * mult);
        }

        private void Update()
        {
            if (_self.IsDead)
            {
                _self.IsMoving = false;
                return;
            }
            UpdatePhase();
            if (!_self.CanAct)
            {
                Stop();
                return;
            }

            CollectParty();
            float time = Time.time;
            if (_chargeAt > 0f && time >= _chargeAt) FinishCharge();
            Func<Combatant, bool> valid = c => c != null && !c.IsDead && _party.Contains(c);
            var taunter = _self.Status.Source(StatusKind.Taunt, time) as Combatant;
            if (valid(taunter))
            {
                _threat.RaiseTo(taunter, _threat.TopThreat(valid) * TauntThreatRatio);
                Target = taunter;
            }
            else Target = _threat.PickTarget(Target, valid, SwitchRatio) ?? NearestPartyMember();
            if (Target == null)
            {
                Stop();
                return;
            }

            float now = Time.time;
            RunPatterns(now);
            if (now < _castingUntil)
            {
                Stop();
                return;
            }

            Vector3 toTarget = CombatService.FlatDirection(transform.position, Target.transform.position);
            float distance = CombatantRegistry.FlatDistance(transform.position, Target.transform.position);
            if (distance > _self.Stats.AttackRange)
            {
                if (_self.CanMove) Move(toTarget);
                return;
            }
            Stop();
            if (toTarget != Vector3.zero) _self.Facing = toTarget;
            _attackTimer.Duration = _self.Stats.AttackInterval * (Phase == BossPhase.Three ? 0.75f : 1f);
            if (_attackTimer.TryTrigger(now))
            {
                _self.NotifyAttacked();
                CombatService.Hit(_self, Target, DamageMultiplier);
            }
        }

        private void UpdatePhase()
        {
            var next = BossPhaseRules.PhaseFor(_self.HealthFraction, Phase);
            if (next != Phase)
            {
                Phase = next;
                float now = Time.time;
                if (Phase == BossPhase.Two)
                {
                    _nextPools = now + 3f;
                    _nextAdds = now + 1f;
                    Announce?.Invoke($"2페이즈 — 장판이 번진다! {(AddData != null ? AddData.DisplayName : "소환수")}를 먼저 처치하세요", new Color(0.85f, 0.55f, 1f));
                }
                else if (Phase == BossPhase.Three)
                {
                    _phaseThreeSince = now;
                    _nextPulse = now + 4f;
                    Announce?.Invoke("3페이즈 — 파멸 파동! 60초 후 광폭화", new Color(1f, 0.45f, 0.35f));
                }
                PhaseChanged?.Invoke(Phase);
            }
            if (IsEnraged && !_enrageAnnounced)
            {
                _enrageAnnounced = true;
                Announce?.Invoke($"{BossName}이(가) 광폭화했습니다! 피해 ×1.5", new Color(1f, 0.3f, 0.25f));
            }
        }

        private void RunPatterns(float now)
        {
            if (now < _castingUntil) return;

            if (now >= _nextSlam)
            {
                _nextSlam = now + SlamEvery;
                RaidHazard.Burst(_self, Target.transform.position, 3f, 1.5f, SlamHp * DamageMultiplier).DealsMaxHealth().Named("내려찍기");
                // 원거리 견제: the farthest member standing away from the fight gets its own slam (no safe back line).
                Combatant far = null;
                float farSq = RangedCheckDistance * RangedCheckDistance;
                foreach (var member in _party)
                {
                    if (member == null || member.IsDead || member == Target) continue;
                    float d = CombatantRegistry.FlatSqrDistance(member.transform.position, transform.position);
                    if (d > farSq) { farSq = d; far = member; }
                }
                if (far != null)
                    RaidHazard.Burst(_self, far.transform.position, 3f, 1.5f, SlamHp * DamageMultiplier).DealsMaxHealth().Named("내려찍기");
                _castingUntil = now + 1.5f;
                return;
            }

            if (Special != RaidSpecial.None && now >= _nextSpecial && (Special != RaidSpecial.VoidCollapse || Phase >= BossPhase.Two))
            {
                _nextSpecial = now + SpecialEvery(Special);
                DoSpecial(now);
                return;
            }

            if (Phase >= BossPhase.Two && now >= _nextPools)
            {
                _nextPools = now + PoolsEvery;
                int placed = 0;
                foreach (var member in _party)
                {
                    if (member.IsDead || placed >= PoolsPerCast) continue;
                    RaidHazard.Linger(_self, member.transform.position, 2f, 1.2f, 6f, 0.5f, PoolTickHp * DamageMultiplier).DealsMaxHealth().Named("장판");
                    placed++;
                }
            }

            if (Phase >= BossPhase.Two && now >= _nextAdds)
            {
                _nextAdds = now + AddsEvery;
                SpawnAdds(2);
            }

            if (Phase == BossPhase.Three && now >= _nextPulse)
            {
                _nextPulse = now + PulseEvery;
                // Unavoidable raid-wide pulse: healers must top everyone up (hazard sits outside AI dodge checks).
                // PulseExecutes (전투력 미달) turns it into an instant death for those it matches.
                RaidHazard.Burst(_self, ArenaCenter, ArenaRadius + 6f, 2f, 0.45f * DamageMultiplier).MarkUnavoidable().Executes(PulseExecutes).Named("파멸 파동");
                Announce?.Invoke("파멸 파동!", new Color(1f, 0.6f, 0.4f));
            }
        }

        public static float SpecialEvery(RaidSpecial special)
        {
            switch (special)
            {
                case RaidSpecial.PoisonMist: return 16f;
                case RaidSpecial.IceFall: return 15f;
                case RaidSpecial.Charge: return 14f;
                case RaidSpecial.VoidCollapse: return 20f;
                default: return float.MaxValue;
            }
        }

        private static float SpecialFirstDelay(RaidSpecial special) => special == RaidSpecial.VoidCollapse ? 4f : 7f;

        /// <summary>Last special the boss used (tests and the HUD can read it).</summary>
        public int SpecialsUsed { get; private set; }

        private void DoSpecial(float now)
        {
            SpecialsUsed++;
            switch (Special)
            {
                case RaidSpecial.PoisonMist:
                    // 독안개 확산: six poison pools scattered over the arena.
                    for (int i = 0; i < 6; i++)
                    {
                        var p = ArenaCenter + RandomInCircle(ArenaRadius - 2f);
                        RaidHazard.Linger(_self, p, 2.5f, 1.2f, 8f, 0.5f, MistTickHp * DamageMultiplier).DealsMaxHealth().Named("독안개");
                    }
                    Announce?.Invoke("독안개 확산! 초록 장판을 피하세요", new Color(0.5f, 0.9f, 0.6f));
                    break;
                case RaidSpecial.IceFall:
                    // 빙염 낙하: a spike under every party member at once — standing together stacks the hits.
                    foreach (var member in _party)
                        if (!member.IsDead) RaidHazard.Burst(_self, member.transform.position, 2.2f, 1.8f, IceFallHp * DamageMultiplier).DealsMaxHealth().Named("빙염 낙하");
                    _castingUntil = now + 1.2f;
                    Announce?.Invoke("빙염 낙하! 흩어지세요", new Color(0.65f, 0.85f, 1f));
                    break;
                case RaidSpecial.Charge:
                {
                    // 수호자의 돌진: telegraphed line to the farthest member, then the boss lands at its end.
                    Combatant far = null;
                    float best = -1f;
                    foreach (var member in _party)
                    {
                        if (member.IsDead) continue;
                        float d = CombatantRegistry.FlatDistance(transform.position, member.transform.position);
                        if (d > best)
                        {
                            best = d;
                            far = member;
                        }
                    }
                    if (far == null) break;
                    _chargeTo = ClampToArena(far.transform.position);
                    Vector3 from = transform.position;
                    float length = CombatantRegistry.FlatDistance(from, _chargeTo);
                    int steps = Mathf.Max(1, Mathf.CeilToInt(length / 2.5f));
                    for (int i = 1; i <= steps; i++)
                        RaidHazard.Burst(_self, Vector3.Lerp(from, _chargeTo, i / (float)steps), 1.8f, 1.5f, ChargeHp * DamageMultiplier).DealsMaxHealth().Named("돌진");
                    _chargeAt = now + 1.5f;
                    _castingUntil = now + 1.7f;
                    Announce?.Invoke($"{BossName}의 돌진! 표시된 길에서 비키세요", new Color(1f, 0.8f, 0.4f));
                    break;
                }
                case RaidSpecial.VoidCollapse:
                {
                    // 심연 붕괴: everything collapses except one bright safe circle.
                    Vector3 safe = ArenaCenter + RandomInCircle(ArenaRadius * 0.55f);
                    const float safeRadius = 4.5f, step = 4f;
                    for (float x = -ArenaRadius; x <= ArenaRadius; x += step)
                        for (float z = -ArenaRadius; z <= ArenaRadius; z += step)
                        {
                            var p = ArenaCenter + new Vector3(x, 0f, z);
                            if (CombatantRegistry.FlatDistance(p, ArenaCenter) > ArenaRadius + 1f) continue;
                            // No blast reaches into the marked circle: what is drawn as safe is safe.
                            if (CombatantRegistry.FlatDistance(p, safe) < safeRadius + 2.7f) continue;
                            RaidHazard.Burst(_self, p, 2.7f, CollapseWarn, CollapseHp * DamageMultiplier).DealsMaxHealth().Named("심연 붕괴");
                        }
                    var marker = new GameObject("Safe Circle");
                    GroundDecal.Disc(marker.transform, safe, safeRadius * 2f, new Color(1f, 0.95f, 0.6f, 0.55f), PlaceholderSprites.Ring);
                    Destroy(marker, CollapseWarn + 0.2f);
                    _castingUntil = now + CollapseWarn;
                    Announce?.Invoke("심연 붕괴! 빛나는 원 안으로!", new Color(0.8f, 0.6f, 1f));
                    break;
                }
            }
        }

        private void FinishCharge()
        {
            _chargeAt = -1f;
            if (_self.IsDead) return;
            _body.enabled = false;
            transform.position = new Vector3(_chargeTo.x, transform.position.y, _chargeTo.z);
            _body.enabled = true;
        }

        private Vector3 ClampToArena(Vector3 p)
        {
            var offset = new Vector3(p.x - ArenaCenter.x, 0f, p.z - ArenaCenter.z);
            float max = ArenaRadius - 1.5f;
            if (offset.magnitude > max) offset = offset.normalized * max;
            return ArenaCenter + offset;
        }

        private static Vector3 RandomInCircle(float radius)
        {
            var v = UnityEngine.Random.insideUnitCircle * radius;
            return new Vector3(v.x, 0f, v.y);
        }

        private void SpawnAdds(int count)
        {
            _adds.RemoveAll(a => a == null);
            int alive = 0;
            foreach (var a in _adds) if (!a.IsDead) alive++;
            if (AddData == null) return;
            for (int i = 0; i < count && alive < MaxAdds; i++, alive++)
            {
                float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                Vector3 pos = transform.position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 3f;
                var add = CharacterFactory.Create(AddData, Team.Monster, pos, $"{AddData.DisplayName} {_adds.Count + 1}");
                add.gameObject.AddComponent<MonsterController>().Home = ArenaCenter;
                _adds.Add(add);
            }
            Announce?.Invoke($"{AddData.DisplayName}이(가) 나타났습니다!", new Color(0.85f, 0.55f, 1f));
        }

        private void CollectParty()
        {
            _party.Clear();
            float rSq = (ArenaRadius + 8f) * (ArenaRadius + 8f);
            foreach (var c in CombatantRegistry.Combatants)
                if (_self.IsEnemyOf(c) && CombatantRegistry.FlatSqrDistance(ArenaCenter, c.transform.position) <= rSq)
                    _party.Add(c);
        }

        private Combatant NearestPartyMember()
        {
            Combatant best = null;
            float bestSq = float.MaxValue;
            foreach (var c in _party)
            {
                if (c.IsDead) continue;
                float d = CombatantRegistry.FlatSqrDistance(transform.position, c.transform.position);
                if (d < bestSq)
                {
                    bestSq = d;
                    best = c;
                }
            }
            return best;
        }

        private void Move(Vector3 direction)
        {
            if (direction == Vector3.zero) return;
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
