using ProjectJ.Core.Spatial;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>
    /// 2.5D character presentation: a camera-facing sprite that picks one of 8 directions from the
    /// combatant's facing relative to the camera, plus simple procedural feedback (walk bob, attack punch,
    /// hit flash, death fade) until real animation frames exist.
    /// </summary>
    [RequireComponent(typeof(Combatant))]
    public sealed class DirectionalSpriteView : MonoBehaviour
    {
        private const float HitFlashTime = 0.12f;
        private const float AttackPunchTime = 0.15f;
        private const float RecoilTime = 0.14f;
        private const float RecoilDistance = 0.16f;

        private Combatant _combatant;
        private Transform _pivot;
        private SpriteRenderer _renderer;
        private Sprite[] _rows;
        private Color _baseColor = Color.white;
        private float _scale = 1f;
        private float _hitUntil, _punchUntil, _walkPhase, _recoilAt = -1f;
        private Vector3 _recoilDir;

        public Direction8 CurrentDirection { get; private set; }
        public SpriteRenderer Renderer => _renderer;
        /// <summary>Extra sprite height (탈것 탑승 중 the rider sits on the mount).</summary>
        public float RideHeight { get; set; }

        public void Setup(Sprite[] rows, float scale)
        {
            _rows = rows;
            _scale = scale;
            if (_pivot == null)
            {
                _pivot = new GameObject("SpritePivot").transform;
                _pivot.SetParent(transform, false);
                _renderer = _pivot.gameObject.AddComponent<SpriteRenderer>();
            }
            _pivot.localScale = Vector3.one * _scale;
            Apply(Direction8.South);
        }

        private void Awake() => _combatant = GetComponent<Combatant>();

        private void OnEnable()
        {
            if (_combatant == null) _combatant = GetComponent<Combatant>();
            _combatant.Damaged += OnDamaged;
            _combatant.Attacked += OnAttacked;
        }

        private void OnDisable()
        {
            _combatant.Damaged -= OnDamaged;
            _combatant.Attacked -= OnAttacked;
        }

        private void OnDamaged(ProjectJ.Core.Combat.DamageResult result, Combatant source)
        {
            if (result.IsMiss) return;
            _hitUntil = Time.time + HitFlashTime;
            if (result.Amount <= 0) return;
            // Visual-only knock: the sprite jolts away from the attacker and springs back (body doesn't move).
            _recoilDir = source != null ? CombatService.FlatDirection(source.transform.position, transform.position) : Vector3.zero;
            _recoilAt = Time.time;
        }
        private void OnAttacked() => _punchUntil = Time.time + AttackPunchTime;

        private void LateUpdate()
        {
            if (_pivot == null) return;

            CameraFacing.Billboard(_pivot);

            CameraFacing.GroundAxes(out var right, out var forward);
            Vector3 f = _combatant.Facing;
            Apply(Direction8Util.FromCameraSpace(Vector3.Dot(f, right), Vector3.Dot(f, forward)));

            // Walk bob
            float bob = 0f;
            if (_combatant.IsMoving && !_combatant.IsDead)
            {
                _walkPhase += Time.deltaTime * 14f;
                bob = Mathf.Abs(Mathf.Sin(_walkPhase)) * 0.08f;
            }
            else _walkPhase = 0f;
            Vector3 offset = new Vector3(0f, bob + RideHeight, 0f);
            float recoil = 0f;
            if (_recoilAt >= 0f)
            {
                float rt = (Time.time - _recoilAt) / RecoilTime;
                if (rt >= 1f) _recoilAt = -1f;
                else
                {
                    recoil = rt < 0.3f ? rt / 0.3f : 1f - (rt - 0.3f) / 0.7f; // snap out, ease back
                    offset += transform.InverseTransformDirection(_recoilDir) * (RecoilDistance * recoil);
                }
            }
            _pivot.localPosition = offset;

            // Attack punch: brief squash/stretch
            float punch = Time.time < _punchUntil ? Mathf.Sin((1f - (_punchUntil - Time.time) / AttackPunchTime) * Mathf.PI) : 0f;
            // Hit squash: wider and shorter for a moment.
            _pivot.localScale = new Vector3(_scale * (1f + punch * 0.15f + recoil * 0.12f), _scale * (1f - punch * 0.08f - recoil * 0.1f), _scale);

            // Colour: hit flash > death fade > normal
            Color c = _baseColor;
            if (_combatant.IsDead) c.a = 0.35f;
            else if (Time.time < _hitUntil)
            {
                // Bright at the start of the flash, fading back.
                float k = (_hitUntil - Time.time) / HitFlashTime;
                c = Color.Lerp(c, new Color(1f, 0.3f, 0.25f), 0.35f + 0.5f * k);
            }
            _renderer.color = c;
        }

        private void Apply(Direction8 direction)
        {
            CurrentDirection = direction;
            if (_rows == null || _rows.Length < Direction8Util.SpriteRowCount) return;
            var (row, flip) = Direction8Util.ToSpriteRow(direction);
            _renderer.sprite = _rows[row];
            _renderer.flipX = flip;
        }
    }
}
