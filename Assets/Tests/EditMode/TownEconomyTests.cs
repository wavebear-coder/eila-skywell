using System.Collections.Generic;
using NUnit.Framework;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Growth;
using ProjectJ.Core.Items;
using ProjectJ.Core.Save;
using UnityEngine;

namespace ProjectJ.Tests.EditMode
{
    /// <summary>Consumable catalog, potion stacks, storage, miss rule, mana formula and save v2.</summary>
    public class TownEconomyTests
    {
        private sealed class CountingRandom : IRandomSource
        {
            private readonly float _value;
            public int Calls;
            public CountingRandom(float value) => _value = value;

            public float NextFloat()
            {
                Calls++;
                return _value;
            }
        }

        private static ItemInstance Item(long uid) => new ItemInstance
        {
            Uid = uid, TemplateId = "t", Name = "x", SlotType = ItemSlotType.Weapon, ItemLevel = 1, MainStat = ItemStat.Attack, MainValue = 5f,
        };

        [Test]
        public void Catalog_HasHpAndFiveGradesPerBuff_BetterGradeIsStrongerLongerPricier()
        {
            var hp = ConsumableCatalog.Find(ConsumableCatalog.HpPotion);
            Assert.IsNotNull(hp);
            Assert.AreEqual(0f, hp.Magnitude, "HP 물약 heals a fixed amount");
            Assert.AreEqual(ConsumableCatalog.HpPotionHeal, hp.Flat);
            Assert.IsNull(ConsumableCatalog.Find("pot_mp"), "no MP 물약");
            Assert.AreEqual(1 + 4 * 5, ConsumableCatalog.All.Count);
            foreach (var kind in new[] { ConsumableKind.Strength, ConsumableKind.Accuracy, ConsumableKind.Evasion, ConsumableKind.Defense })
            {
                for (int grade = 1; grade < 5; grade++)
                {
                    var better = ConsumableCatalog.Find(ConsumableCatalog.BuffId(kind, grade));
                    var worse = ConsumableCatalog.Find(ConsumableCatalog.BuffId(kind, grade + 1));
                    Assert.IsNotNull(better, $"{kind} {grade}");
                    Assert.IsTrue(better.IsBuff);
                    Assert.Greater(better.Magnitude, worse.Magnitude, $"{kind}: grade {grade} stronger than {grade + 1}");
                    Assert.Greater(better.Price, worse.Price);
                    Assert.GreaterOrEqual(better.Duration, worse.Duration);
                }
            }
        }

        [Test]
        public void ShopStock_IsHpAndBuffGrades5To3_Only()
        {
            var stock = ConsumableCatalog.ShopStock;
            Assert.AreEqual(1 + 4 * 3, stock.Count);
            foreach (var def in stock) Assert.IsTrue(!def.IsBuff || def.Grade >= 3, def.Id);
            foreach (var kind in new[] { ConsumableKind.Strength, ConsumableKind.Accuracy, ConsumableKind.Evasion, ConsumableKind.Defense })
            {
                Assert.IsTrue(ConsumableCatalog.Find(ConsumableCatalog.BuffId(kind, 3)).SoldInShop);
                Assert.IsFalse(ConsumableCatalog.Find(ConsumableCatalog.BuffId(kind, 2)).SoldInShop);
                Assert.IsFalse(ConsumableCatalog.Find(ConsumableCatalog.BuffId(kind, 1)).SoldInShop);
            }
        }

        [Test]
        public void RaidPotions_AreGrade2_PlusChanceOfGrade1_Merged()
        {
            // Roll 0.1 → always the first family (힘); final 0.1 < 0.3 → grade 1 drops.
            var got = ConsumableCatalog.RollRaidPotions(new CountingRandom(0.1f), 2, 0.3f);
            Assert.AreEqual(2, got.Count);
            Assert.AreEqual(ConsumableCatalog.BuffId(ConsumableKind.Strength, 2), got[0].Id);
            Assert.AreEqual(2, got[0].Count, "same potion is merged into one stack");
            Assert.AreEqual(ConsumableCatalog.BuffId(ConsumableKind.Strength, 1), got[1].Id);
            foreach (var s in got) Assert.IsFalse(ConsumableCatalog.Find(s.Id).SoldInShop, "raid gives raid-only grades");

            var noLuck = ConsumableCatalog.RollRaidPotions(new CountingRandom(0.9f), 2, 0.3f);
            Assert.AreEqual(1, noLuck.Count, "0.9 ≥ 0.3 → no grade 1");
            Assert.AreEqual(ConsumableCatalog.BuffId(ConsumableKind.Defense, 2), noLuck[0].Id);
            Assert.AreEqual(0, ConsumableCatalog.RollRaidPotions(new CountingRandom(0f), 0, 0f).Count);
        }

