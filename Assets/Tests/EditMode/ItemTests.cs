using System.Collections.Generic;
using NUnit.Framework;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Growth;
using ProjectJ.Core.Items;

namespace ProjectJ.Tests.EditMode
{
    public class ItemTests
    {
        /// <summary>Returns the given values in order, then repeats the last one.</summary>
        private sealed class SequenceRandom : IRandomSource
        {
            private readonly float[] _values;
            private int _index;
            public SequenceRandom(params float[] values) => _values = values;
            public float NextFloat() => _values[System.Math.Min(_index++, _values.Length - 1)];
        }

        private static ItemTemplate Sword() => new ItemTemplate
        {
            Id = "sword",
            Name = "검",
            SlotType = ItemSlotType.Weapon,
            MainStat = ItemStat.Attack,
            MainBase = 10f,
            MainPerLevel = 2f,
            OptionPool = new[] { ItemStat.Strength, ItemStat.Agility, ItemStat.CritPct, ItemStat.AttackSpeedPct, ItemStat.Luck },
        };

        private static ItemInstance MakeItem(ItemSlotType type, int level = 1, ItemStat main = ItemStat.Attack, float value = 5f) =>
            new ItemInstance { Uid = ItemUid.Next(), SlotType = type, ItemLevel = level, MainStat = main, MainValue = value, Name = type.ToString() };

        // ---------- generation ----------

        [TestCase(ItemGrade.Worn, 0)]
        [TestCase(ItemGrade.Sturdy, 1)]
        [TestCase(ItemGrade.Shining, 2)]
        [TestCase(ItemGrade.Starlit, 3)]
        [TestCase(ItemGrade.Wellspring, 4)]
        public void Generate_OptionLinesFollowGrade_AndAreDistinct(ItemGrade grade, int lines)
        {
            var item = ItemGenerator.Generate(Sword(), grade, 1, new SystemRandomSource(3));
            Assert.AreEqual(lines, item.Options.Count);
            var seen = new HashSet<ItemStat>();
            foreach (var o in item.Options) Assert.IsTrue(seen.Add(o.Stat), $"duplicate option {o.Stat}");
        }

        [Test]
        public void Generate_MainStatScalesWithLevelAndGrade()
        {
            var worn = ItemGenerator.Generate(Sword(), ItemGrade.Worn, 1, new SequenceRandom(0f));
            var high = ItemGenerator.Generate(Sword(), ItemGrade.Wellspring, 6, new SequenceRandom(0f));
            Assert.AreEqual(10f, worn.MainValue);
            Assert.AreEqual((10f + 2f * 5) * 2f, high.MainValue);
            Assert.AreEqual(6, high.RequiredLevel);
            Assert.AreNotEqual(worn.Uid, high.Uid);
        }

        [Test]
        public void Generate_OptionCountCappedByPoolSize()
        {
            var t = Sword();
            t.OptionPool = new[] { ItemStat.Luck };
            Assert.AreEqual(1, ItemGenerator.Generate(t, ItemGrade.Wellspring, 1, new SystemRandomSource(1)).Options.Count);
        }

        [TestCase(ItemStat.Strength)]
        [TestCase(ItemStat.CritPct)]
        [TestCase(ItemStat.MaxHealth)]
        public void RollOption_StaysWithinRange(ItemStat stat)
        {
            var (min, max, perLevel) = ItemStats.OptionRange(stat);
            var rng = new SystemRandomSource(9);
            for (int i = 0; i < 200; i++)
            {
                float v = ItemGenerator.RollOption(stat, 10, rng);
                Assert.GreaterOrEqual(v, ItemGenerator.Round(stat, min + perLevel * 9) - 0.05f);
                Assert.LessOrEqual(v, ItemGenerator.Round(stat, max + perLevel * 9) + 0.05f);
            }
        }

        // ---------- loot ----------

        [Test]
        public void PickWeighted_RespectsWeights()
        {
            float[] w = { 1f, 0f, 3f };
            Assert.AreEqual(0, LootRoller.PickWeighted(w, new SequenceRandom(0.1f)));  // 0.4 < 1
            Assert.AreEqual(2, LootRoller.PickWeighted(w, new SequenceRandom(0.3f)));  // 1.2 → third
            Assert.AreEqual(2, LootRoller.PickWeighted(w, new SequenceRandom(0.999f)));
            Assert.AreEqual(-1, LootRoller.PickWeighted(new[] { 0f, 0f }, new SequenceRandom(0.5f)));
        }

        [Test]
        public void Roll_GuaranteedItem_UsesMonsterLevel()
        {
            var table = new LootTable
            {
                ItemRolls = 2, ItemChance = 1f, GoldMin = 5, GoldMax = 5,
                Entries = { new LootEntry { TemplateId = "sword", Weight = 1f } },
            };
            var loot = LootRoller.Roll(table, 7, id => id == "sword" ? Sword() : null, new SystemRandomSource(2));
            Assert.AreEqual(2, loot.Items.Count);
            Assert.AreEqual(7, loot.Items[0].ItemLevel);
            Assert.AreEqual(5, loot.Gold);
        }

        [Test]
        public void Roll_ZeroChance_GivesOnlyCurrency()
        {
            var table = new LootTable
            {
                ItemChance = 0f, GoldMin = 1, GoldMax = 3, ShardChance = 0f, ShardMax = 5,
                Entries = { new LootEntry { TemplateId = "sword", Weight = 1f } },
            };
            var rng = new SystemRandomSource(5);
            for (int i = 0; i < 50; i++)
            {
                var loot = LootRoller.Roll(table, 1, _ => Sword(), rng);
                Assert.AreEqual(0, loot.Items.Count);
                Assert.AreEqual(0, loot.Shards);
                Assert.That(loot.Gold, Is.InRange(1, 3));
            }
        }

