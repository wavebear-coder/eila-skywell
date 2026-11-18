using System;

namespace ProjectJ.Core.Growth
{
    /// <summary>GDD §5 level 1–60. EXP needed for the next level: round(40 × level^1.5 + 20).</summary>
    public static class LevelCurve
    {
        public const int MaxLevel = 60;
        public const int StatPointsPerLevel = 3;

        public static int ExpToNext(int level)
        {
            if (level >= MaxLevel) return 0;
            level = Math.Max(1, level);
            return (int)Math.Round(40.0 * Math.Pow(level, 1.5) + 20.0, MidpointRounding.AwayFromZero);
        }
    }

    /// <summary>
    /// EXP scaling by level gap: monsters more than 3 levels below the player give 20% less per extra level
    /// (floor 10%); higher-level monsters give +5% per level (cap +20%).
    /// </summary>
    public static class ExpReward
    {
        public static int Scale(int baseExp, int monsterLevel, int playerLevel)
        {
            if (baseExp <= 0) return 0;
            int diff = playerLevel - monsterLevel;
            double factor = diff > 3
                ? Math.Max(0.1, 1.0 - 0.2 * (diff - 3))
                : diff < 0 ? Math.Min(1.2, 1.0 + 0.05 * -diff) : 1.0;
            return Math.Max(1, (int)Math.Round(baseExp * factor, MidpointRounding.AwayFromZero));
        }
    }
}
