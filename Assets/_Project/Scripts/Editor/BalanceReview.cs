using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Growth;
using ProjectJ.Core.Items;
using ProjectJ.Core.Quests;
using ProjectJ.Gameplay;
using UnityEditor;
using UnityEngine;

namespace ProjectJ.EditorTools
{
    /// <summary>
    /// Lv.1~90 balance review data (growth · sets · raid gear · economy · main-quest pace), written to
    /// Logs/balance-review-data.md. Reads the game rules only; docs/BALANCE.md is left alone.
    /// Batch: -executeMethod ProjectJ.EditorTools.BalanceReview.Generate
    /// </summary>
    public static class BalanceReview
    {
        public const string OutputPath = "Logs/balance-review-data.md";

        private sealed class MidRandom : IRandomSource
        {
            public float NextFloat() => 0.5f;
        }

        [MenuItem("ProjectJ/Balance Review Data (Lv.1~90)", priority = 21)]
        public static void Generate()
        {
            var sb = new StringBuilder();
            Growth(sb);
            Pace(sb);
            Sets(sb);
            RaidGear(sb);
            Economy(sb);
            PackReach(sb);
            Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));
            File.WriteAllText(OutputPath, sb.ToString());
            Debug.Log($"[ProjectJ] Balance review data written: {OutputPath}");
        }

        /// <summary>
        /// Field monsters are passive, so a 4-pack needs one area skill reaching all four. Spawn points are seeded as in
        /// <see cref="MonsterSpawner.SpawnAll"/>; reach = skill radius, monster bodies and wandering ignored.
        /// </summary>
        private static void PackReach(StringBuilder sb)
        {
            var classes = DefaultContent.AllClasses.ToArray();
            sb.AppendLine("## F. 범위 스킬 1회가 닿는 최대 몬스터 수 (스폰 위치 기준, 4마리 중)");
            sb.AppendLine($"열 순서: {Join(classes, c => c.ToString())}");
            sb.AppendLine("lv | 몬스터 수(반경 m) x5");
            for (int lv = 1; lv <= LevelCurve.MaxLevel; lv++)
            {
                var rng = new System.Random(100 + lv);
                var homes = new Vector2[4];
                for (int i = 0; i < homes.Length; i++)
                {
                    float angle = (float)(rng.NextDouble() * (Mathf.PI * 2f));
                    float radius = Mathf.Lerp(1.5f, HuntingGrounds.SpotRadius - 1f, (float)rng.NextDouble());
                    homes[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                }
                sb.AppendLine($"{lv} | " + string.Join("/", classes.Select(c =>
                {
                    float reach = DefaultContent.CreateClass(c).Skills
                        .Where(s => s.UnlockLevel <= lv && (s.Shape == SkillShape.Circle || s.Shape == SkillShape.GroundCircle))
                        .Select(s => s.Radius).DefaultIfEmpty(0f).Max();
                    return $"{MaxCovered(homes, reach)}({reach:0.#})";
                })));
            }
            sb.AppendLine();
        }

        /// <summary>Most points one circle of <paramref name="reach"/> can hold (centres: each point and each pair's circles).</summary>
        private static int MaxCovered(Vector2[] points, float reach)
        {
            if (reach <= 0f) return 1;
            var centres = new List<Vector2>(points);
            for (int a = 0; a < points.Length; a++)
                for (int b = a + 1; b < points.Length; b++)
                {
                    Vector2 mid = (points[a] + points[b]) * 0.5f, d = points[b] - points[a];
                    float half = d.magnitude * 0.5f;
                    if (half <= 0f || half > reach) continue;
                    var normal = new Vector2(-d.y, d.x).normalized * (Mathf.Sqrt(reach * reach - half * half) * 0.999f);
                    centres.Add(mid + normal);
                    centres.Add(mid - normal);
                }
            return centres.Max(c => points.Count(p => Vector2.Distance(c, p) <= reach + 0.001f));
        }

        private static string Join<T>(IEnumerable<T> items, Func<T, string> f) => string.Join(" | ", items.Select(f));

        private static void Growth(StringBuilder sb)
        {
            var classes = DefaultContent.AllClasses.ToArray();
            string names = Join(classes, c => c.ToString());
            sb.AppendLine("## A. 사냥 Lv.1~90 (고급 장비 처치초 / 버티는 타수 / 참고: 매직 Lv-2 장비 · 평타만 4마리 HP 손실%, 판정 기준 아님)");
            sb.AppendLine($"열 순서: {names}");
            sb.AppendLine("lv | 몬스터 | 처치초 x5 | 타수 x5 | 4마리 손실% x5");
            for (int lv = 1; lv <= LevelCurve.MaxLevel; lv++)
            {
                var m = GearBalance.SpotMonster(lv);
                sb.AppendLine($"{lv} | {m.DisplayName} | " +
                              string.Join("/", classes.Select(c => GearBalance.SecondsToKill(c, lv).ToString("0.0"))) + " | " +
                              string.Join("/", classes.Select(c => GearBalance.HitsToDie(c, lv).ToString("0"))) + " | " +
                              string.Join("/", classes.Select(c => (GearBalance.PackFight(c, lv, lv, 4, ItemGrade.Magic, Math.Min(2, lv - 1)).hpLost * 100f).ToString("0"))));
            }
            sb.AppendLine();
        }

        /// <summary>
        /// Following only the main quest: each level hunts same-level monsters until both the step's kill target is met
        /// and (kill EXP + the step's reward) reaches the next level.
        /// </summary>
        private static void Pace(StringBuilder sb)
        {
            var main = QuestCatalog.Book.Main.Where(q => q.Goal == QuestGoal.KillMonsters).ToDictionary(q => q.Level);
            sb.AppendLine("## B. 메인 퀘스트만 (처치 10초, 하루 20시간)");
            sb.AppendLine("lv(도달) | 필요EXP | 퀘스트EXP | 목표처치 | 실제처치(코스튬) | 구간시간h | 누적일(코스튬) | 누적일(코스튬 없음) | 계획일 | 목표처치 비중% | 구간 수 | 설계처치 | 설계 도달%");
            double hours = 0, bare = 0;
            for (int lv = 1; lv < LevelCurve.MaxLevel; lv++)
            {
                var q = main[lv];
                long need = LevelCurve.ExpToNext(lv);
                double rest = Math.Max(0, need - q.Reward.Exp);
                double perKill = MonsterCurve.Exp(lv);
                double kills = Math.Max(q.Target, Math.Ceiling(rest / Math.Round(perKill * (1 + GrowthPace.ExpBonusAt(lv)))));
                double bareKills = Math.Max(q.Target, Math.Ceiling(rest / perKill));
                double h = kills * GrowthPace.SecondsPerKill / 3600.0;
                hours += h;
                bare += bareKills * GrowthPace.SecondsPerKill / 3600.0;
                sb.AppendLine($"{lv + 1} | {need} | {q.Reward.Exp} | {q.Target} | {kills:0} | {h:0.00} | {hours / GrowthPace.HuntHoursPerDay:0.00} | " +
                              $"{bare / GrowthPace.HuntHoursPerDay:0.00} | {GrowthPace.DaysTo(lv + 1):0.00} | {q.Target / kills * 100:0.##} | {q.Stages} | " +
                              $"{QuestRules.DesignKills(lv):0} | {q.Target / QuestRules.DesignKills(lv) * 100:0.#}");
            }
            sb.AppendLine();
        }

        /// <summary>Raid armour and accessories; raids drop no weapon, so <paramref name="fieldWeapon"/> keeps the field tier's own multiplier on it.</summary>
        public static ItemInstance[] RaidLoadout(ClassId cls, int raid, ItemGrade grade, int classPieces, int commonPieces, bool fieldWeapon = false)
        {
            var set = DefaultContent.CreateRaidSetItems();
            var field = DefaultContent.CreateItems();
            int level = DefaultContent.RaidLevel(raid);
            var worn = new EquipmentSet();
            var bag = new Inventory { Capacity = 64 };

            void Wear(ItemData d, bool keepSet)
            {
                var t = d.ToTemplate();
                bool weapon = d.SlotType == ItemSlotType.Weapon || d.SlotType == ItemSlotType.Offhand;
                if (!(fieldWeapon && weapon)) t.TierMultiplier = DefaultContent.RaidTierMultipliers[raid];
                if (!keepSet) t.SetId = null;
                var item = ItemGenerator.Generate(t, grade, level, new MidRandom());
                bag.Items.Add(item);
                worn.Equip(bag, item.Uid, 99);
            }

            // Same weapon + offhand rule as GearBalance.Loadout: the class's field pieces at the raid's multiplier.
            int tier = Math.Min(DefaultContent.FieldItemTiers, HuntingGrounds.RegionOf(level) + 1);
            foreach (var slot in new[] { ItemSlotType.Weapon, ItemSlotType.Offhand })
                Wear(field.First(d => d.Tier == tier && d.ClassExclusive && d.RequiredClass == cls && d.SlotType == slot), false);
            var armor = set.Where(d => d.SetId == ItemSets.ClassSetsOf(raid)[(int)cls]).ToArray();
            for (int i = 0; i < armor.Length; i++) Wear(armor[i], i < classPieces);
            var accessories = set.Where(d => d.SetId == ItemSets.AccessorySetOf(raid)).ToArray();
            for (int i = 0; i < accessories.Length; i++) Wear(accessories[i], i < commonPieces);
            Wear(accessories.First(d => d.SlotType == ItemSlotType.Ring), false);
            return worn.Slots;
        }

        private static void Sets(StringBuilder sb)
        {
            sb.AppendLine("## C. 세트 (레이드별, 전설, 해당 보스 상대. 목표: 풀세트 +10~15%, 2세트 +3~8%, 신화 단품 > 전설 풀세트)");
            sb.AppendLine("레이드Lv | 직업 | 2세트 | 풀세트 | 신화단품/전설풀세트");
            for (int raid = 0; raid < ItemSets.RaidCount; raid++)
            {
                int level = DefaultContent.RaidLevel(raid);
                foreach (var cls in DefaultContent.AllClasses)
                {
                    float Power(ItemGrade g, int c, int a) => GearBalance.Evaluate(cls, RaidLoadout(cls, raid, g, c, a), level, raid).Power;
                    float plain = Power(ItemGrade.Legendary, 0, 0), full = Power(ItemGrade.Legendary, 6, 3);
                    sb.AppendLine($"{level} | {cls} | {(Power(ItemGrade.Legendary, 2, 0) / plain - 1) * 100:+0.0;-0.0}% | {(full / plain - 1) * 100:+0.0;-0.0}% | " +
                                  $"{(Power(ItemGrade.Mythic, 0, 0) / full - 1) * 100:+0.0;-0.0}%");
                }
            }
            sb.AppendLine();
        }

        private static float PowerOf(ClassId cls, int level, EquipmentSet set) =>
            GearBalance.CombatPower(DefaultContent.CreateClass(cls).ToProfile(), level, set.Slots);

        private static void RaidGear(StringBuilder sb)
        {
            sb.AppendLine("## D. 레이드 입장 기준 장비 (전투력 = CombatPower)");
            sb.AppendLine("레이드Lv | 직업 | 고급+0 | 영웅+8 | 입장 | 압도 | 레이드 전설풀세트+8 | 레이드 신화풀세트+8");
            for (int raid = 0; raid < ItemSets.RaidCount; raid++)
            {
                int level = DefaultContent.RaidLevel(raid);
                foreach (var cls in DefaultContent.AllClasses)
                {
                    float SetPower(ItemGrade g)
                    {
                        var items = RaidLoadout(cls, raid, g, 6, 3, true);
                        foreach (var i in items) if (i != null) i.Enhance = 8;
                        return GearBalance.CombatPower(DefaultContent.CreateClass(cls).ToProfile(), level, items);
                    }
                    sb.AppendLine($"{level} | {cls} | {PowerOf(cls, level, GearBalance.FieldLoadout(cls, level, ItemGrade.Rare, level)):0} | " +
                                  $"{PowerOf(cls, level, GearBalance.FieldLoadout(cls, level, _ => ItemGrade.Heroic, level, 8)):0} | " +
                                  $"{GearBalance.RaidReferencePower(cls, level, false):0} | {GearBalance.RaidReferencePower(cls, level, true):0} | " +
                                  $"{SetPower(ItemGrade.Legendary):0} | {SetPower(ItemGrade.Mythic):0}");
                }
            }
            sb.AppendLine();
        }

        private static void Economy(StringBuilder sb)
        {
            var loots = DefaultContent.CreateRegionLoots(DefaultContent.CreateItems());
            sb.AppendLine("## E. 재화 Lv.1~90 (12칸 도달 일수 · 병목)");
            sb.AppendLine("lv | 골드/일 | 주문서/일 | 핵/주 | +8 | +10 | +15 | 같은 레벨 구간에 머무는 일수");
            for (int lv = 1; lv <= LevelCurve.MaxLevel; lv++)
            {
                var inc = EconomyReport.IncomeAt(lv, loots);
                string To(int target)
                {
                    var one = EconomyReport.CostTo(target, lv);
                    var all = new EconomyReport.Cost { Gold = one.Gold * EconomyReport.Slots, Scrolls = one.Scrolls * EconomyReport.Slots, Cores = one.Cores * EconomyReport.Slots };
                    var (d, b) = EconomyReport.DaysFor(all, inc);
                    return double.IsInfinity(d) ? "불가" : $"{d:0.##} {b}";
                }
                sb.AppendLine($"{lv} | {inc.GoldPerDay:0} | {inc.ScrollsPerDay:0.#} | {inc.CoresPerDay * 7:0} | {To(8)} | {To(10)} | {To(15)} | " +
                              $"{GrowthPace.HoursToNext(lv) / GrowthPace.HuntHoursPerDay:0.###}");
            }
            sb.AppendLine();
            sb.AppendLine("지역 | 레벨 | 골드/처치 | 파편확률 | 장비확률 | 아이템 티어 수");
            for (int r = 0; r < loots.Length; r++)
            {
                var l = loots[r];
                var region = HuntingGrounds.Regions[r];
                sb.AppendLine($"{region.Name} | {region.MinLevel}~{region.MaxLevel} | {(l.GoldMin + l.GoldMax) * 0.5f:0} | {l.ShardChance} | {l.ItemChance} | {Math.Min(DefaultContent.FieldItemTiers, r + 1)}");
            }
            foreach (var l in loots) UnityEngine.Object.DestroyImmediate(l);
        }
    }
}