        [Test]
        public void Roll_UnknownTemplate_IsSkipped()
        {
            var table = new LootTable { ItemChance = 1f, Entries = { new LootEntry { TemplateId = "missing", Weight = 1f } } };
            Assert.IsTrue(LootRoller.Roll(table, 1, _ => null, new SystemRandomSource(1)).IsEmpty);
        }

        // ---------- bag ----------

        [Test]
        public void Inventory_RespectsCapacity_AndSellDismantleGiveCurrency()
        {
            var bag = new Inventory { Capacity = 2 };
            var a = MakeItem(ItemSlotType.Helmet, level: 5);
            var b = MakeItem(ItemSlotType.Boots);
            Assert.IsTrue(bag.TryAdd(a));
            Assert.IsTrue(bag.TryAdd(b));
            Assert.IsFalse(bag.TryAdd(MakeItem(ItemSlotType.Armor)));

            Assert.IsTrue(bag.Sell(a.Uid));
            Assert.AreEqual(a.SellPrice, bag.Gold);
            Assert.IsTrue(bag.Dismantle(b.Uid));
            Assert.AreEqual(b.DismantleShards, bag.Shards);
            Assert.AreEqual(0, bag.Items.Count);
            Assert.IsFalse(bag.Sell(a.Uid));
        }

        // ---------- equipment ----------

        [Test]
        public void Equip_MovesFromBag_AndSwapsPrevious()
        {
            var bag = new Inventory();
            var set = new EquipmentSet();
            var first = MakeItem(ItemSlotType.Weapon, value: 5f);
            var second = MakeItem(ItemSlotType.Weapon, value: 9f);
            bag.TryAdd(first);
            bag.TryAdd(second);

            Assert.AreEqual(EquipResult.Success, set.Equip(bag, first.Uid, 1));
            Assert.AreSame(first, set[EquipSlot.Weapon]);
            Assert.IsNull(bag.Find(first.Uid));

            Assert.AreEqual(EquipResult.Success, set.Equip(bag, second.Uid, 1));
            Assert.AreSame(second, set[EquipSlot.Weapon]);
            Assert.AreSame(first, bag.Find(first.Uid));
            Assert.AreEqual(9f, set.ComputeBonus()[ItemStat.Attack]);
        }

        [Test]
        public void Rings_FillBothSlots()
        {
            var bag = new Inventory();
            var set = new EquipmentSet();
            var r1 = MakeItem(ItemSlotType.Ring, main: ItemStat.CritPct, value: 1f);
            var r2 = MakeItem(ItemSlotType.Ring, main: ItemStat.CritPct, value: 2f);
            bag.TryAdd(r1);
            bag.TryAdd(r2);
            set.Equip(bag, r1.Uid, 1);
            set.Equip(bag, r2.Uid, 1);
            Assert.AreSame(r1, set[EquipSlot.Ring1]);
            Assert.AreSame(r2, set[EquipSlot.Ring2]);
            Assert.AreEqual(3f, set.ComputeBonus()[ItemStat.CritPct], 1e-5);
        }

        [Test]
        public void Equip_RejectsLowLevel_AndWrongSlot()
        {
            var bag = new Inventory();
            var set = new EquipmentSet();
            var item = MakeItem(ItemSlotType.Armor, level: 10);
            bag.TryAdd(item);
            Assert.AreEqual(EquipResult.LevelTooLow, set.Equip(bag, item.Uid, 9));
            Assert.AreEqual(EquipResult.WrongSlot, set.Equip(bag, item.Uid, 10, EquipSlot.Boots));
            Assert.AreEqual(EquipResult.NotFound, set.Equip(bag, -5, 10));
            Assert.AreSame(item, bag.Find(item.Uid));
        }

        [Test]
        public void Unequip_FailsWhenBagFull()
        {
            var bag = new Inventory { Capacity = 1 };
            var set = new EquipmentSet();
            var helmet = MakeItem(ItemSlotType.Helmet);
            bag.TryAdd(helmet);
            set.Equip(bag, helmet.Uid, 1);
            bag.TryAdd(MakeItem(ItemSlotType.Boots));
            Assert.AreEqual(EquipResult.InventoryFull, set.Unequip(bag, EquipSlot.Helmet));
            Assert.AreSame(helmet, set[EquipSlot.Helmet]);
        }

        // ---------- stats ----------

        [Test]
        public void Derive_WithEquipment_AddsPrimaryAndFlatBonuses()
        {
            var profile = new ClassGrowthProfile
            {
                BaseCombat = new CombatStats { MaxHealth = 100f, Attack = 10f, CritChance = 0.1f, AttackInterval = 1f, MoveSpeed = 4f },
                AttackPerStrength = 2f,
            };
            var bonus = new StatBonus();
            bonus.Add(ItemStat.Strength, 5f);
            bonus.Add(ItemStat.Attack, 7f);
            bonus.Add(ItemStat.CritPct, 10f);
            bonus.Add(ItemStat.MoveSpeedPct, 25f);
            bonus.Add(ItemStat.AttackSpeedPct, 100f);

            var s = StatFormula.Derive(profile, 1, default, bonus);
            Assert.AreEqual(10f + 5 * 2f + 7f, s.Attack, 1e-4);
            Assert.AreEqual(0.2f, s.CritChance, 1e-4);
            Assert.AreEqual(5f, s.MoveSpeed, 1e-4);
            Assert.AreEqual(0.5f, s.AttackInterval, 1e-4);
        }
    }
}
