using System;
using System.IO;
using System.Text;
using NUnit.Framework;
using ProjectJ.Core.Cosmetics;
using ProjectJ.Core.Growth;
using ProjectJ.Core.Items;
using ProjectJ.Core.Raid;
using ProjectJ.Core.Save;
using ProjectJ.Gameplay;
using UnityEngine;

namespace ProjectJ.Tests.EditMode
{
    /// <summary>골드 소비처: A 순례 단련 (필드 한정 +0.1%/단계) and D 펫 경험치 결정 판매 (하루 5개).</summary>
    public class GoldSinkTests
    {
        // ---------- A. 순례 단련: 규칙 ----------

        [Test]
        public void Training_PricesBandsAndTotal()
        {
            Assert.AreEqual(3_000_000, PilgrimTraining.PriceOf(1));
            Assert.AreEqual(3_000_000, PilgrimTraining.PriceOf(20));
            Assert.AreEqual(6_000_000, PilgrimTraining.PriceOf(21));
            Assert.AreEqual(7_800_000, PilgrimTraining.PriceOf(41));
            Assert.AreEqual(11_400_000, PilgrimTraining.PriceOf(61));
            Assert.AreEqual(13_000_000, PilgrimTraining.PriceOf(100));
            Assert.AreEqual(824_000_000L, PilgrimTraining.TotalCost());
        }

        [Test]
        public void Training_BandUnlockLevels()
        {
            Assert.AreEqual(30, PilgrimTraining.RequiredLevel(1));
            Assert.AreEqual(30, PilgrimTraining.RequiredLevel(20));
            Assert.AreEqual(45, PilgrimTraining.RequiredLevel(21));
            Assert.AreEqual(60, PilgrimTraining.RequiredLevel(41));
            Assert.AreEqual(75, PilgrimTraining.RequiredLevel(61));
            Assert.AreEqual(90, PilgrimTraining.RequiredLevel(81));
            Assert.AreEqual(90, PilgrimTraining.RequiredLevel(100));
        }

        [Test]
        public void Training_BonusIsOneTenthPercentPerStep_CappedAtTenPercent()
        {
            Assert.AreEqual(0f, PilgrimTraining.Bonus(0), 1e-6f);
            Assert.AreEqual(0.05f, PilgrimTraining.Bonus(50), 1e-6f);
            Assert.AreEqual(0.1f, PilgrimTraining.Bonus(100), 1e-6f);
            Assert.AreEqual(0.1f, PilgrimTraining.Bonus(500), 1e-6f);
            Assert.AreEqual(0f, PilgrimTraining.Bonus(-3), 1e-6f);
            Assert.AreEqual(1f / 1.1f, PilgrimTraining.HpDamageScale(100), 1e-5f);
        }

        [Test]
        public void TryTrain_LevelGate_NoGoldSpent()
        {
            var p = new CharacterProgress { Level = 29 };
            var bag = new Inventory { Gold = 100_000_000 };
            Assert.AreEqual(TrainResult.LevelTooLow, PilgrimTraining.TryTrain(p, bag));
            Assert.AreEqual(0, p.Training);
            Assert.AreEqual(100_000_000, bag.Gold);
            p.Level = 30;
            Assert.AreEqual(TrainResult.Trained, PilgrimTraining.TryTrain(p, bag));
            Assert.AreEqual(1, p.Training);
            Assert.AreEqual(97_000_000, bag.Gold);
        }

        [Test]
        public void TryTrain_NotEnoughGold_ChangesNothing()
        {
            var p = new CharacterProgress { Level = 30 };
            var bag = new Inventory { Gold = 2_999_999 };
            Assert.AreEqual(TrainResult.NotEnoughGold, PilgrimTraining.TryTrain(p, bag));
            Assert.AreEqual(0, p.Training);
            Assert.AreEqual(2_999_999, bag.Gold);
        }

        [Test]
        public void TryTrain_BandBoundary_NeedsNextBandLevel()
        {
            var p = new CharacterProgress { Level = 44, Training = 20 };
            var bag = new Inventory { Gold = 50_000_000 };
            Assert.AreEqual(TrainResult.LevelTooLow, PilgrimTraining.TryTrain(p, bag), "21단계는 Lv.45");
            p.Level = 45;
            Assert.AreEqual(TrainResult.Trained, PilgrimTraining.TryTrain(p, bag));
            Assert.AreEqual(44_000_000, bag.Gold);
        }

