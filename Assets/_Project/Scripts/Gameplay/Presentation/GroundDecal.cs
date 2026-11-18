using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>Persistent flat ground sprites (zones, star links). Owners destroy them. Placeholder for real VFX.</summary>
    public static class GroundDecal
    {
        public static SpriteRenderer Disc(Transform parent, Vector3 position, float diameter, Color color, Sprite sprite = null)
        {
            var go = new GameObject("Decal");
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(new Vector3(position.x, 0.035f, position.z), Quaternion.Euler(90f, 0f, 0f));
            go.transform.localScale = Vector3.one * diameter;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite != null ? sprite : PlaceholderSprites.SoftCircle;
            sr.color = color;
            sr.sortingOrder = -1;
            return sr;
        }

        public static SpriteRenderer Line(Transform parent, Vector3 a, Vector3 b, float width, Color color)
        {
            var go = new GameObject("DecalLine");
            go.transform.SetParent(parent, true);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = PlaceholderSprites.White;
            sr.color = color;
            sr.sortingOrder = -1;
            PlaceLine(go.transform, a, b, width);
            return sr;
        }

        public static void PlaceLine(Transform t, Vector3 a, Vector3 b, float width)
        {
            Vector3 d = b - a;
            d.y = 0f;
            Vector3 mid = (a + b) * 0.5f;
            float yaw = d.sqrMagnitude > 1e-6f ? Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg : 0f;
            t.SetPositionAndRotation(new Vector3(mid.x, 0.04f, mid.z), Quaternion.Euler(90f, yaw, 0f));
            t.localScale = new Vector3(width, Mathf.Max(0.05f, d.magnitude), 1f);
        }
    }
}
