using System.Collections.Generic;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>
    /// Pan / zoom state of the world map, in pure maths (no UI): which world point sits at the viewport centre and how many
    /// UI units one metre takes. Zoom is limited so <see cref="Fit"/> just fits (min) and one hunting spot fills most of the
    /// view (max); the view never leaves <see cref="World"/>. Viewport points are relative to the viewport centre.
    /// </summary>
    public sealed class MapViewport
    {
        /// <summary>Share of the viewport height one spot fills at maximum zoom.</summary>
        public const float SpotFill = 0.85f;
        /// <summary>Largest on-screen distance between a tap and a spot's edge that still hits it (UI units).</summary>
        public const float TapReach = 24f;

        public readonly Rect World, Fit;
        public readonly Vector2 Size;
        public float MinScale { get; }
        public float MaxScale { get; }
        /// <summary>UI units per metre.</summary>
        public float Scale { get; private set; }
        /// <summary>World (x, z) at the viewport centre.</summary>
        public Vector2 Focus { get; private set; }

        /// <param name="world">Pannable bounds.</param>
        /// <param name="fit">Area the minimum zoom shows whole (zone 1).</param>
        /// <param name="size">Viewport size in UI units.</param>
        /// <param name="largestSpotRadius">Radius of the biggest spot (metres) — it fills the view at maximum zoom.</param>
        public MapViewport(Rect world, Rect fit, Vector2 size, float largestSpotRadius)
        {
            World = world;
            Fit = fit;
            Size = size;
            MinScale = Mathf.Min(size.x / fit.width, size.y / fit.height);
            MaxScale = Mathf.Max(MinScale * 2f, size.y * SpotFill / (2f * Mathf.Max(1f, largestSpotRadius)));
            Scale = MinScale;
            Focus = fit.center;
            Clamp();
        }

        public Vector2 ToWorld(Vector2 viewPoint) => Focus + viewPoint / Scale;

        public Vector2 ToView(Vector2 world) => (world - Focus) * Scale;

        /// <summary>Zooms to <paramref name="scale"/> (clamped) keeping the world point under <paramref name="viewPoint"/> still.</summary>
        public void ZoomAt(Vector2 viewPoint, float scale)
        {
            Vector2 under = ToWorld(viewPoint);
            Scale = Mathf.Clamp(scale, MinScale, MaxScale);
            Focus = under - viewPoint / Scale;
            Clamp();
        }

        public void ZoomByAt(Vector2 viewPoint, float factor) => ZoomAt(viewPoint, Scale * factor);

        /// <summary>Drags the map by <paramref name="viewDelta"/> UI units (content follows the finger).</summary>
        public void Pan(Vector2 viewDelta)
        {
            Focus -= viewDelta / Scale;
            Clamp();
        }

        public void CenterOn(Vector2 world, float? scale = null)
        {
            if (scale.HasValue) Scale = Mathf.Clamp(scale.Value, MinScale, MaxScale);
            Focus = world;
            Clamp();
        }

        /// <summary>Minimum zoom: all of <see cref="Fit"/> on one screen.</summary>
        public void ShowAll()
        {
            Scale = MinScale;
            Focus = Fit.center;
            Clamp();
        }

        /// <summary>Keeps the view inside <see cref="World"/>; an axis the world doesn't fill is centred.</summary>
        public void Clamp()
        {
            float hx = Size.x * 0.5f / Scale, hz = Size.y * 0.5f / Scale;
            Focus = new Vector2(ClampAxis(Focus.x, World.xMin, World.xMax, hx), ClampAxis(Focus.y, World.yMin, World.yMax, hz));
        }

        private static float ClampAxis(float v, float min, float max, float half) =>
            max - min <= half * 2f ? (min + max) * 0.5f : Mathf.Clamp(v, min + half, max - half);

        /// <summary>
        /// Bottom-left corner (viewport point) of an info popup of <paramref name="popup"/> size beside an area: above it, under it
        /// when there is no room above, and always shifted back fully inside a viewport of <paramref name="view"/> size.
        /// </summary>
        public static Vector2 PlacePopup(Vector2 areaCentre, float areaRadius, Vector2 popup, Vector2 view, float gap = 8f, float margin = 6f)
        {
            Vector2 half = view * 0.5f;
            bool above = areaCentre.y + areaRadius + gap + popup.y <= half.y - margin;
            float y = above ? areaCentre.y + areaRadius + gap : areaCentre.y - areaRadius - gap - popup.y;
            float x = areaCentre.x - popup.x * 0.5f;
            return new Vector2(FitRange(x, -half.x + margin, half.x - margin - popup.x), FitRange(y, -half.y + margin, half.y - margin - popup.y));
        }

        private static float FitRange(float v, float min, float max) => max < min ? (min + max) * 0.5f : Mathf.Clamp(v, min, max);

        /// <summary>A press that moved no further than <paramref name="slop"/> (screen px) is a tap, anything beyond is a drag.</summary>
        public static bool IsTap(Vector2 down, Vector2 up, float slop) => (up - down).sqrMagnitude <= slop * slop;

        /// <summary>
        /// Index of the tappable area (one with a <see cref="MapArea.Detail"/>) at <paramref name="world"/>; the nearest centre
        /// wins and a small spot is still hit within <see cref="TapReach"/> screen units of its edge. -1 = none.
        /// </summary>
        public int HitTest(IReadOnlyList<MapArea> areas, Vector2 world)
        {
            int best = -1;
            float bestDist = float.MaxValue;
            float reach = TapReach / Scale;
            for (int i = 0; i < areas.Count; i++)
            {
                var a = areas[i];
                if (a.Detail == null || a.InnerRadius > 0f) continue;
                float d = Vector2.Distance(world, new Vector2(a.Center.x, a.Center.z));
                if (d > a.Radius + reach || d >= bestDist) continue;
                best = i;
                bestDist = d;
            }
            return best;
        }
    }
}
