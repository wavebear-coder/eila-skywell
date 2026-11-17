using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>Small camera-facing HP bar above a combatant. Hidden at full HP unless AlwaysVisible.</summary>
    [RequireComponent(typeof(Combatant))]
    public sealed class WorldHealthBar : MonoBehaviour
    {
        private const float Width = 1f, Height = 0.12f;

        public bool AlwaysVisible;
        public float HeightOffset = 1.9f;

        private Combatant _combatant;
        private Transform _root, _fill;
        private SpriteRenderer _fillRenderer;

        private void Awake()
        {
            _combatant = GetComponent<Combatant>();
            _root = new GameObject("HealthBar").transform;
            _root.SetParent(transform, false);

            var bg = CreateQuad("Bg", new Color(0f, 0f, 0f, 0.65f), 10);
            bg.localScale = new Vector3(Width + 0.06f, Height + 0.06f, 1f);

            _fill = CreateQuad("Fill", Color.white, 11);
            _fillRenderer = _fill.GetComponent<SpriteRenderer>();
        }

        private Transform CreateQuad(string name, Color color, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = PlaceholderSprites.White;
            sr.color = color;
            sr.sortingOrder = order;
            return go.transform;
        }

        private void LateUpdate()
        {
            float f = _combatant.HealthFraction;
            bool visible = !_combatant.IsDead && (AlwaysVisible || f < 0.999f);
            _root.gameObject.SetActive(visible);
            if (!visible) return;

            _root.localPosition = new Vector3(0f, HeightOffset, 0f);
            CameraFacing.Billboard(_root);

            _fill.localScale = new Vector3(Width * f, Height, 1f);
            _fill.localPosition = new Vector3(-(Width * (1f - f)) * 0.5f, 0f, -0.001f);
            _fillRenderer.color = _combatant.Team == Team.Player
                ? new Color(0.35f, 0.85f, 0.4f)
                : Color.Lerp(new Color(0.95f, 0.25f, 0.2f), new Color(0.95f, 0.75f, 0.2f), f);
        }
    }
}
