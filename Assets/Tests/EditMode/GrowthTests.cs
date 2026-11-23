using NUnit.Framework;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Growth;

namespace ProjectJ.Tests.EditMode
{
    public class GrowthTests
    {
        private static ClassGrowthProfile Profile() => new ClassGrowthProfile
        {
            BaseCombat = new CombatStats
            {
                MaxHealth = 100f, Attack = 10f, Defense = 5f, CritChance = 0.1f, CritMultiplier = 1.5f,
                MoveSpeed = 4f, AttackRange = 1.5f, AttackInterval = 1f,
            },
            AttackPerLevel = 3f,
            DefensePerLevel = 0.5f,
            HealthPerLevel = 20f,
            BaseMana = 60f,
            ManaPerLevel = 8f,
            AccuracyPerLevel = 2f,
            EvasionPerLevel = 3f,
            BaseHealPower = 1.1f,
            HealPowerPerLevel = 0.05f,
        };

        /// <summary>GDD §5: no stat points — 공격 / 방어 / HP / MP / 명중 / 회피 grow by level; crit and speed stay.</summary>
        [Test]
        public void Derive_GrowsOnlyTheBasicsByLevel()
        {
            var s = StatFormula.Derive(Profile(), 3); // 2 level steps
            Assert.AreEqual(100f + 2 * 20f, s.MaxHealth, 1e-3);
            Assert.AreEqual(10f + 2 * 3f, s.Attack, 1e-3);
            Assert.AreEqual(5f + 2 * 0.5f, s.Defense, 1e-3);
            Assert.AreEqual(0.004f, s.Accuracy, 1e-5, "2 × 2 rating = 0.4%");
            Assert.AreEqual(0.006f, s.Evasion, 1e-5);
            Assert.AreEqual(0.1f, s.CritChance, 1e-5, "crit doesn't grow");
            Assert.AreEqual(1f, s.AttackInterval, 1e-5, "speed doesn't grow");
            Assert.AreEqual(4f, s.MoveSpeed);
            Assert.AreEqual(60f + 2 * 8f, StatFormula.MaxMana(Profile(), 3), 1e-3);
            Assert.AreEqual(1.1f + 2 * 0.05f, StatFormula.HealPower(Profile(), 3), 1e-4);
        }

        [Test]
        public void Derive_AddsEquipment_AndCapsCritChance()
        {
            var bonus = new ProjectJ.Core.Items.StatBonus();
            bonus.Add(ProjectJ.Core.Items.ItemStat.Attack, 7f);
            bonus.Add(ProjectJ.Core.Items.ItemStat.Crit, 10000f);
            bonus.Add(ProjectJ.Core.Items.ItemStat.MaxMana, 15f);
            bonus.Add(ProjectJ.Core.Items.ItemStat.HealPowerPct, 20f);
            var s = StatFormula.Derive(Profile(), 1, bonus);
            Assert.AreEqual(17f, s.Attack, 1e-3);
            Assert.AreEqual(StatFormula.MaxCritChance, s.CritChance, 1e-5);
            Assert.AreEqual(75f, StatFormula.MaxMana(Profile(), 1, bonus), 1e-3);
            Assert.AreEqual(1.3f, StatFormula.HealPower(Profile(), 1, bonus), 1e-4);
        }

        [Test]
        public void LevelCurve_IsIncreasing_AndZeroAtMax()
        {
            Assert.Greater(LevelCurve.ExpToNext(1), 0);
            for (int lv = 1; lv < LevelCurve.MaxLevel - 1; lv++)
                Assert.Less(LevelCurve.ExpToNext(lv), LevelCurve.ExpToNext(lv + 1));
            Assert.AreEqual(0, LevelCurve.ExpToNext(LevelCurve.MaxLevel));
        }

