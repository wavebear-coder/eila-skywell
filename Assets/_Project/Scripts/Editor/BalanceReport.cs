using System.IO;
using System.Text;
using ProjectJ.Core.Balance;
using ProjectJ.Core.Growth;
using ProjectJ.Core.Items;
using ProjectJ.Core.Raid;
using ProjectJ.Gameplay;
using UnityEditor;
using UnityEngine;

namespace ProjectJ.EditorTools
{
    /// <summary>
    /// Writes docs/BALANCE.md from the live data assets (falls back to DefaultContent): class stat curves and
    /// time-to-kill, levelling pace, enhancement expected cost. Menu: ProjectJ ▸ Balance Report.
    /// Batch: -executeMethod ProjectJ.EditorTools.BalanceReport.Generate
    /// </summary>
    public static class BalanceReport
    {
        public const string OutputPath = "docs/BALANCE.md";
        private static readonly int[] Levels = { 1, 5, 10, 20, 30, 45, 60 };

        [MenuItem("ProjectJ/Balance Report", priority = 20)]
        public static void GenerateFromMenu()
        {
            Generate();
            EditorUtility.RevealInFinder(OutputPath);
        }

        public static void Generate()
        {
            var moss = Load<CharacterData>("Assets/_Project/Data/Monsters/MossBlob.asset") ?? DefaultContent.CreateMossBlob();
            var thorn = Load<CharacterData>("Assets/_Project/Data/Monsters/Thornshell.asset") ?? DefaultContent.CreateThornshell();
            var golem = Load<CharacterData>("Assets/_Project/Data/Monsters/CrystalGolem.asset") ?? DefaultContent.CreateCrystalGolem();
            var boss = Load<CharacterData>("Assets/_Project/Data/Raid/Morgen.asset") ?? DefaultContent.CreateMorgen();

            var sb = new StringBuilder();
            sb.AppendLine("# Project J — 밸런스 리포트");
            sb.AppendLine();
            sb.AppendLine("> 자동 생성 (`ProjectJ ▸ Balance Report`). 계산 추정치이며 장비 가정은 절마다 다름(1절만 장비 없음). 처치 시간·피해는 기본공격 기준(스킬·물약 미포함).");
            sb.AppendLine();

            sb.AppendLine("## 1. 직업별 성장 곡선");
            foreach (var id in DefaultContent.AllClasses)
            {
                var cls = Load<ClassData>($"Assets/_Project/Data/Classes/{id}/{id}.asset") ?? DefaultContent.CreateClass(id);
                var profile = cls.ToProfile();
                sb.AppendLine();
                sb.AppendLine($"### {cls.DisplayName} ({cls.Role})");
                sb.AppendLine("| Lv | HP | 공격 | 방어 | 치명 | 공격 간격 | DPS vs 이끼방울 | 이끼방울 처치(s) | 가시껍질 처치(s) | 수정골렘 처치(s) | 모르겐 DPS |");
                sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
                foreach (int lv in Levels)
                {
                    var s = StatFormula.Derive(profile, lv);
                    sb.AppendLine($"| {lv} | {s.MaxHealth:0} | {s.Attack:0.#} | {s.Defense:0.#} | {s.CritChance * 100f:0.#}% | {s.AttackInterval:0.00}s | " +
                                  $"{BalanceMath.BasicDps(s, moss.Stats.Defense):0.#} | {BalanceMath.SecondsToKill(s, moss.Stats.MaxHealth, moss.Stats.Defense):0.0} | " +
                                  $"{BalanceMath.SecondsToKill(s, thorn.Stats.MaxHealth, thorn.Stats.Defense):0.0} | " +
                                  $"{BalanceMath.SecondsToKill(s, golem.Stats.MaxHealth, golem.Stats.Defense):0.0} | {BalanceMath.BasicDps(s, boss.Stats.Defense):0.#} |");
                }
            }

            sb.AppendLine();
            sb.AppendLine("## 2. 레벨업 속도 · 사냥터");
            sb.Append(GearBalance.HuntingReport());
            sb.Append(GearBalance.PackReport());
            sb.AppendLine();
            sb.AppendLine("*같은 레벨 구역에서만 사냥한다고 가정. 3레벨 넘게 낮은 몬스터는 초과 1레벨당 EXP −20%(최저 10%), 높은 몬스터는 1레벨당 +5%(최대 +20%).*");

            sb.AppendLine();
            sb.AppendLine("## 3. 강화 기대 비용 (아이템 Lv.5)");
            sb.AppendLine($"실패 보정: 실패마다 기본 확률 × {Enhancement.PityFactor:0.##} 증가");
            sb.AppendLine();
            sb.AppendLine("| 목표 | 기본 확률 | 최대 실패 | 기대 시도 | 기대 골드 | 기대 주문서 | 기대 균열 핵 | 누적 골드 |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|");
            double cumulativeGold = 0;
            for (int lv = 0; lv < Enhancement.MaxLevel; lv++)
            {
                var step = Enhancement.StepFor(lv, 5);
                double attempts = BalanceMath.ExpectedAttempts(step);
                cumulativeGold += attempts * step.Gold;
                sb.AppendLine($"| +{step.TargetLevel} | {step.BaseChance * 100f:0}% | {step.GuaranteedAfter} | {attempts:0.00} | {attempts * step.Gold:N0} | " +
                              $"{attempts * step.Scrolls:0.#} | {attempts * step.Cores:0.#} | {cumulativeGold:N0} |");
            }

            var mossLoot = moss.LootTable != null ? moss.LootTable : DefaultContent.CreateMossLoot(DefaultContent.CreateItems());
            var thornLoot = thorn.LootTable != null ? thorn.LootTable : DefaultContent.CreateThornshellLoot(DefaultContent.CreateItems());
            var golemLoot = golem.LootTable != null ? golem.LootTable : DefaultContent.CreateGolemLoot(DefaultContent.CreateItems());
            sb.AppendLine();
            sb.AppendLine("## 4. 재화 수입");
            sb.AppendLine("| 몬스터 | 골드/처치 | 파편/처치 | 장비 드롭률 |");
            sb.AppendLine("|---|---|---|---|");
            sb.AppendLine(LootRow(moss.DisplayName, mossLoot));
            sb.AppendLine(LootRow(thorn.DisplayName, thornLoot));
            sb.AppendLine(LootRow(golem.DisplayName, golemLoot));
            RaidDef first = RaidCatalog.All[0], last = RaidCatalog.All[RaidCatalog.Count - 1];
            sb.AppendLine($"| 레이드 클리어(주 {WeeklyLockout.DefaultClearsPerWeek}회, Lv.{first.Level}부터, 1인) | {first.Gold:N0}~{last.Gold:N0} | " +
                          $"{first.Shards}~{last.Shards} + 주문서 {EnhanceScrolls.RaidScrollPool(1)}장 | 세트 장비 {RaidController.SetItemsPerClear}개 (균열 핵 {RaidCatalog.RaidCores}) |");
            sb.Append(EconomyReport.Report());

            Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));
            sb.Append(GearBalance.Report());
            File.WriteAllText(OutputPath, sb.ToString());
            Debug.Log($"[ProjectJ] Balance report written: {OutputPath}");
        }

        private static string LootRow(string name, LootTableData t) =>
            $"| {name} | {(t.GoldMin + t.GoldMax) * 0.5f:0.#} | {t.ShardChance * (t.ShardMin + t.ShardMax) * 0.5f:0.##} | {t.ItemChance * 100f:0}% |";

        private static T Load<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>(path);
    }
}
