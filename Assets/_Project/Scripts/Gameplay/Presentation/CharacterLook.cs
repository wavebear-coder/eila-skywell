using System.Collections.Generic;
using ProjectJ.Core.Account;
using ProjectJ.Core.Spatial;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>
    /// Placeholder pixel art for <see cref="CharacterAppearance"/>: a 2–2.5 head-tall body (head, torso, arms, legs)
    /// in the class outfit with its weapon — 방벽수 plate + shield, 칼날무희 tunic + twin blades, 별자리술사 robe + star
    /// staff, 추적자 cape + bow, 샘지기 vestment + well staff — plus the chosen face, eyes, skin and hair, drawn for the
    /// five sprite rows (S, SW, W, NW, N) with a dark silhouette outline and light from the upper left.
    /// Real sprites can replace this per option index later.
    /// </summary>
    public static class CharacterLook
    {
        private const int W = 64, H = 96;
        private const float PixelsPerUnit = 64f;
        private static readonly Dictionary<string, Sprite[]> Cache = new Dictionary<string, Sprite[]>();
        private static readonly Dictionary<string, Sprite> PreviewCache = new Dictionary<string, Sprite>();

        public static Color ToColor(uint rgb) => new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);

        private static string Key(CharacterAppearance a, ClassId cls, Color outfit) =>
            $"{(int)cls}.{a.Body}.{a.HairStyle}.{a.HairColor}.{a.Face}.{a.EyeColor}.{a.SkinTone}.{ColorUtility.ToHtmlStringRGB(outfit)}";

        /// <summary>In-game sprite rows (pivot at the feet).</summary>
        public static Sprite[] Rows(CharacterAppearance look, ClassId cls, Color outfit)
        {
            look = (look ?? new CharacterAppearance()).Clone().Sanitize();
            string key = Key(look, cls, outfit);
            if (Cache.TryGetValue(key, out var cached)) return cached;
            var rows = new Sprite[Direction8Util.SpriteRowCount];
            for (int row = 0; row < rows.Length; row++) rows[row] = Build(Draw(look, cls, outfit, row, 1), PixelsPerUnit, new Vector2(0.5f, 0.04f));
            Cache[key] = rows;
            return rows;
        }

        /// <summary>Double-resolution sprite of one row for UI previews (0 = front … 4 = back).</summary>
        public static Sprite Preview(CharacterAppearance look, ClassId cls, Color outfit, int row)
        {
            look = (look ?? new CharacterAppearance()).Clone().Sanitize();
            row = Mathf.Clamp(row, 0, Direction8Util.SpriteRowCount - 1);
            string key = Key(look, cls, outfit) + "@" + row;
            if (PreviewCache.TryGetValue(key, out var cached)) return cached;
            var sprite = Build(Draw(look, cls, outfit, row, 2), PixelsPerUnit * 2f, new Vector2(0.5f, 0.5f));
            if (PreviewCache.Count > 256) PreviewCache.Clear(); // customization browses many combinations
            PreviewCache[key] = sprite;
            return sprite;
        }

        /// <summary>Gives a spawned character its look and height.</summary>
        public static void Apply(Combatant character, CharacterAppearance look, ClassId cls, Color outfit, float baseScale)
        {
            if (character == null || look == null) return;
            var view = character.GetComponent<DirectionalSpriteView>();
            if (view == null) return;
            var clean = look.Clone().Sanitize();
            view.Setup(Rows(clean, cls, outfit), Mathf.Max(0.1f, baseScale) * clean.Height);
        }

        // ---------- drawing (64 × 96 design space, y up from the feet) ----------

        private const float Cx = 32f;
        private static readonly Color Ink = new Color(0.1f, 0.08f, 0.12f);
        private static readonly Color Steel = new Color(0.78f, 0.8f, 0.86f);
        private static readonly Color Gold = new Color(0.95f, 0.78f, 0.3f);
        private static readonly Color Wood = new Color(0.45f, 0.3f, 0.18f);
        private static readonly Color Leather = new Color(0.42f, 0.27f, 0.16f);

        private static Texture2D Draw(CharacterAppearance a, ClassId cls, Color outfit, int row, int k)
        {
            int w = W * k, h = H * k;
            float angle = row * 45f * Mathf.Deg2Rad;
            var dir = new Vector2(-Mathf.Sin(angle), -Mathf.Cos(angle)); // S=(0,-1) … N=(0,1)
            float front = -dir.y; // 1 facing the camera, 0 side, −1 back
            bool back = front < -0.5f;
            float side = Mathf.Abs(dir.x);
            float bw = Mathf.Lerp(1f, 0.7f, side); // body width seen from the side
            bool female = a.Body == 1;
            bool robe = cls == ClassId.Astromancer || cls == ClassId.Wellkeeper;

            Color skin = ToColor(CharacterAppearance.SkinTones[a.SkinTone]);
            Color hair = ToColor(CharacterAppearance.HairColors[a.HairColor]);
            Color eye = ToColor(CharacterAppearance.EyeColors[a.EyeColor]);
            Color skinLine = Color.Lerp(skin, Color.black, 0.45f);
            Color hairLine = Color.Lerp(hair, Color.black, 0.5f);
            Color hairLight = Color.Lerp(hair, Color.white, 0.18f);
            Color cloth = cls == ClassId.Wellkeeper ? Color.Lerp(outfit, Color.white, 0.6f)
                : cls == ClassId.Bulwark ? Color.Lerp(outfit, Steel, 0.35f) : outfit;
            Color accent = cls == ClassId.Wellkeeper ? outfit : cls == ClassId.Bulwark ? Gold : Color.Lerp(outfit, Color.white, 0.5f);
            Color pants = Color.Lerp(outfit, new Color(0.18f, 0.16f, 0.2f), 0.7f);
            Color boots = cls == ClassId.Bulwark ? Color.Lerp(Steel, Color.black, 0.35f) : Leather;

            // Hand side: weapons are held on screen-right in front views; side views hold them forward.
            float handX = side > 0.9f ? Cx + dir.x * 3f : Cx + 13.5f * bw;
            float offX = side > 0.9f ? Cx - dir.x * 2f : Cx - 13.5f * bw;
            var head = new Vector2(Cx + dir.x * 1.5f, 66f);
            const float r = 13f;
            float shoulderHalf = (female ? 9.5f : 11f) * bw;
            bool staffBehind = robe && side > 0.9f;

            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var p = new Vector2((x + 0.5f) / k, (y + 0.5f) / k);
                float dx = (p.x - head.x) / r, dy = (p.y - head.y) / r;
                Color c = Color.clear;
                float shade = Mathf.Clamp01((p.x - Cx + 4f) / 22f) * 0.2f; // light from the upper left

                // --- behind the body ---
                if (cls == ClassId.Tracker && !back && Cape(p, bw)) c = Color.Lerp(outfit, Color.black, 0.45f);
                if (!back && a.HairStyle == 2 && Mathf.Abs(dx + dir.x * 0.3f) < 1.05f && dy < 0.2f && dy > -2.1f) c = Color.Lerp(hair, Color.black, 0.15f);
                if (back) c = Weapon(cls, p, handX, true, c, outfit); // weapons behind the body from the back
                else if (staffBehind) c = Weapon(cls, p, Cx - dir.x * 9f, false, c, outfit); // profile: staff behind, not across the face

                // --- legs and boots ---
                if (!robe)
                {
                    for (int s = -1; s <= 1; s += 2)
                    {
                        float lx = Cx + s * 4.6f * bw + dir.x * 0.8f;
                        if (Mathf.Abs(p.x - lx) <= 3.4f && p.y >= 3f && p.y <= 27f)
                            c = p.y <= 10f ? Color.Lerp(boots, Color.black, shade) : Color.Lerp(pants, Color.black, shade);
                    }
                }
                else if (p.y >= 3f && p.y <= 7f && Mathf.Abs(p.x - Cx) <= 7f * bw) c = boots;

                // --- torso / robe / skirt ---
                if (Torso(p, female, robe, bw, shoulderHalf, out float edgeX))
                {
                    Color body = cloth;
                    if (cls == ClassId.Bulwark && Mathf.Repeat(p.y, 7f) < 1.1f && p.y < 50f) body = Color.Lerp(cloth, Color.black, 0.3f); // plates
                    c = Color.Lerp(body, Color.black, shade + (edgeX > 0.85f ? 0.15f : 0f));
                    c = Trim(cls, p, c, accent, front, back, bw);
                }
                if (cls == ClassId.Tracker && back && Cape(p, bw)) c = Color.Lerp(outfit, Color.black, 0.4f + shade);

                // --- arms and hands ---
                for (int s = -1; s <= 1; s += 2)
                {
                    if (side > 0.9f && s != 1) continue; // profile: the near arm only
                    float sx = side > 0.9f ? Cx + dir.x * 1.5f : Cx + s * (shoulderHalf + 2.2f);
                    var shoulder = new Vector2(sx, 50f);
                    var hand = new Vector2(side > 0.9f ? Cx + dir.x * 3f : Cx + s * (shoulderHalf + 3.2f), 31f);
                    if (Capsule(p, shoulder, hand, 3f) <= 1f) c = Color.Lerp(cls == ClassId.Bulwark ? cloth : Color.Lerp(cloth, Color.black, 0.1f), Color.black, shade);
                    if (!back && (p - hand).magnitude <= 3.1f) c = skin;
                }
                if (cls == ClassId.Bulwark)
                    for (int s = -1; s <= 1; s += 2)
                    {
                        if (side > 0.9f && s != 1) continue;
                        float sx = side > 0.9f ? Cx + dir.x * 1f : Cx + s * (shoulderHalf + 1f);
                        float e = new Vector2((p.x - sx) / 6.5f, (p.y - 51f) / 4.5f).magnitude;
                        if (e <= 1f) c = e > 0.75f ? Color.Lerp(Steel, Color.black, 0.35f) : Color.Lerp(Steel, Color.black, shade); // pauldrons
                    }

                // --- head, face, hair ---
                float hd = HeadShape(a.Face, dx, dy);
                if (hd <= 1f) c = hd > 0.88f ? skinLine : Color.Lerp(skin, Color.white, 0.08f);
                if (!back && hd <= 0.85f) c = Face(a, dir, front, dx, dy, c, eye);
                if (HairOnHead(a.HairStyle, dir, back, dx, dy, out float edge))
                    c = edge > 0.9f ? hairLine : (dy > 0.55f && dx < 0f ? hairLight : hair);
                if (back && a.HairStyle == 2 && Mathf.Abs(dx) < 1.0f && dy < 0f && dy > -2.0f) c = Mathf.Abs(dx) > 0.88f ? hairLine : hair;

                // --- in front of the body ---
                if (!back)
                {
                    if (!staffBehind) c = Weapon(cls, p, handX, false, c, outfit);
                    if (cls == ClassId.Bulwark) c = Shield(p, offX, side, c, outfit);
                }
                else if (cls == ClassId.Bulwark) c = Shield(p, Cx, 0f, c, outfit); // carried on the back

                px[y * w + x] = c;
            }

            Outline(px, w, h, k);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>Torso from the hips to the shoulders; robes reach the ankles, 여 has a narrower waist and a skirt.</summary>
        private static bool Torso(Vector2 p, bool female, bool robe, float bw, float shoulderHalf, out float edgeX)
        {
            edgeX = 0f;
            float top = 53f, bottom = robe ? 5f : female ? 17f : 25f;
            if (p.y < bottom || p.y > top) return false;
            float half;
            if (p.y > 47f) half = Mathf.Lerp(shoulderHalf, shoulderHalf - 3f * bw, (p.y - 47f) / 6f); // round shoulders
            else if (robe) half = Mathf.Lerp(shoulderHalf + 5f * bw, shoulderHalf, Mathf.InverseLerp(5f, 36f, p.y));
            else if (female && p.y < 30f) half = Mathf.Lerp(shoulderHalf + 4f * bw, shoulderHalf - 1.5f * bw, Mathf.InverseLerp(17f, 30f, p.y)); // skirt
            else if (female && p.y < 40f) half = shoulderHalf - 1.5f * bw; // waist
            else half = shoulderHalf;
            float d = Mathf.Abs(p.x - Cx);
            if (d > half) return false;
            edgeX = d / Mathf.Max(0.01f, half);
            return true;
        }

        /// <summary>Class details on the torso: belts, sashes, straps, emblems, hems.</summary>
        private static Color Trim(ClassId cls, Vector2 p, Color c, Color accent, float front, bool back, float bw)
        {
            float rx = p.x - Cx;
            switch (cls)
            {
                case ClassId.Bulwark:
                    if (p.y >= 27f && p.y <= 29.5f) return Leather; // belt
                    if (!back && front > 0.5f && new Vector2(rx, p.y - 40f).magnitude <= 2.6f) return accent; // crest
                    break;
                case ClassId.BladeDancer:
                    if (!back && Mathf.Abs((p.y - 30f) - (rx + 10f * bw) * 1.1f) <= 1.6f && p.y > 28f && p.y < 52f) return accent; // sash
                    if (p.y >= 27f && p.y <= 29f) return Color.Lerp(accent, Color.black, 0.3f);
                    break;
                case ClassId.Astromancer:
                    if (p.y <= 8f) return Gold; // hem
                    if (!back && Mathf.Abs(rx) <= 0.9f && p.y < 44f) return Color.Lerp(Gold, Color.black, 0.2f);
                    if (!back && front > 0.3f && Star(new Vector2(rx, p.y - 46f), 3.2f)) return Gold;
                    break;
                case ClassId.Tracker:
                    if (Mathf.Abs((p.y - 30f) + (rx - 6f * bw) * 1.2f) <= 1.4f && p.y > 28f && p.y < 54f) return Leather; // quiver strap
                    if (p.y >= 26f && p.y <= 28.5f) return Leather;
                    break;
                case ClassId.Wellkeeper:
                    if (p.y <= 8f) return accent; // hem
                    if (!back && (Mathf.Abs(rx - 3.5f * bw) <= 1.2f || Mathf.Abs(rx + 3.5f * bw) <= 1.2f) && p.y > 12f && p.y < 50f) return accent; // stole
                    if (!back && front > 0.3f && Drop(new Vector2(rx, p.y - 44f), 2.6f)) return new Color(0.4f, 0.75f, 1f);
                    break;
            }
            return c;
        }

        private static bool Cape(Vector2 p, float bw)
        {
            if (p.y < 12f || p.y > 52f) return false;
            float half = Mathf.Lerp(16f * bw, 11f * bw, Mathf.InverseLerp(12f, 52f, p.y));
            return Mathf.Abs(p.x - Cx) <= half;
        }

        /// <summary>The class weapon in (or, from behind, over) the hand at <paramref name="handX"/>.</summary>
        private static Color Weapon(ClassId cls, Vector2 p, float handX, bool behind, Color c, Color outfit)
        {
            switch (cls)
            {
                case ClassId.BladeDancer:
                    // twin blades pointing down and out from both hands
                    for (int s = -1; s <= 1; s += 2)
                    {
                        float hx = behind ? Cx + s * 13.5f : (s == 1 ? handX : 2f * Cx - handX);
                        var grip = new Vector2(hx, 31f);
                        var tip = new Vector2(hx + s * 5f, 13f);
                        if (Capsule(p, grip, tip, 1.2f) <= 1f) return Color.Lerp(Steel, Color.white, p.y > 22f ? 0.3f : 0f);
                        if (Capsule(p, grip + new Vector2(-2.5f, 1f), grip + new Vector2(2.5f, 1f), 0.9f) <= 1f) return Gold;
                    }
                    break;
                case ClassId.Astromancer:
                case ClassId.Wellkeeper:
                {
                    float sx = behind ? Cx + 12f : handX + 1f;
                    var orbAt = new Vector2(sx, 74f);
                    float orb = (p - orbAt).magnitude;
                    Color glow = cls == ClassId.Astromancer ? new Color(1f, 0.92f, 0.55f) : new Color(0.45f, 0.8f, 1f);
                    if (orb <= 4.2f) return orb <= 2f ? Color.white : glow;
                    if (cls == ClassId.Astromancer && Star(p - orbAt, 7.5f) && orb <= 7.5f) return Color.Lerp(glow, Color.clear, 0.35f);
                    if (Mathf.Abs(p.x - sx) <= 1.2f && p.y >= 5f && p.y <= 70f) return p.y > 66f ? Gold : Wood;
                    break;
                }
                case ClassId.Tracker:
                {
                    // bow: an arc bulging away from the body, with its string
                    float bx = behind ? Cx + 9f : handX + 2f;
                    var center = new Vector2(bx - 9f, 32f);
                    var q = p - center;
                    float dist = q.magnitude;
                    if (q.x > 0f && Mathf.Abs(dist - 12f) <= 1.3f && Mathf.Abs(q.y) <= 11f) return Wood;
                    if (Mathf.Abs(p.x - (center.x + Mathf.Sqrt(Mathf.Max(0f, 144f - 121f)))) <= 0.45f && Mathf.Abs(q.y) <= 11f) return new Color(0.9f, 0.9f, 0.85f);
                    if (behind && p.x >= Cx - 9f && p.x <= Cx - 5f && p.y >= 38f && p.y <= 56f) // quiver
                        return p.y > 53f ? new Color(0.85f, 0.85f, 0.8f) : Leather;
                    break;
                }
            }
            return c;
        }

        private static Color Shield(Vector2 p, float sx, float side, Color c, Color outfit)
        {
            float halfW = Mathf.Lerp(7f, 3f, side), halfH = 10f;
            var q = new Vector2((p.x - sx) / halfW, (p.y - 34f) / halfH);
            // heater shield: flat top, pointed bottom
            float bottomTaper = q.y < 0f ? 1f + q.y * 0.6f : 1f;
            if (Mathf.Abs(q.x) > bottomTaper || q.y < -1.25f || q.y > 1f) return c;
            float rim = Mathf.Max(Mathf.Abs(q.x) / bottomTaper, Mathf.Abs(q.y));
            if (rim > 0.82f) return Gold;
            if (side < 0.5f && Mathf.Abs(q.x) < 0.18f) return Color.Lerp(Gold, Color.black, 0.15f); // cross
            if (side < 0.5f && Mathf.Abs(q.y - 0.25f) < 0.12f) return Color.Lerp(Gold, Color.black, 0.15f);
            return Color.Lerp(outfit, Color.black, 0.15f + (q.x > 0f ? 0.15f : 0f));
        }

        /// <summary>Four-point star of radius <paramref name="size"/>.</summary>
        private static bool Star(Vector2 q, float size)
        {
            float ax = Mathf.Abs(q.x) / size, ay = Mathf.Abs(q.y) / size;
            return Mathf.Sqrt(ax) + Mathf.Sqrt(ay) <= 1f;
        }

        private static bool Drop(Vector2 q, float size)
        {
            if (q.y < 0f) return q.magnitude <= size;
            return Mathf.Abs(q.x) <= size * (1f - q.y / (size * 1.8f));
        }

        private static float Capsule(Vector2 p, Vector2 a, Vector2 b, float radius)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-5f, ab.sqrMagnitude));
            return (p - (a + ab * t)).magnitude / radius;
        }

        /// <summary>Dark outline around the whole silhouette (pixel-art look, readable on any ground).</summary>
        private static void Outline(Color[] px, int w, int h, int k)
        {
            var solid = new bool[px.Length];
            for (int i = 0; i < px.Length; i++) solid[i] = px[i].a > 0.5f;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                if (solid[i]) continue;
                bool near = false;
                for (int oy = -k; oy <= k && !near; oy++)
                for (int ox = -k; ox <= k && !near; ox++)
                {
                    if (Mathf.Abs(ox) + Mathf.Abs(oy) > k) continue;
                    int nx = x + ox, ny = y + oy;
                    if (nx >= 0 && ny >= 0 && nx < w && ny < h && solid[ny * w + nx]) near = true;
                }
                if (near) px[i] = Ink;
            }
        }

        /// <summary>Normalised distance (≤ 1 inside) for the five face shapes.</summary>
        private static float HeadShape(int face, float dx, float dy)
        {
            switch (face)
            {
                case 1: return new Vector2(dx / 0.9f, dy / 1.08f).magnitude; // 갸름한
                case 2: return Mathf.Pow(Mathf.Pow(Mathf.Abs(dx) / 0.97f, 4f) + Mathf.Pow(Mathf.Abs(dy) / 0.97f, 4f), 0.25f); // 각진
                case 3: return new Vector2(dx * (1f + Mathf.Max(0f, -dy) * 0.5f), dy).magnitude; // 날렵한: narrow chin
                case 4: return new Vector2(dx / 1.08f, dy / 0.95f).magnitude; // 온화한
                default: return new Vector2(dx, dy).magnitude; // 둥근
            }
        }

        private static Color Face(CharacterAppearance a, Vector2 dir, float front, float dx, float dy, Color c, Color eye)
        {
            float eyeR = a.Face == 0 || a.Face == 4 ? 0.17f : a.Face == 3 ? 0.12f : 0.14f;
            float spread = 0.36f * Mathf.Max(0.35f, front);
            float shift = dir.x * 0.42f;
            const float ey = -0.1f;
            for (int side = -1; side <= 1; side += 2)
            {
                if (Mathf.Abs(dir.x) > 0.9f && side != (int)Mathf.Sign(dir.x)) continue; // profile: one eye
                float ddx = dx - (shift + side * spread), ddy = (dy - ey) * (a.Face == 3 ? 1.5f : 1f); // 날렵한: narrow eyes
                float d = new Vector2(ddx, ddy).magnitude / eyeR;
                if (d <= 1f)
                {
                    bool glint = ddx < -eyeR * 0.15f && ddy > eyeR * 0.15f && d < 0.6f;
                    return glint ? Color.white : Color.Lerp(eye, Color.black, d > 0.75f ? 0.4f : 0f);
                }
            }
            // blush, then a small mouth (a smile for 온화한)
            if (front > 0.5f && a.Face == 4 && Mathf.Abs(Mathf.Abs(dx - shift) - 0.55f) < 0.14f && Mathf.Abs(dy + 0.35f) < 0.08f)
                return Color.Lerp(c, new Color(1f, 0.5f, 0.5f), 0.45f);
            float mx = dx - shift * 0.9f, my = dy + 0.47f + (a.Face == 4 ? mx * mx * 0.8f : 0f);
            if (front > 0.2f && Mathf.Abs(mx) < 0.15f && Mathf.Abs(my) < 0.05f) return Color.Lerp(c, new Color(0.45f, 0.2f, 0.2f), 0.75f);
            return c;
        }

        /// <summary>Hair over the head: cap with bangs, side curtains, front strands, bun, spikes.</summary>
        private static bool HairOnHead(int style, Vector2 dir, bool back, float dx, float dy, out float edge)
        {
            edge = 0f;
            if (style == 5) return false; // 민머리
            float d = new Vector2(dx, dy).magnitude;

            // Cap: the top of the head (wavy bangs); from behind it covers the whole head, side views the back half too.
            float capLine = back ? -0.75f : 0.22f + 0.06f * Mathf.Sin(dx * 9f);
            bool behindHalf = !back && Mathf.Abs(dir.x) > 0.3f && dx * dir.x < -0.1f && dy > -0.5f - 0.25f * (dx * -dir.x);
            if (d <= 1.12f && (dy >= capLine || behindHalf))
            {
                edge = d / 1.12f;
                return true;
            }

            switch (style)
            {
                case 1: // 단발: curtains down to the chin
                    if (Mathf.Abs(dx) <= 1.14f && Mathf.Abs(dx) >= (back ? 0f : 0.72f) && dy > -0.8f && dy < 0.4f)
                    {
                        edge = Mathf.Abs(dx) / 1.14f;
                        return true;
                    }
                    break;
                case 2: // 긴 머리: strands down the shoulders
                    if (!back && Mathf.Abs(dx) <= 1.12f && Mathf.Abs(dx) >= 0.74f && dy > -1.7f && dy < 0.4f)
                    {
                        edge = Mathf.Abs(dx) / 1.12f;
                        return true;
                    }
                    break;
                case 3: // 묶은 머리: bun on top / behind
                {
                    float b = new Vector2(dx + dir.x * 0.55f, dy - (0.98f - Mathf.Abs(dir.x) * 0.2f)).magnitude / 0.42f;
                    if (b <= 1f)
                    {
                        edge = b;
                        return true;
                    }
                    break;
                }
                case 4: // 삐죽 머리: spikes above the cap
                    if (Mathf.Abs(dx) < 1.02f && dy > 0.6f)
                    {
                        float saw = 1f - Mathf.Abs(Mathf.Repeat(dx * 2.2f + 0.5f, 1f) * 2f - 1f);
                        float top = 1.0f + 0.5f * saw - Mathf.Abs(dx) * 0.25f;
                        if (dy <= top)
                        {
                            edge = dy / top > 0.93f ? 1f : 0f;
                            return true;
                        }
                    }
                    break;
            }
            return false;
        }

        private static Sprite Build(Texture2D tex, float ppu, Vector2 pivot)
        {
            var s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivot, ppu);
            s.hideFlags = HideFlags.DontSave;
            return s;
        }
    }
}
