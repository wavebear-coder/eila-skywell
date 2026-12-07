using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Items;
using ProjectJ.Core.Save;
using ProjectJ.Gameplay;
using UnityEngine;

namespace ProjectJ.Tests.EditMode
{
    /// <summary>
    /// GDD §7.2 item design: 11 slots (어깨·팔찌), two main stats on common gear, class-exclusive weapons/offhands,
    /// hunting-ground tiers, rating stats (치명타·명중·회피·이동 속도) and the v3 save conversion.
    /// </summary>
    public class ItemDesignTests
    {
        private sealed class FixedRandom : IRandomSource
        {
            private readonly float _v;
            public FixedRandom(float v) => _v = v;
            public float NextFloat() => _v;
        }

        private static ItemTemplate Helmet(float tier = 1f) => new ItemTemplate
        {
            Id = "helm", Name = "투구", SlotType = ItemSlotType.Helmet,
            MainStat = ItemStat.MaxHealth, MainBase = 30f, MainPerLevel = 8f,
            SubStat = ItemStat.Defense, SubBase = 2.4f, SubPerLevel = 0.48f,
            TierMultiplier = tier,
        };

        [Test]
        public void Slots_ElevenPositions_ShoulderAndBraceletFitTheirOwnSlot()
        {
            Assert.AreEqual(12, EquipmentSet.SlotCount);
            Assert.IsTrue(ItemStats.Fits(ItemSlotType.Pants, EquipSlot.Pants));
            Assert.IsTrue(ItemStats.Fits(ItemSlotType.Shoulder, EquipSlot.Shoulder));
            Assert.IsTrue(ItemStats.Fits(ItemSlotType.Bracelet, EquipSlot.Bracelet));
            Assert.IsFalse(ItemStats.Fits(ItemSlotType.Bracelet, EquipSlot.Ring1));
            Assert.IsTrue(ItemStats.Fits(ItemSlotType.Ring, EquipSlot.Ring2));
            foreach (EquipSlot slot in System.Enum.GetValues(typeof(EquipSlot)))
                Assert.IsTrue(ItemStats.Fits(ItemStats.TypeOf(slot), slot), slot.ToString());

            var bag = new Inventory();
            var set = new EquipmentSet();
            var shoulder = new ItemInstance { Uid = ItemUid.Next(), TemplateId = "s", SlotType = ItemSlotType.Shoulder, ItemLevel = 1 };
            bag.TryAdd(shoulder);
            Assert.AreEqual(EquipResult.Success, set.Equip(bag, shoulder.Uid, 1));
            Assert.AreSame(shoulder, set[EquipSlot.Shoulder]);
        }

        [Test]
        public void Generate_GivesBothMainStats_ScaledByTierAndGrade_AndEnhancementScalesBoth()
        {
            var t1 = ItemGenerator.Generate(Helmet(), ItemGrade.Normal, 5, new FixedRandom(0f));
            Assert.AreEqual(62f, t1.MainValue);                    // 30 + 8×4
            Assert.AreEqual(ItemStat.Defense, t1.SubStat);
            Assert.AreEqual(4f, t1.SubValue);                      // 2.4 + 0.48×4 = 4.32 → 4
            Assert.IsTrue(t1.HasSub);

            var t2 = ItemGenerator.Generate(Helmet(1.15f), ItemGrade.Normal, 5, new FixedRandom(0f));
            Assert.AreEqual(71f, t2.MainValue);                    // 62 × 1.15 = 71.3
            var legend = ItemGenerator.Generate(Helmet(), ItemGrade.Legendary, 5, new FixedRandom(0f));
            Assert.AreEqual(124f, legend.MainValue);

            t1.Enhance = 10;
            Assert.Greater(t1.EffectiveSubValue, t1.SubValue);
            var bonus = new StatBonus();
            t1.AddTo(ref bonus);
            Assert.AreEqual(t1.EffectiveMainValue, bonus[ItemStat.MaxHealth]);
            Assert.AreEqual(t1.EffectiveSubValue, bonus[ItemStat.Defense]);
        }

        [Test]
        public void ApplyTemplate_RederivesMainStatsAndRegularLines_KeepingGradeEnhancementAndSpecials()
        {
            // An old helmet: only HP, stale value, a rolled option and +3.
            var old = new ItemInstance
            {
                Uid = ItemUid.Next(), TemplateId = "helm", Name = "옛 이름", SlotType = ItemSlotType.Helmet, Grade = ItemGrade.Rare,
                ItemLevel = 5, Enhance = 3, MainStat = ItemStat.MaxHealth, MainValue = 1f,
            };
            old.Options.Add(new ItemOption(ItemStat.Vitality, 2f));
            ItemGenerator.ApplyTemplate(old, Helmet());
            Assert.AreEqual("투구", old.Name);
            Assert.AreEqual(Mathf.Round(62f * 1.35f), old.MainValue);
            Assert.IsTrue(old.HasSub, "sub stat added to old items");
            Assert.AreEqual(3, old.Enhance);
            Assert.AreEqual(ItemGrade.Rare, old.Grade);
            CollectionAssert.AreEqual(ItemGenerator.FixedOptions(Helmet(), ItemGrade.Rare, 5), old.Options, "old rolled line → the fixed lines");

            // A 전설 keeps its random special line (always last) while the regular lines are rebuilt.
            var helm = Helmet();
            helm.OptionPool = new[] { ItemStat.MaxHealth, ItemStat.Defense, ItemStat.SkillDefense, ItemStat.CritResist };
            var legend = ItemGenerator.Generate(helm, ItemGrade.Legendary, 5, new FixedRandom(0.3f));
            Assert.AreEqual(4, legend.Options.Count, "3 regular + 1 special");
            var special = legend.Options[legend.Options.Count - 1];
            legend.Options[0] = new ItemOption(legend.Options[0].Stat, 999f);
            ItemGenerator.ApplyTemplate(legend, helm);
            Assert.AreEqual(special, legend.Options[legend.Options.Count - 1]);
            CollectionAssert.AreEqual(ItemGenerator.FixedOptions(helm, ItemGrade.Legendary, 5),
                legend.Options.Take(legend.Options.Count - 1).ToList());
        }

