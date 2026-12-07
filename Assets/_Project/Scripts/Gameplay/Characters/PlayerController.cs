using System;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Items;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectJ.Gameplay
{
    /// <summary>사망 원인: who hit the player in the last <see cref="Window"/> seconds before death, biggest first.</summary>
    public sealed class DeathRecap
    {
        public const float Window = 10f;

        public readonly struct Source
        {
            public readonly string Name;
            public readonly int Damage, Hits, Crits;

            public Source(string name, int damage, int hits, int crits)
            {
                Name = name;
                Damage = damage;
                Hits = hits;
                Crits = crits;
            }
        }

        /// <summary>Who landed the killing blow ("알 수 없음" if nobody did, e.g. a hazard without a source).</summary>
        public string Killer = "알 수 없음";
        public int KillingBlow;
        public int TotalDamage;
        public float MaxHealth;
        public System.Collections.Generic.List<Source> Sources = new System.Collections.Generic.List<Source>();
    }

    /// <summary>
    /// Player movement + auto-combat:
    /// - Joystick/WASD moves camera-relative; manual movement cancels auto-chase.
    /// - With no input and <see cref="GameSettings.AutoCombat"/> on, auto-targets the nearest enemy within
    ///   the 추적 범위 (<see cref="GameSettings.AutoChaseRange"/>), walks into range and basic-attacks. With it off, the player stands still.
    ///   The range is measured from the 기준점 (<see cref="AutoAnchor"/>): monsters farther from it are neither sought nor chased.
    /// - Holding the attack button (Space / gamepad South / on-screen button) does the same chase-and-attack
    ///   regardless of the auto setting.
    /// </summary>
    [RequireComponent(typeof(CharacterController), typeof(Combatant))]
    public sealed class PlayerController : MonoBehaviour, ICasterHost
    {
        [Tooltip("Chase radius override (raids); 0 = the 설정 추적 범위.")]
        public float AutoChaseRange;
        [Tooltip("사망 후 마을 부활까지 (초). The death screen can revive earlier.")]
        public float RespawnDelay = 30f;
        [Tooltip("Off during raids: a fallen player stays down until the raid ends.")]
        public bool RespawnEnabled = true;
        [Tooltip("Ranged classes draw a tracer for basic attacks.")]
        public bool RangedBasicAttack;
        public Color TracerColor = Color.white;

        private CharacterController _body;
        private Combatant _self;
        private InputAction _move, _attack;
        private CooldownTimer _attackTimer;
        private float _lockedUntil, _respawnAt = -1f;
        private float _recallStart = -1f, _recallDuration;
        private Vector3 _recallTo;
        private readonly System.Collections.Generic.List<Vector3> _travel = new System.Collections.Generic.List<Vector3>();
        private Vector3 _stuckCheckFrom, _sidestep;
        private float _stuckCheckAt, _sidestepUntil;
        private int _steerFrame = -2;

        public Combatant Self => _self;

        /// <summary>The last death's 사망 원인 (null until the player has died once).</summary>
        public DeathRecap LastDeath { get; private set; }
        /// <summary>Seconds until the automatic 마을 부활 (0 when alive or when respawn is disabled, e.g. raids).</summary>
        public float RespawnRemaining => _self != null && _self.IsDead && RespawnEnabled && _respawnAt >= 0f ? Mathf.Max(0f, _respawnAt - Time.time) : 0f;
        /// <summary>Raised after the player comes back in town (death screen button or the countdown).</summary>
        public event System.Action Respawned;

        private readonly System.Collections.Generic.List<(float time, string name, int amount, bool crit)> _recentHits =
            new System.Collections.Generic.List<(float, string, int, bool)>();

        /// <summary>Time.time when HP/MP potions can be drunk again (shared cooldown).</summary>
        public float PotionReadyAt { get; set; }

        /// <summary>Where a fallen player comes back (town). Defaults to the position the player was created at.</summary>
        public Vector3 SpawnPoint { get; set; }

        /// <summary>Raised when a recall finishes (true) or is interrupted (false).</summary>
        public event System.Action<bool> RecallEnded;
        public bool IsRecalling => _recallStart >= 0f;
        public float RecallProgress => IsRecalling ? Mathf.Clamp01((Time.time - _recallStart) / _recallDuration) : 0f;
        public Combatant CurrentTarget { get; private set; }

        /// <summary>지정 대상 (근처 탐지 탭): chased and attacked even with 자동 전투 off, until it dies, moves past this range or the joystick moves.</summary>
        public const float EngageRange = 45f;
        private Combatant _engage;
        public Combatant EngageTarget => _engage != null && !_engage.IsDead ? _engage : null;

        /// <summary>Locks onto <paramref name="target"/> (an enemy): cancels 자동 이동 / 귀환 and fights it.</summary>
        public bool Engage(Combatant target)
        {
            if (_self == null || _self.IsDead || target == null || target == _self || target.IsDead) return false;
            if (!_self.IsEnemyOf(target) || SafeZone.IsSafe(target) || Combatant.PvpBlocked(_self, target)) return false;
            if (IsRecalling) CancelRecall();
            if (IsTraveling) CancelTravel();
            _engage = target;
            CurrentTarget = target;
            AutoAnchor = null;
            _huntHome = null;
            _resting = false;
            return true;
        }

        public void ClearEngage() => _engage = null;

        /// <summary>
        /// 자동 사냥 waits (침입 경고 not answered yet): no new hunting, but 반격 and manual attacks still work. The 자동
        /// setting itself is untouched.
        /// </summary>
        public bool AutoHuntPaused => Time.time < _huntHeldUntil;
        private float _huntHeldUntil;

        /// <summary>Holds 자동 사냥 for <paramref name="seconds"/>; call again to keep holding.</summary>
        public void HoldAutoHunt(float seconds) => _huntHeldUntil = Time.time + seconds;

        public void ReleaseAutoHunt() => _huntHeldUntil = 0f;

        /// <summary>Map travel: walking a waypoint route on its own (no auto-combat on the way).</summary>
        public bool IsTraveling => _travel.Count > 0;
        public Vector3 TravelDestination => IsTraveling ? _travel[_travel.Count - 1] : transform.position;
        /// <summary>Raised when map travel arrives (true) or is cancelled by the player / death (false).</summary>
        public event System.Action<bool> TravelEnded;

        /// <summary>What the current travel heads for ("이끼 들판 Lv.5", later quest targets …); null when not traveling.</summary>
        public string TravelLabel => IsTraveling ? _travelLabel : null;
        private string _travelLabel;

        /// <summary>
        /// Metres left along the route (1 world unit = 1 m): to the next waypoint, then waypoint to waypoint. 0 when not traveling.
        /// </summary>
        public float TravelRemainingDistance
        {
            get
            {
                if (!IsTraveling) return 0f;
                float d = CombatantRegistry.FlatDistance(transform.position, _travel[0]);
                for (int i = 1; i < _travel.Count; i++) d += CombatantRegistry.FlatDistance(_travel[i - 1], _travel[i]);
                return d;
            }
        }

        /// <summary>
        /// Starts walking through <paramref name="waypoints"/> (last = destination). Cancels a recall. <paramref name="label"/>
        /// names the destination for the on-screen distance readout (map travel, quest auto-move …).
        /// </summary>
        public bool BeginTravel(System.Collections.Generic.IList<Vector3> waypoints, string label = null)
        {
            if (_self.IsDead || waypoints == null || waypoints.Count == 0) return false;
            if (IsRecalling) CancelRecall();
            Mount(); // 자동 이동 (맵 이동 · 퀘스트 · 보급) rides automatically
            _travelLabel = label;
            AutoAnchor = null;
            _huntHome = null;
            _travel.Clear();
            _travel.AddRange(waypoints);
            CurrentTarget = null;
            _steerFrame = -2; // a new route starts a new stuck check
            return true;
        }

        public void CancelTravel()
        {
            if (!IsTraveling) return;
            _travel.Clear();
            TravelEnded?.Invoke(false);
        }

        /// <summary>
        /// Direction to walk this frame (자동 이동 · 자동 추적): barely moved for 0.8 s (rock, wall, a body straight ahead)
        /// → side-step briefly. The check restarts whenever steering was interrupted.
        /// </summary>
        private Vector3 Unstick(Vector3 dir)
        {
            if (Time.frameCount - _steerFrame > 1)
            {
                _stuckCheckFrom = transform.position;
                _stuckCheckAt = Time.time + 0.8f;
                _sidestepUntil = 0f;
            }
            _steerFrame = Time.frameCount;
            if (Time.time >= _stuckCheckAt)
            {
                if (CombatantRegistry.FlatDistance(transform.position, _stuckCheckFrom) < 0.4f)
                {
                    _sidestep = Vector3.Cross(Vector3.up, dir) * (UnityEngine.Random.value < 0.5f ? -1f : 1f);
                    _sidestepUntil = Time.time + 0.7f;
                }
                _stuckCheckFrom = transform.position;
                _stuckCheckAt = Time.time + 0.8f;
            }
            return Time.time < _sidestepUntil ? (dir * 0.25f + _sidestep).normalized : dir;
        }

        /// <summary>One travel step.</summary>
        private bool TickTravel()
        {
            if (!IsTraveling) return false;
            const float reach = 0.8f;
            while (_travel.Count > 0 && CombatantRegistry.FlatDistance(transform.position, _travel[0]) <= reach) _travel.RemoveAt(0);
            if (_travel.Count == 0)
            {
                Idle();
                TravelEnded?.Invoke(true);
                return true;
            }

            if (_self.CanMove) MoveTowards(Unstick(CombatService.FlatDirection(transform.position, _travel[0])), 1f);
            else Idle();
            return true;
        }


        // ---------- 탈것 (탑승 / 하차) ----------

        /// <summary>True while riding: the worn mount's speed bonus applies only now.</summary>
        public bool IsMounted { get; private set; }
        /// <summary>(mounted) — raised on every 탑승 / 하차.</summary>
        public event System.Action<bool> MountChanged;

        /// <summary>Worn mount's riding speed bonus in m/s (added to the base move speed); 0 without a mount.</summary>
        public float MountSpeedBonus
        {
            get
            {
                if (_progression == null) _progression = GetComponent<PlayerProgression>();
                return _progression != null && _progression.Cosmetics != null ? _progression.Cosmetics.MountSpeed : 0f;
            }
        }

        public bool CanMount => _self != null && !_self.IsDead && MountSpeedBonus > 0f;

        /// <summary>탑승. False without a worn mount (or when dead / already riding).</summary>
        public bool Mount()
        {
            if (IsMounted || !CanMount) return false;
            IsMounted = true;
            MountChanged?.Invoke(true);
            return true;
        }

        /// <summary>하차 (also automatic on attacking, casting, taking damage, dying or removing the mount).</summary>
        public bool Dismount()
        {
            if (!IsMounted) return false;
            IsMounted = false;
            MountChanged?.Invoke(false);
            return true;
        }

        /// <summary>탑승 / 하차 button.</summary>
        public bool ToggleMount() => IsMounted ? Dismount() : Mount();

        private void OnAttackedDismount() => Dismount();

        /// <summary>m/s added to the move speed right now (riding = the mount's speed, on foot = 0).</summary>
        public float MountSpeedAdd => IsMounted ? MountSpeedBonus : 0f;

        /// <summary>Chase radius: never shorter than the attack range plus a margin (ranged classes).</summary>
        public float EffectiveChaseRange =>
            Mathf.Max(AutoChaseRange > 0f ? AutoChaseRange : GameSettings.AutoChaseRange, _self.Stats.AttackRange + 3f);

        public void Configure(ClassData classData)
        {
            if (classData == null) return;
            RangedBasicAttack = classData.RangedBasicAttack;
            TracerColor = Color.Lerp(classData.Color, Color.white, 0.4f);
        }

        /// <summary>Blocks movement/auto-attack while a skill animation (e.g. dash) runs.</summary>
        public void LockFor(float seconds) => _lockedUntil = Mathf.Max(_lockedUntil, Time.time + seconds);
        public bool IsLocked => Time.time < _lockedUntil;

        /// <summary>자동 사냥: a skill move (순간이동 · 후방 돌진) stays within the 추적 범위 of the 사냥 기준점.</summary>
        public bool AllowsSkillMoveTo(Vector3 point) =>
            !AutoAnchor.HasValue || CombatantRegistry.FlatDistance(AutoAnchor.Value, point) <= EffectiveChaseRange;

        /// <summary>Test/automation hook: overrides stick input when non-null.</summary>
        public Vector2? InputOverride { get; set; }

        /// <summary>Test/automation hook: overrides the attack button state when non-null.</summary>
        public bool? AttackOverride { get; set; }

        /// <summary>True while the basic-attack button is held.</summary>
        public bool IsAttackHeld => AttackOverride ?? _attack.IsPressed();

        private void Awake()
        {
            _body = GetComponent<CharacterController>();
            _self = GetComponent<Combatant>();
            SpawnPoint = transform.position;

            _move = new InputAction("Move", InputActionType.Value);
            _move.AddBinding("<Gamepad>/leftStick"); // also driven by the on-screen joystick
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");

            _attack = new InputAction("Attack", InputActionType.Button);
            _attack.AddBinding("<Gamepad>/buttonSouth"); // also driven by the on-screen attack button
            _attack.AddBinding("<Keyboard>/space");
        }

        private void Start() => _attackTimer = new CooldownTimer(_self.Stats.AttackInterval);

        private void OnEnable()
        {
            _move.Enable();
            _attack.Enable();
            _self.Died += OnDied;
            _self.Damaged += OnDamaged;
            _self.Revived += ForgetAttackers;
            _self.Attacked += OnAttackedDismount;
        }

        private void OnDisable()
        {
            _move.Disable();
            _attack.Disable();
            _self.Died -= OnDied;
            _self.Damaged -= OnDamaged;
            _self.Revived -= ForgetAttackers;
            _self.Attacked -= OnAttackedDismount;
        }

        private void OnDestroy()
        {
            _move.Dispose();
            _attack.Dispose();
        }

        private void OnDamaged(DamageResult result, Combatant source)
        {
            // Another player swung at us (hit or miss): 자동 전투 may fight back, like a 선공 monster.
            if (source != null && source.IsCharacter && _self.IsEnemyOf(source))
            {
                _pvpAggressor = source;
                _pvpAggressorAt = Time.time;
            }
            if (IsRecalling && _recallBreaksOnDamage && result.Amount > 0) CancelRecall();
            if (result.IsMiss || result.Amount <= 0) return;
            Dismount();
            float now = Time.time;
            _lastHurtAt = now;
            if (source != null && _self.IsEnemyOf(source))
            {
                _lastAttacker = source;
                if (_hitBy.Count > 32) _hitBy.Clear(); // old attackers; live ones are re-added by their next hit
                _hitBy[source] = now;
            }
            _recentHits.RemoveAll(h => now - h.time > DeathRecap.Window);
            _recentHits.Add((now, NameOf(source), result.Amount, result.IsCritical));
        }

        private static string NameOf(Combatant source)
        {
            if (source == null) return "알 수 없음";
            var data = source.Data;
            return data != null ? $"{data.DisplayName} Lv.{data.Level}" : source.name;
        }

        private DeathRecap BuildRecap()
        {
            float now = Time.time;
            var recap = new DeathRecap { MaxHealth = _self.Stats.MaxHealth };
            var byName = new System.Collections.Generic.Dictionary<string, (int damage, int hits, int crits)>();
            foreach (var h in _recentHits)
            {
                if (now - h.time > DeathRecap.Window) continue;
                byName.TryGetValue(h.name, out var t);
                byName[h.name] = (t.damage + h.amount, t.hits + 1, t.crits + (h.crit ? 1 : 0));
                recap.TotalDamage += h.amount;
            }
            if (_recentHits.Count > 0)
            {
                var last = _recentHits[_recentHits.Count - 1];
                recap.Killer = last.name;
                recap.KillingBlow = last.amount;
            }
            foreach (var pair in byName) recap.Sources.Add(new DeathRecap.Source(pair.Key, pair.Value.damage, pair.Value.hits, pair.Value.crits));
            recap.Sources.Sort((a, b) => b.Damage.CompareTo(a.Damage));
            return recap;
        }

        private bool _recallBreaksOnDamage = true;

        /// <summary>
        /// Channel for <paramref name="duration"/> seconds, then teleport. Moving cancels; taking damage cancels too unless
        /// <paramref name="breaksOnDamage"/> is false (자동 귀환 when out of potions — it would never finish mid-fight).
        /// </summary>
        public bool BeginRecall(Vector3 destination, float duration, bool breaksOnDamage = true)
        {
            _travel.Clear();
            if (_self.IsDead || IsRecalling) return false;
            _recallTo = destination;
            _recallBreaksOnDamage = breaksOnDamage;
            _recallDuration = Mathf.Max(0.01f, duration);
            _recallStart = Time.time;
            CurrentTarget = null;
            return true;
        }

        public void CancelRecall()
        {
            if (!IsRecalling) return;
            _recallStart = -1f;
            RecallEnded?.Invoke(false);
        }

        /// <summary>True when the last death was dealt by another player (PvP 사망). No death has a penalty.</summary>
        public bool LastDeathWasPvp => _self != null && _self.KilledByPlayer;
        /// <summary><see cref="FieldPlayer.Id"/> of the player who killed us last (null for PvE deaths).</summary>
        public string LastPvpKillerId => _self != null ? _self.KillerPlayerId : null;

        /// <summary>A new life starts without old grudges: no 반격 on whoever hit us before dying.</summary>
        private void ForgetAttackers()
        {
            _pvpAggressor = null;
            _lastAttacker = null;
            _hitBy.Clear();
        }

        private void OnDied()
        {
            LastDeath = BuildRecap();
            _recentHits.Clear();
            CancelRecall();
            AutoAnchor = null;
            _respawnAt = Time.time + RespawnDelay;
            _self.IsMoving = false;
            CurrentTarget = null;
        }

        /// <summary>전투 밖 회복: after this many seconds without taking damage (field only — town heals faster)…</summary>
        public const float OutOfCombatRegenDelay = 4f;
        /// <summary>…regain this share of max HP per second.</summary>
        public const float OutOfCombatRegen = 0.03f;
        private float _lastHurtAt = -999f;
        [Tooltip("전투 밖 회복 on/off (tests that measure other regen switch it off).")]
        public bool OutOfCombatRegenEnabled = true;

        /// <summary>True once the player hasn't been hit for <see cref="OutOfCombatRegenDelay"/> seconds.</summary>
        public bool IsOutOfCombat => Time.time - _lastHurtAt >= OutOfCombatRegenDelay;

        private void TickOutOfCombatRegen()
        {
            if (!OutOfCombatRegenEnabled || _self == null || _self.IsDead || !IsOutOfCombat || _self.HealthFraction >= 1f) return;
            if (SafeZone.IsSafe(_self)) return; // the town has its own (faster) regen
            _self.Regenerate(_self.Stats.MaxHealth * OutOfCombatRegen * Time.deltaTime);
        }

        private float _hpRegenTimer;
        private float _naturalHpTimer;

        /// <summary>HP 자연 회복량 (코스튬): a flat amount every 15 s.</summary>
        private void TickNaturalHp()
        {
            if (_self == null || _self.IsDead || _self.Stats.HpRegenFlat <= 0f)
            {
                _naturalHpTimer = 0f;
                return;
            }
            _naturalHpTimer += Time.deltaTime;
            if (_naturalHpTimer < ProjectJ.Core.Growth.StatFormula.NaturalRegenInterval) return;
            _naturalHpTimer -= ProjectJ.Core.Growth.StatFormula.NaturalRegenInterval;
            _self.Regenerate(_self.Stats.HpRegenFlat);
        }

        /// <summary>HP 재생 (equipment special option): every 5 s, restore that % of max HP at once.</summary>
        private void TickHpRegen()
        {
            if (_self == null || _self.IsDead || _self.Stats.HpRegen <= 0f)
            {
                _hpRegenTimer = 0f;
                return;
            }
            _hpRegenTimer += Time.deltaTime;
            if (_hpRegenTimer < ItemStats.RegenPeriodSeconds) return;
            _hpRegenTimer -= ItemStats.RegenPeriodSeconds;
            _self.Regenerate(_self.Stats.MaxHealth * _self.Stats.HpRegen);
        }

        /// <summary>The joystick / movement keys are moving the character this frame.</summary>
        public bool IsSteering { get; private set; }

        private void Update()
        {
            IsSteering = false;
            TickHpRegen();
            TickNaturalHp();
            TickOutOfCombatRegen();
            if (IsMounted && (_self.IsDead || MountSpeedBonus <= 0f)) Dismount();
            if (_self.IsDead)
            {
                if (IsTraveling) CancelTravel();
                if (RespawnEnabled && _respawnAt >= 0f && Time.time >= _respawnAt) Respawn();
                return;
            }
            if (IsLocked) return;
            if (!_self.CanAct)
            {
                Idle();
                return;
            }

            Vector2 input = InputOverride ?? _move.ReadValue<Vector2>();
            if (IsRecalling)
            {
                if (input.sqrMagnitude > 0.01f) CancelRecall();
                else
                {
                    Idle();
                    if (Time.time >= _recallStart + _recallDuration)
                    {
                        _recallStart = -1f;
                        Teleport(_recallTo);
                        var cam = Camera.main != null ? Camera.main.GetComponent<QuarterViewCamera>() : null;
                        if (cam != null && cam.Target == transform) cam.SnapToTarget();
                        RecallEnded?.Invoke(true);
                    }
                    return;
                }
            }
            if (input.sqrMagnitude > 0.01f && _self.CanMove)
            {
                IsSteering = true;
                CameraFacing.GroundAxes(out var right, out var forward);
                Vector3 dir = right * input.x + forward * input.y;
                if (dir.sqrMagnitude > 1f) dir.Normalize();
                MoveTowards(dir, Mathf.Clamp01(input.magnitude));
                CurrentTarget = null;
                _engage = null;
                AutoAnchor = null;
                _huntHome = null;
                if (IsTraveling) CancelTravel(); // the joystick takes over
                return;
            }
            if (TickTravel()) return;

            if ((GameSettings.AutoCombat && (!AutoHuntPaused || Aggressor != null)) || IsAttackHeld || EngageTarget != null) AutoCombat();
            else
            {
                if (!GameSettings.AutoCombat) AutoAnchor = null; // a 자동 사냥 hold keeps it
                CurrentTarget = null;
                Idle();
            }
        }

        /// <summary>자동 전투 휴식: below this HP share, auto-combat stops pulling new monsters…</summary>
        public const float RestBelow = 0.4f;
        /// <summary>…and waits (전투 밖 회복) until HP is back to this share. Monsters that attack meanwhile are fought.</summary>
        public const float RestUntil = 0.9f;
        private bool _resting;
        private Combatant _lastAttacker;
        private Vector3? _restPoint;
        /// <summary>The spot 휴식 left; auto-combat walks back to it afterwards.</summary>
        private Vector3? _huntHome;

        /// <summary>Set by the bootstrap on the 사냥터 map: 휴식 walks to a gap between spots first (<see cref="HuntingGrounds.RestPointNear"/>).</summary>
        public bool RestAwayFromSpots { get; set; }

        /// <summary>True while 휴식 is walking to its resting place.</summary>
        public bool IsMovingToRest => IsResting && _restPoint.HasValue &&
                                      CombatantRegistry.FlatDistance(transform.position, _restPoint.Value) > 0.8f;

        /// <summary>Walks to the 휴식 자리; false once there (or when not used).</summary>
        private bool MoveToRestPoint()
        {
            if (!RestAwayFromSpots) return false;
            if (!_restPoint.HasValue) _restPoint = HuntingGrounds.RestPointNear(transform.position);
            if (CombatantRegistry.FlatDistance(transform.position, _restPoint.Value) <= 0.8f) return false;
            if (_self.CanMove) MoveTowards(CombatService.FlatDirection(transform.position, _restPoint.Value), 1f);
            else Idle();
            return true;
        }

        /// <summary>True while auto-combat waits for HP to recover before pulling the next monster.</summary>
        public bool IsResting => _resting && _self != null && !_self.IsDead;

        /// <summary>Updates the 휴식 state; true = don't look for a new fight this frame.</summary>
        private bool TickRest()
        {
            bool auto = GameSettings.AutoCombat && !IsAttackHeld && !SafeZone.IsSafe(_self);
            if (!auto || _self.HealthFraction >= RestUntil) _resting = false;
            else if (!_resting && _self.HealthFraction < RestBelow)
            {
                _resting = true;
                if (RestAwayFromSpots) _huntHome = AutoAnchor ?? HuntingGrounds.NearestSpot(transform.position).Position;
            }
            if (!_resting) _restPoint = null;
            if (!_resting) return false;
            // A monster hitting us while we rest gets fought (and only that one).
            bool underAttack = _lastAttacker != null && !_lastAttacker.IsDead && Time.time - _lastHurtAt < 1.5f;
            if (!underAttack) return true;
            if (CurrentTarget == null || CurrentTarget.IsDead) CurrentTarget = _lastAttacker;
            return false;
        }

        /// <summary>자동 전투 fights back against a player who attacked within this many seconds — never starts PvP itself.</summary>
        public const float RetaliateWindow = 8f;
        private Combatant _pvpAggressor;
        private float _pvpAggressorAt = -999f;
        private Func<Combatant, bool> _autoSkip;

        /// <summary>The player who attacked us recently (반격 대상), or null.</summary>
        public Combatant Aggressor => _pvpAggressor != null && !_pvpAggressor.IsDead && !SafeZone.IsSafe(_pvpAggressor) &&
                                      !Combatant.PvpBlocked(_self, _pvpAggressor) && Time.time - _pvpAggressorAt < RetaliateWindow ? _pvpAggressor : null;

        /// <summary>
        /// Whether automatic targeting (자동 전투, auto-aimed skills) may pick <paramref name="c"/>: monsters always, other
        /// players only as 반격 (they attacked first). Hand-picked targets (탐지 탭 · 맞서기 · 공격 버튼) are not limited.
        /// </summary>
        public bool MayAutoTarget(Combatant c) => c != null && (!c.IsCharacter || c == Aggressor);

        /// <summary>Skip filter for automatic searches (see <see cref="MayAutoTarget"/>).</summary>
        public Func<Combatant, bool> AutoTargetSkip => _autoSkip ??= c => !MayAutoTarget(c);

        /// <summary>
        /// 자동 사냥 기준점: where 자동 전투 started hunting. Cleared by anything the player does to move (조이스틱, 자동 이동,
        /// 순간 이동 · 귀환 · 부활, 대상 지정, 공격 버튼) and by turning 자동 off; the next auto frame outside town sets it again.
        /// Kept through chasing, 휴식 and 자동 사냥 hold. Null while a raid / dungeon sets <see cref="AutoChaseRange"/>.
        /// </summary>
        public Vector3? AutoAnchor { get; private set; }

        /// <summary>How long a monster that hit us counts as still attacking (longer than its attack interval).</summary>
        private const float AttackerMemory = 3f;
        /// <summary>Slack on the longer of both attack ranges for 반격 outside the 기준점 range.</summary>
        private const float RetaliateMargin = 0.5f;
        private readonly System.Collections.Generic.Dictionary<Combatant, float> _hitBy = new System.Collections.Generic.Dictionary<Combatant, float>();
        private Func<Combatant, bool> _huntSkip;

        /// <summary>
        /// Monsters: within 추적 범위 of the 기준점, or any that recently hit us from about its or our attack range (during
        /// 휴식: from anywhere). Players (반격) and hunting without a 기준점: within 추적 범위 of ourselves.
        /// </summary>
        private bool InHuntRange(Combatant c)
        {
            float fromSelf = CombatantRegistry.FlatDistance(transform.position, c.transform.position);
            if (!AutoAnchor.HasValue || c.IsCharacter) return fromSelf <= EffectiveChaseRange;
            if (CombatantRegistry.FlatDistance(AutoAnchor.Value, c.transform.position) <= EffectiveChaseRange) return true;
            return _hitBy.TryGetValue(c, out float at) && Time.time - at < AttackerMemory &&
                   (_resting || fromSelf <= Mathf.Max(_self.Stats.AttackRange, c.Stats.AttackRange) + RetaliateMargin);
        }

        private Combatant FindAutoTarget()
        {
            if (!AutoAnchor.HasValue)
                return CombatantRegistry.FindNearestEnemy(_self, EffectiveChaseRange, IsAttackHeld ? null : AutoTargetSkip);
            _huntSkip ??= c => !MayAutoTarget(c) || !InHuntRange(c);
            return CombatantRegistry.FindNearestEnemy(_self, float.PositiveInfinity, _huntSkip);
        }

        private void AutoCombat()
        {
            // 구역 등급 is checked again every frame: a target held from before crossing the border is dropped.
            if (Combatant.PvpBlocked(_self, _engage)) _engage = null;
            if (Combatant.PvpBlocked(_self, CurrentTarget)) CurrentTarget = null;
            var focus = EngageTarget;
            if (focus != null && CombatantRegistry.FlatDistance(transform.position, focus.transform.position) > EngageRange) focus = _engage = null;
            if (!GameSettings.AutoCombat || IsAttackHeld || focus != null || AutoChaseRange > 0f) AutoAnchor = null;
            else if (!SafeZone.IsSafe(_self)) AutoAnchor ??= transform.position;
            // 자동 사냥 held: only 반격 — no new monsters, no walking to rest or back to the hunting spot.
            bool defendOnly = AutoHuntPaused && !IsAttackHeld && focus == null;
            if (focus == null && !defendOnly && TickRest())
            {
                CurrentTarget = null;
                if (!MoveToRestPoint()) Idle();
                return;
            }
            var aggressor = Aggressor;
            if (focus != null) CurrentTarget = focus;
            else if (defendOnly)
                CurrentTarget = aggressor != null &&
                                CombatantRegistry.FlatDistance(transform.position, aggressor.transform.position) <= EngageRange
                    ? aggressor
                    : null;
            else if (!IsAttackHeld && aggressor != null && (CurrentTarget == null || !CurrentTarget.IsCharacter) &&
                     CombatantRegistry.FlatDistance(transform.position, aggressor.transform.position) <= EngageRange)
                CurrentTarget = aggressor; // 반격: a player attacking us comes before monsters
            else if (!IsAttackHeld && CurrentTarget != null && !MayAutoTarget(CurrentTarget))
                CurrentTarget = FindAutoTarget(); // no PvP of our own
            else if (CurrentTarget == null || CurrentTarget.IsDead || !InHuntRange(CurrentTarget))
            {
                CurrentTarget = FindAutoTarget(); // 공격 버튼 = 수동: anyone in 추적 범위
            }

            if (CurrentTarget == null)
            {
                // After 휴식: walk back into the spot that was being hunted.
                if (_huntHome.HasValue && !defendOnly && !IsAttackHeld && CombatantRegistry.FlatDistance(transform.position, _huntHome.Value) > 1.5f)
                {
                    if (_self.CanMove) MoveTowards(CombatService.FlatDirection(transform.position, _huntHome.Value), 1f);
                    else Idle();
                    return;
                }
                _huntHome = null;
                Idle();
                return;
            }
            if (!_resting) _huntHome = null; // fighting back during 휴식 keeps the way home

            Vector3 toTarget = CombatService.FlatDirection(transform.position, CurrentTarget.transform.position);
            float distance = CombatantRegistry.FlatDistance(transform.position, CurrentTarget.transform.position);
            if (distance > _self.Stats.AttackRange)
            {
                // 자동 전투 won't walk into a telegraphed circle — but it never steps out of one either (that's the player's job).
                if (_self.CanMove && !RaidHazard.WouldEnter(transform.position, toTarget))
                {
                    Vector3 dir = Unstick(toTarget);
                    if (dir != toTarget && RaidHazard.WouldEnter(transform.position, dir)) Idle(); // no side-step into a circle either
                    else MoveTowards(dir, 1f);
                }
                else Idle();
                return;
            }

            Idle();
            if (toTarget != Vector3.zero) _self.Facing = toTarget;
            if (TryAutoSkill(GameSettings.AutoSkills)) return;
            _attackTimer.Duration = CombatService.AttackInterval(_self);
            if (_attackTimer.TryTrigger(Time.time))
            {
                _self.NotifyAttacked();
                if (RangedBasicAttack)
                    GroundEffect.SpawnLine(transform.position, CurrentTarget.transform.position, 0.12f, TracerColor, 0.12f);
                CombatService.Hit(_self, CurrentTarget, 1f, HitKind.Basic);
            }
        }

        /// <summary>
        /// 자동 사용: casts the first skill (slot order) that is ready, affordable and worth it at the current target
        /// (<see cref="SkillCaster.IsUsefulAgainst"/>) and allowed by the 스킬 window — HUD 밖 skills with 자동 사용 on in any
        /// combat, HUD skills only in AUTO mode (<paramref name="autoMode"/>). 샘·축복 are cast below 70% HP.
        /// </summary>
        private bool TryAutoSkill(bool autoMode)
        {
            if (_caster == null) _caster = GetComponent<SkillCaster>();
            if (_caster == null) return false;
            if (_progression == null) _progression = GetComponent<PlayerProgression>();
            foreach (int slot in _caster.AutoOrder) // 각성 스킬 first
            {
                bool allowed = _progression != null ? _progression.ShouldAutoCast(slot, autoMode) : autoMode;
                if (!allowed || !_caster.CanCastNow(slot)) continue;
                var skill = _caster.SkillAt(slot);
                bool heal = skill.Shape == SkillShape.HealingWell || skill.Shape == SkillShape.Blessing;
                bool useful = heal ? _self.HealthFraction < AutoHealBelow : _caster.IsUsefulAgainst(slot, CurrentTarget);
                if (useful && _caster.TryCast(slot) == CastResult.Success) return true;
            }
            return false;
        }

        /// <summary>자동 AUTO casts healing skills (샘·축복) below this HP fraction.</summary>
        public const float AutoHealBelow = 0.7f;

        private void MoveTowards(Vector3 direction, float speedFactor)
        {
            if (direction == Vector3.zero)
            {
                Idle();
                return;
            }
            _self.Facing = direction;
            _self.IsMoving = true;
            _body.SimpleMove(direction * ((_self.Stats.MoveSpeed + MountSpeedAdd) * speedFactor * _self.SpeedFactor));
        }

        private SkillCaster _caster;
        private PlayerProgression _progression;

        private void Idle()
        {
            _self.IsMoving = false;
            _body.SimpleMove(Vector3.zero); // keep gravity applied
        }

        private void Respawn()
        {
            _respawnAt = -1f;
            Teleport(SpawnPoint);
            var cam = Camera.main != null ? Camera.main.GetComponent<QuarterViewCamera>() : null;
            if (cam != null && cam.Target == transform) cam.SnapToTarget();
            _self.Revive();
            Respawned?.Invoke();
        }

        /// <summary>마을에서 부활하기 (death screen): come back in town now instead of waiting for the countdown.</summary>
        public bool RespawnInTown()
        {
            if (_self == null || !_self.IsDead || !RespawnEnabled) return false;
            Respawn();
            return true;
        }

        /// <summary>Moves the player instantly (CharacterController must be disabled to move it).</summary>
        public void Teleport(Vector3 position)
        {
            _body.enabled = false;
            transform.position = position;
            _body.enabled = true;
            CurrentTarget = null;
            AutoAnchor = null;
            _travel.Clear(); // recall / raid / respawn moves end any map travel silently
        }

        /// <summary>Raid exit: revive (if fallen) without the respawn timer.</summary>
        public void ReviveNow()
        {
            _respawnAt = -1f;
            if (_self.IsDead) _self.Revive();
            else _self.HealToFull();
        }
    }
}