        [Test]
        public void TryTrain_FullRun_SpendsExactlyTotal_ThenMaxReached()
        {
            var p = new CharacterProgress { Level = 90 };
            var bag = new Inventory { Gold = PilgrimTraining.TotalCost() + 5 };
            for (int i = 0; i < PilgrimTraining.MaxSteps; i++)
                Assert.AreEqual(TrainResult.Trained, PilgrimTraining.TryTrain(p, bag), $"단계 {i + 1}");
            Assert.AreEqual(100, p.Training);
            Assert.AreEqual(5, bag.Gold, "총 824M");
            Assert.AreEqual(TrainResult.MaxReached, PilgrimTraining.TryTrain(p, bag));
            Assert.AreEqual(5, bag.Gold);
        }

        [Test]
        public void Training_WorksAboveIntGold()
        {
            var p = new CharacterProgress { Level = 90 };
            var bag = new Inventory { Gold = 5_000_000_000L };
            Assert.AreEqual(TrainResult.Trained, PilgrimTraining.TryTrain(p, bag));
            Assert.AreEqual(4_997_000_000L, bag.Gold);
        }

        // ---------- A. 저장 (v7) ----------

        [Test]
        public void Save_TrainingRoundTrips_AndV6LoadsAsZero()
        {
            var data = new SaveData();
            data.GetOrAddClass(1).Progress.Training = 37;
            var back = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data));
            Assert.AreEqual(37, back.FindClass(1).Progress.Training);

