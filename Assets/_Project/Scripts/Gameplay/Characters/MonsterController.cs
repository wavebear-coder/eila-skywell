using ProjectJ.Core.AI;
using ProjectJ.Core.Combat;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>Executes MonsterBrain decisions: idle, chase, attack, leash back home (healing), dead.</summary>
    [RequireComponent(typeof(CharacterController), typeof(Combatant))]
    public sealed class MonsterController : MonoBehaviour
    {
        private CharacterController _body;
        private Combatant _self;
        private CooldownTimer _attackTimer;
        private MonsterTuning _tuning;

        public Vector3 Home { get; set; }

        /// <summary>
        /// 비선공 (field monsters): never picks a fight — it only fights back against whoever hit it (or taunts it), and
        /// keeps on that attacker until it dies, gets away (leash) or the monster walks home.
        /// </summary>
        public bool Passive { get; set; }

        private Combatant _provoker;
        public MonsterState State { get; private set; } = MonsterState.Idle;

        private void Awake()
        {
            _body = GetComponent<CharacterController>();
            _self = GetComponent<Combatant>();
            Home = transform.position;
        }

        private void Start()
        {
            _tuning = _self.Data != null ? _self.Data.ToMonsterTuning() : MonsterTuning.Default;
            _attackTimer = new CooldownTimer(_self.Stats.AttackInterval);
            // Stagger first attack so packs don't hit in lockstep.
            _attackTimer.TryTrigger(Time.time - Random.Range(0f, _self.Stats.AttackInterval));
        }

        /// <summary>Seconds a hit keeps a monster provoked (it fights back from outside its aggro range).</summary>
        public const float ProvokeSeconds = 6f;
        private float _provokedUntil;

        private void OnEnable()
        {
            _self.Revived += OnRevived;
            _self.Damaged += OnDamaged;
        }

        private void OnDisable()
        {
            _self.Revived -= OnRevived;
            _self.Damaged -= OnDamaged;
        }

        private void OnRevived()
        {
            State = MonsterState.Idle;
            _body.enabled = true;
            _provokedUntil = 0f;
            _provoker = null;
        }

        private void OnDamaged(DamageResult result, Combatant source)
        {
            if (source == null || !_self.IsEnemyOf(source)) return;
            _provokedUntil = Time.time + ProvokeSeconds;
            if (_provoker == null || _provoker.IsDead || State == MonsterState.Idle || State == MonsterState.Return) _provoker = source;
        }

        private void Update()
        {
            // 도발: the taunter is the target while it lasts.
            var target = _self.Status.Source(StatusKind.Taunt, Time.time) as Combatant;
            if (target == null || target.IsDead) target = Passive ? Retaliation() : CombatantRegistry.FindNearestEnemy(_self);
            else _provokedUntil = Mathf.Max(_provokedUntil, Time.time + 0.5f);
            var senses = new MonsterSenses
            {
                IsDead = _self.IsDead,
                HasTarget = target != null,
                DistanceToTarget = target != null ? CombatantRegistry.FlatDistance(transform.position, target.transform.position) : float.MaxValue,
                DistanceFromHome = CombatantRegistry.FlatDistance(transform.position, Home),
                Provoked = Time.time < _provokedUntil && State != MonsterState.Return,
            };

            if (!_self.IsDead && !_self.CanAct)
            {
                _self.IsMoving = false;
                _body.SimpleMove(Vector3.zero);
                return;
            }

            var previous = State;
            State = MonsterBrain.Decide(State, senses, _tuning);
            if (previous == MonsterState.Return && State == MonsterState.Idle) _self.HealToFull();

            switch (State)
            {
                case MonsterState.Dead:
                    _self.IsMoving = false;
                    if (_body.enabled) _body.enabled = false; // corpses don't block
                    break;
                case MonsterState.Idle:
                    _self.IsMoving = false;
                    _body.SimpleMove(Vector3.zero);
                    break;
                case MonsterState.Chase:
                    Move(CombatService.FlatDirection(transform.position, target.transform.position), 1f);
                    break;
                case MonsterState.Return:
                    Move(CombatService.FlatDirection(transform.position, Home), 1.3f);
                    break;
                case MonsterState.Attack:
                    _self.IsMoving = false;
                    _body.SimpleMove(Vector3.zero);
                    var face = CombatService.FlatDirection(transform.position, target.transform.position);
                    if (face != Vector3.zero) _self.Facing = face;
                    if (_attackTimer.TryTrigger(Time.time))
                    {
                        _self.NotifyAttacked();
                        CombatService.Hit(_self, target, 1f, HitKind.Basic);
                    }
                    break;
            }
        }

        /// <summary>비선공 target: the attacker, while provoked or still fighting it.</summary>
        private Combatant Retaliation()
        {
            if (_provoker == null || _provoker.IsDead || SafeZone.IsSafe(_provoker) || State == MonsterState.Return)
            {
                _provoker = null;
                return null;
            }
            bool fighting = State == MonsterState.Chase || State == MonsterState.Attack;
            if (!fighting && Time.time >= _provokedUntil)
            {
                _provoker = null;
                return null;
            }
            return _provoker;
        }

        private void Move(Vector3 direction, float speedFactor)
        {
            if (direction == Vector3.zero) return;
            if (!_self.CanMove)
            {
                _self.IsMoving = false;
                _body.SimpleMove(Vector3.zero);
                return;
            }
            _self.Facing = direction;
            _self.IsMoving = true;
            _body.SimpleMove(direction * (_self.Stats.MoveSpeed * speedFactor * _self.SpeedFactor));
        }
    }
}
