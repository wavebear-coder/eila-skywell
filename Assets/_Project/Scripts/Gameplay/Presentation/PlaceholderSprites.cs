using System.Collections.Generic;
using ProjectJ.Core.Spatial;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>
    /// Generates throwaway art at runtime so the prototype runs without any imported assets.
    /// Character sprites are a coloured body with a white arrow pointing in the row's screen direction,
    /// which makes the 8-direction + mirroring logic visible.
    /// </summary>
    public static class PlaceholderSprites
    {
        private const int CharW = 64, CharH = 96;
        private const float PixelsPerUnit = 64f;

        private static Sprite _white, _softCircle, _ring, _spark, _vignette, _arrow, _disc;
        private static readonly Dictionary<Color, Sprite[]> CharacterCache = new Dictionary<Color, Sprite[]>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _white = _softCircle = _ring = _spark = _vignette = _arrow = _disc = null;
            CharacterCache.Clear();
        }

        /// <summary>1×1 unit white square, pivot centre.</summary>
        public static Sprite White => _white != null ? _white : (_white = Build(Fill(4, 4, (x, y) => Color.white), 4f, new Vector2(0.5f, 0.5f)));

        /// <summary>1 unit soft-edged disc, pivot centre.</summary>
        public static Sprite SoftCircle => _softCircle != null ? _softCircle : (_softCircle = Build(Fill(64, 64, (x, y) =>
        {
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(32f, 32f)) / 32f;
            return new Color(1f, 1f, 1f, Mathf.Clamp01((1f - d) * 3f));
        }), 64f, new Vector2(0.5f, 0.5f)));

        /// <summary>1 unit ring, pivot centre (skill area indicator).</summary>
        public static Sprite Ring => _ring != null ? _ring : (_ring = Build(Fill(128, 128, (x, y) =>
        {
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(64f, 64f)) / 64f;
            float a = d > 1f ? 0f : Mathf.Clamp01(1f - Mathf.Abs(d - 0.9f) * 12f) + (d < 0.9f ? 0.18f : 0f);
            return new Color(1f, 1f, 1f, Mathf.Clamp01(a));
        }), 128f, new Vector2(0.5f, 0.5f)));

        /// <summary>1 unit four-point star burst with a soft core (hit spark), pivot centre.</summary>
        public static Sprite Spark => _spark != null ? _spark : (_spark = BuildSmooth(Fill(96, 96, (x, y) =>
        {
            float dx = Mathf.Abs(x + 0.5f - 48f) / 48f, dy = Mathf.Abs(y + 0.5f - 48f) / 48f;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            // Two thin diamonds (+ and ×) make an 8-ray burst; the core glow fills the middle.
            float plus = Mathf.Clamp01(1f - (dx * 7f + dy)) + Mathf.Clamp01(1f - (dy * 7f + dx));
            float u = (dx + dy) * 0.7071f, v = Mathf.Abs(dx - dy) * 0.7071f;
            float cross = (Mathf.Clamp01(1f - (v * 9f + u * 1.5f)) ) * 0.7f;
            float core = Mathf.Clamp01(1f - r * 2.6f);
            return new Color(1f, 1f, 1f, Mathf.Clamp01(plus + cross + core));
        }), 96f));

        /// <summary>Screen-edge vignette: clear centre, opaque edges (HUD damage flash), stretched to fill.</summary>
        public static Sprite Vignette => _vignette != null ? _vignette : (_vignette = BuildSmooth(Fill(128, 72, (x, y) =>
        {
            float dx = (x + 0.5f) / 64f - 1f, dy = (y + 0.5f) / 36f - 1f;
            float d = Mathf.Sqrt(dx * dx * 0.8f + dy * dy * 0.8f);
            return new Color(1f, 1f, 1f, Mathf.Clamp01((d - 0.55f) * 1.8f));
        }), 64f));

        /// <summary>Map marker: arrow head pointing up (+y) with a dark outline, pivot centre.</summary>
        public static Sprite Arrow => _arrow != null ? _arrow : (_arrow = BuildSmooth(Fill(48, 48, (x, y) =>
        {
            var p = new Vector2(x + 0.5f, y + 0.5f);
            Vector2 tip = new Vector2(24f, 44f), l = new Vector2(7f, 5f), r = new Vector2(41f, 5f), notch = new Vector2(24f, 15f);
            bool inner = (InTriangle(p, tip, l, notch) || InTriangle(p, tip, notch, r));
            if (!inner) return Color.clear;
            // Shrunk copy = fill; the rest is the outline.
            Vector2 c = new Vector2(24f, 24f);
            Vector2 q = c + (p - c) * 1.18f;
            bool fill = InTriangle(q, tip, l, notch) || InTriangle(q, tip, notch, r);
            return fill ? Color.white : new Color(0.1f, 0.1f, 0.1f, 1f);
        }), 48f));

        /// <summary>Crisp anti-aliased disc (map dots, zones), pivot centre.</summary>
        public static Sprite Disc => _disc != null ? _disc : (_disc = BuildSmooth(Fill(64, 64, (x, y) =>
        {
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(32f, 32f));
            return new Color(1f, 1f, 1f, Mathf.Clamp01(32f - d));
        }), 64f));

        private static Sprite BuildSmooth(Texture2D tex, float ppu)
        {
            tex.filterMode = FilterMode.Bilinear;
            return Build(tex, ppu, new Vector2(0.5f, 0.5f));
        }

        /// <summary>Five rows (S, SW, W, NW, N), pivot at feet.</summary>
        public static Sprite[] CharacterRows(Color body)
        {
            if (CharacterCache.TryGetValue(body, out var cached)) return cached;

            var rows = new Sprite[Direction8Util.SpriteRowCount];
            for (int row = 0; row < rows.Length; row++)
            {
                // Screen direction for this row: S=(0,-1), SW=(-1,-1), W=(-1,0), NW=(-1,1), N=(0,1)
                float angle = row * 45f * Mathf.Deg2Rad;
                var dir = new Vector2(-Mathf.Sin(angle), -Mathf.Cos(angle));
                rows[row] = Build(DrawCharacter(body, dir), PixelsPerUnit, new Vector2(0.5f, 0.04f));
            }
            CharacterCache[body] = rows;
            return rows;
        }

        private static Texture2D DrawCharacter(Color body, Vector2 dir)
        {
            Color outline = Color.Lerp(body, Color.black, 0.55f);
            var bodyCenter = new Vector2(CharW * 0.5f, CharH * 0.42f);
            var radii = new Vector2(CharW * 0.36f, CharH * 0.38f);
            var head = new Vector2(CharW * 0.5f, CharH * 0.78f);
            float headR = CharW * 0.22f;

            Vector2 tip = head + dir * headR * 0.95f;
            Vector2 perp = new Vector2(-dir.y, dir.x) * headR * 0.45f;
            Vector2 baseCenter = head + dir * headR * 0.15f;
            Vector2 t0 = tip, t1 = baseCenter + perp, t2 = baseCenter - perp;

            return Fill(CharW, CharH, (x, y) =>
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                if (InTriangle(p, t0, t1, t2)) return Color.white;

                float hb = Vector2.Distance(p, head) / headR;
                if (hb <= 1f) return hb > 0.85f ? outline : Color.Lerp(body, Color.white, 0.25f);

                Vector2 q = new Vector2((p.x - bodyCenter.x) / radii.x, (p.y - bodyCenter.y) / radii.y);
                float e = q.magnitude;
                if (e <= 1f) return e > 0.9f ? outline : Color.Lerp(body, Color.black, Mathf.Clamp01(-q.x) * 0.25f);

                return Color.clear;
            });
        }

        private static bool InTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float Cross(Vector2 u, Vector2 v, Vector2 w) => (v.x - u.x) * (w.y - u.y) - (v.y - u.y) * (w.x - u.x);
            float d1 = Cross(a, b, p), d2 = Cross(b, c, p), d3 = Cross(c, a, p);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
            return !(neg && pos);
        }

        private static Texture2D Fill(int w, int h, System.Func<int, int, Color> pixel)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = pixel(x, y);
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Sprite Build(Texture2D tex, float ppu, Vector2 pivot)
        {
            var s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivot, ppu);
            s.hideFlags = HideFlags.DontSave;
            return s;
        }
    }
}
