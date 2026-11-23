using System;

namespace ProjectJ.Core.Growth
{
    /// <summary>
    /// GDD §5 성장 속도 목표. One "day" = <see cref="HuntHoursPerDay"/> hours of auto-hunting, with raids and quests
    /// (일일 · 주간 · 메인 · 서브) adding the other <c>1 − HuntShare</c> of the EXP in the remaining time.
    /// <list type="bullet">
    /// <item>Lv.30 in <see cref="DaysToFast"/> days wearing a 노말/매직 body costume (EXP +<see cref="EarlyExpBonus"/>).</item>
    /// <item>Lv.90 in <see cref="DaysToMax"/> days wearing a 신화 body costume from Lv.30 (EXP +<see cref="LateExpBonus"/>).</item>
    /// </list>
    /// Per-level time follows a fixed shape (fast at first, slowly longer), scaled so each segment hits its target.
    /// <see cref="LevelCurve.ExpToNext"/> is derived from it, so the targets hold whatever the per-kill EXP is.
    /// </summary>
    public static class GrowthPace
    {
        public const float HuntHoursPerDay = 20f;
        public const int FastLevel = 30;
        public const float DaysToFast = 3f;
        public const float DaysToMax = 400f;
        /// <summary>Share of the EXP that comes from hunting; the rest is raids and quests.</summary>
        public const float HuntShare = 0.8f;
        /// <summary>Body costume EXP before Lv.30 (노말 22.5% · 매직 27.5%).</summary>
        public const float EarlyExpBonus = 0.25f;
        /// <summary>신화 body costume EXP from Lv.30.</summary>
        public const float LateExpBonus = 0.5f;
        /// <summary>Auto-hunt cycle per same-level kill: the fight plus walking, looting and resting.</summary>
        public const float SecondsPerKill = 10f;

        // Shape of the hours per level (log-interpolated between anchors), before segment scaling.
        private static readonly int[] Anchors = { 1, 10, 20, 29, 30, 50, 70, 89 };
        private static readonly double[] ShapeHours = { 0.03, 0.6, 2.4, 5.0, 6.5, 60, 170, 330 };

        private static readonly double[] Hours = Build();

        private static double[] Build()
        {
            int max = LevelCurve.MaxLevel;
            var h = new double[max + 1];
            double early = 0, late = 0;
            for (int lv = 1; lv < max; lv++)
            {
                h[lv] = Shape(lv);
                if (lv < FastLevel) early += h[lv];
                else late += h[lv];
            }
            double earlyScale = DaysToFast * HuntHoursPerDay / early;
            double lateScale = (DaysToMax - DaysToFast) * HuntHoursPerDay / late;
            for (int lv = 1; lv < max; lv++) h[lv] *= lv < FastLevel ? earlyScale : lateScale;
            return h;
        }

        private static double Shape(int level)
        {
            for (int i = 1; i < Anchors.Length; i++)
            {
                if (level > Anchors[i]) continue;
                double t = (level - Anchors[i - 1]) / (double)(Anchors[i] - Anchors[i - 1]);
                return Math.Exp(Math.Log(ShapeHours[i - 1]) + (Math.Log(ShapeHours[i]) - Math.Log(ShapeHours[i - 1])) * t);
            }
            return ShapeHours[ShapeHours.Length - 1];
        }

        /// <summary>Total play hours (hunting + raids/quests) to go from <paramref name="level"/> to the next.</summary>
        public static double HoursToNext(int level) => level < 1 || level >= LevelCurve.MaxLevel ? 0 : Hours[level];

        /// <summary>Play hours from Lv.1 to <paramref name="level"/>.</summary>
        public static double HoursTo(int level)
        {
            double sum = 0;
            for (int lv = 1; lv < Math.Min(level, LevelCurve.MaxLevel + 1); lv++) sum += Hours[lv];
            return sum;
        }

        /// <summary>Days (of <see cref="HuntHoursPerDay"/> hours) from Lv.1 to <paramref name="level"/>.</summary>
        public static double DaysTo(int level) => HoursTo(level) / HuntHoursPerDay;

        /// <summary>The body costume EXP bonus the pace assumes at <paramref name="level"/>.</summary>
        public static float ExpBonusAt(int level) => level < FastLevel ? EarlyExpBonus : LateExpBonus;

        /// <summary>Same-level kills hunted in a level's time.</summary>
        public static double KillsPerLevel(int level) => HoursToNext(level) * 3600.0 / SecondsPerKill;

        /// <summary>EXP an hour of hunting gives at <paramref name="level"/> (costume bonus included).</summary>
        public static double HuntExpPerHour(int level) =>
            MonsterCurve.Exp(level) * (1.0 + ExpBonusAt(level)) * 3600.0 / SecondsPerKill;
    }
}
