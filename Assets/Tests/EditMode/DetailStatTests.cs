using System.Collections.Generic;
using NUnit.Framework;
using ProjectJ.Core.Items;
using ProjectJ.Core.Save;
using ProjectJ.Gameplay;

namespace ProjectJ.Tests.EditMode
{
    /// <summary>GDD §5.2 세부 능력치: categories, option pools without 1차 스탯, equipment conversion, save v4 migration.</summary>
    public class DetailStatTests
    {
        private static IEnumerable<ItemStat> AllStats()
        {
            for (int i = 0; i < ItemStats.Count; i++) yield return (ItemStat)i;
        }

        [Test]
        public void Categories_Attack_Defense_Utility_AsAgreed()
        {
            // 방어: 회피율 and 치명타 저항 have 일반공격 / 스킬 variants.
            foreach (var s in new[] { ItemStat.EvasionRatePct, ItemStat.BasicEvasionRatePct, ItemStat.SkillEvasionRatePct,
                         ItemStat.CritResist, ItemStat.BasicCritResist, ItemStat.SkillCritResist, ItemStat.BasicDefense, ItemStat.StatusResistPct })
                Assert.AreEqual(StatCategory.Defense, ItemStats.CategoryOf(s), s.ToString());
            // 보조: HP 관련 · 받는 회복량 · 물약 회복량.
            foreach (var s in new[] { ItemStat.MaxHealth, ItemStat.MaxHealthPct, ItemStat.HpRegenPct, ItemStat.HealingReceivedPct, ItemStat.PotionHealPct,
                         ItemStat.MaxMana, ItemStat.CooldownReductionPct, ItemStat.MoveSpeedPct, ItemStat.ExpGainPct })
                Assert.AreEqual(StatCategory.Utility, ItemStats.CategoryOf(s), s.ToString());
            foreach (var s in new[] { ItemStat.Attack, ItemStat.BasicAttackPower, ItemStat.SkillArmorIgnorePct, ItemStat.Penetration, ItemStat.HitRatePct,
                         ItemStat.SkillCritRatePct, ItemStat.MaximizePct, ItemStat.CastSpeedPct, ItemStat.StatusHitPct, ItemStat.StatusTargetDamagePct })
                Assert.AreEqual(StatCategory.Attack, ItemStats.CategoryOf(s), s.ToString());
            Assert.AreEqual(StatCategory.Legacy, ItemStats.CategoryOf(ItemStat.Strength));

            foreach (var s in AllStats())
                Assert.AreNotEqual(s.ToString(), ItemStats.DisplayName(s), $"{s} has a Korean name");
        }

        [Test]
        public void NoItemRollsLegacyPrimaryStats_AndSpecialsKeepGroupExclusions()
        {
            var items = new List<ItemData>(DefaultContent.CreateItems());
            items.AddRange(DefaultContent.CreateRaidSetItems());
            foreach (var d in items)
            {
                Assert.IsFalse(ItemStats.IsLegacy(d.MainStat), $"{d.Id} main");
                foreach (var s in d.OptionPool) Assert.IsFalse(ItemStats.IsLegacy(s), $"{d.Id} pool {s}");
                Assert.Greater(d.OptionPool.Length, 2, d.Id);
            }
            var weapon = ItemStats.SpecialPool(ItemSlotType.Weapon);
            CollectionAssert.DoesNotContain(weapon, ItemStat.DamageReductionPct);
            CollectionAssert.DoesNotContain(weapon, ItemStat.CooldownReductionPct);
            var armor = ItemStats.SpecialPool(ItemSlotType.Pants);
            CollectionAssert.DoesNotContain(armor, ItemStat.LifestealPct);
            CollectionAssert.DoesNotContain(armor, ItemStat.CooldownReductionPct);
            CollectionAssert.DoesNotContain(ItemStats.SpecialPool(ItemSlotType.Ring), ItemStat.LifestealPct);
            foreach (var t in new[] { ItemSlotType.Weapon, ItemSlotType.Helmet, ItemSlotType.Necklace })
                foreach (var s in ItemStats.SpecialPool(t))
                {
                    var (lo, hi) = ItemStats.SpecialRange(s, ItemGrade.Legendary);
                    Assert.Greater(hi, 0f, $"{s} has a 전설 range");
                    Assert.LessOrEqual(lo, hi);
                    Assert.IsTrue(ItemStats.IsSpecial(s));
                }
        }

