using System.Collections.Generic;
using ProjectJ.Core.Growth;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>
    /// 구역 (GDD §6): a part of the continent holding several regions and three towns. Zones sit side by side west → east;
    /// zones 2 and 4 run south → north so the end of one zone is next to the start of the next.
    /// </summary>
    public readonly struct WorldZone
    {
        public readonly string Name;
        public readonly int MinLevel, MaxLevel;
        /// <summary>Centre line (x) of the zone. Zones 2~4: spot columns at X −60 … +60, the travel lane at X + 15.</summary>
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

    /// <summary>A town of the world layout (safe zone + four NPCs), placed between spot rows.</summary>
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
    /// Zone 1 is a 1500 × 1500 m square: 6 × 5 wide spots of monster packs, with lanes between all columns and beside all
    /// rows. It grew west and south, so zones 2~4 (and the instances) keep their coordinates. Inside zones 2~4, regions are
    /// rows of five spots laid out like a snake, separated by 60 m town bands (three towns per zone, west of the zone
    /// lane). A highway along the north and south edge joins the zones. Every region has three species (one per third of
    /// its levels); a spot spawns its species scaled to the spot level.
    /// </summary>
    public static class HuntingGrounds
    {
        /// <summary>Spot radius of zones 2~4 (zone 1: <see cref="Zone1SpotRadius"/>; use <see cref="RadiusOf"/>).</summary>
        public const float SpotRadius = 9f;
        /// <summary>Spot spacing of zones 2~4.</summary>
        public const float SpotSpacing = 30f;
        /// <summary>Spot columns of zones 2~4.</summary>
        public const int Columns = 5;
        /// <summary>First spot column relative to the zone centre line (zones 2~4).</summary>
        public const float FirstColumnX = -60f;
        public const int SpeciesPerRegion = 3;
        /// <summary>Height of the band that holds a town (north–south, zones 2~4).</summary>
        public const float TownBand = 60f;
        public const float TownRadius = 12f;
        /// <summary>Towns of zones 2~4 sit this far west of the zone centre line (the lane is east of them).</summary>
        public const float TownOffsetX = -45f;
        public const float ZoneSpacing = 180f;
        /// <summary>Lane between spot columns 3 and 4, relative to the zone centre line (zones 2~4).</summary>
        public const float LaneOffsetX = FirstColumnX + SpotSpacing * 2.5f;
        /// <summary>Top edge of the spot area (z).</summary>
        public const float TopZ = 60f;

        public const float Zone1SpotRadius = 30f;
        public const float Zone1Size = 1500f;
        public const int Zone1Columns = 6, Zone1Rows = 5;
        public const float Zone1ColumnSpacing = Zone1Size / Zone1Columns, Zone1RowSpacing = Zone1Size / Zone1Rows;
        /// <summary>East and north edges of zone 1 (unchanged by its growth).</summary>
        public const float Zone1East = 90f, Zone1North = TopZ + 35f;
        public const float Zone1West = Zone1East - Zone1Size, Zone1South = Zone1North - Zone1Size;
        /// <summary>East–west lane this far north of a zone-1 spot row.</summary>
        public const float Zone1RowLane = 60f;
        /// <summary>The lane zone 1 shares with the highways (east of its last column).</summary>
        public const float Zone1EastLaneX = Zone1East - 30f;
        /// <summary>Distance from the centre pack to the five packs around it.</summary>
        public const float PackSpacing = 18f;
        /// <summary>Zone-1 휴식 자리 is this far outside the spot circle.</summary>
        public const float Zone1RestMargin = 6f;

        public static readonly WorldZone[] Zones =
        {
            new WorldZone("해오름 평원", 1, 30, Zone1West + Zone1Size * 0.5f, false),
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

        /// <summary>North–south lanes of zone 1, west to east.</summary>
        public static readonly float[] Zone1Lanes =
        {
            Zone1West + Zone1ColumnSpacing, Zone1West + Zone1ColumnSpacing * 2f, Zone1West + Zone1ColumnSpacing * 3f,
            Zone1West + Zone1ColumnSpacing * 4f, Zone1West + Zone1ColumnSpacing * 5f, Zone1EastLaneX,
        };

        /// <summary>해오름 · 이끼골 · 가시울: each just west of a lane, between two spot rows.</summary>
        private static readonly Vector3[] Zone1Towns =
        {
            new Vector3(-45f, 0f, TopZ - 30f), new Vector3(-955f, 0f, -505f), new Vector3(-455f, 0f, -805f),
        };

        public static int MinLevel => Regions[0].MinLevel;
        public static int MaxLevel => Regions[Regions.Length - 1].MaxLevel;
        public static int SpeciesCount => Regions.Length * SpeciesPerRegion;

        private static List<HuntingSpot> _spots;
        private static float[][] _rowZ;
        private static List<TownSite> _towns;
        private static Vector3[] _zone1Packs;
        private static readonly Vector3[] SinglePack = { Vector3.zero };

        /// <summary>Bottom edge of zones 2~4 (the south–north zones start here).</summary>
        public static float BottomZ => TopZ - 390f;

        /// <summary>The highway joining the zones along the north edge.</summary>
        public static float NorthHighwayZ => TopZ + 15f;

        /// <summary>The highway joining the zones along the south edge (it reaches zone 1 at its east lane).</summary>
        public static float SouthHighwayZ => BottomZ - 15f;

        /// <summary>Ground of zone 1.</summary>
        public static Rect Zone1Rect => Rect.MinMaxRect(Zone1West, Zone1South, Zone1East, Zone1North);

        /// <summary>Ground of zones 2~4.</summary>
        public static Rect EastLand => Rect.MinMaxRect(Zone1East, SouthHighwayZ - 20f,
            Zones[Zones.Length - 1].X - FirstColumnX + SpotRadius + 21f, NorthHighwayZ + 20f);

        /// <summary>Bounding box (x, z, width, depth) of the field ground.</summary>
        public static Rect WorldRect => Rect.MinMaxRect(Zone1West, Zone1South, EastLand.xMax, Zone1North);

        /// <summary>True if <paramref name="p"/> is on the field ground, at least <paramref name="margin"/> from the world's walls.</summary>
        public static bool OnLand(Vector3 p, float margin)
        {
            var east = EastLand;
            if (p.z > Zone1North - margin) return false;
            if (p.x < Zone1East) return p.x >= Zone1West + margin && p.z >= Zone1South + margin;
            return p.x <= east.xMax - margin && p.z >= east.yMin + margin;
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
            var rows = new float[Regions.Length][];
            var towns = new List<TownSite>();
            foreach (var position in Zone1Towns) towns.Add(new TownSite(TownNames[towns.Count], 0, position));
            for (int z = 1; z < Zones.Length; z++)
            {
                var zone = Zones[z];
                float start = zone.SouthToNorth ? BottomZ : TopZ;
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

        /// <summary>Zone 1 west of its east edge; otherwise the zone strip nearest to <paramref name="p"/> (by x).</summary>
        public static int ZoneAt(Vector3 p)
        {
            if (p.x < Zone1East) return 0;
            int best = 1;
            for (int z = 2; z < Zones.Length; z++)
                if (Mathf.Abs(p.x - Zones[z].X) < Mathf.Abs(p.x - Zones[best].X)) best = z;
            return best;
        }

        /// <summary>The zone's north–south lane that joins the highways.</summary>
        public static float LaneXOf(int zone) => zone == 0 ? Zone1EastLaneX : Zones[zone].X + LaneOffsetX;

        /// <summary>The lane a town at <paramref name="center"/> opens onto (zone 1: the first one east of it).</summary>
        public static float TownLaneX(Vector3 center)
        {
            int zone = ZoneAt(center);
            if (zone != 0) return LaneXOf(zone);
            foreach (float x in Zone1Lanes)
                if (x > center.x + 0.5f) return x;
            return Zone1EastLaneX;
        }

        /// <summary>North–south lane of the first zone (kept for callers that only know one lane).</summary>
        public static float LaneX => LaneXOf(0);

        public static float Zone1ColumnX(int column) => Zone1West + Zone1ColumnSpacing * (column + 0.5f);

        public static float Zone1RowZ(int row) => Zone1North - Zone1RowSpacing * (row + 0.5f);

        /// <summary>
        /// Zone-1 cell of a level: Lv.1~6 run west along the north row, then the columns snake up and down going east, so
        /// each level is next to the one before and Lv.30 ends beside zone 2's start.
        /// </summary>
        private static void Zone1Cell(int level, out int column, out int row)
        {
            if (level <= Zone1Columns)
            {
                column = Zone1Columns - level;
                row = 0;
                return;
            }
            int k = level - Zone1Columns - 1, perColumn = Zone1Rows - 1;
            column = k / perColumn;
            row = column % 2 == 0 ? 1 + k % perColumn : Zone1Rows - 1 - k % perColumn;
        }

        /// <summary>The zone-1 level whose 250 × 300 m cell holds <paramref name="p"/> (clamped to the zone).</summary>
        private static int Zone1LevelAt(Vector3 p)
        {
            int column = Mathf.Clamp(Mathf.FloorToInt((p.x - Zone1West) / Zone1ColumnSpacing), 0, Zone1Columns - 1);
            int row = Mathf.Clamp(Mathf.FloorToInt((Zone1North - p.z) / Zone1RowSpacing), 0, Zone1Rows - 1);
            if (row == 0) return Zone1Columns - column;
            int perColumn = Zone1Rows - 1;
            return Zone1Columns + 1 + column * perColumn + (column % 2 == 0 ? row - 1 : Zone1Rows - 1 - row);
        }

        public static Vector3 PositionOf(int level)
        {
            EnsureLayout();
            level = Mathf.Clamp(level, MinLevel, MaxLevel);
            int r = RegionOf(level);
            if (Regions[r].Zone == 0)
            {
                Zone1Cell(level, out int column, out int cellRow);
                return new Vector3(Zone1ColumnX(column), 0f, Zone1RowZ(cellRow));
            }
            int offset = level - Regions[r].MinLevel;
            int row = offset / Columns, col = offset % Columns;
            float zx = Zones[Regions[r].Zone].X;
            float x = row % 2 == 0 ? zx + FirstColumnX + SpotSpacing * col : zx - FirstColumnX - SpotSpacing * col;
            return new Vector3(x, 0f, _rowZ[r][Mathf.Min(row, _rowZ[r].Length - 1)]);
        }

        public static float RadiusOf(int level) => ZoneOf(level) == 0 ? Zone1SpotRadius : SpotRadius;

        /// <summary>A hunt that kills farther than this from the spot centre has wandered off the spot.</summary>
        public static float OffSpotDistance(int level) => ZoneOf(level) == 0 ? Zone1SpotRadius : SpotSpacing * 0.5f;

        /// <summary>Monster pack centres relative to the spot centre (zone 1: one in the middle and five around it).</summary>
        public static Vector3[] PackOffsets(int level)
        {
            if (ZoneOf(level) != 0) return SinglePack;
            if (_zone1Packs != null) return _zone1Packs;
            var packs = new Vector3[6];
            for (int i = 1; i < packs.Length; i++)
            {
                float a = (90f + 72f * (i - 1)) * Mathf.Deg2Rad;
                packs[i] = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * PackSpacing;
            }
            return _zone1Packs = packs;
        }

        /// <summary>East–west lane just north of a spot row.</summary>
        public static float LaneZNorthOf(int level) => PositionOf(level).z + (ZoneOf(level) == 0 ? Zone1RowLane : SpotSpacing * 0.5f);

        /// <summary>The gate a town (or any safe circle) is left by: the side facing its lane.</summary>
        public static Vector3 GateOf(Vector3 center, float radius) =>
            new Vector3(center.x, 0f, center.z) + GateDirection(center) * (radius + 1.5f);

        /// <summary>Direction from a town's centre to its gate (towards its lane; south when on the lane).</summary>
        public static Vector3 GateDirection(Vector3 center)
        {
            float lane = TownLaneX(center);
            return lane > center.x + 0.5f ? Vector3.right : lane < center.x - 0.5f ? Vector3.left : Vector3.back;
        }

        /// <summary>True if <paramref name="p"/> is within <paramref name="margin"/> of a travel lane (props stay off them).</summary>
        public static bool OnLane(Vector3 p, float margin)
        {
            EnsureLayout();
            if (Mathf.Abs(p.z - NorthHighwayZ) < margin) return true;
            if (Mathf.Abs(p.z - SouthHighwayZ) < margin && p.x > Zone1EastLaneX - margin) return true;
            int zone = ZoneAt(p);
            foreach (var town in _towns)
                if (town.Zone == zone && Mathf.Abs(p.z - town.Position.z) < margin && p.x > town.Position.x &&
                    p.x < TownLaneX(town.Position) + margin)
                    return true;
            if (zone == 0)
            {
                float bottom = Zone1RowZ(Zone1Rows - 1) + Zone1RowLane;
                if (p.z < NorthHighwayZ + margin && p.z > bottom - margin)
                    foreach (float x in Zone1Lanes)
                        if (Mathf.Abs(p.x - x) < margin) return true;
                for (int row = 0; row < Zone1Rows; row++)
                    if (Mathf.Abs(p.z - (Zone1RowZ(row) + Zone1RowLane)) < margin) return true;
                return false;
            }
            if (Mathf.Abs(p.x - LaneXOf(zone)) < margin && p.z < NorthHighwayZ + margin && p.z > SouthHighwayZ - margin) return true;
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
        /// lane (or the town by its gate), take a north–south lane — and a highway when the target is in another zone —
        /// then the target's row lane, then step into the target.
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

            float laneA = fromTown >= 0 ? TownLaneX(towns[fromTown].Center) : LaneXOf(exitZone);
            float laneB = toTown >= 0 ? TownLaneX(towns[toTown].Center) : LaneXOf(entryZone);
            if (exitZone == 0 && entryZone == 0)
            {
                // Zone 1: any lane will do for spots, but a town is only entered and left along its own lane.
                if (fromTown < 0 && toTown < 0) laneA = laneB = BestZone1Lane(from.x, to.x);
                else if (fromTown < 0) laneA = laneB;
                else if (toTown < 0) laneB = laneA;
                Add(laneA, exitZ);
                if (Mathf.Abs(laneA - laneB) > 0.5f)
                {
                    float across = NearestZone1RowLane(entryZ);
                    Add(laneA, across);
                    Add(laneB, across);
                }
                Add(laneB, entryZ);
            }
            else
            {
                Add(laneA, exitZ);
                // A zone-1 town off the east lane is joined to it along the nearest row lane.
                if (exitZone == 0 && exitZone != entryZone && laneA < Zone1EastLaneX - 0.5f)
                {
                    exitZ = NearestZone1RowLane(exitZ);
                    Add(laneA, exitZ);
                    laneA = Zone1EastLaneX;
                    Add(laneA, exitZ);
                }
                bool detour = entryZone == 0 && exitZone != entryZone && laneB < Zone1EastLaneX - 0.5f;
                float joinLane = detour ? Zone1EastLaneX : laneB;
                float joinZ = detour ? NearestZone1RowLane(entryZ) : entryZ;
                if (exitZone != entryZone)
                {
                    float north = Mathf.Abs(NorthHighwayZ - exitZ) + Mathf.Abs(NorthHighwayZ - joinZ);
                    float south = Mathf.Abs(SouthHighwayZ - exitZ) + Mathf.Abs(SouthHighwayZ - joinZ);
                    float highway = north <= south ? NorthHighwayZ : SouthHighwayZ;
                    Add(laneA, highway);
                    Add(joinLane, highway);
                }
                Add(joinLane, joinZ);
                if (detour)
                {
                    Add(laneB, joinZ);
                    Add(laneB, entryZ);
                }
            }
            if (entryGate.HasValue) Add(entryGate.Value.x, entryGate.Value.z);
            else Add(to.x, entryZ);
            Add(to.x, to.z);
            return route;
        }

        private static float BestZone1Lane(float fromX, float toX)
        {
            float best = Zone1EastLaneX, bestLength = float.MaxValue;
            foreach (float x in Zone1Lanes)
            {
                // Total east–west walk; among equals the lane nearer the target.
                float length = Mathf.Abs(fromX - x) + Mathf.Abs(x - toX) * 1.001f;
                if (length >= bestLength) continue;
                bestLength = length;
                best = x;
            }
            return best;
        }

        private static float NearestZone1RowLane(float z)
        {
            float best = Zone1RowZ(0) + Zone1RowLane;
            for (int row = 1; row < Zone1Rows; row++)
            {
                float lane = Zone1RowZ(row) + Zone1RowLane;
                if (Mathf.Abs(lane - z) < Mathf.Abs(best - z)) best = lane;
            }
            return best;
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
            if (zone == 0)
            {
                // Level with a town: step past its edge first, so the walk across never runs through it.
                foreach (var town in _towns)
                    if (town.Zone == 0 && Mathf.Abs(p.z - town.Position.z) < TownRadius + 1.5f)
                        return town.Position.z + (p.z >= town.Position.z ? TownRadius + 3f : -TownRadius - 3f);
                // Only the north side of a zone-1 row has a lane.
                for (int row = 0; row < Zone1Rows; row++)
                {
                    float z = Zone1RowZ(row);
                    if (Mathf.Abs(p.z - z) < Zone1SpotRadius + 1.5f) return z + Zone1RowLane;
                }
                return p.z;
            }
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
            CombatantRegistry.FlatDistance(p, PositionOf(ProjectJ.Core.Combat.PvpRules.MinHostileLevel)) <=
            RadiusOf(ProjectJ.Core.Combat.PvpRules.MinHostileLevel) + PvpSpotMargin;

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
        /// 휴식 자리, beyond spawn radius + aggro range. Zones 2~4: the corner between four spots nearest to
        /// <paramref name="p"/> (≈ 21 m from every spot centre). Zone 1 (spots 250 m apart): just outside the nearest spot,
        /// straight out from its centre — or where you are, if already farther.
        /// </summary>
        public static Vector3 RestPointNear(Vector3 p)
        {
            var nearest = NearestSpot(p);
            Vector3 c = nearest.Position, result = c;
            if (ZoneOf(nearest.Level) == 0)
            {
                var outward = new Vector3(p.x - c.x, 0f, p.z - c.z);
                float ring = Zone1SpotRadius + Zone1RestMargin;
                if (outward.magnitude >= ring) return p;
                var at = c + (outward.sqrMagnitude > 0.01f ? outward.normalized : Vector3.forward) * ring;
                return new Vector3(at.x, p.y, at.z);
            }
            float h = SpotSpacing * 0.5f;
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
            float max = float.MinValue, min = float.MaxValue;
            for (int level = Regions[region].MinLevel; level <= Regions[region].MaxLevel; level++)
            {
                float z = PositionOf(level).z;
                max = Mathf.Max(max, z);
                min = Mathf.Min(min, z);
            }
            float pad = RadiusOf(Regions[region].MinLevel) + 3f;
            northZ = max + pad;
            southZ = min - pad;
        }

        /// <summary>West / east edge (x) of a region's zone strip (zone 1: the whole square).</summary>
        public static void RegionSides(int region, out float westX, out float eastX)
        {
            if (Regions[region].Zone == 0)
            {
                westX = Zone1West;
                eastX = Zone1East;
                return;
            }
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
                if (CombatantRegistry.FlatDistance(p, s.Position) > RadiusOf(s.Level) + 1.5f) continue;
                spot = s;
                return true;
            }
            spot = default;
            return false;
        }

        /// <summary>Region whose band (zone 1: whose spot cell) contains <paramref name="p"/> (−1 = none).</summary>
        public static int RegionAt(Vector3 p)
        {
            if (p.x < Zone1East) return Zone1Rect.Contains(new Vector2(p.x, p.z)) ? RegionOf(Zone1LevelAt(p)) : -1;
            for (int r = 0; r < Regions.Length; r++)
            {
                if (Regions[r].Zone == 0) continue;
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
