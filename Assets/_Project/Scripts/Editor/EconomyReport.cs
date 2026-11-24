using System;
using System.Linq;
using System.Text;
using ProjectJ.Core.Balance;
using ProjectJ.Core.Growth;
using ProjectJ.Core.Items;
using ProjectJ.Core.Raid;
using ProjectJ.Gameplay;

namespace ProjectJ.EditorTools
{
    /// <summary>
    /// BALANCE.md §5 강화 경제: expected enhancement cost (+1 → +20) against the income of the current reward rules —
    /// field gold, 파편 (field drop + 50% dismantle), 오늘의 제작, weekly raid clears — on the <see cref="GrowthPace"/>
    /// hunting baseline (one kill per <see cref="GrowthPace.SecondsPerKill"/> s, <see cref="GrowthPace.HuntHoursPerDay"/> h a day).
    /// </summary>
    public static class EconomyReport
    {
        public const int Slots = 12;
        private static readonly int[] Levels = { 30, 45, 60, 75, 90 };
        private static readonly int[] Milestones = { 10, 15, 18, 20 };

        public struct Income
        {
            public double GoldPerDay, ScrollsPerDay, CoresPerDay;
            public double FieldGold, RaidGold, DismantleScrolls, DropScrolls, DailyScrolls, RaidScrolls;
        }

        public struct Cost
        {
            public double Gold, Scrolls, Cores;
        }

        public static double KillsPerDay => GrowthPace.HuntHoursPerDay * 3600.0 / GrowthPace.SecondsPerKill;

        /// <summary>Highest raid at or below <paramref name="level"/> (null below Lv.30).</summary>
        public static RaidDef BestRaid(int level) => RaidCatalog.All.Where(r => r.Level <= level).OrderByDescending(r => r.Level).FirstOrDefault();

        public static Income IncomeAt(int level, LootTableData[] regionLoots)
        {
            var loot = regionLoots[HuntingGrounds.RegionOf(level)];
            double kills = KillsPerDay;
            var raid = BestRaid(level);
            double clearsPerDay = WeeklyLockout.DefaultClearsPerWeek / 7.0;
            var inc = new Income
            {
                FieldGold = kills * (loot.GoldMin + loot.GoldMax) * 0.5,
                RaidGold = raid != null ? raid.Gold * clearsPerDay : 0,
                DismantleScrolls = kills * loot.ItemChance * ItemInstance.DismantleChance * ItemInstance.ShardsPerDismantle / EnhanceScrolls.ShardsPerScroll,
                DropScrolls = kills * loot.ShardChance * (loot.ShardMin + loot.ShardMax) * 0.5 / EnhanceScrolls.ShardsPerScroll,
                DailyScrolls = EnhanceScrolls.DailyDirectCrafts,
                RaidScrolls = raid != null ? (EnhanceScrolls.RaidScrollPool(1) + raid.Shards / (double)EnhanceScrolls.ShardsPerScroll) * clearsPerDay : 0,
                CoresPerDay = raid != null ? raid.Cores * clearsPerDay : 0,
            };
            inc.GoldPerDay = inc.FieldGold + inc.RaidGold;
            inc.ScrollsPerDay = inc.DismantleScrolls + inc.DropScrolls + inc.DailyScrolls + inc.RaidScrolls;
            return inc;
        }

        /// <summary>Expected cost of +0 → +<paramref name="target"/> on one item of <paramref name="itemLevel"/>.</summary>
        public static Cost CostTo(int target, int itemLevel)
        {
            var c = new Cost();
            for (int lv = 0; lv < Math.Min(target, Enhancement.MaxLevel); lv++)
            {
                var step = Enhancement.StepFor(lv, itemLevel);
                double tries = BalanceMath.ExpectedAttempts(step);
                c.Gold += tries * step.Gold;
                c.Scrolls += tries * step.Scrolls;
                c.Cores += tries * step.Cores;
            }
            return c;
        }

        /// <summary>Days until all three resources cover <paramref name="cost"/>, and which one binds.</summary>
        public static (double days, string bottleneck) DaysFor(Cost cost, Income inc)
        {
            double g = inc.GoldPerDay > 0 ? cost.Gold / inc.GoldPerDay : double.PositiveInfinity;
            double s = inc.ScrollsPerDay > 0 ? cost.Scrolls / inc.ScrollsPerDay : double.PositiveInfinity;
            double k = cost.Cores <= 0 ? 0 : inc.CoresPerDay > 0 ? cost.Cores / inc.CoresPerDay : double.PositiveInfinity;
            double days = Math.Max(g, Math.Max(s, k));
            string which = k > 0 && days == k ? "균열 핵" : days == g ? "골드" : "주문서";
            return (days, which);
        }

        private static string Days(double d) =>
            double.IsInfinity(d) ? "불가" : d < 1 ? $"{d * GrowthPace.HuntHoursPerDay:0.#}시간" : d < 60 ? $"{d:0.#}일" : $"{d:N0}일 ({d / 30.0:0.#}개월)";

