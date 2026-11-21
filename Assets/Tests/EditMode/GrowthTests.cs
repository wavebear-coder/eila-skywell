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
            Assert.AreEqual(60, LevelCurve.ExpToNext(1));
            for (int lv = 1; lv < LevelCurve.MaxLevel - 1; lv++)
                Assert.Less(LevelCurve.ExpToNext(lv), LevelCurve.ExpToNext(lv + 1));
            Assert.AreEqual(0, LevelCurve.ExpToNext(LevelCurve.MaxLevel));
        }

        [Test]
        public void AddExp_LevelsUpMultipleTimes_CarryingRemainder()
        {
            var p = new CharacterProgress();
            int need = LevelCurve.ExpToNext(1) + LevelCurve.ExpToNext(2);
            int gained = p.AddExp(need + 5);
            Assert.AreEqual(2, gained);
            Assert.AreEqual(3, p.Level);
            Assert.AreEqual(5, p.Exp);
        }

        [Test]
        public void AddExp_StopsAtMaxLevel()
        {
            var p = new CharacterProgress();
            p.AddExp(int.MaxValue / 2);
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