        [Test]
        public void Consumables_StackCapAndTake()
        {
            var bag = new Inventory();
            int changes = 0;
            bag.Changed += () => changes++;
            Assert.AreEqual(5, bag.AddConsumable(ConsumableCatalog.HpPotion, 5));
            Assert.AreEqual(5, bag.CountOf(ConsumableCatalog.HpPotion));
            Assert.AreEqual(ConsumableStack.MaxStack - 5, bag.AddConsumable(ConsumableCatalog.HpPotion, 5000));
            Assert.AreEqual(ConsumableStack.MaxStack, bag.CountOf(ConsumableCatalog.HpPotion));
            Assert.AreEqual(0, bag.AddConsumable(ConsumableCatalog.HpPotion, 1), "full stack");

            var bag2 = new Inventory();
            bag2.AddConsumable(ConsumableCatalog.HpPotion, 1);
            Assert.IsTrue(bag2.TryTakeConsumable(ConsumableCatalog.HpPotion));
            Assert.IsFalse(bag2.TryTakeConsumable(ConsumableCatalog.HpPotion));
            Assert.AreEqual(0, bag2.Consumables.Count, "empty stacks are removed");
            Assert.Greater(changes, 0);
            Assert.AreEqual(0, bag.Items.Count, "potions don't use bag slots");
        }

        [Test]
        public void SpendGold_OnlyWhenAffordable()
        {
            var bag = new Inventory { Gold = 100 };
            Assert.IsFalse(bag.TrySpendGold(101));
            Assert.AreEqual(100, bag.Gold);
            Assert.IsTrue(bag.TrySpendGold(60));
            Assert.AreEqual(40, bag.Gold);
        }

        [Test]
        public void Storage_DepositWithdraw_KeepsTheSameItem_AndRespectsCapacity()
        {
            var bag = new Inventory();
            var storage = new Storage { Capacity = 1 };
            var a = Item(1);
            var b = Item(2);
            bag.TryAdd(a);
            bag.TryAdd(b);
            Assert.IsTrue(storage.Deposit(bag, 1));
            Assert.IsNull(bag.Find(1));
            Assert.AreSame(a, storage.Find(1));
            Assert.IsFalse(storage.Deposit(bag, 2), "storage full");
            Assert.IsFalse(storage.Deposit(bag, 99), "not in the bag");

            bag.Capacity = 1; // bag holds b → full
            Assert.IsFalse(storage.Withdraw(bag, 1), "bag full");
            bag.Capacity = 40;
            Assert.IsTrue(storage.Withdraw(bag, 1));
            Assert.AreSame(a, bag.Find(1));
            Assert.AreEqual(0, storage.Items.Count);
        }

        [Test]
        public void MissChance_IsEvasionMinusAccuracy_Clamped_AndZeroDoesNotRoll()
        {
            Assert.AreEqual(0.1f, HitChance.MissChance(0f, 0.1f), 1e-6);
            Assert.AreEqual(0f, HitChance.MissChance(0.2f, 0.1f), 1e-6, "accuracy cancels evasion");
            Assert.AreEqual(HitChance.MaxMiss, HitChance.MissChance(0f, 5f), 1e-6);

            var rng = new CountingRandom(0f);
            Assert.IsFalse(HitChance.Rolls(0f, 0f, rng));
            Assert.AreEqual(0, rng.Calls, "no evasion → no random number used (keeps old damage sequences)");
            Assert.IsTrue(HitChance.Rolls(0f, 0.1f, rng));
            Assert.AreEqual(1, rng.Calls);
            Assert.IsFalse(HitChance.Rolls(0f, 0.1f, new CountingRandom(0.5f)));
            Assert.IsTrue(DamageResult.Miss.IsMiss);
            Assert.AreEqual(0, DamageResult.Miss.Amount);
        }

