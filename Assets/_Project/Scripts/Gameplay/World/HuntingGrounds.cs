using System.Collections.Generic;
using ProjectJ.Core.Growth;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>
    /// 구역 (GDD §6): a part of the continent holding several regions and three towns. The four zones lie side by side west → east,
    /// each inside its own 1500 × 1500 m square, with an irregular outline.
    /// </summary>
    public readonly struct WorldZone
    {
        public readonly string Name;
        public readonly int MinLevel, MaxLevel;
        /// <summary>Centre of the zone's 1500 m square.</summary>
        public readonly Vector2 Center;

        public WorldZone(string name, int minLevel, int maxLevel, Vector2 center)
        {
            Name = name;
            MinLevel = minLevel;
            MaxLevel = maxLevel;
            Center = center;
        }

        public float X => Center.x;
    }

    /// <summary>A region made of consecutive level spots (이끼 들판 Lv.1~9 …).</summary>
    public readonly struct HuntingRegion
    {
        public readonly string Name;
        public readonly int MinLevel, MaxLevel;
        public readonly Color Color;
        public readonly int Zone;

        public HuntingRegion(string name, int minLevel, int maxLevel, Color color, int zone)
        {
            Name = name;
            MinLevel = minLevel;
            MaxLevel = maxLevel;
            Color = color;
            Zone = zone;
        }
    }

    /// <summary>One monster area per level.</summary>
    public readonly struct HuntingSpot
    {
        public readonly int Level, Region;
        public readonly Vector3 Position;

        public HuntingSpot(int level, int region, Vector3 position)
        {
            Level = level;
            Region = region;
            Position = position;
        }
    }

    /// <summary>A town of the world layout (safe zone + four NPCs), beside the spot it serves.</summary>
    public readonly struct TownSite
    {
        public readonly string Name;
        public readonly int Zone;
        public readonly Vector3 Position;

        public TownSite(string name, int zone, Vector3 position)
        {
            Name = name;
            Zone = zone;
            Position = position;
        }
    }

    /// <summary>
    /// GDD §6 사냥터: Lv.1–90, one spot per level, on one continent of four zones (1~30 / 31~50 / 51~70 / 71~90). Every zone is a
    /// 1500 m wide area with an irregular outline; its spots (irregular lumpy outline, same area as a ~30 m circle, six packs of four monsters 18 m apart) are scattered
    /// by <see cref="HuntingLayout"/> (fixed seed), so no two zones look alike and nothing sits on a grid. Levels climb along a short
    /// walk from the zone's west to its east end; the zones follow each other west → east. There are no lanes: the way between two
    /// points is open ground, walked around every spot and town (<see cref="Route"/>).
    /// </summary>
    public static class HuntingGrounds
    {
        /// <summary>Mean spot radius (every zone); the spots of one layout vary a little around it.</summary>
        public const float SpotRadius = 30f;
        /// <summary>Radius of one monster pack inside a spot.</summary>
        public const float PackRadius = 8f;
        public const int SpeciesPerRegion = 3;
        public const float TownRadius = 12f;
        public const float ZoneSize = HuntingLayout.ZoneSize, ZoneGap = HuntingLayout.ZoneGap;
        /// <summary>Zone 1 keeps its old position: its east edge and the north edge of every zone.</summary>
        public const float ZoneNorth = 95f, Zone1East = 90f;
        /// <summary>Distance from the centre pack to the five packs around it.</summary>
        public const float PackSpacing = 18f;
        /// <summary>휴식 자리 is this far outside the spot circle.</summary>
        public const float RestMargin = 6f;
        /// <summary>Spots of zone 1 are kept this far apart (centre to centre) at least; zones 2~4 hold fewer spots and keep more.</summary>
        public const float MinSpacingZone1 = 215f, MinSpacingOthers = 255f;
        /// <summary>PvP reaches this far beyond the circle of the first PvP spot.</summary>
        public const float PvpSpotMargin = 4f;
        /// <summary>Walking routes keep this far from a spot's / town's edge.</summary>
        private const float RouteMargin = 5f;

        /// <summary>Test / measurement switch: the old regular grid layout (square zones) instead of the generated one.</summary>
        public static bool GridLayout
        {
            get => _grid;
            set
            {
                if (_grid == value) return;
                _grid = value;
                _layout = null;
                _spots = null;
                _towns = null;
                _packs = null;
            }
        }

        private static bool _grid = false;

        private static float ZoneCenterX(int zone) => zone == 0 ? Zone1East - ZoneSize * 0.5f : Zone1East + ZoneGap + ZoneSize * 0.5f + (zone - 1) * (ZoneSize + ZoneGap);

        public static readonly WorldZone[] Zones =
        {
            new WorldZone("해오름 평원", 1, 30, new Vector2(ZoneCenterX(0), ZoneNorth - ZoneSize * 0.5f)),
            new WorldZone("안개 저지대", 31, 50, new Vector2(ZoneCenterX(1), ZoneNorth - ZoneSize * 0.5f)),
            new WorldZone("서리불 고원", 51, 70, new Vector2(ZoneCenterX(2), ZoneNorth - ZoneSize * 0.5f)),
            new WorldZone("균열 변경", 71, 90, new Vector2(ZoneCenterX(3), ZoneNorth - ZoneSize * 0.5f)),
        };

        public static readonly HuntingRegion[] Regions =
        {
            new HuntingRegion("이끼 들판", 1, 9, new Color(0.45f, 0.85f, 0.4f), 0),
            new HuntingRegion("가시 덤불", 10, 19, new Color(0.95f, 0.6f, 0.3f), 0),
            new HuntingRegion("수정 협곡", 20, 30, new Color(0.6f, 0.55f, 1f), 0),
            new HuntingRegion("안개 늪", 31, 40, new Color(0.4f, 0.75f, 0.7f), 1),
            new HuntingRegion("잿빛 황무지", 41, 50, new Color(0.75f, 0.68f, 0.55f), 1),
            new HuntingRegion("서리 고원", 51, 60, new Color(0.7f, 0.9f, 1f), 2),
            new HuntingRegion("용암 균열지", 61, 70, new Color(1f, 0.45f, 0.3f), 2),
            new HuntingRegion("고대 유적", 71, 80, new Color(0.88f, 0.8f, 0.5f), 3),
            new HuntingRegion("균열의 심연", 81, 90, new Color(0.7f, 0.4f, 0.9f), 3),
        };

        /// <summary>Town names, three per zone (zone start, between its regions, zone end).</summary>
        private static readonly string[] TownNames =
        {
            "해오름 마을", "이끼골 마을", "가시울 마을",
            "물안개 나루", "늪지기 마을", "잿바람 마을",
            "서리꽃 마을", "얼음샘 마을", "불씨 마을",
            "옛돌 마을", "유적지기 마을", "심연 감시탑",
        };

        /// <summary>Band order inside each zone, from its start: town (−1) or region index.</summary>
        private static readonly int[][] ZoneBands =
        {
            new[] { -1, 0, -1, 1, -1, 2 },
            new[] { -1, 3, -1, 4, -1 },
            new[] { -1, 5, -1, 6, -1 },
            new[] { -1, 7, -1, 8, -1 },
        };

        public static int MinLevel => Regions[0].MinLevel;
        public static int MaxLevel => Regions[Regions.Length - 1].MaxLevel;
        public static int SpeciesCount => Regions.Length * SpeciesPerRegion;

        private static HuntingLayout _layout;
        private static List<HuntingSpot> _spots;
        private static List<TownSite> _towns;
        private static Vector3[] _packs;

        /// <summary>The generated (or, for measurements, grid) layout.</summary>
        public static HuntingLayout Layout
        {
            get
            {
                if (_layout != null) return _layout;
                var specs = new HuntingLayout.ZoneSpec[Zones.Length];
                for (int z = 0; z < Zones.Length; z++)
                {
                    var towns = new List<int>();
                    foreach (int band in ZoneBands[z])
                        towns.Add(band >= 0 ? Regions[band].MinLevel : -1);
                    // Each town serves the first spot of the region after it; the trailing one serves the zone's last spot.
                    for (int i = 0; i < towns.Count; i++) if (towns[i] < 0) towns[i] = i + 1 < towns.Count ? towns[i + 1] : Zones[z].MaxLevel;
                    var townLevels = new List<int>();
                    for (int i = 0; i < ZoneBands[z].Length; i++) if (ZoneBands[z][i] < 0) townLevels.Add(towns[i]);
                    specs[z] = new HuntingLayout.ZoneSpec(Zones[z].Center, Zones[z].MinLevel, Zones[z].MaxLevel,
                        z == 0 ? MinSpacingZone1 : MinSpacingOthers, townLevels.ToArray());
                }
                _layout = HuntingLayout.Generate(specs, SpotRadius, _grid, townRadius: TownRadius);
                return _layout;
            }
        }

        /// <summary>The ground of zone <paramref name="zone"/>: closed outline, counter-clockwise, x = world x, y = world z.</summary>
        public static Vector2[] ZoneOutline(int zone) => Layout.Zones[zone].Outline;

        /// <summary>Bounding box (x, z) of zone <paramref name="zone"/>.</summary>
        public static Rect ZoneBounds(int zone) => Layout.Zones[zone].Bounds;

        /// <summary>Bounding box (x, z, width, depth) of the field ground.</summary>
        public static Rect WorldRect => Layout.WorldRect;

        /// <summary>True if <paramref name="p"/> is on the field ground, at least <paramref name="margin"/> from the world's walls.</summary>
        public static bool OnLand(Vector3 p, float margin)
        {
            var w = WorldRect;
            return p.x >= w.xMin + margin && p.x <= w.xMax - margin && p.z >= w.yMin + margin && p.z <= w.yMax - margin;
        }

        /// <summary>True if <paramref name="p"/> is inside the outline of one of the zones (open ground between the zones is not).</summary>
        public static bool InsideAnyZone(Vector3 p, float margin = 0f)
        {
            var l = Layout;
            for (int z = 0; z < l.Zones.Length; z++)
                if (l.Zones[z].Contains(new Vector2(p.x, p.z), margin)) return true;
            return false;
        }

        /// <summary>The twelve towns in zone order (index 0 = 해오름 마을, the starting town).</summary>
        public static IReadOnlyList<TownSite> Towns
        {
            get
            {
                if (_towns != null) return _towns;
                var towns = new List<TownSite>();
                foreach (var t in Layout.Towns) towns.Add(new TownSite(TownNames[towns.Count], t.Zone, new Vector3(t.Position.x, 0f, t.Position.y)));
                _towns = towns;
                return _towns;
            }
        }

        public static IReadOnlyList<HuntingSpot> Spots
        {
            get
            {
                if (_spots != null) return _spots;
                var spots = new List<HuntingSpot>();
                for (int level = MinLevel; level <= MaxLevel; level++) spots.Add(new HuntingSpot(level, RegionOf(level), PositionOf(level)));
                _spots = spots;
                return _spots;
            }
        }

        /// <summary>Index (in <see cref="Towns"/>) of the town just before <paramref name="region"/> on the way through its zone.</summary>
        public static int TownBefore(int region)
        {
            int town = -1;
            for (int z = 0; z < ZoneBands.Length; z++)
                foreach (int band in ZoneBands[z])
                {
                    if (band < 0) town++;
                    else if (band == region) return Mathf.Max(0, town);
                }
            return 0;
        }

        /// <summary>Region index for a level (clamped to the first / last region).</summary>
        public static int RegionOf(int level)
        {
            for (int r = 0; r < Regions.Length; r++)
                if (level <= Regions[r].MaxLevel) return r;
            return Regions.Length - 1;
        }

        public static int ZoneOf(int level) => Regions[RegionOf(level)].Zone;

        /// <summary>The zone strip <paramref name="p"/> lies in (nearest by x; the open ground between two zones counts for the nearer).</summary>
        public static int ZoneAt(Vector3 p)
        {
            int best = 0;
            for (int z = 1; z < Zones.Length; z++)
                if (Mathf.Abs(p.x - Zones[z].Center.x) < Mathf.Abs(p.x - Zones[best].Center.x)) best = z;
            return best;
        }

        public static Vector3 PositionOf(int level)
        {
            level = Mathf.Clamp(level, MinLevel, MaxLevel);
            var p = Layout.Spots[level - 1].Position;
            return new Vector3(p.x, 0f, p.y);
        }

        /// <summary>Bounding radius of the spot: its outline never reaches farther from the centre (use <see cref="ShapeOf"/> for the real edge).</summary>
        public static float RadiusOf(int level) => Layout.Spots[Mathf.Clamp(level, MinLevel, MaxLevel) - 1].Radius;

        /// <summary>The spot's irregular ground (area = a circle of <see cref="SpotShape.AreaRadius"/>).</summary>
        public static SpotShape ShapeOf(int level) => Layout.Spots[Mathf.Clamp(level, MinLevel, MaxLevel) - 1].Shape;

        /// <summary>Outline of the spot in world coordinates (x, z), counter-clockwise.</summary>
        public static Vector2[] OutlineOf(int level)
        {
            var v = ShapeOf(level).Vertices();
            var c = Layout.Spots[Mathf.Clamp(level, MinLevel, MaxLevel) - 1].Position;
            for (int i = 0; i < v.Length; i++) v[i] += c;
            return v;
        }

        /// <summary>Metres past the spot's edge as seen from its centre (negative = inside the outline).</summary>
        public static float EdgeOvershoot(Vector3 p, int level)
        {
            var c = PositionOf(level);
            return ShapeOf(level).Overshoot(new Vector2(p.x - c.x, p.z - c.z));
        }

        /// <summary>A hunt that kills farther than this from the spot centre has wandered off the spot.</summary>
        public static float OffSpotDistance(int level) => RadiusOf(level);

        /// <summary>Monster pack centres relative to the spot centre (one in the middle and five around it) — the same in every spot.</summary>
        public static Vector3[] PackOffsets(int level)
        {
            if (_packs != null) return _packs;
            var packs = new Vector3[6];
            for (int i = 1; i < packs.Length; i++)
            {
                float a = (90f + 72f * (i - 1)) * Mathf.Deg2Rad;
                packs[i] = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * PackSpacing;
            }
            return _packs = packs;
        }

        /// <summary>Where a town's gate is: its side facing the spot it serves.</summary>
        public static Vector3 GateOf(Vector3 center, float radius) =>
            new Vector3(center.x, 0f, center.z) + GateDirection(center) * (radius + 1.5f);

        /// <summary>Direction from a town's centre to its gate (towards its spot; south for anything else).</summary>
        public static Vector3 GateDirection(Vector3 center)
        {
            foreach (var t in Layout.Towns)
                if (Mathf.Abs(t.Position.x - center.x) < 0.5f && Mathf.Abs(t.Position.y - center.z) < 0.5f)
                    return new Vector3(t.Gate.x, 0f, t.Gate.y);
            return Vector3.back;
        }

        /// <summary>A walking destination in a spot: half-way between its centre and its north edge.</summary>
        public static Vector3 ArrivalOf(int level) => PositionOf(level) + new Vector3(0f, 0f, ShapeOf(level).RadiusAt(Mathf.PI * 0.5f) * 0.5f);

        /// <summary>The way into a spot from the north: just outside its outline (a teleporter lands here, not among the monsters).</summary>
        public static Vector3 EntranceOf(int level) => PositionOf(level) + new Vector3(0f, 0f, ShapeOf(level).RadiusAt(Mathf.PI * 0.5f) + RestMargin + 4f);

        // ---- routes ----------------------------------------------------------------------------------------------

        /// <summary>A safe circle the route may start or end in (a town): centre and radius.</summary>
        public readonly struct RouteTown
        {
            public readonly Vector3 Center;
            public readonly float Radius;

            public RouteTown(Vector3 center, float radius)
            {
                Center = center;
                Radius = radius;
            }
        }

        private readonly struct Obstacle
        {
            public readonly Vector2 Center;
            public readonly float Radius;

            public Obstacle(Vector2 center, float radius)
            {
                Center = center;
                Radius = radius;
            }
        }

        /// <summary>
        /// Walking route between two points over open ground that never crosses a spot or a town other than the ones it starts / ends
        /// in: straight lines, bent around each circle in the way. A town is left and entered by its gate.
        /// </summary>
        public static List<Vector3> Route(Vector3 from, Vector3 to, IReadOnlyList<RouteTown> towns = null)
        {
            var route = new List<Vector3>();
            void Add(Vector2 p)
            {
                var v = new Vector3(p.x, 0f, p.y);
                Vector3 last = route.Count == 0 ? from : route[route.Count - 1];
                if (CombatantRegistry.FlatDistance(last, v) > 0.5f) route.Add(v);
            }
            int fromTown = TownIndex(from, towns), toTown = TownIndex(to, towns);
            if (fromTown >= 0 && fromTown == toTown)
            {
                route.Add(new Vector3(to.x, 0f, to.z)); // inside one town (e.g. walking to an NPC): straight there
                return route;
            }

            var obstacles = new List<Obstacle>();
            foreach (var s in Layout.Spots) obstacles.Add(new Obstacle(s.Position, s.Radius + RouteMargin));
            foreach (var t in Layout.Towns)
            {
                // The town the route starts / ends in is left / entered by its gate: only a tight ring there, or the gate
                // itself would count as "inside" and the route would loop around its own town.
                bool own = (fromTown >= 0 && Mathf.Abs(t.Position.x - towns[fromTown].Center.x) < 0.5f && Mathf.Abs(t.Position.y - towns[fromTown].Center.z) < 0.5f)
                           || (toTown >= 0 && Mathf.Abs(t.Position.x - towns[toTown].Center.x) < 0.5f && Mathf.Abs(t.Position.y - towns[toTown].Center.z) < 0.5f);
                obstacles.Add(new Obstacle(t.Position, TownRadius + (own ? 0.5f : RouteMargin)));
            }

            Vector2 a = new Vector2(from.x, from.z), b = new Vector2(to.x, to.z);
            if (fromTown >= 0)
            {
                var gate = GateOf(towns[fromTown].Center, towns[fromTown].Radius);
                a = new Vector2(gate.x, gate.z);
                Add(a);
            }
            Vector2? entry = null;
            if (toTown >= 0)
            {
                var gate = GateOf(towns[toTown].Center, towns[toTown].Radius);
                entry = new Vector2(gate.x, gate.z);
                b = entry.Value;
            }
            var path = new List<Vector2>();
            Plan(a, b, obstacles, path, 0);
            foreach (var p in path) Add(p);
            Add(b);
            if (entry.HasValue) Add(new Vector2(to.x, to.z));
            else if (route.Count == 0 || CombatantRegistry.FlatDistance(route[route.Count - 1], to) > 0.5f) route.Add(new Vector3(to.x, 0f, to.z));
            return route;
        }

        /// <summary>Appends the waypoints (not the end points) of a way from <paramref name="a"/> to <paramref name="b"/>.</summary>
        private static void Plan(Vector2 a, Vector2 b, List<Obstacle> obstacles, List<Vector2> path, int depth)
        {
            if (depth > 12) return;
            int hit = -1;
            float hitT = float.MaxValue;
            var ab = b - a;
            float len2 = ab.sqrMagnitude;
            for (int i = 0; i < obstacles.Count; i++)
            {
                var o = obstacles[i];
                // An end point inside a circle (the spot it walks to / from) doesn't block that circle.
                // The margin band (R..R+margin) counts as inside, otherwise the way back out of it keeps hitting the same circle.
                if ((a - o.Center).magnitude < o.Radius || (b - o.Center).magnitude < o.Radius) continue;
                float t = len2 > 0.0001f ? Mathf.Clamp01(Vector2.Dot(o.Center - a, ab) / len2) : 0f;
                if ((a + ab * t - o.Center).magnitude >= o.Radius) continue;
                if (t < hitT)
                {
                    hitT = t;
                    hit = i;
                }
            }
            if (hit < 0) return;
            var c = obstacles[hit];
            var dir = len2 > 0.0001f ? ab / Mathf.Sqrt(len2) : Vector2.right;
            var normal = new Vector2(-dir.y, dir.x);
            float side = (c.Radius + 3f) * 1.2f;
            Vector2 left = c.Center + normal * side, right = c.Center - normal * side;
            float costLeft = (left - a).magnitude + (b - left).magnitude, costRight = (right - a).magnitude + (b - right).magnitude;
            var way = costLeft <= costRight ? left : right;
            Plan(a, way, obstacles, path, depth + 1);
            path.Add(way);
            Plan(way, b, obstacles, path, depth + 1);
        }

        private static int TownIndex(Vector3 p, IReadOnlyList<RouteTown> towns)
        {
            if (towns == null) return -1;
            for (int i = 0; i < towns.Count; i++)
                if (CombatantRegistry.FlatDistance(p, towns[i].Center) <= towns[i].Radius + 1f) return i;
            return -1;
        }

        // ---- areas -----------------------------------------------------------------------------------------------

        /// <summary>West edge of the zones that allow PvP everywhere: the zone after the first PvP level's.</summary>
        public static float PvpZonesFromX => Zones[Mathf.Min(ZoneOf(ProjectJ.Core.Combat.PvpRules.MinHostileLevel) + 1, Zones.Length - 1)].Center.x
                                             - ZoneSize * 0.5f - ZoneGap * 0.5f;

        /// <summary>
        /// 구역 등급: false = PvP 불가. In the zone of the first PvP level (<see cref="ProjectJ.Core.Combat.PvpRules.MinHostileLevel"/>)
        /// only that spot's circle plus <see cref="PvpSpotMargin"/> allows PvP — empty ground and the way to the next zone don't. The
        /// later zones allow PvP everywhere. Assumes that level is the last spot of its zone (higher spots of the same zone would stay safe).
        /// </summary>
        public static bool InPvpArea(Vector3 p) =>
            p.x >= PvpZonesFromX ||
            EdgeOvershoot(p, ProjectJ.Core.Combat.PvpRules.MinHostileLevel) <= PvpSpotMargin;

        /// <summary>The spot whose centre is closest to <paramref name="p"/>.</summary>
        public static HuntingSpot NearestSpot(Vector3 p)
        {
            var spots = Spots;
            HuntingSpot nearest = spots[0];
            float best = float.MaxValue;
            for (int i = 0; i < spots.Count; i++) // indexed: no enumerator allocation (called on combat paths)
            {
                var s = spots[i];
                float d = CombatantRegistry.FlatSqrDistance(p, s.Position);
                if (d < best)
                {
                    best = d;
                    nearest = s;
                }
            }
            return nearest;
        }

        /// <summary>
        /// 휴식 자리, beyond spawn radius + aggro range: just outside the nearest spot, straight out from its centre — or where you
        /// are, if already farther. (Spots are 215 m+ apart and every town keeps 40 m from every spot, so that ring is clear.)
        /// </summary>
        public static Vector3 RestPointNear(Vector3 p)
        {
            var nearest = NearestSpot(p);
            Vector3 c = nearest.Position;
            var outward = new Vector3(p.x - c.x, 0f, p.z - c.z);
            var dir = outward.sqrMagnitude > 0.01f ? outward.normalized : Vector3.forward;
            float ring = ShapeOf(nearest.Level).RadiusToward(new Vector2(dir.x, dir.z)) + RestMargin;
            if (outward.magnitude >= ring) return p;
            var at = c + dir * ring;
            return new Vector3(at.x, p.y, at.z);
        }

        /// <summary>Which species (0–26) lives at this level: each region's levels split in thirds (10 levels → 4 / 3 / 3).</summary>
        public static int SpeciesIndex(int level)
        {
            int r = RegionOf(level);
            var region = Regions[r];
            int span = region.MaxLevel - region.MinLevel + 1;
            int offset = Mathf.Clamp(level - region.MinLevel, 0, span - 1);
            int slot = SpeciesPerRegion - 1, start = 0;
            for (int i = 0; i < SpeciesPerRegion; i++)
            {
                int size = span / SpeciesPerRegion + (i < span % SpeciesPerRegion ? 1 : 0);
                if (offset < start + size)
                {
                    slot = i;
                    break;
                }
                start += size;
            }
            return r * SpeciesPerRegion + slot;
        }

        /// <summary>First level of species <paramref name="index"/> (its base level).</summary>
        public static int SpeciesBaseLevel(int index)
        {
            for (int lv = MinLevel; lv <= MaxLevel; lv++)
                if (SpeciesIndex(lv) == index) return lv;
            return MaxLevel;
        }

        public static string SpotName(int level) => $"{Regions[RegionOf(level)].Name} Lv.{level}";

        public static string RegionLabel(int region) => $"{Regions[region].Name} (Lv.{Regions[region].MinLevel}~{Regions[region].MaxLevel})";

        public static string ZoneLabel(int zone) => $"{zone + 1}구역 {Zones[zone].Name} (Lv.{Zones[zone].MinLevel}~{Zones[zone].MaxLevel})";

        /// <summary>The spot whose outline (plus a small margin) contains <paramref name="p"/>, if any.</summary>
        public static bool TryFindSpot(Vector3 p, out HuntingSpot spot)
        {
            var spots = Spots;
            for (int i = 0; i < spots.Count; i++)
            {
                var s = spots[i];
                if (CombatantRegistry.FlatDistance(p, s.Position) > RadiusOf(s.Level) + 1.5f) continue; // bounding circle: cheap reject
                if (EdgeOvershoot(p, s.Level) > 1.5f) continue;
                spot = s;
                return true;
            }
            spot = default;
            return false;
        }

        /// <summary>Region of the nearest spot, if <paramref name="p"/> is inside one of the zones (−1 = open ground).</summary>
        public static int RegionAt(Vector3 p) => InsideAnyZone(p) ? NearestSpot(p).Region : -1;

        /// <summary>Where the map names a region: above its first spot.</summary>
        public static Vector3 RegionLabelPoint(int region) =>
            PositionOf(Regions[region].MinLevel) + new Vector3(0f, 0f, RadiusOf(Regions[region].MinLevel) + 40f);

        /// <summary>
        /// Runtime copy of <paramref name="species"/> moved to <paramref name="level"/> (stats and EXP follow
        /// <see cref="MonsterCurve"/>; the loot table is shared, and drops take this item level).
        /// </summary>
        public static CharacterData AtLevel(CharacterData species, int level)
        {
            if (species == null) return null;
            var copy = Object.Instantiate(species);
            copy.name = $"{species.name} Lv{level}";
            int from = Mathf.Max(1, species.Level);
            copy.Stats = MonsterCurve.Scale(species.Stats, from, level);
            copy.ExpReward = MonsterCurve.ScaleExp(species.ExpReward, from, level);
            copy.Level = level;
            return copy;
        }
    }
}
