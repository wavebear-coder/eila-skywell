using System;
using ProjectJ.Core.Combat;

namespace ProjectJ.Core.Growth
{
    /// <summary>
    /// GDD §6 몬스터 레벨 곡선: a standard monster's HP / 공격 / 방어 per level (piecewise linear between anchors) and
    /// its EXP per kill. Species keep their shape (e.g. tanky, hard-hitting) by scaling
    /// their stats with the curve ratio between their base level and the spawn level.
    /// </summary>
    public static class MonsterCurve
    {
        private static readonly int[] Anchors = { 1, 5, 12, 20, 29, 40, 60, 75, 90 };
        // Tuned for basic-attack hunting without MP 물약 (docs/BALANCE.md 무리 사냥): ~0.85× HP, ~0.55× 공격 of the first pass.
        private static readonly float[] HealthAt = { 100f, 360f, 1200f, 2050f, 3250f, 4800f, 7700f, 9500f, 11400f };
        private static readonly float[] AttackAt = { 5f, 12.5f, 32f, 69f, 113f, 155f, 220f, 265f, 310f };
        private static readonly float[] DefenseAt = { 5f, 18f, 35f, 50f, 65f, 80f, 105f, 120f, 135f };

        public static float Health(int level) => Sample(HealthAt, level);
        public static float Attack(int level) => Sample(AttackAt, level);
        public static float Defense(int level) => Sample(DefenseAt, level);

        /// <summary>Per-kill EXP of a Lv.1 monster.</summary>
        public const double FirstExp = 12;
        /// <summary>Lv.80 monster EXP before bonuses: 70,000 → 105,000 with the 신화 costume's +50%.</summary>
        public const int Lv80Exp = 70000;
        /// <summary>Growth per level above Lv.80 (+3%).</summary>
        public const double GrowthAbove80 = 1.03;

        /// <summary>
        /// EXP for killing a standard same-level monster: grows by the same ratio every level from 12 (Lv.1) to 70,000
        /// (Lv.80, ≈ ×1.116 a level), then +3% a level. How many kills a level takes is <see cref="GrowthPace"/>'s job —
        /// the EXP needed grows with this, so the pace targets don't move.
        /// </summary>
        public static int Exp(int level)
        {
            level = Math.Max(1, Math.Min(LevelCurve.MaxLevel - 1, level));
            double ratio = Math.Pow(Lv80Exp / FirstExp, 1.0 / 79.0);
            double exp = level <= 80
                ? FirstExp * Math.Pow(ratio, level - 1)
                : Lv80Exp * Math.Pow(GrowthAbove80, level - 80);
            return Math.Max(1, (int)Math.Round(exp, MidpointRounding.AwayFromZero));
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