        [Test]
        public void ClassExclusiveGear_OnlyItsClassMayEquip_AndForeignGearReturnsToTheBag()
        {
            var bag = new Inventory();
            var set = new EquipmentSet();
            var sabre = new ItemInstance { Uid = ItemUid.Next(), TemplateId = "w", SlotType = ItemSlotType.Weapon, ItemLevel = 1, RequiredClass = 1 };
            bag.TryAdd(sabre);
            Assert.AreEqual(EquipResult.WrongClass, set.Equip(bag, sabre.Uid, 10, null, 0));
            Assert.IsNotNull(bag.Find(sabre.Uid));
            Assert.AreEqual(EquipResult.Success, set.Equip(bag, sabre.Uid, 10, null, 1));

            Assert.AreEqual(0, set.ReturnForeignItems(bag, 1), "its own class keeps it");
            Assert.AreEqual(1, set.ReturnForeignItems(bag, 2));
            Assert.IsNull(set[EquipSlot.Weapon]);
            Assert.AreSame(sabre, bag.Find(sabre.Uid));
            Assert.IsTrue(new ItemInstance().CanBeWornBy(3), "common gear (-1) fits everyone");
        }

        [Test]
        public void RatingStats_ConvertTenToOnePercent_AndMoveSpeedToMetres()
        {
            var bonus = new StatBonus();
            bonus.Add(ItemStat.Crit, 27f);
            bonus.Add(ItemStat.Accuracy, 40f);
            bonus.Add(ItemStat.Evasion, 19f);
            bonus.Add(ItemStat.MoveSpeed, 20f);
            var s = bonus.ApplyTo(new CombatStats { CritChance = 0.1f, MoveSpeed = 4.5f, AttackInterval = 1f });
            Assert.AreEqual(0.127f, s.CritChance, 1e-5);
            Assert.AreEqual(0.04f, s.Accuracy, 1e-5);
            Assert.AreEqual(0.019f, s.Evasion, 1e-5);
            Assert.AreEqual(4.7f, s.MoveSpeed, 1e-5);
            Assert.IsFalse(ItemStats.IsPercent(ItemStat.Crit));
            Assert.IsTrue(ItemStats.IsPercent(ItemStat.AttackSpeedPct));
            Assert.AreEqual("치명타 +27", ItemStats.Format(ItemStat.Crit, 27f));
            Assert.AreEqual("회피 +19", ItemStats.Format(ItemStat.Evasion, 19f));
        }

        [Test]
        public void SaveV2_PercentCritAndMoveSpeed_BecomeRatings()
        {
            var json = "{\"Version\":2,\"Bag\":{\"Items\":[{\"Uid\":5,\"TemplateId\":\"rng_ember_ring\",\"SlotType\":7," +
                       "\"MainStat\":3,\"MainValue\":1.5,\"Options\":[{\"Stat\":3,\"Value\":2.0},{\"Stat\":5,\"Value\":3.0},{\"Stat\":0,\"Value\":4.0}]}]},\"Classes\":[]}";
            var data = JsonUtility.FromJson<SaveData>(json);
            Assert.AreEqual(SaveCheck.Ok, SaveRules.Migrate(data));
            SaveRules.Sanitize(data);
            var ring = data.Bag.Items[0];
            Assert.AreEqual(SaveData.CurrentVersion, data.Version);
            Assert.AreEqual(15f, ring.MainValue, "1.5% crit → 15");
            Assert.AreEqual(20f, ring.Options[0].Value, "2% crit → 20");
            Assert.AreEqual(15f, ring.Options[1].Value, "3% move → 15");
            Assert.AreEqual(4f, ring.Options[2].Value, "flat stats untouched");
            Assert.AreEqual(-1, ring.RequiredClass, "old items default to any class");
        }

        // ---------- options (GDD §7.3) ----------