        [Test]
        public void StatBonus_RatingsAreTenPerPercent_PercentsArePercent()
        {
            var b = new StatBonus();
            b.Add(ItemStat.BasicCrit, 50f);
            b.Add(ItemStat.SkillCritRatePct, 3f);
            b.Add(ItemStat.CritResist, 20f);
            b.Add(ItemStat.BasicEvasionRatePct, 4f);
            b.Add(ItemStat.SkillEvasion, 30f);
            b.Add(ItemStat.HitRatePct, 2f);
            b.Add(ItemStat.Accuracy, 10f);
            b.Add(ItemStat.MaxHealth, 100f);
            b.Add(ItemStat.MaxHealthPct, 10f);
            b.Add(ItemStat.Penetration, 12f);
            b.Add(ItemStat.SkillArmorIgnorePct, 80f); // capped at 50%
            b.Add(ItemStat.HealingReceivedPct, 6f);
            var s = b.ApplyTo(new ProjectJ.Core.Combat.CombatStats { MaxHealth = 400f, AttackInterval = 1f });
            Assert.AreEqual(0.05f, s.BasicCritChance, 1e-5);
            Assert.AreEqual(0.03f, s.SkillCritChance, 1e-5);
            Assert.AreEqual(0.02f, s.CritResist, 1e-5);
            Assert.AreEqual(0.04f, s.BasicEvasion, 1e-5);
            Assert.AreEqual(0.03f, s.SkillEvasion, 1e-5);
            Assert.AreEqual(0.03f, s.Accuracy, 1e-5, "명중 10 (1%) + 명중률 2%");
            Assert.AreEqual(550f, s.MaxHealth, 1e-3, "(400 + 100) × 1.1");
            Assert.AreEqual(12f, s.Penetration);
            Assert.AreEqual(ItemStats.MaxArmorIgnore, s.SkillArmorIgnore, 1e-5);
            Assert.AreEqual(0.06f, s.HealingReceived, 1e-5);
        }

        [Test]
        public void SaveV4_ConvertsPrimaryOptions_MergingSameStat()
        {
            var item = new ItemInstance { Uid = 1, TemplateId = "x", SlotType = ItemSlotType.Ring, ItemLevel = 10 };
            item.Options.Add(new ItemOption(ItemStat.Attack, 4f));
            item.Options.Add(new ItemOption(ItemStat.Strength, 3f));   // → 공격력 +3 (merged with the 4)
            item.Options.Add(new ItemOption(ItemStat.Vitality, 2f));   // → 최대 HP +20
            item.Options.Add(new ItemOption(ItemStat.Luck, 5f));       // → 치명타 +20
            item.Options.Add(new ItemOption(ItemStat.Spirit, 3f));     // → 회복량 증가 +6%
            var data = new SaveData { Version = 3 };
            data.Bag.Items.Add(item);
            Assert.AreEqual(SaveCheck.Ok, SaveRules.Migrate(data));
            Assert.AreEqual(SaveData.CurrentVersion, data.Version);

            var options = data.Bag.Items[0].Options;
            Assert.AreEqual(4, options.Count);
            foreach (var o in options) Assert.IsFalse(ItemStats.IsLegacy(o.Stat));
            Assert.AreEqual(7f, options.Find(o => o.Stat == ItemStat.Attack).Value);
            Assert.AreEqual(20f, options.Find(o => o.Stat == ItemStat.MaxHealth).Value);
            Assert.AreEqual(20f, options.Find(o => o.Stat == ItemStat.Crit).Value);
            Assert.AreEqual(6f, options.Find(o => o.Stat == ItemStat.HealPowerPct).Value);
        }

        [Test]
        public void HealPower_ShownAsRating_TenPerPercent()
        {
            Assert.AreEqual(0f, StatRatings.HealPowerRating(1f), 0.01f);
            Assert.AreEqual(3530f, StatRatings.HealPowerRating(4.53f), 0.5f);
            Assert.AreEqual("회복력 +40", ItemStats.Format(ItemStat.HealPowerPct, 4f));
            Assert.AreEqual("40", ItemStats.ValueText(ItemStat.HealPowerPct, 4f));
            Assert.AreEqual("5%", ItemStats.ValueText(ItemStat.CritDamagePct, 5f));
        }
    }
}
