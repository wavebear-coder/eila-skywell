using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>Short-lived flat ground decal (skill area flash). Placeholder for real VFX.</summary>
    public sealed class GroundEffect : MonoBehaviour
    {
        private SpriteRenderer _renderer;
        private Color _color;
        private float _born, _life;

        public static void Spawn(Vector3 position, float diameter, Color color, float life = 0.35f, Sprite sprite = null)
        {
            var go = new GameObject("GroundEffect");
            go.transform.position = new Vector3(position.x, 0.03f, position.z);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = Vector3.one * diameter;
            var fx = go.AddComponent<GroundEffect>();
            fx._renderer = go.AddComponent<SpriteRenderer>();
            fx._renderer.sprite = sprite != null ? sprite : PlaceholderSprites.Ring;
            fx._renderer.sortingOrder = -1;
            fx._color = color;
            fx._born = Time.time;
            fx._life = life;
        }

        /// <summary>Stretched bar from a to b (dash trail).</summary>
        public static void SpawnLine(Vector3 a, Vector3 b, float width, Color color, float life = 0.3f)
        {
            Vector3 mid = (a + b) * 0.5f;
            Vector3 d = b - a;
            d.y = 0f;
            var go = new GameObject("GroundEffectLine");
            go.transform.position = new Vector3(mid.x, 0.03f, mid.z);
            float yaw = d.sqrMagnitude > 1e-6f ? Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg : 0f;
            go.transform.rotation = Quaternion.Euler(90f, yaw, 0f);
            go.transform.localScale = new Vector3(width, Mathf.Max(0.1f, d.magnitude), 1f);
            var fx = go.AddComponent<GroundEffect>();
            fx._renderer = go.AddComponent<SpriteRenderer>();
            fx._renderer.sprite = PlaceholderSprites.White;
            fx._renderer.sortingOrder = -1;
            fx._color = color;
            fx._born = Time.time;
            fx._life = life;
        }

        private void Update()
        {
            float t = (Time.time - _born) / _life;
            if (t >= 1f)
            {
                Destroy(gameObject);
                return;
            }
            var c = _color;
            c.a *= 0.8f * (1f - t);
            _renderer.color = c;
        }
    }
}