        [Test]
        public void OptionRules_LinesAndMultipliersPerGrade()
        {
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 3, 3 }, Enumerable.Range(0, 6).Select(g => ItemGrades.OptionLines((ItemGrade)g)).ToArray());
            CollectionAssert.AreEqual(new[] { 0, 0, 0, 0, 1, 2 }, Enumerable.Range(0, 6).Select(g => ItemGrades.SpecialLines((ItemGrade)g)).ToArray());
            CollectionAssert.AreEqual(new[] { 1f, 1.1f, 1.2f, 1.35f, 1.5f, 1.8f },
                Enumerable.Range(0, 6).Select(g => ItemGrades.OptionMultiplier((ItemGrade)g)).ToArray());
            foreach (ItemSlotType t in System.Enum.GetValues(typeof(ItemSlotType)))
            {
                var pool = ItemStats.SpecialPool(t);
                Assert.GreaterOrEqual(pool.Length, 3, $"{t}: 신화 needs 3 distinct specials");
                Assert.IsTrue(pool.All(ItemStats.IsSpecial));
            }
            // GDD §5.2: the original 8 specials + 18 detailed ones (피해량, 방어력 무시, 극대화, 확률 %, 회피율, 일반/스킬 피해 감소 …).
            Assert.AreEqual(26, Enumerable.Range(0, ItemStats.Count).Count(i => ItemStats.IsSpecial((ItemStat)i)));
            Assert.IsTrue(ItemStats.SpecialPool(ItemSlotType.Weapon).Contains(ItemStat.BasicAttackDamagePct));
        }

        [TestCase(ItemSlotType.Weapon, ItemStat.DamageReductionPct, ItemStat.CooldownReductionPct)]
        [TestCase(ItemSlotType.Offhand, ItemStat.DamageReductionPct, ItemStat.CooldownReductionPct)]
        [TestCase(ItemSlotType.Helmet, ItemStat.LifestealPct, ItemStat.CooldownReductionPct)]
        [TestCase(ItemSlotType.Armor, ItemStat.LifestealPct, ItemStat.CooldownReductionPct)]
        [TestCase(ItemSlotType.Gloves, ItemStat.LifestealPct, ItemStat.CooldownReductionPct)]
        [TestCase(ItemSlotType.Boots, ItemStat.LifestealPct, ItemStat.CooldownReductionPct)]
        [TestCase(ItemSlotType.Shoulder, ItemStat.LifestealPct, ItemStat.CooldownReductionPct)]
        [TestCase(ItemSlotType.Pants, ItemStat.LifestealPct, ItemStat.CooldownReductionPct)]
        [TestCase(ItemSlotType.Necklace, ItemStat.LifestealPct)]
        [TestCase(ItemSlotType.Ring, ItemStat.LifestealPct)]
        [TestCase(ItemSlotType.Bracelet, ItemStat.LifestealPct)]
        public void SpecialPool_IsAllSpecialsExceptTheGroupsExclusions(ItemSlotType slot, params ItemStat[] excluded)
        {
            var pool = ItemStats.SpecialPool(slot);
            foreach (var x in excluded) CollectionAssert.DoesNotContain(pool, x, $"{slot} must not roll {x}");
            var original = new[] { ItemStat.CritDamagePct, ItemStat.SkillDamagePct, ItemStat.BasicAttackDamagePct, ItemStat.CooldownReductionPct,
                ItemStat.DamageReductionPct, ItemStat.LifestealPct, ItemStat.HpRegenPct, ItemStat.MpRegen };
            foreach (var o in original.Except(excluded)) CollectionAssert.Contains(pool, o, $"{slot} keeps {o}");
            Assert.AreEqual(ItemStats.IsWeaponGroup(slot) ? 18 : ItemStats.IsAccessory(slot) ? 13 : 12, pool.Length);

            // Rolled items respect it too.
            var t = Helmet();
            t.SlotType = slot;
            for (int i = 0; i < 20; i++)
            {
                var item = ItemGenerator.Generate(t, ItemGrade.Mythic, 1, new SystemRandomSource(i));
                foreach (var o in item.Options.Where(o => ItemStats.IsSpecial(o.Stat))) CollectionAssert.DoesNotContain(excluded, o.Stat);
            }
        }

        // (전설 min, 전설 max, 신화 min, 신화 max)
        [TestCase(ItemStat.CritDamagePct, 3f, 6f, 5f, 8f)]
        [TestCase(ItemStat.SkillDamagePct, 3f, 6f, 5f, 8f)]
        [TestCase(ItemStat.BasicAttackDamagePct, 3f, 6f, 5f, 8f)]
        [TestCase(ItemStat.CooldownReductionPct, 3f, 6f, 5f, 8f)]
        [TestCase(ItemStat.DamageReductionPct, 2.5f, 4f, 3.5f, 5f)]
        [TestCase(ItemStat.LifestealPct, 2.5f, 5f, 4.5f, 7f)]
        [TestCase(ItemStat.HpRegenPct, 0.55f, 0.8f, 0.75f, 1f)]
        [TestCase(ItemStat.MpRegen, 0.55f, 0.8f, 0.75f, 1f)]
        public void Specials_RollTheirOwnRangePerGrade(ItemStat stat, float lMin, float lMax, float mMin, float mMax)
        {
            Assert.AreEqual(lMin, ItemGenerator.RollSpecial(stat, ItemGrade.Legendary, new FixedRandom(0f)), 1e-4);
            Assert.AreEqual(lMax, ItemGenerator.RollSpecial(stat, ItemGrade.Legendary, new FixedRandom(0.99999f)), 1e-4);
            Assert.AreEqual(mMin, ItemGenerator.RollSpecial(stat, ItemGrade.Mythic, new FixedRandom(0f)), 1e-4);
            Assert.AreEqual(mMax, ItemGenerator.RollSpecial(stat, ItemGrade.Mythic, new FixedRandom(0.99999f)), 1e-4);
        }

        [Test]
        public void OptionRounding_PercentUpToHalf_RegenUpToFiveHundredths_FlatWhole()
        {
            Assert.AreEqual(3.5f, ItemGenerator.RoundOption(ItemStat.DamageReductionPct, 3.1f));
            Assert.AreEqual(4f, ItemGenerator.RoundOption(ItemStat.SkillDamagePct, 4.0000002f), "float noise isn't rounded up");
            Assert.AreEqual(2.5f, ItemGenerator.RoundOption(ItemStat.AttackSpeedPct, 2.04f));
            Assert.AreEqual(0.35f, ItemGenerator.RoundOption(ItemStat.HpRegenPct, 0.31f), 1e-5);
            Assert.AreEqual(0.2f, ItemGenerator.RoundOption(ItemStat.MpRegen, 0.2f), 1e-5);
            Assert.AreEqual(13f, ItemGenerator.RoundOption(ItemStat.Attack, 12.6f));
        }

        [Test]
        public void OptionValue_IsRollBetweenMinAndMax_PlusLevelGrowth_TimesTierAndGrade()
        {
            // 공격력 (2~5, +0.6/Lv): worst roll 0, best roll ~1.
            Assert.AreEqual(2f, ItemGenerator.RollOption(ItemStat.Attack, 1, new FixedRandom(0f)));
            Assert.AreEqual(5f, ItemGenerator.RollOption(ItemStat.Attack, 1, new FixedRandom(0.9999f)));
            // Lv12, 3구간 ×1.3, 전설 ×1.5: (2 + 0.6×11) × 1.95 = 16.77 → 17
            Assert.AreEqual(17f, ItemGenerator.RollOption(ItemStat.Attack, 12, new FixedRandom(0f), 1.3f * 1.5f));

            var t = Helmet(1.3f);
            t.OptionPool = new[] { ItemStat.Vitality };
            var mythic = ItemGenerator.Generate(t, ItemGrade.Mythic, 1, new FixedRandom(0f));
            var regular = mythic.Options.First(o => !ItemStats.IsSpecial(o.Stat));
            var (vMin, vMax, _) = ItemStats.OptionRange(ItemStat.Vitality);
            Assert.AreEqual(ItemGenerator.RoundOption(ItemStat.Vitality, (vMin + vMax) * 0.5f * 1.3f * 1.8f), regular.Value,
                "regular: fixed at the middle of the range × tier × grade");
            Assert.AreEqual(2, mythic.Options.Count(o => ItemStats.IsSpecial(o.Stat)), "신화: 특수 2줄");
            var special = mythic.Options.First(o => ItemStats.IsSpecial(o.Stat));
            float min = ItemStats.SpecialRange(special.Stat, ItemGrade.Mythic).min;
            Assert.AreEqual(ItemGenerator.RoundOption(special.Stat, min), special.Value, 1e-4, "special: the grade's own range");
        }

        [Test]
        public void SpecialStats_ApplyToCombatStats_WithCaps()
        {
            var bonus = new StatBonus();
            bonus.Add(ItemStat.CritDamagePct, 20f);
            bonus.Add(ItemStat.SkillDamagePct, 8f);
            bonus.Add(ItemStat.BasicAttackDamagePct, 12f);
            bonus.Add(ItemStat.CooldownReductionPct, 70f);
            bonus.Add(ItemStat.DamageReductionPct, 45f);
            bonus.Add(ItemStat.LifestealPct, 2f);
            bonus.Add(ItemStat.HpRegenPct, 0.5f);
            bonus.Add(ItemStat.MpRegen, 1f);
            var s = bonus.ApplyTo(new CombatStats { CritMultiplier = 1.5f, AttackInterval = 1f });
            Assert.AreEqual(1.7f, s.CritMultiplier, 1e-5);
            Assert.AreEqual(0.08f, s.SkillDamage, 1e-5);
            Assert.AreEqual(0.12f, s.BasicAttackDamage, 1e-5);
            Assert.AreEqual(ItemStats.MaxCooldownReduction, s.CooldownReduction, 1e-5, "capped");
            Assert.AreEqual(ItemStats.MaxDamageReduction, s.DamageReduction, 1e-5, "capped");
            Assert.AreEqual(0.02f, s.Lifesteal, 1e-5);
            Assert.AreEqual(0.005f, s.HpRegen, 1e-7, "0.5% of max HP every 5 s");
            Assert.AreEqual(0.01f, s.MpRegen, 1e-7, "1% of max MP every 5 s");
            Assert.AreEqual(0.5f, ItemStats.MaxCooldownReduction, "쿨감 최대 50%");

            Assert.AreEqual(70, CombatService.Reduce(new DamageResult(100, false), 0.3f).Amount);
            Assert.AreEqual(1, CombatService.Reduce(new DamageResult(1, true), 0.3f).Amount, "a hit always deals at least 1");
            Assert.IsTrue(CombatService.Reduce(new DamageResult(100, true), 0.1f).IsCritical);
            Assert.AreEqual("HP 재생 +0.65%/5초", ItemStats.Format(ItemStat.HpRegenPct, 0.65f));
            Assert.AreEqual("MP 재생 +0.8%/5초", ItemStats.Format(ItemStat.MpRegen, 0.8f));
            Assert.AreEqual("받는 피해 감소 3.5%", ItemStats.Format(ItemStat.DamageReductionPct, 3.5f));
        }

        // ---------- sets (GDD §7.4) ----------

        /// <summary>A set piece at the set values' reference item level (Lv.8 → level scale ×1).</summary>
        private static ItemInstance Piece(ItemSlotType slot, string set, ItemGrade grade = ItemGrade.Legendary, int level = ItemSets.FlatReferenceLevel) => new ItemInstance
        {
            Uid = ItemUid.Next(), TemplateId = "p", SlotType = slot, ItemLevel = level, MainStat = ItemStat.Defense, MainValue = 1f,
            SetId = set, Grade = grade,
        };

        /// <summary>Raid gear is Lv.30+: 공격/방어/HP set bonuses grow like item main stats, ratings and % stay.</summary>
        [Test]
        public void SetBonuses_FlatAttackDefenseHp_ScaleWithTheLowestItemLevel()
        {
            Assert.AreEqual(1f, ItemSets.LevelScale(8), 1e-5);
            Assert.AreEqual(50f / 28f, ItemSets.LevelScale(30), 1e-5);
            var worn = Wear(Piece(ItemSlotType.Necklace, ItemSets.RiftEye, level: 30), Piece(ItemSlotType.Ring, ItemSets.RiftEye, level: 35));
            var b = new StatBonus();
            ItemSets.AddBonuses(worn, ref b);
            Assert.AreEqual(18f, b[ItemStat.Attack], "10 × 50/28 = 17.9 → 18 (lowest item level 30)");
            Assert.AreEqual(60f, b[ItemStat.Accuracy], "명중 is a rating: no level scaling");

            var bulwark = Wear(ArmorSix.Select(t => Piece(t, ItemSets.Bulwark, level: 30)).ToArray());
            var all = new StatBonus();
            ItemSets.AddBonuses(bulwark, ref all);
            Assert.AreEqual(Mathf.Round(32f * 50f / 28f) + Mathf.Round(5.8f * 50f / 28f), all[ItemStat.Defense], "2세트 20 + 12, 4세트 5.8 (rounded per line)");
            Assert.AreEqual(Mathf.Round(10f * 50f / 28f) + Mathf.Round(4.8f * 50f / 28f), all[ItemStat.Attack], "2세트 10 + 4세트 4.8");
            Assert.AreEqual(Mathf.Round(28.8f * 50f / 28f), all[ItemStat.MaxHealth]);
            Assert.AreEqual(4f, all[ItemStat.DamageReductionPct], "% bonuses don't scale with level");
        }

        private static ItemInstance[] Wear(params ItemInstance[] items)
        {
            var worn = new ItemInstance[EquipmentSet.SlotCount];
            var set = new EquipmentSet();
            foreach (var i in items)
            {
                var slot = EquipmentSet.TargetSlot(i.SlotType, set);
                set.Slots[(int)slot] = i;
            }
            return set.Slots;
        }

        private static readonly ItemSlotType[] ArmorSix =
            { ItemSlotType.Helmet, ItemSlotType.Armor, ItemSlotType.Pants, ItemSlotType.Shoulder, ItemSlotType.Gloves, ItemSlotType.Boots };

        [Test]
        public void ClassSets_TwoFourSix_AndCommonSetTwoThree()
        {
            foreach (var id in ItemSets.ClassSets)
            {
                var s = ItemSets.Find(id);
                Assert.AreEqual(6, s.PieceCount, id);
                CollectionAssert.AreEqual(new[] { 2, 4, 6 }, s.Tiers.Select(t => t.Pieces).ToArray(), id);
                Assert.AreNotEqual(SetEffect.None, s.Tiers[2].Effect, $"{id}: 6세트 is the conditional effect");
            }
            var eye = ItemSets.Find(ItemSets.RiftEye);
            CollectionAssert.AreEqual(new[] { 2, 3 }, eye.Tiers.Select(t => t.Pieces).ToArray());
            Assert.IsFalse(ItemSets.Find(ItemSets.RiftLord).ScalesWithGrade, "legacy set keeps fixed numbers");

            // 2세트 values requested for each class (고급 기준).
            void Two(string id, ItemStat a, float av, ItemStat b, float bv)
            {
                var t = ItemSets.Find(id).Tiers[0].Bonuses;
                Assert.AreEqual(av, t.First(o => o.Stat == a).Value, id);
                Assert.AreEqual(bv, t.First(o => o.Stat == b).Value, id);
            }
            Two(ItemSets.Bulwark, ItemStat.Defense, 32f, ItemStat.Attack, 10f);
            Two(ItemSets.BladeDancer, ItemStat.Attack, 10f, ItemStat.AttackSpeedPct, 3f);
            Two(ItemSets.Astromancer, ItemStat.Attack, 10f, ItemStat.Crit, 50f);
            Two(ItemSets.Tracker, ItemStat.Attack, 15f, ItemStat.Accuracy, 30f);
            Two(ItemSets.Wellkeeper, ItemStat.Attack, 15f, ItemStat.Defense, 27f);
            // 4세트 고정 수치 after the Lv.30 scale: 최대 HP / 방어력 / 공격력, a missing line is 0.
            void Four(string id, float hp, float defense, float attack)
            {
                var four = ItemSets.Find(id).Tiers[1].Bonuses;
                Assert.AreEqual(hp, four.Where(o => o.Stat == ItemStat.MaxHealth).Sum(o => o.Value), 1e-4, id);
                Assert.AreEqual(defense, four.Where(o => o.Stat == ItemStat.Defense).Sum(o => o.Value), 1e-4, id);
                Assert.AreEqual(attack, four.Where(o => o.Stat == ItemStat.Attack).Sum(o => o.Value), 1e-4, id);
                Assert.AreEqual(four.Length, four.Select(o => o.Stat).Distinct().Count(), $"{id}: one line per stat");
                Assert.IsTrue(four.All(o => o.Value > 0f), $"{id}: no empty lines");
            }
            Four(ItemSets.Bulwark, 28.8f, 5.8f, 4.8f);
            Four(ItemSets.BladeDancer, 0f, 8.6f, 18f);
            Four(ItemSets.Astromancer, 0f, 2.9f, 6f);
            Four(ItemSets.Tracker, 0f, 1f, 2f);
            Four(ItemSets.Wellkeeper, 0f, 0f, 0f);
            Assert.AreEqual(6f, ItemSets.Find(ItemSets.Wellkeeper).Tiers[1].Bonuses.First(o => o.Stat == ItemStat.SkillDamagePct).Value);
        }

        [Test]
        public void SetBonuses_ActivateByDistinctPieces_RingsCountOnce()
        {
            var worn = Wear(Piece(ItemSlotType.Necklace, ItemSets.RiftEye), Piece(ItemSlotType.Ring, ItemSets.RiftEye), Piece(ItemSlotType.Ring, ItemSets.RiftEye));
            Assert.AreEqual(2, ItemSets.CountWorn(worn, ItemSets.RiftEye), "two rings of the set count as one piece");
            var b = new StatBonus();
            ItemSets.AddBonuses(worn, ref b);
            Assert.AreEqual(60f, b[ItemStat.Accuracy]);
            Assert.AreEqual(10f, b[ItemStat.Attack]);
            Assert.AreEqual(0f, b[ItemStat.SkillDamagePct], "3세트 not yet");

            var six = Wear(ArmorSix.Select(t => Piece(t, ItemSets.Bulwark)).ToArray());
            var all = new StatBonus();
            ItemSets.AddBonuses(six, ref all);
            Assert.AreEqual(38f, all[ItemStat.Defense], "32 + 6");
            Assert.AreEqual(4f, all[ItemStat.DamageReductionPct]);
            Assert.AreEqual(29f, all[ItemStat.MaxHealth]);
            var effects = ItemSets.ActiveEffects(six);
            Assert.AreEqual(1, effects.Count);
            Assert.AreEqual(SetEffect.LowHealthGuard, effects[0].effect);
            Assert.AreEqual(1f, effects[0].scale, 1e-5);
            Assert.AreEqual(0, ItemSets.ActiveEffects(Wear(ArmorSix.Take(5).Select(t => Piece(t, ItemSets.Bulwark)).ToArray())).Count, "5 pieces: no 6세트");
        }

        [Test]
        public void SetBonuses_ScaleWithTheLowestWornGrade()
        {
            Assert.AreEqual(0.8f, ItemSets.GradeScale(ItemGrade.Rare), 1e-5);
            Assert.AreEqual(0.9f, ItemSets.GradeScale(ItemGrade.Heroic), 1e-5);
            Assert.AreEqual(1f, ItemSets.GradeScale(ItemGrade.Legendary), 1e-5, "전설 = base values (raids drop 전설+)");
            Assert.AreEqual(1.2f, ItemSets.GradeScale(ItemGrade.Mythic), 1e-5);

            var mixed = Wear(Piece(ItemSlotType.Helmet, ItemSets.Tracker, ItemGrade.Mythic), Piece(ItemSlotType.Armor, ItemSets.Tracker, ItemGrade.Legendary));
            var b = new StatBonus();
            ItemSets.AddBonuses(mixed, ref b);
            Assert.AreEqual(15f, b[ItemStat.Attack], "lowest worn grade (전설) decides");
            var allMythic = Wear(Piece(ItemSlotType.Helmet, ItemSets.Tracker, ItemGrade.Mythic), Piece(ItemSlotType.Armor, ItemSets.Tracker, ItemGrade.Mythic));
            var m = new StatBonus();
            ItemSets.AddBonuses(allMythic, ref m);
            Assert.AreEqual(18f, m[ItemStat.Attack], "15 × 1.2");
            Assert.AreEqual(36f, m[ItemStat.Accuracy], "30 × 1.2");
        }

        [Test]
        public void SetPieces_RollOneRegularOptionFewer()
        {
            var t = Helmet();
            t.OptionPool = new[] { ItemStat.Vitality, ItemStat.Spirit, ItemStat.Luck, ItemStat.Strength };
            var plain = ItemGenerator.Generate(t, ItemGrade.Heroic, 1, new SystemRandomSource(2));
            t.SetId = ItemSets.Bulwark;
            var setPiece = ItemGenerator.Generate(t, ItemGrade.Heroic, 1, new SystemRandomSource(2));
            Assert.AreEqual(3, plain.Options.Count(o => !ItemStats.IsSpecial(o.Stat)));
            // Lv.30 sets give back 15% of the traded line as a smaller third line.
            var full = ItemGenerator.FixedOptions(Pool(null), ItemGrade.Heroic, 1);
            var restored = ItemGenerator.FixedOptions(t, ItemGrade.Heroic, 1);
            Assert.AreEqual(3, setPiece.Options.Count(o => !ItemStats.IsSpecial(o.Stat)));
            CollectionAssert.AreEqual(full.Take(2).ToList(), restored.Take(2).ToList());
            Assert.AreEqual(full[2].Stat, restored[2].Stat);
            Assert.AreEqual(ItemGenerator.RoundOption(full[2].Stat, full[2].Value * 0.15f), restored[2].Value);

            // Lv.90 sets give nothing back: set pieces trade one line for the set bonus.
            t.SetId = ItemSets.ClassSetsOf(4)[0];
            Assert.AreEqual(2, ItemGenerator.FixedOptions(t, ItemGrade.Heroic, 1).Count);

            ItemTemplate Pool(string setId)
            {
                var copy = Helmet();
                copy.OptionPool = t.OptionPool;
                copy.SetId = setId;
                return copy;
            }
        }

        [Test]
        public void RaidContent_ClassSetsAreExclusive_SixPiecesEach_PlusCommonAndLegacy()
        {
            var raid = DefaultContent.CreateRaidSetItems();
            for (int c = 0; c < ItemSets.ClassSets.Length; c++)
            {
                var pieces = raid.Where(r => r.SetId == ItemSets.ClassSets[c]).ToArray();
                Assert.AreEqual(6, pieces.Length, ItemSets.ClassSets[c]);
                CollectionAssert.AreEquivalent(ArmorSix, pieces.Select(p => p.SlotType).ToArray());
                Assert.IsTrue(pieces.All(p => p.ClassExclusive && (int)p.RequiredClass == c));
            }
            var eye = raid.Where(r => r.SetId == ItemSets.RiftEye).ToArray();
            CollectionAssert.AreEquivalent(new[] { ItemSlotType.Necklace, ItemSlotType.Ring, ItemSlotType.Bracelet }, eye.Select(p => p.SlotType).ToArray());
            Assert.IsTrue(eye.All(p => !p.ClassExclusive), "공용 세트");
            Assert.AreEqual(4, raid.Count(r => r.SetId == ItemSets.RiftLord), "legacy pieces still registered");
            Assert.AreEqual(raid.Length, raid.Select(r => r.Id).Distinct().Count());
        }

        [Test]
        public void SetBalance_MeetsTheGdtTargets()
        {
            TestContext.WriteLine(GearBalance.Report());
            var problems = new List<string>();
            foreach (var cls in DefaultContent.AllClasses)
            {
                foreach (var g in new[] { ItemGrade.Legendary })
                {
                    float plain = GearBalance.Evaluate(cls, g, 0, 0).Power;
                    float two = GearBalance.Evaluate(cls, g, 2, 0).Power;
                    float full = GearBalance.Evaluate(cls, g, 6, 3).Power;
                    float next = GearBalance.Evaluate(cls, g + 1, 0, 0).Power;
                    float fullGain = full / plain - 1f, twoGain = two / plain - 1f;
                    // Hard rules: a full set is worth wearing, and never beats the next grade's plain gear.
                    if (fullGain < 0.045f) problems.Add($"{cls} {g}: 풀세트 {fullGain:P1} (최소 +4.5%)");
                    if (next <= full) problems.Add($"{cls} {g}: 한 등급 위 단품 {next:0} ≤ 풀세트 {full:0}");
                    // Soft targets (reported in docs/BALANCE.md; 2세트 values are designer-set).
                    if (fullGain > 0.105f) TestContext.WriteLine($"[참고] {cls} {g}: 풀세트 {fullGain:P1} (목표 5~10%)");
                    if (Mathf.Abs(twoGain) > 0.03f) TestContext.WriteLine($"[참고] {cls} {g}: 2세트 {twoGain:P1} (목표 ±3%)");
                }
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        // ---------- content ----------

        private static readonly ItemSlotType[] CommonSlots =
        {
            ItemSlotType.Helmet, ItemSlotType.Armor, ItemSlotType.Gloves, ItemSlotType.Boots,
            ItemSlotType.Shoulder, ItemSlotType.Necklace, ItemSlotType.Ring, ItemSlotType.Bracelet, ItemSlotType.Pants,
        };

        [Test]
        public void FieldLoot_EveryRegion_FivePercent_SameGradeOdds_OwnTierOnly_FixedLevels()
        {
            var items = DefaultContent.CreateItems();
            var loots = DefaultContent.CreateRegionLoots(items);
            Assert.AreEqual(HuntingGrounds.Regions.Length, loots.Length);
            for (int r = 0; r < loots.Length; r++)
            {
                Assert.AreEqual(0.05f, loots[r].ItemChance, 1e-6, $"region {r + 1} item chance");
                CollectionAssert.AreEqual(new[] { 50.5f, 30f, 10f, 5f, 3f, 1.5f }, loots[r].GradeWeights, $"region {r + 1} grades");
                Assert.AreEqual(100f, loots[r].GradeWeights.Sum(), 1e-4);
                foreach (var e in loots[r].Entries)
                {
                    Assert.AreEqual(r + 1, e.Item.Tier, $"region {r + 1} drops only its own tier");
                    Assert.AreEqual(HuntingGrounds.Regions[r].MinLevel, e.Item.ItemLevel, $"{e.Item.Id}: fixed at the region's first level");
                }
            }
            foreach (var d in DefaultContent.CreateRaidSetItems())
                Assert.GreaterOrEqual(d.ItemLevel, 30, $"{d.Id}: raid items have a fixed raid level");
        }

        [Test]
        public void Content_EachTierHasEveryClassWeaponAndOffhand_PlusEightCommonPieces()
        {
            var items = DefaultContent.CreateItems();
            Assert.AreEqual(9 * (5 * 2 + 9), items.Length);
            Assert.AreEqual(items.Length, items.Select(i => i.Id).Distinct().Count(), "unique ids");
            foreach (var oldId in new[] { "wpn_shard_blade", "wpn_star_rod", "off_tide_shield", "hlm_moss_hood", "arm_pilgrim_coat",
                         "glv_wind_gloves", "bts_trail_boots", "nck_spring_drop", "rng_ember_ring" })
                Assert.IsTrue(items.Any(i => i.Id == oldId), $"old id {oldId} kept for saves");

            Assert.AreEqual(9, DefaultContent.FieldItemTiers, "one item tier per hunting region");
            Assert.AreEqual(9 * 19, items.Count(i => i.Tier > 0));
            Assert.AreEqual(9 * 19, items.Select(i => i.Id).Distinct().Count(), "unique ids");
            Assert.AreEqual(9 * 19, items.Select(i => i.DisplayName).Distinct().Count(), "unique names");
            for (int tier = 1; tier <= 9; tier++)
            {
                var t = DefaultContent.ByTier(items, tier);
                Assert.AreEqual(19, t.Length, $"tier {tier}");
                foreach (ClassId cls in System.Enum.GetValues(typeof(ClassId)))
                {
                    Assert.AreEqual(1, t.Count(i => i.ClassExclusive && i.RequiredClass == cls && i.SlotType == ItemSlotType.Weapon), $"{cls} weapon T{tier}");
                    Assert.AreEqual(1, t.Count(i => i.ClassExclusive && i.RequiredClass == cls && i.SlotType == ItemSlotType.Offhand), $"{cls} offhand T{tier}");
                }
                foreach (var slot in CommonSlots)
                    Assert.AreEqual(1, t.Count(i => !i.ClassExclusive && i.SlotType == slot), $"{slot} T{tier}");
                Assert.AreEqual(DefaultContent.TierMultipliers[tier - 1], t[0].TierMultiplier, 1e-6);
            }
        }

        [TestCase(ItemSlotType.Helmet, ItemStat.MaxHealth, ItemStat.Defense)]
        [TestCase(ItemSlotType.Gloves, ItemStat.Attack, ItemStat.Defense)]
        [TestCase(ItemSlotType.Boots, ItemStat.MaxHealth, ItemStat.Defense)]
        [TestCase(ItemSlotType.Shoulder, ItemStat.Evasion, ItemStat.MaxHealth)]
        [TestCase(ItemSlotType.Necklace, ItemStat.MaxHealth, ItemStat.Accuracy)]
        [TestCase(ItemSlotType.Ring, ItemStat.Crit, ItemStat.Attack)]
        [TestCase(ItemSlotType.Bracelet, ItemStat.Evasion, ItemStat.Defense)]
        public void Content_CommonGearFollowsTheMainStatRules(ItemSlotType slot, ItemStat main, ItemStat sub)
        {
            foreach (var d in DefaultContent.CreateItems().Where(i => i.SlotType == slot))
            {
                Assert.AreEqual(main, d.MainStat, d.Id);
                Assert.AreEqual(sub, d.SubStat, d.Id);
                Assert.IsTrue(d.ToTemplate().HasSub, d.Id);
            }
        }

        [Test]
        public void Content_RatiosMatchTheArmourAndWeaponReferences()
        {
            var items = DefaultContent.CreateItems();
            var armor = items.First(i => i.Id == "arm_pilgrim_coat");
            var helmet = items.First(i => i.Id == "hlm_moss_hood");
            var bracelet = items.First(i => i.Id == "brc_spring_band");
            var gloves = items.First(i => i.Id == "glv_wind_gloves");
            var pants = items.First(i => i.Id == "pnt_moss_trousers");
            Assert.AreEqual(ItemStat.Defense, pants.MainStat);
            Assert.AreEqual(armor.MainBase * 0.75f, pants.MainBase, 1e-4, "바지 방어 = 갑옷의 75%");
            Assert.AreEqual(armor.MainPerLevel * 0.75f, pants.MainPerLevel, 1e-4);
            Assert.IsFalse(pants.ToTemplate().HasSub, "바지 has only 방어력");
            Assert.AreEqual(ItemStat.Defense, armor.MainStat);
            Assert.IsFalse(armor.ToTemplate().HasSub, "갑옷 has only 방어력");
            Assert.AreEqual(armor.MainBase * 0.3f, helmet.SubBase, 1e-4, "투구 방어 = 갑옷의 30%");
            Assert.AreEqual(armor.MainBase * 0.1f, bracelet.SubBase, 1e-4, "팔찌 방어 = 갑옷의 10%");
            Assert.AreEqual(DefaultContent.WeaponAtkBase * 0.15f, gloves.MainBase, 1e-4, "장갑 공격 = 무기의 15%");
        }

        [Test]
        public void Content_LootTablesDropOnlyTheirOwnTier()
        {
            var items = DefaultContent.CreateItems();
            var tables = DefaultContent.CreateRegionLoots(items);
            Assert.AreEqual(HuntingGrounds.Regions.Length, tables.Length);
            for (int t = 0; t < tables.Length; t++)
            {
                Assert.AreEqual(19, tables[t].Entries.Length);
                foreach (var e in tables[t].Entries) Assert.AreEqual(t + 1, e.Item.Tier, $"{tables[t].name}: {e.Item.Id}");
            }
            foreach (var raid in DefaultContent.CreateRaidSetItems())
            {
                Assert.AreEqual(0, raid.Tier, "raid set isn't a field drop");
                Assert.IsTrue(raid.ToTemplate().HasSub || raid.SlotType == ItemSlotType.Armor || raid.SlotType == ItemSlotType.Pants, raid.Id);
            }
        }

        [Test]
        public void RaidMastery_EntryGearTakesFullPatternDamage_FullMythicPlus8IsReduced([Values(30, 60, 90)] int level)
        {
            foreach (var cls in new[] { ClassId.Bulwark, ClassId.BladeDancer, ClassId.Astromancer, ClassId.Tracker, ClassId.Wellkeeper })
            {
                float entry = GearBalance.RaidOverwhelmPower(cls, level, false), mastery = GearBalance.RaidOverwhelmPower(cls, level, true);
                Assert.Greater(entry, GearBalance.RaidReferencePower(cls, level, false), $"{cls} Lv.{level}: 압도 기준 includes 각성");
                Assert.Greater(mastery, entry * 1.1f, $"{cls} Lv.{level}: 신화 +8 clearly stronger than 입장 장비");
                Assert.AreEqual(1f, GearBalance.RaidHazardScale(cls, level, entry), 1e-4f, $"{cls} entry");
                Assert.AreEqual(GearBalance.MasteredHazardScale, GearBalance.RaidHazardScale(cls, level, mastery), 1e-4f, $"{cls} mastery");
                Assert.AreEqual(GearBalance.MasteredHazardScale, GearBalance.RaidHazardScale(cls, level, mastery * 2f), 1e-4f, $"{cls} above mastery");
                float mid = GearBalance.RaidHazardScale(cls, level, (entry + mastery) * 0.5f);
                Assert.That(mid, Is.InRange(GearBalance.MasteredHazardScale + 0.01f, 0.99f), $"{cls} in between");
            }
        }

        [Test]
        public void RaidPulse_Plus0Dies_Plus5IsInTheBand_Plus8Passes([Values(30, 45, 60, 75, 90)] int level)
        {
            foreach (var cls in new[] { ClassId.Bulwark, ClassId.BladeDancer, ClassId.Astromancer, ClassId.Tracker, ClassId.Wellkeeper })
            {
                var profile = DefaultContent.CreateClass(cls).ToProfile();
                float Chance(int enhance) => GearBalance.RaidPulseDeathChance(cls, level,
                    GearBalance.CombatPower(profile, level, GearBalance.RaidEntryLoadout(cls, level, enhance).Slots));
                Assert.AreEqual(1f, Chance(0), $"{cls} +0");
                Assert.AreEqual(GearBalance.RaidPulseBandDeathChance, Chance(5), $"{cls} +5");
                Assert.AreEqual(0f, Chance(8), $"{cls} +8");
                // The lines themselves belong to the upper band.
                Assert.AreEqual(GearBalance.RaidPulseBandDeathChance,
                    GearBalance.RaidPulseDeathChance(cls, level, GearBalance.RaidPulseKillPower(cls, level)), $"{cls} kill line");
                Assert.AreEqual(0f, GearBalance.RaidPulseDeathChance(cls, level, GearBalance.RaidPulseSafePower(cls, level)), $"{cls} safe line");
            }
        }
    }
}