        public static string Report()
        {
            var loots = DefaultContent.CreateRegionLoots(DefaultContent.CreateItems());
            var sb = new StringBuilder();
            sb.AppendLine();
            sb.AppendLine("## 5. 강화 경제 (+1 → +20)");
            sb.AppendLine();
            sb.AppendLine($"> 기준: 처치 {GrowthPace.SecondsPerKill:0}초/마리 · 하루 사냥 {GrowthPace.HuntHoursPerDay:0}시간(= {KillsPerDay:N0}마리) · 같은 레벨 구역 · 드롭 장비는 모두 분해 · " +
                          $"레이드는 갈 수 있는 최고 레이드 1인 클리어 주 {WeeklyLockout.DefaultClearsPerWeek}회 · 오늘의 제작 매일 {EnhanceScrolls.DailyDirectCrafts}장 · 장비 Lv = 캐릭터 Lv. 골드·주문서를 강화에만 쓴다고 가정.");
            sb.AppendLine();

            sb.AppendLine("### 5.1 단계별 기대 비용 (장비 1개)");
            sb.AppendLine();
            sb.AppendLine("| 목표 | 확률 | 기대 시도 | 주문서/회 | 누적 주문서 | 누적 균열 핵 | 누적 골드 Lv.30 | 누적 골드 Lv.60 | 누적 골드 Lv.90 |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|");
            for (int t = 1; t <= Enhancement.MaxLevel; t++)
            {
                var step = Enhancement.StepFor(t - 1, 30);
                var c30 = CostTo(t, 30);
                sb.AppendLine($"| +{t} | {step.BaseChance * 100f:0}% | {BalanceMath.ExpectedAttempts(step):0.00} | {step.Scrolls} | {c30.Scrolls:N0} | {c30.Cores:N0} | " +
                              $"{c30.Gold:N0} | {CostTo(t, 60).Gold:N0} | {CostTo(t, 90).Gold:N0} |");
            }

            sb.AppendLine();
            sb.AppendLine("### 5.2 하루 수입");
            sb.AppendLine();
            sb.AppendLine("| Lv | 골드/일 (사냥 + 레이드) | 주문서/일 합계 | 분해 | 파편 드롭 | 오늘의 제작 | 레이드 | 균열 핵/주 |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|");
            foreach (int lv in Levels)
            {
                var i = IncomeAt(lv, loots);
                sb.AppendLine($"| {lv} | {i.GoldPerDay:N0} ({i.FieldGold:N0} + {i.RaidGold:N0}) | {i.ScrollsPerDay:N0} | {i.DismantleScrolls:N0} | {i.DropScrolls:0.#} | " +
                              $"{i.DailyScrolls:0} | {i.RaidScrolls:0.#} | {i.CoresPerDay * 7:0} |");
            }

            sb.AppendLine();
            sb.AppendLine($"### 5.3 도달 기간 (장비 1개 / {Slots}칸 전체, 병목 자원)");
            sb.AppendLine();
            var header = new StringBuilder("| Lv |");
            var line = new StringBuilder("|---|");
            foreach (int m in Milestones) { header.Append($" +{m} 1개 | +{m} {Slots}칸 |"); line.Append("---|---|"); }
            sb.AppendLine(header.ToString());
            sb.AppendLine(line.ToString());
            foreach (int lv in Levels)
            {
                var inc = IncomeAt(lv, loots);
                var row = new StringBuilder($"| {lv} |");
                foreach (int m in Milestones)
                {
                    var one = CostTo(m, lv);
                    var all = new Cost { Gold = one.Gold * Slots, Scrolls = one.Scrolls * Slots, Cores = one.Cores * Slots };
                    var (d1, b1) = DaysFor(one, inc);
                    var (dn, bn) = DaysFor(all, inc);
                    row.Append($" {Days(d1)} · {b1} | {Days(dn)} · {bn} |");
                }
                sb.AppendLine(row.ToString());
            }

            sb.AppendLine();
            sb.AppendLine($"### 5.4 자원별 소요 ({Slots}칸 +20, 장비 Lv = 캐릭터 Lv)");
            sb.AppendLine();
            sb.AppendLine("| Lv | 골드만 | 주문서만 | 균열 핵만 |");
            sb.AppendLine("|---|---|---|---|");
            foreach (int lv in Levels)
            {
                var inc = IncomeAt(lv, loots);
                var c = CostTo(Enhancement.MaxLevel, lv);
                sb.AppendLine($"| {lv} | {Days(c.Gold * Slots / inc.GoldPerDay)} | {Days(c.Scrolls * Slots / inc.ScrollsPerDay)} | {Days(c.Cores * Slots / inc.CoresPerDay)} |");
            }
            foreach (var l in loots) UnityEngine.Object.DestroyImmediate(l);
            return sb.ToString();
        }
    }
}
