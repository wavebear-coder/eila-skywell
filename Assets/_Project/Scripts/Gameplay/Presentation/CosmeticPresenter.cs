using ProjectJ.Core.Cosmetics;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>
    /// Shows the worn 외형 on the player (placeholder art): the pet trots behind, and while riding the mount appears
    /// under the player, who is lifted onto it.
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public sealed class CosmeticPresenter : MonoBehaviour
    {
        private const float RideHeight = 0.38f;

        private PlayerController _controller;
        private PlayerProgression _progression;
        private DirectionalSpriteView _view;
        private CosmeticCollection _bound;
        private PetFollower _pet;
        private Transform _mountPivot;
        private SpriteRenderer _mountRenderer;

        public PetFollower Pet => _pet;
        public bool MountVisible => _mountPivot != null && _mountPivot.gameObject.activeSelf;

        private void Awake()
        {
            _controller = GetComponent<PlayerController>();
            _progression = GetComponent<PlayerProgression>();
            _view = GetComponent<DirectionalSpriteView>();
        }

        private void OnEnable()
        {
            _controller.MountChanged += OnMountChanged;
        }

        private void OnDisable()
        {
            _controller.MountChanged -= OnMountChanged;
            if (_bound != null) _bound.Changed -= Refresh;
            _bound = null;
        }

        private void OnDestroy()
        {
            if (_pet != null) Destroy(_pet.gameObject);
        }

        private void Start() => Refresh();

        private void Update()
        {
            var c = _progression != null ? _progression.Cosmetics : null;
            if (c == _bound) return;
            if (_bound != null) _bound.Changed -= Refresh;
            _bound = c;
            if (_bound != null) _bound.Changed += Refresh;
            Refresh();
        }

        private void OnMountChanged(bool mounted) => Refresh();

        public void Refresh()
        {
            var c = _progression != null ? _progression.Cosmetics : null;
            RefreshPet(c?.Equipped(CosmeticKind.Pet)?.Def);
            RefreshMount(_controller.IsMounted ? c?.Equipped(CosmeticKind.Mount)?.Def : null);
        }

        private void RefreshPet(CosmeticDef def)
        {
            if (def == null)
            {
                if (_pet != null) Destroy(_pet.gameObject);
                _pet = null;
                return;
            }
            if (_pet == null)
            {
                _pet = new GameObject("Pet").AddComponent<PetFollower>();
                _pet.Owner = transform;
                _pet.transform.position = transform.position - transform.forward;
            }
            _pet.Show(def);
        }

        private void RefreshMount(CosmeticDef def)
        {
            bool riding = def != null;
            if (_view != null) _view.RideHeight = riding ? RideHeight : 0f;
            if (!riding)
            {
                if (_mountPivot != null) _mountPivot.gameObject.SetActive(false);
                return;
            }
            if (_mountPivot == null)
            {
                _mountPivot = new GameObject("Mount").transform;
                _mountPivot.SetParent(transform, false);
                _mountRenderer = _mountPivot.gameObject.AddComponent<SpriteRenderer>();
                _mountRenderer.sprite = PlaceholderSprites.Disc;
                _mountRenderer.sortingOrder = -1; // under the rider
            }
            _mountPivot.gameObject.SetActive(true);
            _mountRenderer.color = new Color(def.R, def.G, def.B);
            _mountPivot.localPosition = new Vector3(0f, 0.32f, 0f);
            _mountPivot.localScale = new Vector3(1.5f, 0.7f, 1f);
        }

        private void LateUpdate()
        {
            if (_mountPivot != null && _mountPivot.gameObject.activeSelf) CameraFacing.Billboard(_mountPivot);
        }
    }

    /// <summary>Small companion that follows its owner (no combat body — its abilities are stats on the owner).</summary>
    public sealed class PetFollower : MonoBehaviour
    {
        public Transform Owner;
        private Transform _pivot;
        private SpriteRenderer _renderer;
        private string _shownId;
        private float _phase;

        public string ShownId => _shownId;

        public void Show(CosmeticDef def)
        {
            if (_pivot == null)
            {
                _pivot = new GameObject("SpritePivot").transform;
                _pivot.SetParent(transform, false);
                _renderer = _pivot.gameObject.AddComponent<SpriteRenderer>();
            }
            if (_shownId == def.Id) return;
            _shownId = def.Id;
            var rows = PlaceholderSprites.CharacterRows(new Color(def.R, def.G, def.B));
            _renderer.sprite = rows[0];
            // Higher grades are a little bigger.
            _pivot.localScale = Vector3.one * (0.42f + 0.03f * (int)def.Grade);
        }

        private void LateUpdate()
        {
            if (Owner == null)
            {
                Destroy(gameObject);
                return;
            }
            Vector3 target = Owner.position + new Vector3(-0.7f, 0f, -0.9f);
            Vector3 pos = transform.position;
            float dist = Vector3.Distance(new Vector3(pos.x, 0f, pos.z), new Vector3(target.x, 0f, target.z));
            if (dist > 12f) pos = target; // teleports / recalls
            else if (dist > 0.25f) pos = Vector3.MoveTowards(pos, target, Mathf.Max(3f, dist * 4f) * Time.deltaTime);
            pos.y = Owner.position.y;
            transform.position = pos;

            _phase += Time.deltaTime * (dist > 0.3f ? 12f : 3f);
            if (_pivot != null)
            {
                _pivot.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Sin(_phase)) * 0.12f, 0f);
                CameraFacing.Billboard(_pivot);
                if (Mathf.Abs(target.x - pos.x) > 0.05f) _renderer.flipX = target.x < pos.x;
            }
        }
    }
}
