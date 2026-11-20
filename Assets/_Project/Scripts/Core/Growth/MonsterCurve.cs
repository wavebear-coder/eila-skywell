using System;
using ProjectJ.Core.Combat;

namespace ProjectJ.Core.Growth
{
    /// <summary>
    /// GDD §6 몬스터 레벨 곡선: a standard monster's HP / 공격 / 방어 per level (piecewise linear between anchors) and
    /// its EXP (= EXP to next level ÷ kills per level). Species keep their shape (e.g. tanky, hard-hitting) by scaling
    /// their stats with the curve ratio between their base level and the spawn level.
    /// </summary>
    public static class MonsterCurve
    {
        private static readonly int[] Anchors = { 1, 5, 12, 20, 29, 40, 60 };
        private static readonly float[] HealthAt = { 120f, 420f, 1400f, 2400f, 3800f, 5600f, 9000f };
        private static readonly float[] AttackAt = { 9f, 23f, 58f, 125f, 205f, 280f, 400f };
        private static readonly float[] DefenseAt = { 5f, 18f, 35f, 50f, 65f, 80f, 105f };

        public static float Health(int level) => Sample(HealthAt, level);
        public static float Attack(int level) => Sample(AttackAt, level);
        public static float Defense(int level) => Sample(DefenseAt, level);

        /// <summary>Same-level kills needed for one level: 5 at Lv.1, +0.5 per level (≈ 19 at Lv.29).</summary>
        public static float KillsPerLevel(int level) => 5f + 0.5f * (Math.Max(1, level) - 1);

        /// <summary>EXP for killing a standard same-level monster.</summary>
        public static int Exp(int level)
        {
            level = Math.Max(1, Math.Min(LevelCurve.MaxLevel - 1, level));
            return Math.Max(1, (int)Math.Round(LevelCurve.ExpToNext(level) / KillsPerLevel(level), MidpointRounding.AwayFromZero));
        }

        /// <summary>Stats of a species defined at <paramref name="fromLevel"/>, moved to <paramref name="toLevel"/>.</summary>
        public static CombatStats Scale(CombatStats stats, int fromLevel, int toLevel)
        {
            if (fromLevel == toLevel) return stats;
            stats.MaxHealth *= Health(toLevel) / Health(fromLevel);
            stats.Attack *= Attack(toLevel) / Attack(fromLevel);
            stats.Defense *= Defense(toLevel) / Defense(fromLevel);
            return stats;
        }

        public static int ScaleExp(int exp, int fromLevel, int toLevel) =>
            fromLevel == toLevel ? exp : Math.Max(1, (int)Math.Round(exp * (double)Exp(toLevel) / Exp(fromLevel), MidpointRounding.AwayFromZero));

        private static float Sample(float[] values, int level)
        {
            level = Math.Max(Anchors[0], Math.Min(Anchors[Anchors.Length - 1], level));
            for (int i = 1; i < Anchors.Length; i++)
            {
                if (level > Anchors[i]) continue;
                float t = (level - Anchors[i - 1]) / (float)(Anchors[i] - Anchors[i - 1]);
                return values[i - 1] + (values[i] - values[i - 1]) * t;
            }
            return values[values.Length - 1];
        }
    }
}
