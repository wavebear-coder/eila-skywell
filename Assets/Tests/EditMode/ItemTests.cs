using System.Linq;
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
            OptionPool = new[] { ItemStat.Strength, ItemStat.Agility, ItemStat.Crit, ItemStat.AttackSpeedPct, ItemStat.Luck },
        };

        private static ItemInstance MakeItem(ItemSlotType type, int level = 1, ItemStat main = ItemStat.Attack, float value = 5f) =>
            new ItemInstance { Uid = ItemUid.Next(), SlotType = type, ItemLevel = level, MainStat = main, MainValue = value, Name = type.ToString() };

        // ---------- generation ----------

        // 일반: 노말 0, 매직 1, 고급 2, 영웅+ 3 · 특수: 전설 1, 신화 2
        [TestCase(ItemGrade.Normal, 0, 0)]
        [TestCase(ItemGrade.Magic, 1, 0)]
        [TestCase(ItemGrade.Rare, 2, 0)]
        [TestCase(ItemGrade.Heroic, 3, 0)]
        [TestCase(ItemGrade.Legendary, 3, 1)]
        [TestCase(ItemGrade.Mythic, 3, 2)]
        public void Generate_OptionLinesFollowGrade_AndAreDistinct(ItemGrade grade, int regular, int special)
        {
            var item = ItemGenerator.Generate(Sword(), grade, 1, new SystemRandomSource(3));
            Assert.AreEqual(regular, item.Options.Count(o => !ItemStats.IsSpecial(o.Stat)));
            Assert.AreEqual(special, item.Options.Count(o => ItemStats.IsSpecial(o.Stat)));
            foreach (var o in item.Options.Where(o => ItemStats.IsSpecial(o.Stat)))
                CollectionAssert.Contains(ItemStats.SpecialPool(ItemSlotType.Weapon), o.Stat, "special comes from the slot's pool");
            var seen = new HashSet<ItemStat>();
            foreach (var o in item.Options) Assert.IsTrue(seen.Add(o.Stat), $"duplicate option {o.Stat}");
        }

        [Test]
        public void Generate_MainStatScalesWithLevelAndGrade()
        {
            var worn = ItemGenerator.Generate(Sword(), ItemGrade.Normal, 1, new SequenceRandom(0f));
            var high = ItemGenerator.Generate(Sword(), ItemGrade.Legendary, 6, new SequenceRandom(0f));
            Assert.AreEqual(10f, worn.MainValue);
            Assert.AreEqual((10f + 2f * 5) * 2f, high.MainValue);
            Assert.AreEqual(1, high.RequiredLevel, "착용 레벨 제한 없음");
            Assert.AreNotEqual(worn.Uid, high.Uid);
        }

        [Test]
        public void Generate_FixedTemplateLevel_IgnoresTheMonsterLevel_AndRegularLinesAreFixed()
        {
            var t = Sword();
            t.Level = 20;
            t.OptionPool = new[] { ItemStat.Attack, ItemStat.Crit, ItemStat.Accuracy, ItemStat.Penetration };
            var a = ItemGenerator.Generate(t, ItemGrade.Heroic, 24, new SequenceRandom(0f));
            var b = ItemGenerator.Generate(t, ItemGrade.Heroic, 29, new SequenceRandom(0.99f));
            Assert.AreEqual(20, a.ItemLevel);
            Assert.AreEqual(20, b.ItemLevel);
            Assert.AreEqual(a.MainValue, b.MainValue, "main stat fixed");
            CollectionAssert.AreEqual(a.Options, b.Options, "regular lines fixed (stat and value)");
            // Higher grades keep the lower grade's lines and add one.
            var magic = ItemGenerator.Generate(t, ItemGrade.Magic, 1, new SequenceRandom(0f));
            Assert.AreEqual(magic.Options[0].Stat, a.Options[0].Stat);
            Assert.Greater(a.Options[0].Value, magic.Options[0].Value, "grade raises the same line");
        }

        [Test]
        public void SixGrades_NamedInOrder_StrongerEachStep_AndOldSaveValuesKeepTheirSlot()
        {
            Assert.AreEqual(6, ItemGrades.Count);
            CollectionAssert.AreEqual(new[] { "노말", "매직", "고급", "영웅", "전설", "신화" },
                new[] { ItemGrade.Normal, ItemGrade.Magic, ItemGrade.Rare, ItemGrade.Heroic, ItemGrade.Legendary, ItemGrade.Mythic }
                    .Select(ItemGrades.DisplayName).ToArray());
            for (int g = 1; g < ItemGrades.Count; g++)
                Assert.Greater(ItemGrades.MainMultiplier((ItemGrade)g), ItemGrades.MainMultiplier((ItemGrade)(g - 1)));
            // Saves store the int: 0..4 were 바랜…샘의 and now read as 노말…전설.
            Assert.AreEqual(ItemGrade.Legendary, (ItemGrade)4);
            Assert.AreEqual(ItemGrade.Mythic, ItemGrades.Clamp((ItemGrade)99));
            Assert.AreEqual(ItemGrade.Normal, ItemGrades.Clamp((ItemGrade)(-3)));
        }

        [Test]
        public void DisplayName_IsEnhancePlusName_WithoutGradeWord()
        {
            var item = ItemGenerator.Generate(Sword(), ItemGrade.Heroic, 1, new SystemRandomSource(1));
            Assert.AreEqual("검", item.DisplayName);
            item.Enhance = 3;
            Assert.AreEqual("+3 검", item.DisplayName);
        }

        [Test]
        public void Generate_OptionCountCappedByPoolSize()
        {
            var t = Sword();
            t.OptionPool = new[] { ItemStat.Luck };
            var item = ItemGenerator.Generate(t, ItemGrade.Legendary, 1, new SystemRandomSource(1));
            Assert.AreEqual(1, item.Options.Count(o => !ItemStats.IsSpecial(o.Stat)), "regular lines capped by the template pool");
            Assert.AreEqual(1, item.Options.Count(o => ItemStats.IsSpecial(o.Stat)));
        }

        [TestCase(ItemStat.Strength)]
        [TestCase(ItemStat.Crit)]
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
        public void BagExpansion_ThirtyCrystalsPerSlot_UpTo550()
        {
            Assert.AreEqual(150, Inventory.DefaultCapacity);
            var bag = new Inventory();
            Assert.AreEqual(150, bag.Capacity);
            var wallet = new ProjectJ.Core.Cosmetics.CosmeticCollection();
            wallet.AddCrystals(29);
            Assert.AreEqual(0, bag.Expand(wallet, 1), "샘결정 부족");
            Assert.AreEqual(29, wallet.Crystals);

            wallet.AddCrystals(1 + 300);
            Assert.AreEqual(1, bag.Expand(wallet, 1));
            Assert.AreEqual(151, bag.Capacity);
            Assert.AreEqual(300, wallet.Crystals);
            Assert.AreEqual(10, bag.Expand(wallet, 10));
            Assert.AreEqual(161, bag.Capacity);
            Assert.AreEqual(0, wallet.Crystals);

            bag.Capacity = 545;
            wallet.AddCrystals(1000);
            Assert.AreEqual(5, bag.Expand(wallet, 10), "최대 550칸까지만");
            Assert.AreEqual(550, bag.Capacity);
            Assert.AreEqual(1000 - 5 * 30, wallet.Crystals);
            Assert.AreEqual(0, bag.Expand(wallet, 1));

            var data = new ProjectJ.Core.Save.SaveData { Bag = new Inventory { Capacity = 40 } };
            ProjectJ.Core.Save.SaveRules.Sanitize(data);
            Assert.AreEqual(150, data.Bag.Capacity, "예전 저장(40칸)은 150칸으로");
            data.Bag.Capacity = 9999;
            ProjectJ.Core.Save.SaveRules.Sanitize(data);
            Assert.AreEqual(550, data.Bag.Capacity);
        }

        [Test]
        public void StorageExpansion_StartsAt60_SameCostAndCapAsTheBag()
        {
            var storage = new Storage();
            Assert.AreEqual(60, storage.Capacity);
            var wallet = new ProjectJ.Core.Cosmetics.CosmeticCollection();
            wallet.AddCrystals(330);
            Assert.AreEqual(1, storage.Expand(wallet, 1));
            Assert.AreEqual(10, storage.Expand(wallet, 10));
            Assert.AreEqual(71, storage.Capacity);
            Assert.AreEqual(0, wallet.Crystals);
            Assert.AreEqual(0, storage.Expand(wallet, 1), "샘결정 부족");

            storage.Capacity = 548;
            wallet.AddCrystals(1000);
            Assert.AreEqual(2, storage.Expand(wallet, 10), "최대 550칸까지만");
            Assert.AreEqual(550, storage.Capacity);
            Assert.AreEqual(940, wallet.Crystals);

            var data = new ProjectJ.Core.Save.SaveData { Storage = new Storage { Capacity = 9999 } };
            ProjectJ.Core.Save.SaveRules.Sanitize(data);
            Assert.AreEqual(550, data.Storage.Capacity);
        }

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
            Assert.IsTrue(bag.Dismantle(b.Uid, out int got));
            Assert.That(got, Is.EqualTo(0).Or.EqualTo(1));
            Assert.AreEqual(got, bag.Shards);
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
            var r1 = MakeItem(ItemSlotType.Ring, main: ItemStat.Crit, value: 1f);
            var r2 = MakeItem(ItemSlotType.Ring, main: ItemStat.Crit, value: 2f);
            bag.TryAdd(r1);
            bag.TryAdd(r2);
            set.Equip(bag, r1.Uid, 1);
            set.Equip(bag, r2.Uid, 1);
            Assert.AreSame(r1, set[EquipSlot.Ring1]);
            Assert.AreSame(r2, set[EquipSlot.Ring2]);
            Assert.AreEqual(3f, set.ComputeBonus()[ItemStat.Crit], 1e-5);
        }

        [Test]
        public void Equip_HasNoLevelLimit_ButRejectsWrongSlot()
        {
            var bag = new Inventory();
            var set = new EquipmentSet();
            var item = MakeItem(ItemSlotType.Armor, level: 10);
            bag.TryAdd(item);
            Assert.AreEqual(EquipResult.WrongSlot, set.Equip(bag, item.Uid, 10, EquipSlot.Boots));
            Assert.AreEqual(EquipResult.NotFound, set.Equip(bag, -5, 10));
            Assert.AreSame(item, bag.Find(item.Uid));
            Assert.AreEqual(EquipResult.Success, set.Equip(bag, item.Uid, 1), "Lv.1 can wear an item level 10 piece");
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
        public void Derive_WithEquipment_AddsFlatRatingAndPercentBonuses()
        {
            var profile = new ClassGrowthProfile
            {
                BaseCombat = new CombatStats { MaxHealth = 100f, Attack = 10f, CritChance = 0.1f, AttackInterval = 1f, MoveSpeed = 4f },
            };
            var bonus = new StatBonus();
            bonus.Add(ItemStat.Attack, 7f);
            bonus.Add(ItemStat.Crit, 100f);      // rating: 10 = 1% → +10%
            bonus.Add(ItemStat.MoveSpeed, 100f); // rating: 1 = 0.01 m/s → +1 m/s
            bonus.Add(ItemStat.AttackSpeedPct, 100f);

            var s = StatFormula.Derive(profile, 1, bonus);
            Assert.AreEqual(10f + 7f, s.Attack, 1e-4);
            Assert.AreEqual(0.2f, s.CritChance, 1e-4);
            Assert.AreEqual(5f, s.MoveSpeed, 1e-4);
            Assert.AreEqual(0.5f, s.AttackInterval, 1e-4);
        }
    }
}
