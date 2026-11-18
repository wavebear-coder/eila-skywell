using ProjectJ.Core.Combat;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectJ.Gameplay
{
    /// <summary>
    /// Player movement + auto-combat:
    /// - Joystick/WASD moves camera-relative; manual movement cancels auto-chase.
    /// - With no input and <see cref="GameSettings.AutoCombat"/> on, auto-targets the nearest enemy within
    ///   AutoChaseRange, walks into range and basic-attacks. With it off, the player stands still.
    /// - Holding the attack button (Space / gamepad South / on-screen button) does the same chase-and-attack
    ///   regardless of the auto setting.
    /// </summary>
    [RequireComponent(typeof(CharacterController), typeof(Combatant))]
    public sealed class PlayerController : MonoBehaviour, ICasterHost
    {
        public float AutoChaseRange = 7f;
        public float RespawnDelay = 3f;
        [Tooltip("Off during raids: a fallen player stays down until the raid ends.")]
        public bool RespawnEnabled = true;
        [Tooltip("Ranged classes draw a tracer for basic attacks.")]
        public bool RangedBasicAttack;
        public Color TracerColor = Color.white;

        private CharacterController _body;
        private Combatant _self;
        private InputAction _move, _attack;
        private CooldownTimer _attackTimer;
        private Vector3 _spawnPoint;
        private float _lockedUntil, _respawnAt = -1f;

        public Combatant Self => _self;
        public Combatant CurrentTarget { get; private set; }

        /// <summary>Chase radius: never shorter than the attack range plus a margin (ranged classes).</summary>
        public float EffectiveChaseRange => Mathf.Max(AutoChaseRange, _self.Stats.AttackRange + 3f);

        public void Configure(ClassData classData)
        {
            if (classData == null) return;
            RangedBasicAttack = classData.RangedBasicAttack;
            TracerColor = Color.Lerp(classData.Color, Color.white, 0.4f);
        }

        /// <summary>Blocks movement/auto-attack while a skill animation (e.g. dash) runs.</summary>
        public void LockFor(float seconds) => _lockedUntil = Mathf.Max(_lockedUntil, Time.time + seconds);
        public bool IsLocked => Time.time < _lockedUntil;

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
            _spawnPoint = transform.position;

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
        }

        private void OnDisable()
        {
            _move.Disable();
            _attack.Disable();
            _self.Died -= OnDied;
        }

        private void OnDestroy()
        {
            _move.Dispose();
            _attack.Dispose();
        }

        private void OnDied()
        {
            _respawnAt = Time.time + RespawnDelay;
            _self.IsMoving = false;
            CurrentTarget = null;
        }

        private void Update()
        {
            if (_self.IsDead)
            {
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
            if (input.sqrMagnitude > 0.01f && _self.CanMove)
            {
                CameraFacing.GroundAxes(out var right, out var forward);
                Vector3 dir = right * input.x + forward * input.y;
                if (dir.sqrMagnitude > 1f) dir.Normalize();
                MoveTowards(dir, Mathf.Clamp01(input.magnitude));
                CurrentTarget = null;
                return;
            }

            if (GameSettings.AutoCombat || IsAttackHeld) AutoCombat();
            else
            {
                CurrentTarget = null;
                Idle();
            }
        }

        private void AutoCombat()
        {
            if (CurrentTarget == null || CurrentTarget.IsDead ||
                CombatantRegistry.FlatDistance(transform.position, CurrentTarget.transform.position) > EffectiveChaseRange)
            {
                CurrentTarget = CombatantRegistry.FindNearestEnemy(_self, EffectiveChaseRange);
            }

            if (CurrentTarget == null)
            {
                Idle();
                return;
            }

            Vector3 toTarget = CombatService.FlatDirection(transform.position, CurrentTarget.transform.position);
            float distance = CombatantRegistry.FlatDistance(transform.position, CurrentTarget.transform.position);
            if (distance > _self.Stats.AttackRange)
            {
                if (_self.CanMove) MoveTowards(toTarget, 1f);
                else Idle();
                return;
            }

            Idle();
            if (toTarget != Vector3.zero) _self.Facing = toTarget;
            _attackTimer.Duration = _self.Stats.AttackInterval;
            if (_attackTimer.TryTrigger(Time.time))
            {
                _self.NotifyAttacked();
                if (RangedBasicAttack)
                    GroundEffect.SpawnLine(transform.position, CurrentTarget.transform.position, 0.12f, TracerColor, 0.12f);
                CombatService.Hit(_self, CurrentTarget, 1f);
            }
        }

        private void MoveTowards(Vector3 direction, float speedFactor)
        {
            if (direction == Vector3.zero)
            {
                Idle();
                return;
            }
            _self.Facing = direction;
            _self.IsMoving = true;
            _body.SimpleMove(direction * (_self.Stats.MoveSpeed * speedFactor * _self.SpeedFactor));
        }

        private void Idle()
        {
            _self.IsMoving = false;
            _body.SimpleMove(Vector3.zero); // keep gravity applied
        }

        private void Respawn()
        {
            _respawnAt = -1f;
            Teleport(_spawnPoint);
            _self.Revive();
        }

        /// <summary>Moves the player instantly (CharacterController must be disabled to move it).</summary>
        public void Teleport(Vector3 position)
        {
            _body.enabled = false;
            transform.position = position;
            _body.enabled = true;
            CurrentTarget = null;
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
