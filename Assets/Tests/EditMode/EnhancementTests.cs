using NUnit.Framework;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Items;

namespace ProjectJ.Tests.EditMode
{
    public class EnhancementTests
    {
        private sealed class FixedRandom : IRandomSource
        {
            public float Value;
            public FixedRandom(float value) => Value = value;
            public float NextFloat() => Value;
        }

        private static ItemInstance Sword(int enhance = 0, int level = 1) => new ItemInstance
        {
            Uid = ItemUid.Next(), Name = "검", SlotType = ItemSlotType.Weapon, ItemLevel = level,
            MainStat = ItemStat.Attack, MainValue = 20f, Enhance = enhance,
        };

        private static Inventory Rich() => new Inventory { Gold = 1_000_000, Shards = 10_000, RiftCores = 10_000 };

        [Test]
        public void Table_HasFifteenStages_WithFallingChance_AndCoresFromPlus11()
        {
            float previous = 1.01f;
            for (int lv = 0; lv < Enhancement.MaxLevel; lv++)
            {
                var s = Enhancement.StepFor(lv, 1);
                Assert.AreEqual(lv + 1, s.TargetLevel);
                Assert.LessOrEqual(s.BaseChance, previous);
                Assert.Greater(s.BaseChance, 0f);
                Assert.AreEqual(s.TargetLevel >= 11, s.Cores > 0, $"+{s.TargetLevel} cores");
                previous = s.BaseChance;
            }
            Assert.Throws<System.ArgumentOutOfRangeException>(() => Enhancement.StepFor(Enhancement.MaxLevel, 1));
        }

        [Test]
        public void GoldCost_ScalesWithItemLevel()
        {
            Assert.AreEqual(50, Enhancement.StepFor(0, 1).Gold);
            Assert.AreEqual(73, Enhancement.StepFor(0, 10).Gold); // 50 × 1.45 = 72.5 → 73
        }

        [Test]
        public void MainMultiplier_TieredBonuses()
        {
            Assert.AreEqual(1f, Enhancement.MainMultiplier(0), 1e-5);
            Assert.AreEqual(1.25f, Enhancement.MainMultiplier(5), 1e-5);
            Assert.AreEqual(1.65f, Enhancement.MainMultiplier(10), 1e-5);
            Assert.AreEqual(2.25f, Enhancement.MainMultiplier(15), 1e-5);
            Assert.AreEqual(33f, Sword(enhance: 10).EffectiveMainValue); // 20 × 1.65
        }

        [Test]
        public void Success_RaisesLevel_ConsumesCost_ResetsPity()
        {
            var bag = Rich();
            var item = Sword(enhance: 4);
            item.EnhanceFailures = 2;
            var step = Enhancement.StepFor(4, 1);

            Assert.AreEqual(EnhanceOutcome.Success, Enhancement.Attempt(item, bag, new FixedRandom(0f)));
            Assert.AreEqual(5, item.Enhance);
            Assert.AreEqual(0, item.EnhanceFailures);
            Assert.AreEqual(1_000_000 - step.Gold, bag.Gold);
            Assert.AreEqual(10_000 - step.Shards, bag.Shards);
        }

        [Test]
        public void Failure_KeepsItem_ConsumesCost_AndRaisesNextChance()
        {
            var bag = Rich();
            var item = Sword(enhance: 9); // +10: 30%
            var step = Enhancement.StepFor(9, 1);
            float before = step.ChanceWith(item.EnhanceFailures);

            Assert.AreEqual(EnhanceOutcome.Failed, Enhancement.Attempt(item, bag, new FixedRandom(0.99f)));
            Assert.AreEqual(9, item.Enhance, "no downgrade, no destruction");
            Assert.AreEqual(1, item.EnhanceFailures);
            Assert.AreEqual(1_000_000 - step.Gold, bag.Gold);
            Assert.Greater(step.ChanceWith(item.EnhanceFailures), before);
            Assert.AreEqual(0.39f, step.ChanceWith(1), 1e-5); // 30% + 30% × 30%
        }

        [TestCase(0)]
        [TestCase(9)]
        [TestCase(14)]
        public void Pity_GuaranteesSuccess_WithinCeiling(int fromLevel)
        {
            var bag = Rich();
            var item = Sword(enhance: fromLevel);
            var step = Enhancement.StepFor(fromLevel, 1);
            var worst = new FixedRandom(0.999999f); // fails whenever chance < 100%

            int attempts = 0;
            while (item.Enhance == fromLevel)
            {
                var outcome = Enhancement.Attempt(item, bag, worst);
                Assert.That(outcome, Is.EqualTo(EnhanceOutcome.Failed).Or.EqualTo(EnhanceOutcome.Success));
                attempts++;
                Assert.LessOrEqual(attempts, step.GuaranteedAfter + 1, "pity ceiling exceeded");
            }
            Assert.AreEqual(fromLevel + 1, item.Enhance);
            Assert.AreEqual(1f, step.ChanceWith(step.GuaranteedAfter));
        }

        [Test]
        public void NotEnoughMaterials_ConsumesNothing()
        {
            var item = Sword();
            var poor = new Inventory { Gold = 10, Shards = 5 };
            Assert.AreEqual(EnhanceOutcome.NotEnoughGold, Enhancement.Attempt(item, poor, new FixedRandom(0f)));
            Assert.AreEqual(10, poor.Gold);
            Assert.AreEqual(5, poor.Shards);

            var noShards = new Inventory { Gold = 1000, Shards = 0 };
            Assert.AreEqual(EnhanceOutcome.NotEnoughShards, Enhancement.Attempt(item, noShards, new FixedRandom(0f)));

            var noCores = new Inventory { Gold = 1_000_000, Shards = 1000, RiftCores = 0 };
            Assert.AreEqual(EnhanceOutcome.NotEnoughCores, Enhancement.Attempt(Sword(enhance: 10), noCores, new FixedRandom(0f)));
            Assert.AreEqual(1_000_000, noCores.Gold);
            Assert.AreEqual(0, item.Enhance);
        }

        [Test]
        public void MaxLevel_CannotEnhanceFurther()
        {
            var bag = Rich();
            var item = Sword(enhance: Enhancement.MaxLevel);
            Assert.AreEqual(EnhanceOutcome.MaxLevel, Enhancement.Attempt(item, bag, new FixedRandom(0f)));
            Assert.AreEqual(1_000_000, bag.Gold);
        }

        [Test]
        public void EnhancedItem_AddsEffectiveMainToBonus_AndShowsInName()
        {
            var item = Sword(enhance: 5);
            var bonus = new StatBonus();
            item.AddTo(ref bonus);
            Assert.AreEqual(25f, bonus[ItemStat.Attack]);
            StringAssert.StartsWith("+5 ", item.DisplayName);
        }
    }
}
