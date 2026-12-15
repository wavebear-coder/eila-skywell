using NUnit.Framework;
using ProjectJ.Core.Balance;
using ProjectJ.Core.Growth;
using ProjectJ.Core.Items;
using ProjectJ.Core.Save;
using UnityEngine;

namespace ProjectJ.Tests.EditMode
{
    public class SaveTests
    {
        private static ItemInstance Item(long uid, ItemSlotType slot = ItemSlotType.Weapon) => new ItemInstance
        {
            Uid = uid, TemplateId = "t", Name = "x", SlotType = slot, ItemLevel = 3, MainStat = ItemStat.Attack, MainValue = 9f,
        };

        private static SaveData Sample()
        {
            var data = new SaveData { LastClass = 3, LockoutWeekKey = "20261116", LockoutClears = 2 };
            data.Bag.Gold = 1234;
            data.Bag.Shards = 56;
            data.Bag.RiftCores = 7;
            var sword = Item(10);
            sword.Enhance = 6;
            sword.EnhanceFailures = 2;
            sword.Options.Add(new ItemOption(ItemStat.Crit, 2.5f));
            data.Bag.Items.Add(sword);
            var cls = data.GetOrAddClass(1);
            cls.Progress.Level = 12;
            cls.Progress.Exp = 40;
            var helm = Item(11, ItemSlotType.Helmet);
            helm.SetId = ItemSets.RiftLord;
            cls.Equipment.Add(new EquippedItem { Slot = (int)EquipSlot.Helmet, Item = helm });
            return data;
        }

        [Test]
        public void JsonRoundTrip_KeepsEverything()
        {
            var json = JsonUtility.ToJson(Sample());
            var back = JsonUtility.FromJson<SaveData>(json);
            Assert.AreEqual(SaveCheck.Ok, SaveRules.Migrate(back));
            SaveRules.Sanitize(back);

            Assert.AreEqual(3, back.LastClass);
            Assert.AreEqual(1234, back.Bag.Gold);
            Assert.AreEqual(7, back.Bag.RiftCores);
            Assert.AreEqual(1, back.Bag.Items.Count);
            var sword = back.Bag.Items[0];
            Assert.AreEqual(6, sword.Enhance);
            Assert.AreEqual(2, sword.EnhanceFailures);
            Assert.AreEqual(ItemStat.Crit, sword.Options[0].Stat);
            Assert.AreEqual(2.5f, sword.Options[0].Value);
            Assert.IsNull(sword.SetId);

            var cls = back.FindClass(1);
            Assert.AreEqual(12, cls.Progress.Level);
            var equipment = SaveRules.ToEquipment(cls);
            Assert.AreEqual(11, equipment[EquipSlot.Helmet].Uid);
            Assert.AreEqual(ItemSets.RiftLord, equipment[EquipSlot.Helmet].SetId);
            Assert.AreEqual(11, back.LastItemUid);
            Assert.AreEqual("20261116", back.LockoutWeekKey);
        }

        [Test]
        public void Sanitize_ClampsAndDropsBadEntries()
        {
            var data = Sample();
            data.Bag.Gold = -5;
            data.Bag.Capacity = 3;
            data.Bag.Items.Add(new ItemInstance()); // JsonUtility "null" item
            data.Bag.Items.Add(Item(10));           // duplicate uid
            var over = Item(20);
            over.Enhance = 99;
            data.Bag.Items.Add(over);
            var cls = data.FindClass(1);
            cls.Progress.Level = 999;
            cls.Equipment.Add(new EquippedItem { Slot = (int)EquipSlot.Boots, Item = Item(21, ItemSlotType.Weapon) }); // wrong slot
            cls.Equipment.Add(new EquippedItem { Slot = 42, Item = Item(22) });                                      // bad slot
            data.Classes.Add(new ClassSave { ClassId = 1 });                                                         // duplicate class

            SaveRules.Sanitize(data);

            Assert.AreEqual(0, data.Bag.Gold);
            Assert.AreEqual(Inventory.DefaultCapacity, data.Bag.Capacity);
            Assert.AreEqual(2, data.Bag.Items.Count);
            Assert.AreEqual(Enhancement.MaxLevel, data.Bag.Items[1].Enhance);
            Assert.AreEqual(LevelCurve.MaxLevel, cls.Progress.Level);
            Assert.AreEqual(0, cls.Progress.Exp);
            Assert.AreEqual(1, cls.Equipment.Count);
            Assert.AreEqual(1, data.Classes.Count);
            Assert.AreEqual(20, data.LastItemUid);
        }

        [Test]
        public void Migrate_RejectsNewerVersion()
        {
            var data = new SaveData { Version = SaveData.CurrentVersion + 1 };
            Assert.AreEqual(SaveCheck.FromNewerVersion, SaveRules.Migrate(data));
            var old = new SaveData { Version = 0 };
            Assert.AreEqual(SaveCheck.Ok, SaveRules.Migrate(old));
            Assert.AreEqual(SaveData.CurrentVersion, old.Version);
        }

        // ---------- 골드 long (feat/gold-long) ----------

        [Test]
        public void AddCurrency_NearIntMax_DoesNotWrapToZero()
        {
            var bag = new Inventory { Gold = int.MaxValue - 10 };
            bag.AddCurrency(100, 0);
            Assert.AreEqual((long)int.MaxValue + 90, bag.Gold);
            bag.AddCurrency(int.MaxValue, 0);
            Assert.AreEqual((long)int.MaxValue * 2 + 90, bag.Gold);
        }