        /// <summary>
        /// GDD §5 성장 속도: 20 hours of auto-hunting a day (raids and quests on top), Lv.30 in 3 days with a 노말/매직 body
        /// costume, Lv.90 in about 400 days with a 신화 one — fast at first, every level a little longer than the last.
        /// </summary>
        [Test]
        public void GrowthPace_Lv30In3Days_Lv90In400Days_SlowlyLonger()
        {
            Assert.AreEqual(3.0, GrowthPace.DaysTo(30), 0.01);
            Assert.AreEqual(400.0, GrowthPace.DaysTo(90), 0.5);
            Assert.Less(GrowthPace.HoursToNext(1) * 60.0, 5.0, "Lv.1 takes a few minutes");
            Assert.Less(GrowthPace.DaysTo(10), 0.25, "Lv.10 the same session");
            for (int lv = 2; lv < LevelCurve.MaxLevel; lv++)
                Assert.Greater(GrowthPace.HoursToNext(lv), GrowthPace.HoursToNext(lv - 1), $"Lv.{lv}");
            Assert.Less(GrowthPace.HoursToNext(30) / GrowthPace.HoursToNext(29), 1.5, "no wall at Lv.30");

            // Per-kill EXP climbs every level: 12 at Lv.1 → 70,000 at Lv.80 (105,000 with 신화 +50%), then +3% a level.
            Assert.AreEqual(12, MonsterCurve.Exp(1));
            Assert.AreEqual(70000, MonsterCurve.Exp(80));
            Assert.AreEqual(105000.0, MonsterCurve.Exp(80) * (1.0 + GrowthPace.LateExpBonus), 0.5);
            for (int lv = 2; lv < LevelCurve.MaxLevel; lv++) Assert.Greater(MonsterCurve.Exp(lv), MonsterCurve.Exp(lv - 1), $"Lv.{lv}");
            Assert.Greater(LevelCurve.ExpToNext(89), (long)int.MaxValue, "late levels need more than an int holds");

            // The EXP table carries the pace: hunting EXP/hour × hours ÷ hunting share.
            foreach (int lv in new[] { 1, 15, 29, 30, 60, 89 })
                Assert.AreEqual(GrowthPace.HuntExpPerHour(lv) * GrowthPace.HoursToNext(lv) / GrowthPace.HuntShare,
                    LevelCurve.ExpToNext(lv), 1.0, $"Lv.{lv}");
            Assert.AreEqual(1.5, GrowthPace.HuntExpPerHour(60) / (MonsterCurve.Exp(60) * 360.0), 1e-9, "신화 +50% from Lv.30");
            Assert.AreEqual(1.25, GrowthPace.HuntExpPerHour(20) / (MonsterCurve.Exp(20) * 360.0), 1e-9, "노말/매직 +25% before");
        }

        [Test]
        public void AddExp_LevelsUpMultipleTimes_CarryingRemainder()
        {
            var p = new CharacterProgress();
            long need = LevelCurve.ExpToNext(1) + LevelCurve.ExpToNext(2);
            int gained = p.AddExp(need + 5);
            Assert.AreEqual(2, gained);
            Assert.AreEqual(3, p.Level);
            Assert.AreEqual(5, p.Exp);
        }

        [Test]
        public void AddExp_StopsAtMaxLevel()
        {
            var p = new CharacterProgress();
            p.AddExp(long.MaxValue);
            Assert.AreEqual(LevelCurve.MaxLevel, p.Level);
            Assert.AreEqual(0, p.Exp);
            Assert.AreEqual(1f, p.ExpFraction);
            Assert.AreEqual(0, p.AddExp(100));
        }

        [TestCase(1, 1, 100)]
        [TestCase(1, 4, 100)]   // within 3 levels: full
        [TestCase(1, 5, 80)]    // 4 below: -20%
        [TestCase(1, 20, 10)]   // floor 10%
        [TestCase(5, 1, 120)]   // 4 above: +20% cap
        [TestCase(3, 1, 110)]
        public void ExpReward_ScalesByLevelGap(int monsterLevel, int playerLevel, int expected)
        {
            Assert.AreEqual(expected, ExpReward.Scale(100, monsterLevel, playerLevel));
        }
    }
}
