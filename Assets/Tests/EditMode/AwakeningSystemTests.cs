using NUnit.Framework;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Growth;
using ProjectJ.Gameplay;
using UnityEngine;

namespace ProjectJ.Tests.EditMode
{
    /// <summary>각성 · 스킬 확장 ④: quest opening, +5%/차, CombatPower, names, 각성의 시험 hand calculation.</summary>
    public class AwakeningSystemTests
    {
        [TestCase(29, 0, 0)]
        [TestCase(30, 0, 1)]
        [TestCase(60, 0, 1)]
        [TestCase(49, 1, 0)]
        [TestCase(50, 1, 2)]
        [TestCase(70, 2, 0)]
        public void PendingStage_OpensByLevel_SecondAfterFirst(int level, int done, int pending) =>
            Assert.AreEqual(pending, AwakeningRules.PendingStage(new CharacterProgress { Level = level, Awakening = done }));

        [Test]
        public void Stats_GainFivePercentPerStage()
        {
            var s = new CombatStats { Attack = 100f, Defense = 50f, MaxHealth = 1000f };
            AwakeningRules.ApplyStats(ref s, 2);
            Assert.AreEqual((110f, 55f, 1100f), (Mathf.Round(s.Attack), Mathf.Round(s.Defense), Mathf.Round(s.MaxHealth)));
        }

        [Test]
        public void CombatPower_CountsAwakening()
        {
            foreach (var cls in DefaultContent.AllClasses)
            {
                var profile = DefaultContent.CreateClass(cls).ToProfile();
                var gear = GearBalance.FieldLoadout(cls, 50, ProjectJ.Core.Items.ItemGrade.Rare, 50).Slots;
                float none = GearBalance.CombatPower(profile, 50, gear, 0, cls);
                float first = GearBalance.CombatPower(profile, 50, gear, 1, cls);
                float second = GearBalance.CombatPower(profile, 50, gear, 2, cls);
                Assert.Greater(first, none * 1.04f, cls.ToString());
                Assert.Greater(second, first * 1.03f, cls.ToString());
            }
        }

        [Test]
        public void EveryClass_HasTwoNamesAndPassives()
        {
            foreach (var cls in DefaultContent.AllClasses)
                for (int stage = 1; stage <= 2; stage++)
                {
                    Assert.IsNotEmpty(AwakeningCatalog.Name(cls, stage));
                    Assert.IsNotEmpty(AwakeningCatalog.Passive(cls, stage));
                }
        }

        [TestCase(1)]
        [TestCase(2)]
        public void TrialBoss_TakesOneToTwoMinutes_AndCannotOutdamageTheHunter(int stage)
        {
            var report = new System.Text.StringBuilder();
            foreach (var cls in DefaultContent.AllClasses)
            {
                var (kill, basicOnly, survive) = AwakeningTrialController.Estimate(cls, stage);
                report.Append($"{cls}: kill {kill:0}s basicOnly {basicOnly:0}s survive {survive:0}s; ");
            }
            var boss = AwakeningTrialController.CreateBoss(stage);
            report.Append($"boss HP {boss.Stats.MaxHealth:0} ATK {boss.Stats.Attack:0} DEF {boss.Stats.Defense:0} interval {boss.Stats.AttackInterval}");
            Debug.Log($"[Trial {stage}] " + report);
            foreach (var cls in DefaultContent.AllClasses)
            {
                var (kill, _, survive) = AwakeningTrialController.Estimate(cls, stage);
                Assert.That(kill, Is.InRange(60f, 120f), report.ToString());
                Assert.Greater(survive, kill * 1.2f, report.ToString());
            }
        }
    }
}
