using System;

namespace ProjectJ.Core.Growth
{
    /// <summary>
    /// GDD §5 level 1–90. EXP for the next level comes from <see cref="GrowthPace"/>: a level's hunting hours × the
    /// same-level hunting EXP per hour (costume bonus included) ÷ the hunting share (raids and quests give the rest).
    /// </summary>
    public static class LevelCurve
    {
        public const int MaxLevel = 90;

        private static long[] _table;

        /// <summary>EXP to the next level (long: late levels need tens of billions).</summary>
        public static long ExpToNext(int level)
        {
            if (level >= MaxLevel) return 0;
            level = Math.Max(1, level);
            if (_table == null)
            {
                var t = new long[MaxLevel];
                for (int lv = 1; lv < MaxLevel; lv++)
                    t[lv] = (long)Math.Round(GrowthPace.HuntExpPerHour(lv) * GrowthPace.HoursToNext(lv) / GrowthPace.HuntShare,
                        MidpointRounding.AwayFromZero);
                _table = t;
            }
            return _table[level];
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