        [Test]
        public void AddCurrency_SaturatesAtLongMax_AndNeverGoesNegative()
        {
            var bag = new Inventory { Gold = long.MaxValue - 5 };
            bag.AddCurrency(100, 0);
            Assert.AreEqual(long.MaxValue, bag.Gold);
            bag.Gold = 50;
            bag.AddCurrency(-1000, 0);
            Assert.AreEqual(0, bag.Gold);
        }

        [Test]
        public void SpendAndTrySpend_WorkAboveIntRange()
        {
            long big = 5_000_000_000L;
            var bag = new Inventory { Gold = big };
            Assert.IsTrue(bag.TrySpendGold(3_000_000_000L));
            Assert.AreEqual(2_000_000_000L, bag.Gold);
            Assert.IsFalse(bag.TrySpendGold(2_000_000_001L));
            bag.Spend(1_999_999_999L, 0, 0);
            Assert.AreEqual(1, bag.Gold);
            bag.Spend(long.MaxValue, 0, 0);
            Assert.AreEqual(0, bag.Gold);
        }

        [Test]
        public void SaturatingAdd_Boundaries()
        {
            Assert.AreEqual(0, Inventory.SaturatingAdd(100, long.MinValue));
            Assert.AreEqual(0, Inventory.SaturatingAdd(-5, long.MinValue + 1));
            Assert.AreEqual(long.MaxValue, Inventory.SaturatingAdd(long.MaxValue, long.MaxValue));
            Assert.AreEqual(7, Inventory.SaturatingAdd(10, -3));
        }

        [Test]
        public void Spend_IgnoresNegativeAndZeroGold()
        {
            var bag = new Inventory { Gold = 100 };
            bag.Spend(-5, 0, 0);
            Assert.AreEqual(100, bag.Gold);
            bag.Spend(long.MinValue, 0, 0);
            Assert.AreEqual(100, bag.Gold);
        }

        [Test]
        public void Sell_NearLongMax_Saturates()
        {
            var bag = new Inventory { Gold = long.MaxValue - 1 };
            bag.Items.Add(Item(1));
            Assert.IsTrue(bag.Sell(1));
            Assert.AreEqual(long.MaxValue, bag.Gold);
        }

        [Test]
        public void Json_GoldAboveIntMax_RoundTrips()
        {
            var data = new SaveData();
            data.Bag.Gold = 9_876_543_210L;
            var back = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data));
            Assert.AreEqual(9_876_543_210L, back.Bag.Gold);
        }

        [Test]
        public void Migrate_V5IntGoldSave_LoadsAndBumpsVersion()
        {
            // v5 저장: 골드가 int 범위 숫자로 저장됨.
            var old = JsonUtility.FromJson<SaveData>("{\"Version\":5,\"Bag\":{\"Gold\":2147483647,\"Shards\":3}}");
            Assert.AreEqual(SaveCheck.Ok, SaveRules.Migrate(old));
            SaveRules.Sanitize(old);
            Assert.AreEqual(SaveData.CurrentVersion, old.Version);
            Assert.AreEqual(6, SaveData.CurrentVersion);
            Assert.AreEqual((long)int.MaxValue, old.Bag.Gold);
            Assert.AreEqual(3, old.Bag.Shards);
        }

        [Test]
        public void Sanitize_NegativeGold_BecomesZero()
        {
            var data = new SaveData();
            data.Bag.Gold = -5;
            SaveRules.Sanitize(data);
            Assert.AreEqual(0, data.Bag.Gold);
        }

        [Test]
        public void LockoutStore_WritesThroughAndMarksDirty()
        {
            var data = new SaveData();
            int changes = 0;
            var store = new SaveLockoutStore(data, () => changes++);
            store.WeekKey = "20261116";
            store.Clears = 2;
            Assert.AreEqual("20261116", data.LockoutWeekKey);
            Assert.AreEqual(2, data.LockoutClears);
            Assert.AreEqual(2, changes);
        }

        // ---------- balance math ----------

        [Test]
        public void ExpectedAttempts_AreBetweenOneAndCeiling_AndBeatNoPity()
        {
            Assert.AreEqual(1.0, BalanceMath.ExpectedAttempts(Enhancement.StepFor(0, 1)), 1e-9);
            for (int lv = 1; lv < Enhancement.MaxLevel; lv++)
            {
                var step = Enhancement.StepFor(lv, 1);
                double e = BalanceMath.ExpectedAttempts(step);
                Assert.GreaterOrEqual(e, 1.0);
                Assert.LessOrEqual(e, step.GuaranteedAfter + 1);
                Assert.Less(e, 1.0 / step.BaseChance, $"+{step.TargetLevel}: pity must help");
            }
        }

        [Test]
        public void ExpectedAttempts_MatchesHandComputedCase()
        {
            // 50% base, pity 50% → second attempt guaranteed: E = 1 + 0.5 = 1.5
            var step = new EnhanceStep(1, 0.5f, 0.5f, 0, 0, 0);
            Assert.AreEqual(1.5, BalanceMath.ExpectedAttempts(step), 1e-9);
        }
    }
}
