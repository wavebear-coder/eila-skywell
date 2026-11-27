using System.Collections.Generic;
using ProjectJ.Core.Growth;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>
    /// 구역 (GDD §6): a north–south strip of the continent holding several regions and three towns. Zones sit side by
    /// side west → east; zones 2 and 4 run south → north so the end of one zone is next to the start of the next.
    /// </summary>
    public readonly struct WorldZone
    {
        public readonly string Name;
        public readonly int MinLevel, MaxLevel;
        /// <summary>Centre line (x) of the zone; spot columns are at X −60 … +60, the travel lane at X + 15.</summary>
        public readonly float X;
        /// <summary>Levels go up northwards (zones 2 and 4).</summary>
        public readonly bool SouthToNorth;

        public WorldZone(string name, int minLevel, int maxLevel, float x, bool southToNorth)
        {
            Name = name;
            MinLevel = minLevel;
            MaxLevel = maxLevel;
            X = x;
            SouthToNorth = southToNorth;
        }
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

    /// <summary>A town of the world layout (safe zone + four NPCs), placed in a band between regions.</summary>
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
    /// GDD §6 사냥터: Lv.1–90, one spot per level, on one continent of four zones (1~30 / 31~50 / 51~70 / 71~90).
    /// Inside a zone, regions are rows of five spots laid out like a snake, separated by 60 m town bands (three towns per
    /// zone, west of the zone lane). Walking uses lanes: each zone's north–south lane, the lane beside every spot row,
    /// and a highway along the north and south edge that joins the zones. Every region has three species (one per third
    /// of its levels); a spot spawns its species scaled to the spot level.
    /// </summary>
    public static class HuntingGrounds
    {
        public const float SpotRadius = 9f;
        public const float SpotSpacing = 30f;
        public const int Columns = 5;
        /// <summary>First spot column relative to the zone centre line.</summary>
        public const float FirstColumnX = -60f;
        public const int SpeciesPerRegion = 3;
        /// <summary>Height of the band that holds a town (north–south).</summary>
        public const float TownBand = 60f;
        public const float TownRadius = 12f;
        /// <summary>Towns sit this far west of the zone centre line (the lane is east of them).</summary>
        public const float TownOffsetX = -45f;
        public const float ZoneSpacing = 180f;
        /// <summary>Lane between spot columns 3 and 4, relative to the zone centre line.</summary>
        public const float LaneOffsetX = FirstColumnX + SpotSpacing * 2.5f;
        /// <summary>Top edge of the north–south zones (z).</summary>
        public const float TopZ = 60f;

        public static readonly WorldZone[] Zones =
        {
            new WorldZone("해오름 평원", 1, 30, 0f, false),
            new WorldZone("안개 저지대", 31, 50, ZoneSpacing, true),
            new WorldZone("서리불 고원", 51, 70, ZoneSpacing * 2f, false),
            new WorldZone("균열 변경", 71, 90, ZoneSpacing * 3f, true),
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

        private static List<HuntingSpot> _spots;
        private static float[][] _rowZ;
        private static List<TownSite> _towns;
        private static float _bottomZ;

        /// <summary>Bottom edge of the layout (the south–north zones start here).</summary>
        public static float BottomZ
        {
            get
            {
                EnsureLayout();
                return _bottomZ;
            }
        }

        /// <summary>The highway joining the zones along the north edge.</summary>
        public static float NorthHighwayZ => TopZ + 15f;

        /// <summary>The highway joining the zones along the south edge.</summary>
        public static float SouthHighwayZ => BottomZ - 15f;

        /// <summary>Walkable ground (x, z, width, depth) with a margin around zones and highways.</summary>
        public static Rect WorldRect
        {
            get
            {
                float west = Zones[0].X + FirstColumnX - SpotRadius - 21f;
                float east = Zones[Zones.Length - 1].X - FirstColumnX + SpotRadius + 21f;
                float south = SouthHighwayZ - 20f, north = NorthHighwayZ + 20f;
                return new Rect(west, south, east - west, north - south);
            }
        }

        /// <summary>The twelve towns in zone order (index 0 = 해오름 마을, the starting town).</summary>
        public static IReadOnlyList<TownSite> Towns
        {
            get
            {
                EnsureLayout();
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

        private static void EnsureLayout()
        {
            if (_rowZ != null) return;
            float[] length = new float[Zones.Length];
            float longest = 0f;
            for (int z = 0; z < Zones.Length; z++)
            {
                foreach (int band in ZoneBands[z]) length[z] += band < 0 ? TownBand : RowCount(band) * SpotSpacing;
                longest = Mathf.Max(longest, length[z]);
            }
            float bottom = TopZ - longest;
            var rows = new float[Regions.Length][];
            var towns = new List<TownSite>();
            for (int z = 0; z < Zones.Length; z++)
            {
                var zone = Zones[z];
                float start = zone.SouthToNorth ? bottom : TopZ;
                float dir = zone.SouthToNorth ? 1f : -1f; // z change per metre of progress
                float s = 0f;
                foreach (int band in ZoneBands[z])
                {
                    if (band < 0)
                    {
                        towns.Add(new TownSite(TownNames[towns.Count], z,
                            new Vector3(zone.X + TownOffsetX, 0f, start + dir * (s + TownBand * 0.5f))));
                        s += TownBand;
                        continue;
                    }
                    int count = RowCount(band);
                    rows[band] = new float[count];
                    for (int r = 0; r < count; r++) rows[band][r] = start + dir * (s + SpotSpacing * 0.5f + SpotSpacing * r);
                    s += count * SpotSpacing;
                }
            }
            _bottomZ = bottom;
            _towns = towns;
            _rowZ = rows;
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

        private static int RowCount(int region) => (Regions[region].MaxLevel - Regions[region].MinLevel) / Columns + 1;

        /// <summary>Region index for a level (clamped to the first / last region).</summary>
        public static int RegionOf(int level)
        {
            for (int r = 0; r < Regions.Length; r++)
                if (level <= Regions[r].MaxLevel) return r;
            return Regions.Length - 1;
        }

        public static int ZoneOf(int level) => Regions[RegionOf(level)].Zone;

        /// <summary>The zone whose strip is nearest to <paramref name="p"/> (by x).</summary>
        public static int ZoneAt(Vector3 p)
        {
            int best = 0;
            for (int z = 1; z < Zones.Length; z++)
                if (Mathf.Abs(p.x - Zones[z].X) < Mathf.Abs(p.x - Zones[best].X)) best = z;
            return best;
        }

        public static float LaneXOf(int zone) => Zones[zone].X + LaneOffsetX;

        /// <summary>North–south lane of the first zone (kept for callers that only know one lane).</summary>
        public static float LaneX => LaneXOf(0);

        public static Vector3 PositionOf(int level)
        {
            EnsureLayout();
            level = Mathf.Clamp(level, MinLevel, MaxLevel);
            int r = RegionOf(level);
            int offset = level - Regions[r].MinLevel;
            int row = offset / Columns, col = offset % Columns;
            float zx = Zones[Regions[r].Zone].X;
            float x = row % 2 == 0 ? zx + FirstColumnX + SpotSpacing * col : zx - FirstColumnX - SpotSpacing * col;
            return new Vector3(x, 0f, _rowZ[r][Mathf.Min(row, _rowZ[r].Length - 1)]);
        }

        /// <summary>East–west lane just north of a spot row (half-way to the next row).</summary>
        public static float LaneZNorthOf(int level) => PositionOf(level).z + SpotSpacing * 0.5f;

        /// <summary>The gate a town (or any safe circle) is left by: the side facing its zone lane.</summary>
        public static Vector3 GateOf(Vector3 center, float radius) =>
            new Vector3(center.x, 0f, center.z) + GateDirection(center) * (radius + 1.5f);

        /// <summary>Direction from a town's centre to its gate (towards the zone lane; south when on the lane).</summary>
        public static Vector3 GateDirection(Vector3 center)
        {
            float lane = LaneXOf(ZoneAt(center));
            return lane > center.x + 0.5f ? Vector3.right : lane < center.x - 0.5f ? Vector3.left : Vector3.back;
        }

        /// <summary>True if <paramref name="p"/> is within <paramref name="margin"/> of a travel lane (props stay off them).</summary>
        public static bool OnLane(Vector3 p, float margin)
        {
            EnsureLayout();
            if (Mathf.Abs(p.z - NorthHighwayZ) < margin || Mathf.Abs(p.z - SouthHighwayZ) < margin) return true;
            int zone = ZoneAt(p);
            if (Mathf.Abs(p.x - LaneXOf(zone)) < margin && p.z < NorthHighwayZ + margin && p.z > SouthHighwayZ - margin) return true;
            foreach (var town in _towns)
                if (town.Zone == zone && Mathf.Abs(p.z - town.Position.z) < margin && p.x > town.Position.x && p.x < LaneXOf(zone) + margin)
                    return true;
            for (int r = 0; r < Regions.Length; r++)
            {
                if (Regions[r].Zone != zone) continue;
                foreach (float z in _rowZ[r])
                    if (Mathf.Abs(p.z - (z + SpotSpacing * 0.5f)) < margin) return true;
            }
            return false;
        }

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

        /// <summary>
        /// Walking route between two points that never crosses another spot: leave the current spot northwards to its
        /// lane (or the town by its gate), take the zone lane — and a highway when the target is in another zone — then
        /// the target's row lane, then step into the target.
        /// </summary>
        public static List<Vector3> Route(Vector3 from, Vector3 to, IReadOnlyList<RouteTown> towns = null)
        {
            EnsureLayout();
            var route = new List<Vector3>();
            void Add(float x, float z)
            {
                var p = new Vector3(x, 0f, z);
                Vector3 last = route.Count == 0 ? from : route[route.Count - 1];
                if (CombatantRegistry.FlatDistance(last, p) > 0.5f) route.Add(p);
            }
            int fromTown = TownIndex(from, towns), toTown = TownIndex(to, towns);
            if (fromTown >= 0 && fromTown == toTown)
            {
                route.Add(new Vector3(to.x, 0f, to.z)); // inside one town (e.g. walking to an NPC): straight there
                return route;
            }

            float exitZ, entryZ;
            int exitZone, entryZone;
            if (fromTown >= 0)
            {
                var t = towns[fromTown];
                var gate = GateOf(t.Center, t.Radius);
                Add(gate.x, gate.z);
                exitZ = gate.z;
                exitZone = ZoneAt(t.Center);
            }
            else if (TryFindSpot(from, out var a))
            {
                exitZ = LaneZNorthOf(a.Level);
                exitZone = Regions[a.Region].Zone;
                Add(from.x, exitZ);
            }
            else
            {
                exitZone = ZoneAt(from);
                exitZ = FreeZ(from, exitZone);
                Add(from.x, exitZ);
            }

            Vector3? entryGate = null;
            if (toTown >= 0)
            {
                var t = towns[toTown];
                entryGate = GateOf(t.Center, t.Radius);
                entryZ = entryGate.Value.z;
                entryZone = ZoneAt(t.Center);
            }
            else if (TryFindSpot(to, out var b))
            {
                entryZ = LaneZNorthOf(b.Level);
                entryZone = Regions[b.Region].Zone;
            }
            else
            {
                entryZone = ZoneAt(to);
                entryZ = FreeZ(to, entryZone);
            }

            float laneA = LaneXOf(exitZone), laneB = LaneXOf(entryZone);
            Add(laneA, exitZ);
            if (exitZone != entryZone)
            {
                float north = Mathf.Abs(NorthHighwayZ - exitZ) + Mathf.Abs(NorthHighwayZ - entryZ);
                float south = Mathf.Abs(SouthHighwayZ - exitZ) + Mathf.Abs(SouthHighwayZ - entryZ);
                float highway = north <= south ? NorthHighwayZ : SouthHighwayZ;
                Add(laneA, highway);
                Add(laneB, highway);
            }
            Add(laneB, entryZ);
            if (entryGate.HasValue) Add(entryGate.Value.x, entryGate.Value.z);
            else Add(to.x, entryZ);
            Add(to.x, to.z);
            return route;
        }

        private static int TownIndex(Vector3 p, IReadOnlyList<RouteTown> towns)
        {
            if (towns == null) return -1;
            for (int i = 0; i < towns.Count; i++)
                if (CombatantRegistry.FlatDistance(p, towns[i].Center) <= towns[i].Radius + 1f) return i;
            return -1;
        }

        /// <summary>
        /// A z at <paramref name="p"/>'s x that is clear of spot rows: its own z, or — when it stands in a row band — the
        /// nearer lane beside that row.
        /// </summary>
        private static float FreeZ(Vector3 p, int zone)
        {
            for (int r = 0; r < Regions.Length; r++)
            {
                if (Regions[r].Zone != zone) continue;
                foreach (float z in _rowZ[r])
                    if (Mathf.Abs(p.z - z) < SpotRadius + 1.5f)
                        return p.z >= z ? z + SpotSpacing * 0.5f : z - SpotSpacing * 0.5f;
            }
            return p.z;
        }

        /// <summary>PvP reaches this far beyond the circle of the first PvP spot.</summary>
        public const float PvpSpotMargin = 4f;

        /// <summary>West edge of the zones that allow PvP everywhere: the spot strip of the zone after the first PvP level's.</summary>
        public static float PvpZonesFromX =>
            Zones[ZoneOf(ProjectJ.Core.Combat.PvpRules.MinHostileLevel) + 1].X + FirstColumnX - SpotRadius;

        /// <summary>
        /// 구역 등급: false = PvP 불가. In the zone of the first PvP level (<see cref="ProjectJ.Core.Combat.PvpRules.MinHostileLevel"/>)
        /// only that spot's circle plus <see cref="PvpSpotMargin"/> allows PvP — empty ground, roads and the lanes don't, and
        /// neither does the gap up to the next zone. The later zones allow PvP everywhere. Assumes that level is the last
        /// spot of its zone (higher spots of the same zone would stay safe).
        /// </summary>
        public static bool InPvpArea(Vector3 p) =>
            p.x >= PvpZonesFromX ||
            CombatantRegistry.FlatDistance(p, PositionOf(ProjectJ.Core.Combat.PvpRules.MinHostileLevel)) <= SpotRadius + PvpSpotMargin;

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
        /// 휴식 자리: the corner between four spots nearest to <paramref name="p"/> (half a spacing off the nearest spot centre
        /// on both axes, ≈ 21 m from every spot centre) — beyond spawn radius + aggro range and the monsters' leash.
        /// </summary>
        public static Vector3 RestPointNear(Vector3 p)
        {
            var nearest = NearestSpot(p);
            float h = SpotSpacing * 0.5f;
            Vector3 c = nearest.Position, result = c;
            float best = float.MaxValue;
            foreach (var (dx, dz) in new[] { (h, h), (-h, h), (h, -h), (-h, -h) })
            {
                var corner = new Vector3(c.x + dx, p.y, c.z + dz);
                float d = CombatantRegistry.FlatSqrDistance(p, corner);
                if (d < best)
                {
                    best = d;
                    result = corner;
                }
            }
            return result;
        }

        /// <summary>North / south edge (z) of a region including its spots.</summary>
        public static void RegionBounds(int region, out float northZ, out float southZ)
        {
            EnsureLayout();
            float max = float.MinValue, min = float.MaxValue;
            foreach (float z in _rowZ[region])
            {
                max = Mathf.Max(max, z);
                min = Mathf.Min(min, z);
            }
            northZ = max + SpotRadius + 3f;
            southZ = min - SpotRadius - 3f;
        }

        /// <summary>West / east edge (x) of a region's zone strip.</summary>
        public static void RegionSides(int region, out float westX, out float eastX)
        {
            float zx = Zones[Regions[region].Zone].X;
            westX = zx + FirstColumnX - SpotRadius - 3f;
            eastX = zx - FirstColumnX + SpotRadius + 3f;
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

        /// <summary>The spot whose circle (plus a small margin) contains <paramref name="p"/>, if any.</summary>
        public static bool TryFindSpot(Vector3 p, out HuntingSpot spot)
        {
            foreach (var s in Spots)
            {
                if (CombatantRegistry.FlatDistance(p, s.Position) > SpotRadius + 1.5f) continue;
                spot = s;
                return true;
            }
            spot = default;
            return false;
        }

        /// <summary>Region whose band (in its zone strip) contains <paramref name="p"/> (−1 = none).</summary>
        public static int RegionAt(Vector3 p)
        {
            for (int r = 0; r < Regions.Length; r++)
            {
                RegionBounds(r, out float north, out float south);
                RegionSides(r, out float west, out float east);
                if (p.z <= north && p.z >= south && p.x >= west && p.x <= east) return r;
            }
            return -1;
        }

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
