using System.Collections.Generic;
using ProjectJ.Core.Growth;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>A region made of consecutive level spots (이끼 들판 Lv.1~9 …).</summary>
    public readonly struct HuntingRegion
    {
        public readonly string Name;
        public readonly int MinLevel, MaxLevel;
        public readonly Color Color;
        public readonly int TeleportPrice;

        public HuntingRegion(string name, int minLevel, int maxLevel, Color color, int teleportPrice)
        {
            Name = name;
            MinLevel = minLevel;
            MaxLevel = maxLevel;
            Color = color;
            TeleportPrice = teleportPrice;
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

    /// <summary>
    /// GDD §6 사냥터: Lv.1–29, one spot per level, grouped into three regions south of the town. Each region is two
    /// rows of up to five spots laid out like a snake (row 1 west → east, row 2 east → west) so levelling walks forward.
    /// Every region has three species (one per third of its levels); a spot spawns its species scaled to the spot level.
    /// </summary>
    public static class HuntingGrounds
    {
        public const float SpotRadius = 7f;
        public const float SpotSpacing = 18f;
        public const int Columns = 5;
        public const float FirstColumnX = -36f;
        public const int SpeciesPerRegion = 3;

        public static readonly HuntingRegion[] Regions =
        {
            new HuntingRegion("이끼 들판", 1, 9, new Color(0.45f, 0.85f, 0.4f), 20),
            new HuntingRegion("가시 덤불", 10, 19, new Color(0.95f, 0.6f, 0.3f), 60),
            new HuntingRegion("수정 협곡", 20, 29, new Color(0.6f, 0.55f, 1f), 150),
        };

        /// <summary>Row centres (z) of each region, north to south.</summary>
        private static readonly float[][] RowZ = { new[] { 26f, 8f }, new[] { -16f, -34f }, new[] { -60f, -80f } };

        public static int MinLevel => Regions[0].MinLevel;
        public static int MaxLevel => Regions[Regions.Length - 1].MaxLevel;
        public static int SpeciesCount => Regions.Length * SpeciesPerRegion;

        private static List<HuntingSpot> _spots;

        public static IReadOnlyList<HuntingSpot> Spots
        {
            get
            {
                if (_spots != null) return _spots;
                _spots = new List<HuntingSpot>();
                for (int level = MinLevel; level <= MaxLevel; level++) _spots.Add(new HuntingSpot(level, RegionOf(level), PositionOf(level)));
                return _spots;
            }
        }

        /// <summary>Region index for a level (clamped to the first / last region).</summary>
        public static int RegionOf(int level)
        {
            for (int r = 0; r < Regions.Length; r++)
                if (level <= Regions[r].MaxLevel) return r;
            return Regions.Length - 1;
        }

        public static Vector3 PositionOf(int level)
        {
            level = Mathf.Clamp(level, MinLevel, MaxLevel);
            int r = RegionOf(level);
            int offset = level - Regions[r].MinLevel;
            int row = offset / Columns, col = offset % Columns;
            float x = row % 2 == 0 ? FirstColumnX + SpotSpacing * col : -FirstColumnX - SpotSpacing * col;
            return new Vector3(x, 0f, RowZ[r][Mathf.Min(row, RowZ[r].Length - 1)]);
        }

        /// <summary>North / south edge (z) of a region including its spots.</summary>
        public static void RegionBounds(int region, out float northZ, out float southZ)
        {
            var rows = RowZ[region];
            northZ = rows[0] + SpotRadius + 3f;
            southZ = rows[rows.Length - 1] - SpotRadius - 3f;
        }

        /// <summary>Which species (0–8) lives at this level: each region's levels split in thirds (10 levels → 4 / 3 / 3).</summary>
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

        public static string SpotName(int level) => $"{Regions[RegionOf(level)].Name} Lv.{level}";

        public static string RegionLabel(int region) => $"{Regions[region].Name} (Lv.{Regions[region].MinLevel}~{Regions[region].MaxLevel})";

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

        /// <summary>Region whose band contains <paramref name="p"/> (−1 = none).</summary>
        public static int RegionAt(Vector3 p)
        {
            for (int r = 0; r < Regions.Length; r++)
            {
                RegionBounds(r, out float north, out float south);
                if (p.z <= north && p.z >= south) return r;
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
