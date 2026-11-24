using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>A raid boss's own pattern on top of the shared three phases.</summary>
    public enum RaidSpecial
    {
        None,
        /// <summary>늪안개 마녀: poison pools all over the arena.</summary>
        PoisonMist,
        /// <summary>서리불 거인: an ice spike under every party member at once — spread out.</summary>
        IceFall,
        /// <summary>고대 수호자: charges the farthest party member along a telegraphed line.</summary>
        Charge,
        /// <summary>심연 군주: the whole arena collapses except one safe circle.</summary>
        VoidCollapse,
    }

    /// <summary>One raid: entry level, boss pattern, set family and per-clear rewards.</summary>
    public sealed class RaidDef
    {
        public int Index;
        public int Level;
        /// <summary>Where the boss lives (구역 테마).</summary>
        public string Place;
        public RaidSpecial Special;
        public string SpecialName;
        public string SpecialText;
        /// <summary>Phase 2 adds' description for the entry window.</summary>
        public string AddText;
        public Color Color;
        public int Gold, Shards, Cores, Exp;
        /// <summary>Set item grade weights: 노말, 매직, 고급, 영웅, 전설, 신화.</summary>
        public float[] SetGradeWeights;
    }

    /// <summary>
    /// GDD §9 raids: one every 15 levels from Lv.30 (30 · 45 · 60 · 75 · 90). They share the weekly reward limit,
    /// the three boss phases and the party of AI companions; each boss adds its own pattern and drops its own sets.
    /// </summary>
    public static class RaidCatalog
    {
        public static readonly RaidDef[] All =
        {
            new RaidDef
            {
                Index = 0, Level = 30, Place = "균열의 제단", Special = RaidSpecial.None,
                AddText = "분열체 소환", Color = new Color(0.6f, 0.3f, 0.9f),
                Gold = 75000, Shards = 25, Cores = RaidCores, Exp = ClearExp(30), SetGradeWeights = new[] { 0f, 0f, 55f, 30f, 13f, 2f },
            },
            new RaidDef
            {
                Index = 1, Level = 45, Place = "안개 저지대 · 마녀의 늪", Special = RaidSpecial.PoisonMist,
                SpecialName = "독안개 확산", SpecialText = "아레나 곳곳에 독 장판 6개 (1페이즈부터, 16초마다)",
                AddText = "늪 거머리 소환", Color = new Color(0.35f, 0.7f, 0.55f),
                Gold = 150000, Shards = 35, Cores = RaidCores, Exp = ClearExp(45), SetGradeWeights = new[] { 0f, 0f, 50f, 32f, 15f, 3f },
            },
            new RaidDef
            {
                Index = 2, Level = 60, Place = "서리불 고원 · 거인의 화구", Special = RaidSpecial.IceFall,
                SpecialName = "빙염 낙하", SpecialText = "모든 파티원 발밑에 동시에 얼음 기둥 — 흩어져서 피하기 (15초마다)",
                AddText = "서리불 정령 소환", Color = new Color(0.6f, 0.85f, 1f),
                Gold = 250000, Shards = 45, Cores = RaidCores, Exp = ClearExp(60), SetGradeWeights = new[] { 0f, 0f, 45f, 33f, 18f, 4f },
            },
            new RaidDef
            {
                Index = 3, Level = 75, Place = "균열 변경 · 잊힌 성소", Special = RaidSpecial.Charge,
                SpecialName = "수호자의 돌진", SpecialText = "가장 먼 파티원에게 표시된 길을 따라 돌진 — 길에서 비키기 (14초마다)",
                AddText = "유적 파수병 소환", Color = new Color(0.9f, 0.75f, 0.4f),
                Gold = 400000, Shards = 60, Cores = RaidCores, Exp = ClearExp(75), SetGradeWeights = new[] { 0f, 0f, 40f, 34f, 21f, 5f },
            },
            new RaidDef
            {
                Index = 4, Level = 90, Place = "균열의 심연 · 군주의 옥좌", Special = RaidSpecial.VoidCollapse,
                SpecialName = "심연 붕괴", SpecialText = "안전한 원 하나만 남기고 아레나 전체 붕괴 — 빛나는 원으로 (20초마다)",
                AddText = "공허 분열체 소환", Color = new Color(0.55f, 0.25f, 0.85f),
                Gold = 600000, Shards = 80, Cores = RaidCores, Exp = ClearExp(90), SetGradeWeights = new[] { 0f, 0f, 35f, 35f, 24f, 6f },
            },
        };

        /// <summary>
        /// 균열 핵 per rewarded clear, the same in every raid: +11~+15 cost the same cores at any item level, so 12칸 +15
        /// on the basic play pace (3 clears a week) takes about 6 months. Events and paid items are meant to shorten it.
        /// </summary>
        public const int RaidCores = 8;

        public static int Count => All.Length;

        /// <summary>
        /// A clear is worth <see cref="ClearExpHours"/> hours of same-level hunting (GDD §5: raids and quests give the
        /// EXP hunting doesn't — 3 clears a week ≈ 6% of a week's hunting EXP).
        /// </summary>
        public const float ClearExpHours = 3f;

        private static int ClearExp(int level) =>
            (int)System.Math.Round(ProjectJ.Core.Growth.GrowthPace.HuntExpPerHour(level) * ClearExpHours);

        /// <summary>The highest raid a character of <paramref name="level"/> may enter (−1 = none yet).</summary>
        public static int HighestFor(int level)
        {
            int best = -1;
            foreach (var r in All) if (level >= r.Level) best = r.Index;
            return best;
        }
    }
}
