using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>One zone's ground: an irregular outline (rounded square with a wobbling edge) and the levels it holds.</summary>
    public sealed class ZoneShape
    {
        public const int OutlinePoints = 64;

        public readonly Vector2 Center;
        public readonly int FirstLevel, LastLevel;
        /// <summary>Closed outline, counter-clockwise (no repeated end point).</summary>
        public readonly Vector2[] Outline;
        private readonly float[] _radii;

        public ZoneShape(Vector2 center, int firstLevel, int lastLevel, float[] radii)
        {
            Center = center;
            FirstLevel = firstLevel;
            LastLevel = lastLevel;
            _radii = radii;
            Outline = new Vector2[radii.Length];
            for (int i = 0; i < radii.Length; i++)
            {
                float a = i * Mathf.PI * 2f / radii.Length;
                Outline[i] = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radii[i];
            }
        }

        /// <summary>Outline radius in the direction of <paramref name="angle"/> (radians), interpolated between samples.</summary>
        public float RadiusAt(float angle)
        {
            float t = angle / (Mathf.PI * 2f);
            t -= Mathf.Floor(t);
            float f = t * _radii.Length;
            int i = Mathf.FloorToInt(f) % _radii.Length, j = (i + 1) % _radii.Length;
            return Mathf.Lerp(_radii[i], _radii[j], f - Mathf.Floor(f));
        }

        /// <summary>True if <paramref name="p"/> is inside the outline, at least <paramref name="margin"/> metres from it.</summary>
        public bool Contains(Vector2 p, float margin = 0f)
        {
            var d = p - Center;
            return d.magnitude <= RadiusAt(Mathf.Atan2(d.y, d.x)) - margin;
        }

        /// <summary>Distance from <paramref name="p"/> to the outline (negative outside), measured along the ray from the centre.</summary>
        public float DepthAt(Vector2 p)
        {
            var d = p - Center;
            return RadiusAt(Mathf.Atan2(d.y, d.x)) - d.magnitude;
        }

        public Rect Bounds
        {
            get
            {
                Vector2 min = Outline[0], max = Outline[0];
                foreach (var p in Outline)
                {
                    min = Vector2.Min(min, p);
                    max = Vector2.Max(max, p);
                }
                return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            }
        }
    }

    /// <summary>
    /// A hunting spot's ground: a lumpy star-shaped outline (radius sampled per angle, linear in between). Its area equals the
    /// area of a circle of <see cref="AreaRadius"/>, so hunting density and EXP per spot stay what the old circle gave.
    /// </summary>
    public sealed class SpotShape
    {
        public const int Samples = 48;
        /// <summary>Outline limits relative to <see cref="AreaRadius"/> (before the area is re-normalised).</summary>
        public const float MinFactor = 0.78f, MaxFactor = 1.3f;

        /// <summary>Radius of the circle with the same area.</summary>
        public readonly float AreaRadius;
        public readonly float MinRadius = float.MaxValue, MaxRadius;
        private readonly float[] _radii;

        private SpotShape(float areaRadius, float[] radii)
        {
            AreaRadius = areaRadius;
            _radii = radii;
            foreach (float r in radii)
            {
                MinRadius = Mathf.Min(MinRadius, r);
                MaxRadius = Mathf.Max(MaxRadius, r);
            }
        }

        public static SpotShape Circle(float radius)
        {
            var radii = new float[Samples];
            for (int i = 0; i < radii.Length; i++) radii[i] = radius;
            return new SpotShape(radius, radii);
        }

        /// <summary>Lumpy outline: a few low-frequency waves (2~6 lobes) around the circle, area kept equal to the circle's.</summary>
        public static SpotShape Create(float areaRadius, System.Random rng)
        {
            var radii = new float[Samples];
            var phase = new float[7];
            var amp = new float[7];
            for (int k = 2; k <= 6; k++)
            {
                phase[k] = (float)rng.NextDouble() * Mathf.PI * 2f;
                amp[k] = (0.06f + 0.1f * (float)rng.NextDouble()) / Mathf.Pow(k - 1f, 0.55f);
            }
            for (int i = 0; i < Samples; i++)
            {
                float a = i * Mathf.PI * 2f / Samples, f = 1f;
                for (int k = 2; k <= 6; k++) f += amp[k] * Mathf.Cos(k * a + phase[k]);
                radii[i] = Mathf.Clamp(f, MinFactor, MaxFactor);
            }
            float scale = areaRadius * Mathf.Sqrt(Mathf.PI / PolygonArea(radii));
            for (int i = 0; i < Samples; i++) radii[i] *= scale;
            return new SpotShape(areaRadius, radii);
        }

        private static float PolygonArea(float[] radii)
        {
            float area = 0f, sin = Mathf.Sin(Mathf.PI * 2f / radii.Length);
            for (int i = 0; i < radii.Length; i++) area += 0.5f * radii[i] * radii[(i + 1) % radii.Length] * sin;
            return area;
        }

        /// <summary>Polygon area (m²).</summary>
        public float Area => PolygonArea(_radii);

        /// <summary>Outline radius towards <paramref name="angle"/> (radians; 0 = east, counter-clockwise).</summary>
        public float RadiusAt(float angle)
        {
            float t = angle / (Mathf.PI * 2f);
            t -= Mathf.Floor(t);
            float f = t * _radii.Length;
            int i = Mathf.FloorToInt(f) % _radii.Length, j = (i + 1) % _radii.Length;
            return Mathf.Lerp(_radii[i], _radii[j], f - Mathf.Floor(f));
        }

        public float RadiusToward(Vector2 offset) => RadiusAt(Mathf.Atan2(offset.y, offset.x));

        /// <summary>True if <paramref name="offset"/> (from the spot centre) lies inside the outline, <paramref name="margin"/> m in from the edge.</summary>
        public bool Contains(Vector2 offset, float margin = 0f) => offset.magnitude <= RadiusToward(offset) - margin;

        /// <summary>Radial overshoot past the edge in metres (negative inside): distance from the centre minus the outline radius that way.</summary>
        public float Overshoot(Vector2 offset) => offset.magnitude - RadiusToward(offset);

        /// <summary>Pulls <paramref name="offset"/> back inside the outline, <paramref name="margin"/> m from the edge.</summary>
        public Vector2 Clamp(Vector2 offset, float margin)
        {
            float limit = Mathf.Max(0f, RadiusToward(offset) - margin), len = offset.magnitude;
            return len > limit && len > 0.0001f ? offset * (limit / len) : offset;
        }

        /// <summary>Distance from <paramref name="offset"/> to the outline polygon: positive outside, negative inside.</summary>
        public float SignedDistance(Vector2 offset)
        {
            float best = float.MaxValue;
            Vector2 prev = Vertex(_radii.Length - 1);
            for (int i = 0; i < _radii.Length; i++)
            {
                var cur = Vertex(i);
                var ab = cur - prev;
                float t = Mathf.Clamp01(Vector2.Dot(offset - prev, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
                best = Mathf.Min(best, (offset - (prev + ab * t)).magnitude);
                prev = cur;
            }
            return Overshoot(offset) > 0f ? best : -best;
        }

        private Vector2 Vertex(int i)
        {
            float a = i * Mathf.PI * 2f / _radii.Length;
            return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * _radii[i];
        }

        /// <summary>Outline vertices relative to the centre, counter-clockwise (no repeated end point).</summary>
        public Vector2[] Vertices()
        {
            var v = new Vector2[_radii.Length];
            for (int i = 0; i < v.Length; i++) v[i] = Vertex(i);
            return v;
        }
    }

    public readonly struct LayoutSpot
    {
        public readonly int Level;
        public readonly Vector2 Position;
        /// <summary>Bounding radius: the farthest the outline reaches from <see cref="Position"/>.</summary>
        public readonly float Radius;
        public readonly SpotShape Shape;

        public LayoutSpot(int level, Vector2 position, SpotShape shape)
        {
            Level = level;
            Position = position;
            Shape = shape;
            Radius = shape.MaxRadius;
        }
    }

    public readonly struct LayoutTown
    {
        public readonly int Zone;
        /// <summary>The spot this town serves (the first one of the region after it, or the zone's last).</summary>
        public readonly int TargetLevel;
        public readonly Vector2 Position;
        /// <summary>Unit vector from the town towards its gate (towards the spot it serves).</summary>
        public readonly Vector2 Gate;

        public LayoutTown(int zone, int targetLevel, Vector2 position, Vector2 gate)
        {
            Zone = zone;
            TargetLevel = targetLevel;
            Position = position;
            Gate = gate;
        }
    }

    /// <summary>
    /// Generated world layout (fixed seed → the same result every time): four 1500 m zones side by side west → east, each with an
    /// irregular outline; one hunting spot per level scattered inside it by relaxation (no overlaps, an even spread), the levels
    /// following a short walk from the zone's west to its east end (so a level's neighbours are the next levels); towns beside the
    /// spots they serve. Pure data and maths: no scene, no Unity objects.
    /// </summary>
    public sealed class HuntingLayout
    {
        public const int Seed = 20261214;
        public const float ZoneSize = 1500f, ZoneGap = 100f;
        /// <summary>Metres between a spot's edge and a town's edge, at least.</summary>
        public const float TownClearance = 40f;
        public const float TownGap = 200f;

        public readonly ZoneShape[] Zones;
        /// <summary>Index = level − 1.</summary>
        public readonly LayoutSpot[] Spots;
        public readonly LayoutTown[] Towns;

        public Rect WorldRect
        {
            get
            {
                var first = Zones[0].Bounds;
                var last = Zones[Zones.Length - 1].Bounds;
                return Rect.MinMaxRect(first.xMin - 20f, first.yMin - 20f, last.xMax + 20f, first.yMax + 20f);
            }
        }

        private HuntingLayout(ZoneShape[] zones, LayoutSpot[] spots, LayoutTown[] towns)
        {
            Zones = zones;
            Spots = spots;
            Towns = towns;
        }

        /// <summary>Everything needed to place one zone.</summary>
        public readonly struct ZoneSpec
        {
            public readonly Vector2 Center;
            public readonly int FirstLevel, LastLevel;
            public readonly float MinSpacing;
            /// <summary>Level at which each town of the zone is wanted (the first spot of the region after it; the last level = trailing town).</summary>
            public readonly int[] TownLevels;

            public ZoneSpec(Vector2 center, int firstLevel, int lastLevel, float minSpacing, int[] townLevels)
            {
                Center = center;
                FirstLevel = firstLevel;
                LastLevel = lastLevel;
                MinSpacing = minSpacing;
                TownLevels = townLevels;
            }
        }

        /// <summary>
        /// <paramref name="grid"/> = the old regular layout (square zones, spots on a grid): only the baseline the natural layout
        /// is measured against.
        /// </summary>
        public static HuntingLayout Generate(IReadOnlyList<ZoneSpec> specs, float radiusMean, bool grid = false, int seed = Seed,
            float townRadius = 12f)
        {
            var zones = new ZoneShape[specs.Count];
            var spots = new List<LayoutSpot>();
            var towns = new List<LayoutTown>();
            for (int z = 0; z < specs.Count; z++)
            {
                var spec = specs[z];
                var rng = new System.Random(seed + z * 7919);
                zones[z] = grid ? SquareZone(spec) : WobblyZone(spec, rng);
                int count = spec.LastLevel - spec.FirstLevel + 1;
                var radii = new float[count];
                for (int i = 0; i < count; i++) radii[i] = grid ? radiusMean : radiusMean * Mathf.Lerp(0.9f, 1.12f, (float)rng.NextDouble());

                var points = grid ? GridPoints(zones[z], count) : ScatterPoints(zones[z], count, spec.MinSpacing, radii, rng);
                var order = LevelOrder(points, grid);
                var zoneSpots = new LayoutSpot[count];
                for (int i = 0; i < count; i++)
                {
                    // Own random stream per spot: placement above and the level order stay as they were with circles.
                    var shape = grid ? SpotShape.Circle(radii[i]) : SpotShape.Create(radii[i], new System.Random(seed + z * 7919 + 104729 + i * 31));
                    zoneSpots[i] = new LayoutSpot(spec.FirstLevel + i, points[order[i]], shape);
                }
                spots.AddRange(zoneSpots);

                var zoneTowns = new List<LayoutTown>();
                foreach (int level in spec.TownLevels)
                    zoneTowns.Add(PlaceTown(z, level, zones[z], zoneSpots, zoneTowns, towns, townRadius));
                towns.AddRange(zoneTowns);
            }
            return new HuntingLayout(zones, spots.ToArray(), towns.ToArray());
        }

        // ---- outlines --------------------------------------------------------------------------------------------

        private const float HalfSize = ZoneSize * 0.5f;

        private static ZoneShape SquareZone(ZoneSpec spec)
        {
            var radii = new float[ZoneShape.OutlinePoints];
            for (int i = 0; i < radii.Length; i++)
            {
                float a = i * Mathf.PI * 2f / radii.Length;
                float c = Mathf.Abs(Mathf.Cos(a)), s = Mathf.Abs(Mathf.Sin(a));
                radii[i] = HalfSize / Mathf.Max(c, s);
            }
            return new ZoneShape(spec.Center, spec.FirstLevel, spec.LastLevel, radii);
        }

        /// <summary>A rounded square (superellipse) with a few waves added: never beyond its 1500 m square.</summary>
        private static ZoneShape WobblyZone(ZoneSpec spec, System.Random rng)
        {
            const float exponent = 2.6f, half = 715f;
            var radii = new float[ZoneShape.OutlinePoints];
            var phase = new float[6];
            var amp = new float[6];
            for (int k = 2; k <= 5; k++)
            {
                phase[k] = (float)rng.NextDouble() * Mathf.PI * 2f;
                amp[k] = (0.025f + 0.02f * (float)rng.NextDouble()) / (k - 1);
            }
            float size = half * Mathf.Lerp(0.96f, 1.0f, (float)rng.NextDouble()); // "size varies slightly"
            for (int i = 0; i < radii.Length; i++)
            {
                float a = i * Mathf.PI * 2f / radii.Length;
                float basis = size / Mathf.Pow(Mathf.Pow(Mathf.Abs(Mathf.Cos(a)), exponent) + Mathf.Pow(Mathf.Abs(Mathf.Sin(a)), exponent), 1f / exponent);
                float wobble = 0f;
                for (int k = 2; k <= 5; k++) wobble += amp[k] * Mathf.Cos(k * a + phase[k]);
                radii[i] = Mathf.Min(basis * (1f + wobble), HalfSize / Mathf.Max(Mathf.Abs(Mathf.Cos(a)), Mathf.Abs(Mathf.Sin(a))) - 4f);
            }
            return new ZoneShape(spec.Center, spec.FirstLevel, spec.LastLevel, radii);
        }

        // ---- spots -----------------------------------------------------------------------------------------------

        /// <summary>Old layout: columns of a grid inside the square (6 × 5 for 30 spots, 5 × 4 for 20).</summary>
        private static Vector2[] GridPoints(ZoneShape zone, int count)
        {
            int columns = count == 30 ? 6 : 5, rows = (count + columns - 1) / columns;
            var points = new Vector2[count];
            float cw = ZoneSize / columns, ch = ZoneSize / rows;
            for (int i = 0; i < count; i++)
            {
                int c = i / rows, r = i % rows;
                points[i] = zone.Center + new Vector2(-HalfSize + cw * (c + 0.5f), HalfSize - ch * (r + 0.5f));
            }
            return points;
        }

        /// <summary>
        /// <paramref name="count"/> points inside the outline (inset by the spot radius): random start, then repeated pushing
        /// apart of pairs closer than <paramref name="minSpacing"/> (and from the edge) until they all keep it or the budget ends.
        /// </summary>
        private static Vector2[] ScatterPoints(ZoneShape zone, int count, float minSpacing, float[] radii, System.Random rng)
        {
            var p = new Vector2[count];
            var bounds = zone.Bounds;
            for (int i = 0; i < count; i++)
            {
                p[i] = zone.Center;
                for (int tries = 0; tries < 200; tries++)
                {
                    var c = new Vector2(Mathf.Lerp(bounds.xMin, bounds.xMax, (float)rng.NextDouble()),
                        Mathf.Lerp(bounds.yMin, bounds.yMax, (float)rng.NextDouble()));
                    if (!zone.Contains(c, radii[i] + 20f)) continue;
                    p[i] = c;
                    break;
                }
            }
            for (int iteration = 0; iteration < 600; iteration++)
            {
                bool moved = false;
                for (int i = 0; i < count; i++)
                    for (int j = i + 1; j < count; j++)
                    {
                        var d = p[j] - p[i];
                        float len = d.magnitude;
                        if (len >= minSpacing) continue;
                        var push = (len > 0.01f ? d / len : Vector2.right) * ((minSpacing - len) * 0.5f + 0.05f);
                        p[i] -= push;
                        p[j] += push;
                        moved = true;
                    }
                for (int i = 0; i < count; i++)
                {
                    float inset = radii[i] + 20f;
                    var off = p[i] - zone.Center;
                    float depth = zone.RadiusAt(Mathf.Atan2(off.y, off.x)) - inset;
                    if (off.magnitude > depth) p[i] = zone.Center + off.normalized * Mathf.Max(0f, depth - 0.1f);
                }
                if (!moved) break;
            }
            return p;
        }

        /// <summary>
        /// Order in which the levels visit the points: a short open path from the westernmost to the easternmost point
        /// (nearest-neighbour chain improved by 2-opt), so levels climb steadily across the zone and nearby levels sit together.
        /// Result[i] = index of the point that holds level i + first.
        /// </summary>
        private static int[] LevelOrder(Vector2[] p, bool grid)
        {
            int n = p.Length;
            var order = new List<int>(n);
            if (grid)
            {
                // Columns west → east, snaking up and down (the old layout).
                int columns = n == 30 ? 6 : 5, rows = n / columns;
                for (int c = 0; c < columns; c++)
                    for (int r = 0; r < rows; r++) order.Add(c * rows + (c % 2 == 0 ? r : rows - 1 - r));
                return order.ToArray();
            }
            int start = 0, end = 0;
            for (int i = 1; i < n; i++)
            {
                if (p[i].x < p[start].x) start = i;
                if (p[i].x > p[end].x) end = i;
            }
            if (start == end) end = (start + 1) % n;
            var used = new bool[n];
            order.Add(start);
            used[start] = true;
            used[end] = true; // the last stop is kept for the end
            for (int step = 1; step < n - 1; step++)
            {
                int cur = order[order.Count - 1], best = -1;
                float bestDist = float.MaxValue;
                for (int i = 0; i < n; i++)
                {
                    if (used[i]) continue;
                    // Pull towards the east so the chain doesn't wander back: the wanted progress is added to the distance.
                    float d = (p[i] - p[cur]).magnitude + Mathf.Max(0f, p[cur].x - p[i].x) * 0.5f;
                    if (d < bestDist)
                    {
                        bestDist = d;
                        best = i;
                    }
                }
                order.Add(best);
                used[best] = true;
            }
            if (n > 1) order.Add(end);
            // Local search with both ends fixed. The cost is the sum of squared hops: a long jump hurts more than two medium ones.
            float cost = PathCost(order, p);
            bool improved = true;
            for (int guard = 0; improved && guard < 200; guard++)
            {
                improved = false;
                for (int i = 1; i < n - 1; i++)
                    for (int j = i + 1; j < n - 1; j++)
                    {
                        order.Reverse(i, j - i + 1); // 2-opt
                        float c = PathCost(order, p);
                        if (c < cost - 0.01f)
                        {
                            cost = c;
                            improved = true;
                        }
                        else order.Reverse(i, j - i + 1);
                    }
                for (int len = 1; len <= 3; len++) // or-opt: move a run of 1~3 stops somewhere else
                    for (int i = 1; i + len < n; i++)
                        for (int to = 1; to < n - len; to++)
                        {
                            if (to == i) continue;
                            var run = order.GetRange(i, len);
                            order.RemoveRange(i, len);
                            order.InsertRange(to, run);
                            float c = PathCost(order, p);
                            if (c < cost - 0.01f)
                            {
                                cost = c;
                                improved = true;
                            }
                            else
                            {
                                order.RemoveRange(to, len);
                                order.InsertRange(i, run);
                            }
                        }
            }
            return order.ToArray();
        }

        private static float PathCost(List<int> order, Vector2[] p)
        {
            float cost = 0f;
            for (int i = 1; i < order.Count; i++) cost += (p[order[i]] - p[order[i - 1]]).sqrMagnitude;
            return cost;
        }

        // ---- towns -----------------------------------------------------------------------------------------------

        /// <summary>The free spot nearest to the served spot: clear of every spot, other towns and the outline.</summary>
        private static LayoutTown PlaceTown(int zone, int level, ZoneShape shape, LayoutSpot[] zoneSpots,
            List<LayoutTown> placedInZone, List<LayoutTown> placedBefore, float townRadius)
        {
            var target = zoneSpots[Mathf.Clamp(level - shape.FirstLevel, 0, zoneSpots.Length - 1)];
            Vector2 best = target.Position + Vector2.left * (target.Radius + townRadius + TownClearance);
            float bestScore = float.MaxValue;
            bool found = false;
            for (float dist = target.Radius + townRadius + TownClearance; dist <= target.Radius + townRadius + 260f; dist += 8f)
                for (int a = 0; a < 72; a++)
                {
                    float angle = a * Mathf.PI * 2f / 72f;
                    var c = target.Position + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * dist;
                    if (!shape.Contains(c, townRadius + 30f)) continue;
                    bool free = true;
                    foreach (var s in zoneSpots)
                        if (s.Shape.SignedDistance(c - s.Position) < townRadius + TownClearance) { free = false; break; }
                    if (!free) continue;
                    foreach (var t in placedInZone) if ((t.Position - c).magnitude < TownGap) { free = false; break; }
                    if (!free) continue;
                    foreach (var t in placedBefore) if ((t.Position - c).magnitude < TownGap) { free = false; break; }
                    if (!free) continue;
                    // Nearest to the served spot, lightly preferring the side facing the zone's west (the way the levels come from).
                    float score = dist + (c.x - target.Position.x) * 0.05f;
                    if (score >= bestScore) continue;
                    bestScore = score;
                    best = c;
                    found = true;
                }
            if (!found)
                Debug.LogWarning($"[HuntingLayout] zone {zone + 1} Lv.{level}: no free town position, using the unchecked fallback");
            var gate = target.Position - best;
            return new LayoutTown(zone, level, best, gate.sqrMagnitude > 0.01f ? gate.normalized : Vector2.right);
        }
    }
}