        [Test]
        public void Mana_GrowsWithLevelAndEquipment()
        {
            var profile = new ClassGrowthProfile { BaseMana = 70f, ManaPerLevel = 7f };
            Assert.AreEqual(70f, StatFormula.MaxMana(profile, 1), 1e-4);
            Assert.AreEqual(70f + 9 * 7f, StatFormula.MaxMana(profile, 10), 1e-4);
            var bonus = new StatBonus();
            bonus.Add(ItemStat.MaxMana, 20f);
            Assert.AreEqual(90f, StatFormula.MaxMana(profile, 1, bonus), 1e-4);
            Assert.AreEqual(30f, StatFormula.ManaRegen(1), 1e-4, "자연 재생: fixed by level, no % of max MP");
            Assert.AreEqual(30f + 29 * 5f, StatFormula.ManaRegen(30), 1e-4);
            Assert.AreEqual(15f, StatFormula.ManaRegenInterval);
        }

        [Test]
        public void Progress_LearnsEachSkillOnce()
        {
            var p = new CharacterProgress();
            Assert.IsFalse(p.Knows("s"));
            Assert.IsTrue(p.Learn("s"));
            Assert.IsFalse(p.Learn("s"));
            Assert.IsTrue(p.Knows("s"));
            Assert.IsFalse(p.Learn(""));
        }

