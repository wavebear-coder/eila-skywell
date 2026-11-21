using System;
using System.Collections.Generic;
using ProjectJ.Core.AI;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Raid;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>
    /// 균열군주 모르겐 (GDD §9). Targets the highest-threat party member (방벽수 deals 3× threat).
    /// P1: basic attacks + telegraphed 균열 강타 on the target · P2: + lingering 균열 장판 under party members and
    /// 분열체 adds · P3: faster attacks + unavoidable 파멸 파동, enrage after 60 s.
    /// </summary>
    [RequireComponent(typeof(CharacterController), typeof(Combatant))]
    public sealed class RaidBossController : MonoBehaviour
    {
        public const float TankThreatMultiplier = 4f;

        public CharacterData AddData;
        public Vector3 ArenaCenter;
        public float ArenaRadius = 16f;
        public int MaxAdds = 4;

        [Header("Pattern timings (s)")]
        public float SlamEvery = 9f;
        public float PoolsEvery = 14f;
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
            Target = _threat.Top(c => c != null && !c.IsDead && _party.Contains(c)) ?? NearestPartyMember();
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
                    Announce?.Invoke("2페이즈 — 균열이 번진다! 분열체를 먼저 처치하세요", new Color(0.85f, 0.55f, 1f));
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
                Announce?.Invoke("모르겐이 광폭화했습니다! 피해 ×1.5", new Color(1f, 0.3f, 0.25f));
            }
        }

        private void RunPatterns(float now)
        {
            if (now < _castingUntil) return;

            if (now >= _nextSlam)
            {
                _nextSlam = now + SlamEvery;
                RaidHazard.Burst(_self, Target.transform.position, 3f, 1.5f, 1.8f * DamageMultiplier);
                _castingUntil = now + 1.5f;
                return;
            }

            if (Phase >= BossPhase.Two && now >= _nextPools)
            {
                _nextPools = now + PoolsEvery;
                int placed = 0;
                foreach (var member in _party)
                {
                    if (member.IsDead || placed >= 3) continue;
                    RaidHazard.Linger(_self, member.transform.position, 2f, 1.2f, 6f, 0.5f, 0.25f * DamageMultiplier);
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
                RaidHazard.Burst(_self, ArenaCenter, ArenaRadius + 6f, 2f, 0.45f * DamageMultiplier).MarkUnavoidable();
                Announce?.Invoke("파멸 파동!", new Color(1f, 0.6f, 0.4f));
            }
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
            Announce?.Invoke("분열체가 나타났습니다!", new Color(0.85f, 0.55f, 1f));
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
