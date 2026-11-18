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
            BasePrimary = new PrimaryStats(10, 10, 0, 10, 10, 10),
            GrowthPerLevel = new PrimaryStats(1.5f, 0.5f, 0f, 1f, 0f, 0f),
            AttackPerStrength = 2f,
            AttackPerAgility = 1f,
            AttackPerIntelligence = 0f,
            HealthPerLevel = 20f,
        };

        [Test]
        public void PrimaryAt_FloorsAccumulatedGrowth_AndAddsAllocated()
        {
            var p = StatFormula.PrimaryAt(Profile(), 4, new PrimaryStats(2, 0, 0, 0, 0, 0)); // 3 level steps
            Assert.AreEqual(10 + 4 + 2, p.Strength);   // 10 + floor(4.5) + 2
            Assert.AreEqual(11, p.Agility);            // 10 + floor(1.5)
            Assert.AreEqual(13, p.Vitality);
        }

        [Test]
        public void Derive_AppliesSharedAndClassRules()
        {
            var primary = new PrimaryStats(10, 10, 0, 10, 0, 25);
            var s = StatFormula.Derive(Profile(), 3, primary);
            Assert.AreEqual(100f + 10 * 10f + 2 * 20f, s.MaxHealth, 1e-3);
            Assert.AreEqual(10f + 10 * 2f + 10 * 1f + 2 * 1f, s.Attack, 1e-3);
            Assert.AreEqual(5f + 10 * 0.4f, s.Defense, 1e-3);
            Assert.AreEqual(0.1f + 25 * 0.004f, s.CritChance, 1e-4);
            Assert.AreEqual(1f / 1.05f, s.AttackInterval, 1e-4);
            Assert.AreEqual(4f, s.MoveSpeed); // untouched
        }

        [Test]
        public void Derive_CapsCritChance()
        {
            var s = StatFormula.Derive(Profile(), 1, new PrimaryStats(0, 0, 0, 0, 0, 1000));
            Assert.AreEqual(StatFormula.MaxCritChance, s.CritChance, 1e-5);
        }

        [Test]
        public void HealPower_ScalesWithSpirit()
        {
            Assert.AreEqual(1.2f, StatFormula.HealPower(new PrimaryStats(0, 0, 0, 0, 10, 0)), 1e-5);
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
            Assert.AreEqual(2 * LevelCurve.StatPointsPerLevel, p.FreePoints);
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

        [Test]
        public void Allocate_SpendsPoints_AndResetRefunds()
        {
            var p = new CharacterProgress { FreePoints = 2 };
            Assert.IsTrue(p.TryAllocate(PrimaryStat.Luck));
            Assert.IsTrue(p.TryAllocate(PrimaryStat.Luck));
            Assert.IsFalse(p.TryAllocate(PrimaryStat.Strength));
            Assert.AreEqual(2f, p.Allocated.Luck);
            p.ResetAllocation();
            Assert.AreEqual(2, p.FreePoints);
            Assert.AreEqual(0f, p.Allocated.Luck);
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