        [Test]
        public void SaveV2_RoundTripsPotionsStorageAndLearnedSkills()
        {
            var data = new SaveData();
            data.Bag.AddConsumable(ConsumableCatalog.BuffId(ConsumableKind.Strength, 1), 3);
            data.Storage.Items.Add(Item(7));
            data.GetOrAddClass(0).Progress.Learn("bd_whirl_dance");
            data.SkillsGrandfathered = true;

            var back = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data));
            Assert.AreEqual(SaveCheck.Ok, SaveRules.Migrate(back));
            SaveRules.Sanitize(back);
            Assert.AreEqual(3, back.Bag.CountOf(ConsumableCatalog.BuffId(ConsumableKind.Strength, 1)));
            Assert.AreEqual(7, back.Storage.Items[0].Uid);
            Assert.IsTrue(back.FindClass(0).Progress.Knows("bd_whirl_dance"));
            Assert.IsTrue(back.SkillsGrandfathered);
            Assert.AreEqual(7, back.LastItemUid, "storage ids count towards the uid counter");
        }

        [Test]
        public void MigrateFromV1_AsksForSkillGrandfathering()
        {
            var v1 = JsonUtility.FromJson<SaveData>("{\"Version\":1,\"Bag\":{\"Gold\":5},\"Classes\":[]}");
            Assert.AreEqual(SaveCheck.Ok, SaveRules.Migrate(v1));
            SaveRules.Sanitize(v1);
            Assert.AreEqual(SaveData.CurrentVersion, v1.Version);
            Assert.IsFalse(v1.SkillsGrandfathered);
            Assert.IsNotNull(v1.Storage);
            Assert.AreEqual(0, v1.Storage.Items.Count);
            Assert.AreEqual(5, v1.Bag.Gold);
        }

        [Test]
        public void Sanitize_MergesAndDropsBadPotionStacks_AndDedupesItemsAcrossBagAndStorage()
        {
            var data = new SaveData();
            data.Bag.Consumables = new List<ConsumableStack>
            {
                new ConsumableStack { Id = ConsumableCatalog.HpPotion, Count = 600 },
                new ConsumableStack { Id = ConsumableCatalog.HpPotion, Count = 600 },
                new ConsumableStack { Id = "nope", Count = 3 },
                new ConsumableStack { Id = ConsumableCatalog.HpPotion, Count = -2 },
                new ConsumableStack { Id = "pot_mp", Count = 7 }, // removed MP 물약 in an old save
            };
            var corrupt = Item(1);
            corrupt.Grade = (ItemGrade)9; // unknown grade from a hand-edited save
            data.Bag.Items.Add(corrupt);
            data.Storage.Items.Add(Item(1)); // duplicate uid
            data.Storage.Items.Add(Item(2));
            data.Storage.Capacity = 1;
            data.GetOrAddClass(0).Progress.LearnedSkills = new List<string> { "a", "a", "", null };

            SaveRules.Sanitize(data);
            Assert.AreEqual(1, data.Bag.Consumables.Count);
            Assert.AreEqual(ConsumableStack.MaxStack, data.Bag.CountOf(ConsumableCatalog.HpPotion));
            Assert.AreEqual(ItemGrade.Mythic, data.Bag.Items[0].Grade, "grade clamped to the last real grade");
            Assert.AreEqual(1, data.Storage.Items.Count);
            Assert.AreEqual(2, data.Storage.Items[0].Uid);
            Assert.AreEqual(Storage.DefaultCapacity, data.Storage.Capacity);
            CollectionAssert.AreEqual(new[] { "a" }, data.FindClass(0).Progress.LearnedSkills);
        }

        private static ItemInstance Graded(long uid, ItemGrade grade, ItemSlotType slot = ItemSlotType.Weapon, int level = 1) => new ItemInstance
        {
            Uid = uid, TemplateId = "t", Name = "x", SlotType = slot, Grade = grade, ItemLevel = level, MainStat = ItemStat.Attack, MainValue = 5f,
        };

        [Test]
        public void LockedItems_CantBeSoldOrDismantled_AndBulkSkipsThem()
        {
            var bag = new Inventory();
            var normal = Graded(1, ItemGrade.Normal);
            var lockedNormal = Graded(2, ItemGrade.Normal);
            var magic = Graded(3, ItemGrade.Magic);
            var rare = Graded(4, ItemGrade.Rare);
            foreach (var i in new[] { normal, lockedNormal, magic, rare }) bag.TryAdd(i);
            bag.SetLocked(2, true);
            Assert.IsFalse(bag.Sell(2), "locked: no single sale");
            Assert.IsFalse(bag.Dismantle(2), "locked: no single dismantle");

            var grades = new bool[6];
            grades[(int)ItemGrade.Normal] = grades[(int)ItemGrade.Magic] = true;
            CollectionAssert.AreEquivalent(new[] { normal, magic }, bag.BulkCandidates(grades));
            var (count, gold) = bag.SellAll(grades);
            Assert.AreEqual(2, count);
            Assert.AreEqual(normal.SellPrice + magic.SellPrice, gold);
            Assert.AreEqual(gold, bag.Gold);
            CollectionAssert.AreEquivalent(new[] { lockedNormal, rare }, bag.Items);

            grades[(int)ItemGrade.Rare] = true;
            int shardsBefore = bag.Shards;
            var (n, shards) = bag.DismantleAll(grades);
            Assert.AreEqual(1, n, "the locked 일반 stays");
            Assert.That(shards, Is.InRange(0, 1), "1 item: 0 or 1 파편 (10%)");
            Assert.AreEqual(shards, bag.Shards - shardsBefore);
            CollectionAssert.AreEqual(new[] { lockedNormal }, bag.Items);
        }

        [Test]
        public void Bulk_SkipsWhatTheKeepRuleProtects()
        {
            var bag = new Inventory();
            var plain = Graded(1, ItemGrade.Normal);
            var better = Graded(2, ItemGrade.Normal);
            bag.TryAdd(plain);
            bag.TryAdd(better);
            var grades = new bool[6];
            grades[(int)ItemGrade.Normal] = true;
            System.Predicate<ItemInstance> keep = i => i.Uid == 2; // "▲ better than what is worn"
            CollectionAssert.AreEqual(new[] { plain }, bag.BulkCandidates(grades, keep));
            Assert.AreEqual(1, bag.SellAll(grades, keep).count);
            CollectionAssert.AreEqual(new[] { better }, bag.Items);
            Assert.AreEqual(0, bag.DismantleAll(grades, keep).count);
        }

        [Test]
        public void Sort_BestGradeFirst_ThenSlot_ThenHigherLevel()
        {
            var bag = new Inventory();
            bag.TryAdd(Graded(1, ItemGrade.Normal, ItemSlotType.Helmet, 5));
            bag.TryAdd(Graded(2, ItemGrade.Heroic, ItemSlotType.Ring, 3));
            bag.TryAdd(Graded(3, ItemGrade.Normal, ItemSlotType.Weapon, 2));
            bag.TryAdd(Graded(4, ItemGrade.Normal, ItemSlotType.Weapon, 9));
            bag.SortItems();
            CollectionAssert.AreEqual(new long[] { 2, 4, 3, 1 }, bag.Items.ConvertAll(i => i.Uid));
        }

        [Test]
        public void ChaseRange_StepsThroughTheList_AndSnaps()
        {
            Assert.AreEqual(10, ProjectJ.Gameplay.GameSettings.StepChaseRange(7, 1));
            Assert.AreEqual(5, ProjectJ.Gameplay.GameSettings.StepChaseRange(7, -1));
            Assert.AreEqual(5, ProjectJ.Gameplay.GameSettings.StepChaseRange(5, -1), "clamped at the shortest");
            Assert.AreEqual(20, ProjectJ.Gameplay.GameSettings.StepChaseRange(20, 1), "clamped at the longest");
            Assert.AreEqual(10, ProjectJ.Gameplay.GameSettings.StepChaseRange(12, 0), "odd values snap to the nearest step");
        }
    }
}