            // v6 저장: 단련 · 펫 판매 필드가 없다.
            var v6 = JsonUtility.FromJson<SaveData>("{\"Version\":6,\"Classes\":[{\"ClassId\":1,\"Progress\":{\"Level\":40}}]}");
            Assert.AreEqual(SaveCheck.Ok, SaveRules.Migrate(v6));
            SaveRules.Sanitize(v6);
            Assert.AreEqual(SaveData.CurrentVersion, v6.Version);
            Assert.AreEqual(0, v6.FindClass(1).Progress.Training);
            Assert.AreEqual(0, v6.PetSaleCount);
            Assert.AreEqual(40, v6.FindClass(1).Progress.Level);
        }

        [Test]
        public void Sanitize_ClampsTrainingAndPetSale()
        {
            var data = new SaveData { PetSaleCount = -4 };
            data.GetOrAddClass(0).Progress.Training = 500;
            data.GetOrAddClass(1).Progress.Training = -9;
            SaveRules.Sanitize(data);
            Assert.AreEqual(100, data.FindClass(0).Progress.Training);
            Assert.AreEqual(0, data.FindClass(1).Progress.Training);
            Assert.AreEqual(0, data.PetSaleCount);
        }

        [Test]
        public void SaveVersion_IsSeven_WithKnownOldFixturesStillLoading()
        {
            // 형식이 바뀌면 이 값과 마이그레이션 · 구버전 고정 테스트를 함께 갱신한다 (v5, v6 입력은 위 테스트들).
            Assert.AreEqual(7, SaveData.CurrentVersion);
            var v5 = JsonUtility.FromJson<SaveData>("{\"Version\":5}");
            Assert.AreEqual(SaveCheck.Ok, SaveRules.Migrate(v5));
            Assert.AreEqual(7, v5.Version);
        }

        // ---------- D. 펫 경험치 결정 판매 ----------

        private static (DailyLockout limit, SaveData data, Func<DateTime> clock, DateTime[] now) PetLimit(DateTime start)
        {
            var data = new SaveData();
            var now = new[] { start };
            Func<DateTime> clock = () => now[0];
            return (new DailyLockout(new SavePetSaleStore(data, null), clock, PetExpSaleRules.DailyLimit), data, clock, now);
        }

        [Test]
        public void PetSale_PricesAndExp()
        {
            Assert.AreEqual(200_000, PetExpSaleRules.PriceOf(PetExpItem.Small));
            Assert.AreEqual(600_000, PetExpSaleRules.PriceOf(PetExpItem.Medium));
            Assert.AreEqual(1_600_000, PetExpSaleRules.PriceOf(PetExpItem.Large));
            Assert.AreEqual(300, PetDungeonRules.ExpOf(PetExpItem.Small));
            Assert.AreEqual(1000, PetDungeonRules.ExpOf(PetExpItem.Medium));
            Assert.AreEqual(3000, PetDungeonRules.ExpOf(PetExpItem.Large));
            Assert.AreEqual(5, PetExpSaleRules.DailyLimit);
        }

        [Test]
        public void PetSale_FivePerDay_SharedAcrossSizes_ResetsAtMidnight()
        {
            var (limit, data, _, now) = PetLimit(new DateTime(2026, 12, 15, 10, 0, 0));
            var bag = new Inventory { Gold = 100_000_000 };
            var wallet = new CosmeticCollection();
            Assert.AreEqual(PetSaleResult.Ok, PetExpSaleRules.TryBuy(bag, wallet, limit, PetExpItem.Large));
            Assert.AreEqual(PetSaleResult.Ok, PetExpSaleRules.TryBuy(bag, wallet, limit, PetExpItem.Medium));
            Assert.AreEqual(PetSaleResult.Ok, PetExpSaleRules.TryBuy(bag, wallet, limit, PetExpItem.Small));
            Assert.AreEqual(PetSaleResult.Ok, PetExpSaleRules.TryBuy(bag, wallet, limit, PetExpItem.Small));
            Assert.AreEqual(PetSaleResult.Ok, PetExpSaleRules.TryBuy(bag, wallet, limit, PetExpItem.Large));
            long goldAfterFive = bag.Gold;
            Assert.AreEqual(100_000_000L - 1_600_000 - 600_000 - 200_000 - 200_000 - 1_600_000, goldAfterFive);
            Assert.AreEqual(PetSaleResult.DailyLimit, PetExpSaleRules.TryBuy(bag, wallet, limit, PetExpItem.Small), "6번째");
            Assert.AreEqual(goldAfterFive, bag.Gold);
            Assert.AreEqual(2, wallet.PetExpItemCount(PetExpItem.Large));
            Assert.AreEqual(1, wallet.PetExpItemCount(PetExpItem.Medium));
            Assert.AreEqual(2, wallet.PetExpItemCount(PetExpItem.Small));
            Assert.AreEqual(5, data.PetSaleCount);

            now[0] = new DateTime(2026, 12, 16, 0, 0, 1); // 매일 0시 초기화
            Assert.AreEqual(5, limit.Remaining);
            Assert.AreEqual(PetSaleResult.Ok, PetExpSaleRules.TryBuy(bag, wallet, limit, PetExpItem.Small));
            Assert.AreEqual(1, data.PetSaleCount);
        }

        [Test]
        public void PetSale_NotEnoughGold_DoesNotUseUpTheDailyCount()
        {
            var (limit, data, _, _) = PetLimit(new DateTime(2026, 12, 15, 10, 0, 0));
            var bag = new Inventory { Gold = 199_999 };
            var wallet = new CosmeticCollection();
            Assert.AreEqual(PetSaleResult.NotEnoughGold, PetExpSaleRules.TryBuy(bag, wallet, limit, PetExpItem.Small));
            Assert.AreEqual(199_999, bag.Gold);
            Assert.AreEqual(0, wallet.PetExpItemCount(PetExpItem.Small));
            Assert.AreEqual(5, limit.Remaining);
            Assert.AreEqual(0, data.PetSaleCount);
        }

        [Test]
        public void PetSale_AccountDaily_CarriesTheCounter()
        {
            var daily = JsonUtility.FromJson<ProjectJ.Core.Account.AccountDaily>("{\"PetSaleDayKey\":\"20261215\",\"PetSaleCount\":3}");
            Assert.AreEqual("20261215", daily.PetSaleDayKey);
            Assert.AreEqual(3, daily.PetSaleCount);
            var old = JsonUtility.FromJson<ProjectJ.Core.Account.AccountDaily>("{\"ScrollCrafted\":2}");
            Assert.AreEqual(0, old.PetSaleCount, "구 daily.json");
        }

        // ---------- 측정: 사냥 속도 · EXP 영향 (계산) ----------

        private static readonly ClassId[] Classes =
            { ClassId.Bulwark, ClassId.BladeDancer, ClassId.Astromancer, ClassId.Tracker, ClassId.Wellkeeper };
        private static readonly int[] Levels = { 30, 45, 60, 75, 90 };

        /// <summary>Seconds to kill a same-level spot monster (basic attacks), with 단련 <paramref name="steps"/> on 공격력.</summary>
        private static float KillSeconds(ClassId cls, int level, int steps)
        {
            var m = GearBalance.SpotMonster(level);
            var h = GearBalance.FieldHunter(cls, level);
            h.Attack *= 1f + PilgrimTraining.Bonus(steps);
            var target = m.Stats;
            target.Evasion += m.EffectiveEvasion;
            return m.Stats.MaxHealth / Mathf.Max(0.01f, GearBalance.ExpectedHit(h, target, true) / Mathf.Max(0.05f, h.AttackInterval));
        }

        /// <summary>Same-level monster hits survived, with 방어력 and 최대 HP of 단련 <paramref name="steps"/>.</summary>
        private static float HitsToDie(ClassId cls, int level, int steps)
        {
            var m = GearBalance.SpotMonster(level);
            var h = GearBalance.FieldHunter(cls, level);
            float b = PilgrimTraining.Bonus(steps);
            h.Defense *= 1f + b;
            var attacker = m.Stats;
            attacker.CritChance = 0f;
            return h.MaxHealth * (1f + b) / Mathf.Max(1f, GearBalance.ExpectedHit(attacker, h, true));
        }

        [Test, Explicit("Writes Logs/training-measure.md; run on demand")]
        public void Measure_TrainingEffectOnHuntingSpeed_WritesReport()
        {
            var sb = new StringBuilder();
            sb.AppendLine("# 순례 단련 — 사냥 속도 · EXP 영향 측정 (EditMode 계산)");
            sb.AppendLine();
            sb.AppendLine("- 기준: `GearBalance` 필드 사냥꾼(고급 장비 12칸) vs 같은 레벨 사냥터 몬스터, 기본공격 기대 피해. 단련은 필드 몬스터 대상 공격력(+x%, 기본 공격력 스탯) · 방어력 · 최대 HP");
            sb.AppendLine("- 단련 수준 = 그 레벨에서 살 수 있는 최대 단계 (Lv.30 20 · Lv.45 40 · Lv.60 60 · Lv.75 80 · Lv.90 100), 비교 = 0단계");
            sb.AppendLine("- EXP/시간 변화는 처치 속도 비례의 이론 상한(이동 · 리스폰 · 스킬 제외). 레이드 · PvP는 단련 미적용이라 대상 아님");
            sb.AppendLine();
            sb.AppendLine("| Lv | 직업 | 단계 | 처치(s) 0단계 | 처치(s) 단련 | 처치시간 변화 | 시간당 EXP 변화(상한) | 버티는 타수 0단계 | 버티는 타수 단련 | 생존 변화 |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
            foreach (int lv in Levels)
            {
                int steps = Mathf.Min(PilgrimTraining.MaxSteps, (Array.IndexOf(Levels, lv) + 1) * PilgrimTraining.StepsPerBand);
                foreach (var cls in Classes)
                {
                    float t0 = KillSeconds(cls, lv, 0), t1 = KillSeconds(cls, lv, steps);
                    float h0 = HitsToDie(cls, lv, 0), h1 = HitsToDie(cls, lv, steps);
                    Assert.Less(t1, t0, $"{cls} Lv.{lv}: 단련하면 더 빨리 잡는다");
                    Assert.GreaterOrEqual(t1, t0 / (1f + PilgrimTraining.Bonus(steps)) * 0.999f, "공격력 증가율 이상으로 빨라지지 않는다");
                    Assert.Greater(h1, h0, $"{cls} Lv.{lv}: 더 오래 버틴다");
                    sb.AppendLine($"| {lv} | {cls} | {steps} | {t0:0.00} | {t1:0.00} | {(t1 / t0 - 1f) * 100f:+0.0;-0.0}% | {(t0 / t1 - 1f) * 100f:+0.0;-0.0}% | " +
                                  $"{h0:0.#} | {h1:0.#} | {(h1 / h0 - 1f) * 100f:+0.0;-0.0}% |");
                }
            }
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "training-measure.md"));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, sb.ToString());
            TestContext.Out.WriteLine("training measure report: " + path);
        }
    }
}
