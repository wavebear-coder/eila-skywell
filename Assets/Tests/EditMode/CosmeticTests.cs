using System.Linq;
using NUnit.Framework;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Cosmetics;
using ProjectJ.Core.Growth;
using ProjectJ.Core.Items;
using ProjectJ.Core.Save;
using UnityEngine;

namespace ProjectJ.Tests.EditMode
{
    /// <summary>외형 (코스튬 · 탈것 · 펫): catalog, 뽑기, 합성, 펫 성장 · 초월, stats, save.</summary>
    public class CosmeticTests
    {
        private sealed class FixedRandom : IRandomSource
        {
            private readonly float _value;
            public FixedRandom(float value) => _value = value;
            public float NextFloat() => _value;
        }

        private static float Sum(StatLine[] lines, ItemStat stat) => lines.Where(l => l.Stat == stat).Sum(l => l.Value);

        [Test]
        public void Catalog_HasEveryKindAtEveryGrade_WithItsOwnStatFamily()
        {
            for (int g = 0; g < CosmeticCatalog.GradeCount; g++)
            {
                var grade = (ItemGrade)g;
                foreach (var w in CosmeticCatalog.Of(CosmeticKind.WeaponCostume, grade))
                {
                    Assert.Greater(Sum(w.Stats, ItemStat.Attack) + Sum(w.Stats, ItemStat.BasicAttackPower) + Sum(w.Stats, ItemStat.SkillAttackPower), 0f, w.Id);
                    Assert.Greater(Sum(w.Stats, ItemStat.AttackSpeedPct), 0f, w.Id);
                }
                foreach (var b in CosmeticCatalog.Of(CosmeticKind.BodyCostume, grade))
                {
                    Assert.Greater(Sum(b.Stats, ItemStat.ExpGainPct), 0f, b.Id);
                    Assert.Greater(Sum(b.Stats, ItemStat.Defense) + Sum(b.Stats, ItemStat.BasicDefense) + Sum(b.Stats, ItemStat.SkillDefense), 0f, b.Id);
                }
                foreach (var m in CosmeticCatalog.Of(CosmeticKind.Mount, grade))
                {
                    Assert.AreEqual(CosmeticCatalog.MountSpeedByGrade[g], m.MountSpeed, 1e-4f, m.Id);
                    Assert.Greater(Sum(m.Stats, ItemStat.Evasion), 0f, m.Id);
                }
                Assert.AreEqual(CosmeticCatalog.CostumesPerGrade[g], CosmeticCatalog.Of(CosmeticKind.WeaponCostume, grade).Count);
                Assert.AreEqual(CosmeticCatalog.CostumesPerGrade[g], CosmeticCatalog.Of(CosmeticKind.BodyCostume, grade).Count);
                Assert.AreEqual(2, CosmeticCatalog.Of(CosmeticKind.Mount, grade).Count);
                Assert.AreEqual(5, CosmeticCatalog.Of(CosmeticKind.Pet, grade).Count, "every species at every grade (초월 path)");
            }
            CollectionAssert.AreEqual(new[] { 90, 80, 60, 40, 20, 3 }, CosmeticCatalog.CostumesPerGrade);
            Assert.AreEqual(2 * 293 + 6 * 2 + 6 * 5, CosmeticCatalog.All.Count);
            Assert.AreEqual(CosmeticCatalog.All.Count, CosmeticCatalog.All.Select(d => d.Id).Distinct().Count(), "unique ids");
            foreach (var kind in new[] { CosmeticKind.WeaponCostume, CosmeticKind.BodyCostume })
            {
                var names = CosmeticCatalog.All.Where(d => d.Kind == kind).Select(d => d.Name).ToList();
                Assert.AreEqual(names.Count, names.Distinct().Count(), $"unique {kind} names");
            }
            Assert.AreEqual("새벽불꽃 검", CosmeticCatalog.Find("cw_4_a").Name, "old saves keep their costume");
            Assert.AreEqual("바닷바람 셔츠", CosmeticCatalog.Find("cb_1_b").Name);
            for (int g = 1; g < CosmeticCatalog.GradeCount; g++)
                Assert.Greater(CosmeticCatalog.MountSpeedByGrade[g], CosmeticCatalog.MountSpeedByGrade[g - 1], "speed steps up by grade");
        }

        private static float BaseValue(CosmeticCatalog.CostumeOption[] options, ItemStat stat, int grade) =>
            options.First(o => o.Stat == stat).Values[grade];

        [Test]
        public void CostumeBaseOptions_FollowTheGradeCurve_FromTheMythicBase()
        {
            // 신화 대비 45 / 55 / 65 / 75 / 85 / 100%, 고정 수치는 5 단위 올림.
            var w = CosmeticCatalog.WeaponBase;
            foreach (var choice in CosmeticCatalog.WeaponPowerChoice.Concat(CosmeticCatalog.BodyGuardChoice))
                CollectionAssert.AreEqual(new float[] { 115, 140, 165, 190, 215, 250 }, choice.Values, choice.Stat.ToString());
            CollectionAssert.AreEqual(new[] { ItemStat.Attack, ItemStat.BasicAttackPower, ItemStat.SkillAttackPower },
                CosmeticCatalog.WeaponPowerChoice.Select(o => o.Stat).ToArray());
            CollectionAssert.AreEqual(new[] { ItemStat.Defense, ItemStat.BasicDefense, ItemStat.SkillDefense },
                CosmeticCatalog.BodyGuardChoice.Select(o => o.Stat).ToArray());
            CollectionAssert.AreEqual(new float[] { 54, 66, 78, 90, 102, 120 }, w.First(o => o.Stat == ItemStat.AttackSpeedPct).Values);
            CollectionAssert.AreEqual(new float[] { 90, 110, 130, 150, 170, 200 }, w.First(o => o.Stat == ItemStat.Crit).Values);
            CollectionAssert.AreEqual(new float[] { 45, 55, 65, 75, 85, 100 }, w.First(o => o.Stat == ItemStat.Penetration).Values);
            CollectionAssert.AreEqual(new float[] { 115, 140, 165, 190, 215, 250 }, w.First(o => o.Stat == ItemStat.Accuracy).Values);
            var b = CosmeticCatalog.BodyBase;
            CollectionAssert.AreEqual(new[] { 22.5f, 27.5f, 32.5f, 37.5f, 42.5f, 50f }, b.First(o => o.Stat == ItemStat.ExpGainPct).Values);
            CollectionAssert.AreEqual(new float[] { 30, 35, 40, 45, 55, 60 }, b.First(o => o.Stat == ItemStat.PotionHealFlat).Values);
            CollectionAssert.AreEqual(new float[] { 115, 140, 165, 190, 215, 250 }, b.First(o => o.Stat == ItemStat.Evasion).Values);
            Assert.AreEqual(4, w.Length);
            Assert.AreEqual(4, b.Length);
            Assert.AreEqual(5, CosmeticCatalog.BaseLineCount(CosmeticKind.WeaponCostume), "기본 5줄 = 1 of 3 + 4");

            // 심화 (고급 / 영웅 / 전설 / 신화).
            CollectionAssert.AreEqual(new float[] { 0, 0, 75, 100, 125, 150 }, CosmeticCatalog.WeaponDeep[0].Values);
            CollectionAssert.AreEqual(new float[] { 0, 0, 65, 80, 95, 110 }, CosmeticCatalog.WeaponDeep[1].Values);
            CollectionAssert.AreEqual(new float[] { 0, 0, 36, 44, 52, 60 }, CosmeticCatalog.BodyDeep[4].Values);
            CollectionAssert.AreEqual(new float[] { 0, 0, 29, 36, 43, 50 }, CosmeticCatalog.BodyDeep[6].Values);
            Assert.AreEqual(21, CosmeticCatalog.DeepPairs.Length, "7 후보 중 2줄");
        }

        [Test]
        public void CostumeLines_BaseForAll_DeepFromRare_SpecialFromLegendary_MythicExtra()
        {
            foreach (var kind in new[] { CosmeticKind.WeaponCostume, CosmeticKind.BodyCostume })
            {
                int baseLines = CosmeticCatalog.BaseLineCount(kind);
                int[] expected = { baseLines, baseLines, baseLines + 2, baseLines + 2, baseLines + 3, baseLines + 4 };
                for (int g = 0; g < CosmeticCatalog.GradeCount; g++)
                    foreach (var d in CosmeticCatalog.Of(kind, (ItemGrade)g))
                        Assert.AreEqual(expected[g], d.Stats.Length, $"{d.Id} {d.Name}");
            }
            Assert.AreEqual(3, CosmeticCatalog.CostumesPerGrade[5], "신화 3종 고정");

            // Same grade → same 기본 옵션; 전설 20 are all different 심화 + 특수 combos, 특수 7 / 7 / 6.
            var legendary = CosmeticCatalog.Of(CosmeticKind.WeaponCostume, ItemGrade.Legendary);
            ItemStat[] power = { ItemStat.Attack, ItemStat.BasicAttackPower, ItemStat.SkillAttackPower };
            foreach (var kind in new[] { CosmeticKind.WeaponCostume, CosmeticKind.BodyCostume })
            {
                var three = kind == CosmeticKind.WeaponCostume ? power : new[] { ItemStat.Defense, ItemStat.BasicDefense, ItemStat.SkillDefense };
                foreach (var d in CosmeticCatalog.All.Where(x => x.Kind == kind))
                    Assert.AreEqual(1, d.Stats.Count(l => three.Contains(l.Stat)), $"{d.Id}: exactly one of the three");
                foreach (var stat in three)
                    Assert.Greater(CosmeticCatalog.Of(kind, ItemGrade.Normal).Count(d => Sum(d.Stats, stat) > 0f), 25, $"{stat} is common");
            }
            Assert.IsTrue(legendary.All(d => power.Sum(p => Sum(d.Stats, p)) == 215f));
            var choiceSpecial = legendary.Select(d => string.Join(",", d.Stats.Where(l => power.Contains(l.Stat) || l.Value == 3f).Select(l => l.Stat))).Distinct().Count();
            Assert.AreEqual(9, choiceSpecial, "every 기본 choice meets every 특수");
            var signatures = legendary.Select(d => string.Join(",", d.Stats.Select(l => l.Stat))).ToList();
            Assert.AreEqual(20, signatures.Distinct().Count(), "every 전설 design is unique");
            Assert.AreEqual(7, legendary.Count(d => Sum(d.Stats, ItemStat.AttackPct) == 3f));
            Assert.AreEqual(7, legendary.Count(d => Sum(d.Stats, ItemStat.BasicAttackPowerPct) == 3f));
            Assert.AreEqual(6, legendary.Count(d => Sum(d.Stats, ItemStat.SkillAttackPowerPct) == 3f));

            // 고급 60: the 21 pairs repeat evenly (2–3 each).
            var rare = CosmeticCatalog.Of(CosmeticKind.BodyCostume, ItemGrade.Rare);
            var counts = rare.GroupBy(d => string.Join(",", d.Stats.Skip(5).Select(l => l.Stat))).Select(gr => gr.Count()).ToList();
            Assert.AreEqual(21, counts.Count);
            Assert.IsTrue(counts.All(n => n == 2 || n == 3));
        }

        [Test]
        public void MythicCostumes_AreTheThreeHandPickedBuilds()
        {
            var a = CosmeticCatalog.Find("cw_5_a"); // ① 일반 공격 특화
            Assert.AreEqual(150f, Sum(a.Stats, ItemStat.BasicPenetration));
            Assert.AreEqual(110f, Sum(a.Stats, ItemStat.BasicCrit));
            Assert.AreEqual(7f, Sum(a.Stats, ItemStat.BasicAttackPowerPct));
            Assert.AreEqual(3f, Sum(a.Stats, ItemStat.MaximizePct));
            Assert.AreEqual(250f, Sum(a.Stats, ItemStat.BasicAttackPower), "① 일반공격력");
            Assert.AreEqual(0f, Sum(a.Stats, ItemStat.Attack));
            Assert.AreEqual(120f, Sum(a.Stats, ItemStat.AttackSpeedPct));
            var b = CosmeticCatalog.Find("cw_5_b"); // ② 스킬 특화
            Assert.AreEqual(150f, Sum(b.Stats, ItemStat.SkillPenetration));
            Assert.AreEqual(7f, Sum(b.Stats, ItemStat.SkillAttackPowerPct));
            Assert.AreEqual(250f, Sum(b.Stats, ItemStat.SkillAttackPower), "② 스킬공격력");
            var c = CosmeticCatalog.Find("cw_5_02"); // ③ 만능
            Assert.AreEqual(150f, Sum(c.Stats, ItemStat.BasicPenetration));
            Assert.AreEqual(150f, Sum(c.Stats, ItemStat.SkillPenetration));
            Assert.AreEqual(7f, Sum(c.Stats, ItemStat.AttackPct));
            Assert.AreEqual(250f, Sum(c.Stats, ItemStat.Attack), "③ 공격력");

            var body = CosmeticCatalog.Find("cb_5_a");
            Assert.AreEqual(150f, Sum(body.Stats, ItemStat.BasicAttackIgnore));
            Assert.AreEqual(110f, Sum(body.Stats, ItemStat.BasicCritResist));
            Assert.AreEqual(7f, Sum(body.Stats, ItemStat.BasicDefensePct));
            Assert.AreEqual(3f, Sum(body.Stats, ItemStat.DamageReductionPct));
            Assert.AreEqual(250f, Sum(body.Stats, ItemStat.BasicDefense));
            var survive = CosmeticCatalog.Find("cb_5_02"); // ③ 생존: 기본 물약 60 + 심화 물약 60
            Assert.AreEqual(120f, Sum(survive.Stats, ItemStat.PotionHealFlat));
            Assert.AreEqual(50f, Sum(survive.Stats, ItemStat.HpRegenFlat));
            Assert.AreEqual(7f, Sum(survive.Stats, ItemStat.DefensePct));
            Assert.AreEqual(250f, Sum(survive.Stats, ItemStat.Defense));
        }

        [Test]
        public void NewCostumeStats_ApplyToCombatStats()
        {
            var bonus = new StatBonus();
            bonus.Add(ItemStat.Attack, 100f);
            bonus.Add(ItemStat.AttackPct, 10f);
            bonus.Add(ItemStat.Defense, 50f);
            bonus.Add(ItemStat.DefensePct, 20f);
            bonus.Add(ItemStat.BasicPenetration, 150f);
            bonus.Add(ItemStat.SkillAttackPowerPct, 7f);
            bonus.Add(ItemStat.BasicDefensePct, 7f);
            bonus.Add(ItemStat.BasicAttackIgnore, 150f);
            bonus.Add(ItemStat.PotionHealFlat, 60f);
            bonus.Add(ItemStat.HpRegenFlat, 50f);
            bonus.Add(ItemStat.MpRegenFlat, 50f);
            var s = bonus.ApplyTo(new CombatStats { Attack = 100f, Defense = 50f });
            Assert.AreEqual(220f, s.Attack, 1e-3f, "(100 + 100) × 1.1");
            Assert.AreEqual(120f, s.Defense, 1e-3f, "(50 + 50) × 1.2");
            Assert.AreEqual(150f, s.BasicPenetration);
            Assert.AreEqual(0.07f, s.SkillPowerBonus, 1e-5f);
            Assert.AreEqual(0.07f, s.BasicDefenseBonus, 1e-5f);
            Assert.AreEqual(150f, s.BasicAttackIgnore);
            Assert.AreEqual(60f, s.PotionHealFlat);
            Assert.AreEqual(50f, s.HpRegenFlat);
            Assert.AreEqual(50f, s.MpRegenFlat);
            Assert.AreEqual(15f, StatFormula.NaturalRegenInterval);
            Assert.AreEqual("HP 자연 회복량 +50/15초", ItemStats.Format(ItemStat.HpRegenFlat, 50f));
        }

        [Test]
        public void NewCostumeStats_ChangeTheExpectedHit()
        {
            var a = new CombatStats { Attack = 300f, CritMultiplier = 1.5f };
            var d = new CombatStats { Defense = 200f };
            float plain = ProjectJ.Gameplay.GearBalance.ExpectedHit(a, d, true);
            var pierce = a;
            pierce.BasicPenetration = 150f;
            Assert.Greater(ProjectJ.Gameplay.GearBalance.ExpectedHit(pierce, d, true), plain, "일반공격 방어력 무시");
            Assert.AreEqual(plain, ProjectJ.Gameplay.GearBalance.ExpectedHit(pierce, d, false), 1e-3f, "not on skills");
            var power = a;
            power.BasicPowerBonus = 0.07f;
            Assert.AreEqual(plain * 1.07f, ProjectJ.Gameplay.GearBalance.ExpectedHit(power, d, true), plain * 1e-4f, "일반공격력 증가율");
            var guard = d;
            guard.BasicAttackIgnore = 150f;
            Assert.Less(ProjectJ.Gameplay.GearBalance.ExpectedHit(a, guard, true), plain, "일반공격력 무시");
            guard = d;
            guard.SkillDefenseBonus = 0.07f;
            Assert.Less(ProjectJ.Gameplay.GearBalance.ExpectedHit(a, guard, false), ProjectJ.Gameplay.GearBalance.ExpectedHit(a, d, false), "스킬 방어력 증가율");
            guard = d;
            guard.AttackIgnore = 0.06f;
            Assert.AreEqual(plain * 0.94f, ProjectJ.Gameplay.GearBalance.ExpectedHit(a, guard, true), plain * 1e-4f, "공격력 무시율 (일반)");
            float skill = ProjectJ.Gameplay.GearBalance.ExpectedHit(a, d, false);
            Assert.AreEqual(skill * 0.94f, ProjectJ.Gameplay.GearBalance.ExpectedHit(a, guard, false), skill * 1e-4f, "공격력 무시율 (스킬)");
            var bonus = new StatBonus();
            bonus.Add(ItemStat.AttackIgnorePct, 6f);
            bonus.Add(ItemStat.PvpAttackPct, 6f);
            bonus.Add(ItemStat.PvpDefensePct, 6f);
            var applied = bonus.ApplyTo(new CombatStats());
            Assert.AreEqual(0.06f, applied.AttackIgnore, 1e-5f);
            Assert.AreEqual(0.06f, applied.PvpAttack, 1e-5f);
            Assert.AreEqual(0.06f, applied.PvpDefense, 1e-5f);
        }

        [Test]
        public void Pets_EachSpeciesHasDifferentAbilities()
        {
            var signatures = CosmeticCatalog.Of(CosmeticKind.Pet, ItemGrade.Normal)
                .Select(p => string.Join(",", p.Stats.Select(s => s.Stat.ToString()).OrderBy(x => x)))
                .ToList();
            Assert.AreEqual(signatures.Count, signatures.Distinct().Count());
        }

        [Test]
        public void GachaRates_SumTo100_AndRollPicksTheRightGrade()
        {
            Assert.AreEqual(100f, CosmeticRules.GachaRates.Sum(), 1e-3f);
            Assert.AreEqual(ItemGrade.Normal, Gacha.RollGrade(new FixedRandom(0f)));
            Assert.AreEqual(ItemGrade.Normal, Gacha.RollGrade(new FixedRandom(0.6f)), "노말 73.948%");
            Assert.AreEqual(ItemGrade.Magic, Gacha.RollGrade(new FixedRandom(0.8f)));
            Assert.AreEqual(ItemGrade.Rare, Gacha.RollGrade(new FixedRandom(0.96f)), "고급 5%");
            Assert.AreEqual(ItemGrade.Legendary, Gacha.RollGrade(new FixedRandom(0.9997f)));
            Assert.AreEqual(ItemGrade.Mythic, Gacha.RollGrade(new FixedRandom(0.99999f)));
            CollectionAssert.AreEqual(new[] { 73.948f, 20f, 5f, 1f, 0.05f, 0.002f }, CosmeticRules.GachaRates);
            CollectionAssert.AreEqual(new[] { 0.3f, 0.15f, 0.11f, 0.1f, 0.05f }, CosmeticRules.MergeSuccess);
        }

        [Test]
        public void Draw_SpendsTickets_AndNeedsEnough()
        {
            var c = new CosmeticCollection();
            Assert.IsNull(Gacha.Draw(c, GachaBanner.Pet, 1, new FixedRandom(0f)), "no 뽑기권");
            c.AddTickets(GachaBanner.Pet, 3);
            var got = Gacha.Draw(c, GachaBanner.Pet, 2, new FixedRandom(0f));
            Assert.AreEqual(2, got.Count);
            Assert.IsTrue(got.All(i => i.Def.IsPet && i.Def.Grade == ItemGrade.Normal));
            Assert.AreEqual(1, c.Tickets(GachaBanner.Pet));
            Assert.AreEqual(0, c.Tickets(GachaBanner.Costume), "tickets are per kind");
            Assert.IsNull(Gacha.Draw(c, GachaBanner.Pet, 10, new FixedRandom(0f)));
            Assert.AreEqual(1, c.Tickets(GachaBanner.Pet), "a refused draw spends nothing");

            c.AddTickets(GachaBanner.Costume, 20);
            var costumes = Gacha.Draw(c, GachaBanner.Costume, 20, new SystemRandomSource(3));
            Assert.IsTrue(costumes.All(i => i.Def.Kind == CosmeticKind.WeaponCostume || i.Def.Kind == CosmeticKind.BodyCostume));
        }

        [Test]
        public void Draw_PaysCrystalsDirectly_200Each_2000ForTenPlusOne_TicketsFirst()
        {
            Assert.AreEqual(200, CosmeticRules.TicketPrice);
            Assert.AreEqual(2000, CosmeticRules.TicketCost(CosmeticRules.BundleDraws));
            Assert.AreEqual(10000, CosmeticRules.TestChargeAmount);
            var c = new CosmeticCollection();
            Assert.IsNull(Gacha.Draw(c, GachaBanner.Mount, 1, new FixedRandom(0f)), "no 샘결정");
            c.AddCrystals(CosmeticRules.TestChargeAmount);
            Assert.AreEqual(11, Gacha.Draw(c, GachaBanner.Mount, 11, new FixedRandom(0f)).Count);
            Assert.AreEqual(8000, c.Crystals, "10+1 = 2,000");
            Assert.AreEqual(1, Gacha.Draw(c, GachaBanner.Mount, 1, new FixedRandom(0f)).Count);
            Assert.AreEqual(7800, c.Crystals, "1회 = 200");
            Assert.AreEqual(0, c.Tickets(GachaBanner.Mount), "no 뽑기권 involved");

            c.AddTickets(GachaBanner.Mount, 1);
            Gacha.Draw(c, GachaBanner.Mount, 1, new FixedRandom(0f));
            Assert.AreEqual(0, c.Tickets(GachaBanner.Mount), "a raid 뽑기권 is used first");
            Assert.AreEqual(7800, c.Crystals);
            c.AddTickets(GachaBanner.Mount, 3);
            Gacha.Draw(c, GachaBanner.Mount, 11, new FixedRandom(0f));
            Assert.AreEqual(3, c.Tickets(GachaBanner.Mount), "not enough tickets for 11: 샘결정 pays");
            Assert.AreEqual(5800, c.Crystals);
        }

        [Test]
        public void Merge_FourOfAGrade_SucceedsUpOrFallsBackToSameGrade_AndNeverUsesTheWornOne()
        {
            var c = new CosmeticCollection();
            var worn = c.Add("mt_0_a");
            c.Equip(worn.Uid);
            for (int i = 0; i < 3; i++) c.Add("mt_0_b");
            var r = c.Merge(CosmeticKind.Mount, ItemGrade.Normal, new FixedRandom(0f));
            Assert.IsFalse(r.Done, "only 3 unworn");
            StringAssert.Contains("4개", r.Error);

            var spareOfWorn = c.Add("mt_0_a");
            var candidates = c.MergeCandidates(CosmeticKind.Mount, ItemGrade.Normal);
            Assert.AreEqual(4, candidates.Count);
            Assert.AreEqual("mt_0_b", candidates.Last().DefId, "the only spare-less look goes last");
            Assert.AreNotSame(spareOfWorn, candidates.Last(), "spare copies are used first");
            r = c.Merge(CosmeticKind.Mount, ItemGrade.Normal, new FixedRandom(0f));
            Assert.IsTrue(r.Done && r.Upgraded);
            Assert.AreEqual(ItemGrade.Magic, r.Result.Def.Grade);
            Assert.AreEqual(CosmeticKind.Mount, r.Result.Def.Kind);
            Assert.AreSame(worn, c.Find(worn.Uid), "worn mount kept");
            Assert.AreEqual(2, c.Owned.Count);

            for (int i = 0; i < 4; i++) c.Add("cw_1_a");
            r = c.Merge(CosmeticKind.WeaponCostume, ItemGrade.Magic, new FixedRandom(0.99f));
            Assert.IsTrue(r.Done);
            Assert.IsFalse(r.Upgraded);
            Assert.AreEqual(ItemGrade.Magic, r.Result.Def.Grade, "failure: a look of the same grade");

            for (int i = 0; i < 4; i++) c.Add(CosmeticCatalog.Of(CosmeticKind.Pet, ItemGrade.Normal)[0].Id);
            var leveled = c.MergeCandidates(CosmeticKind.Pet, ItemGrade.Normal)[0];
            leveled.Level = 7;
            r = c.Merge(CosmeticKind.Pet, ItemGrade.Normal, new FixedRandom(0f));
            Assert.IsTrue(r.Done, "pets merge too (same rates as costumes)");
            Assert.IsTrue(r.Upgraded);
            Assert.AreEqual(CosmeticKind.Pet, r.Result.Def.Kind);
            Assert.AreEqual(ItemGrade.Magic, r.Result.Def.Grade);
            Assert.AreEqual(1, r.Result.Level, "merged pet starts at Lv.1");
            Assert.IsNull(c.Find(leveled.Uid), "inputs consumed");
            Assert.IsFalse(c.Merge(CosmeticKind.Mount, ItemGrade.Mythic, new FixedRandom(0f)).Done);
        }

        [Test]
        public void MergePity_GuaranteesAfterTheFailStreak_PerKindAndGrade_AndResetsOnSuccess()
        {
            CollectionAssert.AreEqual(new[] { 0, 0, 15, 10, 8 }, CosmeticRules.MergePity);
            var c = new CosmeticCollection();
            string legendaryMount = CosmeticCatalog.Of(CosmeticKind.Mount, ItemGrade.Legendary)[0].Id;
            var fail = new FixedRandom(0.99f);
            for (int n = 0; n < 8; n++)
            {
                for (int i = 0; i < 4; i++) c.Add(legendaryMount);
                var r = c.Merge(CosmeticKind.Mount, ItemGrade.Legendary, fail);
                Assert.IsFalse(r.Upgraded, $"fail {n + 1}");
            }
            Assert.AreEqual(8, c.MergeFailCount(CosmeticKind.Mount, ItemGrade.Legendary));
            Assert.IsTrue(c.MergePityReady(CosmeticKind.Mount, ItemGrade.Legendary));
            Assert.IsFalse(c.MergePityReady(CosmeticKind.BodyCostume, ItemGrade.Legendary), "천장 is per kind");

            for (int i = 0; i < 4; i++) c.Add(legendaryMount);
            var pity = c.Merge(CosmeticKind.Mount, ItemGrade.Legendary, fail);
            Assert.IsTrue(pity.Upgraded && pity.Pity, "9th 합성 after 8 fails: 신화 확정");
            Assert.AreEqual(ItemGrade.Mythic, pity.Result.Def.Grade);
            Assert.AreEqual(0, c.MergeFailCount(CosmeticKind.Mount, ItemGrade.Legendary), "reset on success");

            // No 천장 below 고급.
            for (int n = 0; n < 30; n++)
            {
                for (int i = 0; i < 4; i++) c.Add(CosmeticCatalog.Of(CosmeticKind.Mount, ItemGrade.Normal)[0].Id);
                Assert.IsFalse(c.Merge(CosmeticKind.Mount, ItemGrade.Normal, fail).Upgraded);
            }
        }

        [Test]
        public void Pet_LevelsWithExp_UpToTheCap_AndStatsGrow()
        {
            var c = new CosmeticCollection();
            var pet = c.Add(CosmeticCatalog.PetOf(PetSpecies.EmberLizard, ItemGrade.Normal).Id);
            Assert.AreEqual(0, c.GainPetExp(10_000), "only the worn pet learns");
            c.Equip(pet.Uid);
            var lv1 = new StatBonus();
            c.AddBonusTo(ref lv1);

            Assert.AreEqual(1, c.GainPetExp(CosmeticRules.PetExpToNext(1)));
            Assert.AreEqual(2, pet.Level);
            c.GainPetExp(1_000_000);
            Assert.AreEqual(CosmeticRules.PetMaxLevel, pet.Level);
            Assert.IsTrue(pet.IsMaxLevel);
            Assert.AreEqual(0, c.GainPetExp(1000));

            var max = new StatBonus();
            c.AddBonusTo(ref max);
            Assert.AreEqual(1f, CosmeticRules.PetStatScale(CosmeticRules.PetMaxLevel), 1e-5f, "기본 option values are the MAX values");
            Assert.AreEqual(max[ItemStat.BasicAttackPower] * CosmeticRules.PetStatScale(1), lv1[ItemStat.BasicAttackPower], 1e-3f);
            Assert.AreEqual(2.45f, max[ItemStat.BasicAttackPower] / lv1[ItemStat.BasicAttackPower], 1e-3f, "Lv.30 = ×2.45 of Lv.1");
            Assert.Greater(max[ItemStat.BasicDefense], lv1[ItemStat.BasicDefense]);
        }

        /// <summary>
        /// 펫 options: 기본 2줄 (신화 MAX = the values below, lower grades on the costume grade curve, level-scaled),
        /// 심화 2줄 from 고급 (명중 · 회피 · HP / MP 자연 회복 중 2개, per species), 특화 2줄 from 전설 (종류별 + PvP 공격력/방어력 %, 3% / 6%, fixed).
        /// </summary>
        [Test]
        public void Pets_MythicMaxValues_DeepFromRare_SpecialFromLegendary()
        {
            float Max(PetSpecies s, ItemGrade g, ItemStat stat)
            {
                var inst = new CosmeticInstance { DefId = CosmeticCatalog.PetOf(s, g).Id, Level = CosmeticRules.PetMaxLevel };
                var line = CosmeticCollection.StatsOf(inst).Find(l => l.Stat == stat);
                return line.Stat == stat ? line.Value : 0f;
            }
            var M = ItemGrade.Mythic;
            Assert.AreEqual(220f, Max(PetSpecies.ShardFox, M, ItemStat.BasicAttackPower));
            Assert.AreEqual(220f, Max(PetSpecies.ShardFox, M, ItemStat.SkillAttackPower));
            Assert.AreEqual(6f, Max(PetSpecies.ShardFox, M, ItemStat.PvpAttackPct), "특화 2번째 줄 = PvP");
            Assert.AreEqual(3f, Max(PetSpecies.ShardFox, ItemGrade.Legendary, ItemStat.PvpAttackPct));
            Assert.AreEqual(0f, Max(PetSpecies.ShardFox, ItemGrade.Heroic, ItemStat.PvpAttackPct));
            Assert.AreEqual(6f, Max(PetSpecies.MossTurtle, M, ItemStat.PvpDefensePct));
            Assert.AreEqual(220f, Max(PetSpecies.MossTurtle, M, ItemStat.BasicDefense));
            Assert.AreEqual(220f, Max(PetSpecies.MossTurtle, M, ItemStat.SkillDefense));
            Assert.AreEqual(6f, Max(PetSpecies.MossTurtle, M, ItemStat.AttackIgnorePct), "이끼거북 특화 = 공격력 무시율");
            Assert.AreEqual(220f, Max(PetSpecies.StarOwl, M, ItemStat.SkillAttackPower));
            Assert.AreEqual(220f, Max(PetSpecies.StarOwl, M, ItemStat.SkillDefense));
            Assert.AreEqual(220f, Max(PetSpecies.SpringSprite, M, ItemStat.SkillAttackPower));
            Assert.AreEqual(220f, Max(PetSpecies.SpringSprite, M, ItemStat.BasicDefense));
            Assert.AreEqual(6f, Max(PetSpecies.SpringSprite, M, ItemStat.PvpDefensePct));
            Assert.AreEqual(6f, Max(PetSpecies.SpringSprite, M, ItemStat.SkillDamagePct), "샘물정령 특화 = 스킬 피해 증가");
            Assert.AreEqual(220f, Max(PetSpecies.EmberLizard, M, ItemStat.BasicAttackPower));
            Assert.AreEqual(220f, Max(PetSpecies.EmberLizard, M, ItemStat.BasicDefense));
            // 4 base stats (일반/스킬 공격력 · 방어력) × 5 pets × 2 lines = 10 lines, 공격 5 · 방어 5.
            var counts = new System.Collections.Generic.Dictionary<ItemStat, int>();
            foreach (PetSpecies sp in System.Enum.GetValues(typeof(PetSpecies)))
            {
                if (sp == PetSpecies.None) continue;
                var opts = CosmeticCatalog.PetOptions(sp);
                for (int i = 0; i < CosmeticRules.PetBaseLines; i++)
                    counts[opts[i].Stat] = (counts.TryGetValue(opts[i].Stat, out var n) ? n : 0) + 1;
            }
            Assert.AreEqual(4, counts.Count, "일반/스킬 공격력 · 방어력 4종을 모두 사용");
            foreach (var kv in counts) Assert.That(kv.Value, Is.InRange(2, 3), kv.Key.ToString());
            Assert.AreEqual(5, counts[ItemStat.BasicAttackPower] + counts[ItemStat.SkillAttackPower], "공격 5줄 · 방어 5줄");

            foreach (PetSpecies s in System.Enum.GetValues(typeof(PetSpecies)))
            {
                if (s == PetSpecies.None) continue;
                Assert.AreEqual(2, CosmeticCatalog.PetOf(s, ItemGrade.Magic).Stats.Length, "노말 · 매직: 기본만");
                Assert.AreEqual(4, CosmeticCatalog.PetOf(s, ItemGrade.Rare).Stats.Length, "고급: + 심화 2줄");
                Assert.AreEqual(4, CosmeticCatalog.PetOf(s, ItemGrade.Heroic).Stats.Length);
                Assert.AreEqual(6, CosmeticCatalog.PetOf(s, ItemGrade.Legendary).Stats.Length, "전설: + 특화 2줄");
                var mythic = CosmeticCatalog.PetOf(s, M).Stats;
                Assert.AreEqual(6, mythic.Length);
                Assert.Contains(mythic[5].Stat, new[] { ItemStat.PvpAttackPct, ItemStat.PvpDefensePct }, "특화 2번째 줄 = PvP");
                Assert.AreEqual(6f, mythic[5].Value);
                Assert.AreEqual(3f, CosmeticCatalog.PetOf(s, ItemGrade.Legendary).Stats[5].Value);
                foreach (var deep in new[] { mythic[2], mythic[3] })
                    Assert.Contains(deep.Stat, new[] { ItemStat.Accuracy, ItemStat.Evasion, ItemStat.HpRegenFlat, ItemStat.MpRegenFlat });
                Assert.AreEqual(6f, mythic[4].Value, "신화 특화 6%");
                Assert.AreEqual(3f, CosmeticCatalog.PetOf(s, ItemGrade.Legendary).Stats[4].Value, "전설 특화 3%");

                // 심화 · 특화 don't grow with the pet's level.
                var lv1 = CosmeticCollection.StatsOf(new CosmeticInstance { DefId = CosmeticCatalog.PetOf(s, M).Id, Level = 1 });
                Assert.AreEqual(mythic[3].Value, lv1[3].Value);
                Assert.AreEqual(mythic[4].Value, lv1[4].Value);
                Assert.Less(lv1[0].Value, mythic[0].Value);
            }
            Assert.AreEqual(ItemStat.ArmorIgnorePct, CosmeticCatalog.PetOf(PetSpecies.ShardFox, M).Stats[4].Stat);

            var bonus = new StatBonus();
            bonus.Add(ItemStat.ArmorIgnorePct, 6f);
            var applied = bonus.ApplyTo(new ProjectJ.Core.Combat.CombatStats());
            Assert.AreEqual(0.06f, applied.BasicArmorIgnore, 1e-5f, "방어력 무시율: basic and skill hits");
            Assert.AreEqual(0.06f, applied.SkillArmorIgnore, 1e-5f);
        }

        /// <summary>
        /// 펫 경험치 던전: Lv.15 then every 15 levels (6 단계), 14 monsters + a boss, once a day; more 펫 경험치 결정 and a
        /// growing 대 chance per 단계. Pets cap at Lv.30 (MAX), and crystals are never spent on a MAX pet.
        /// </summary>
        [Test]
        public void PetDungeon_Tiers_Rewards_DailyLimit_AndExpItemsUpToLv30()
        {
            Assert.AreEqual(30, CosmeticRules.PetMaxLevel);
            Assert.AreEqual(14, PetDungeonRules.Monsters);
            Assert.AreEqual(1, PetDungeonRules.DailyEntries);
            Assert.AreEqual(6, PetDungeonRules.Tiers.Length);
            for (int i = 0; i < PetDungeonRules.Tiers.Length; i++)
            {
                var t = PetDungeonRules.Tiers[i];
                Assert.AreEqual(15 + 15 * i, t.Level);
                if (i == 0) continue;
                var prev = PetDungeonRules.Tiers[i - 1];
                Assert.Greater(t.LargeChance, prev.LargeChance, "대 more likely each 단계");
                Assert.Greater(t.ExpectedExp, prev.ExpectedExp, "more pet EXP each 단계");
            }
            Assert.AreEqual(-1, PetDungeonRules.HighestFor(14));
            Assert.AreEqual(0, PetDungeonRules.HighestFor(15));
            Assert.AreEqual(5, PetDungeonRules.HighestFor(90));

            var all = PetDungeonRules.RollRewards(PetDungeonRules.Tiers[5], new FixedRandom(0f));
            Assert.AreEqual(PetDungeonRules.Tiers[5].ItemCount, all[(int)PetExpItem.Large], "roll below 대 chance → 대");
            var small = PetDungeonRules.RollRewards(PetDungeonRules.Tiers[0], new FixedRandom(0.99f));
            Assert.AreEqual(PetDungeonRules.Tiers[0].ItemCount, small[(int)PetExpItem.Small]);

            var store = new ProjectJ.Core.Raid.MemoryLockoutStore();
            var now = new System.DateTime(2026, 11, 23, 23, 0, 0);
            var daily = new DailyLockout(store, () => now, PetDungeonRules.DailyEntries);
            Assert.IsTrue(daily.TryConsume());
            Assert.IsFalse(daily.TryConsume(), "once a day");
            now = now.AddHours(2); // past midnight
            Assert.AreEqual(1, daily.Remaining);

            var c = new CosmeticCollection();
            var pet = c.Add(CosmeticCatalog.PetOf(PetSpecies.ShardFox, ItemGrade.Normal).Id);
            c.AddPetExpItems(PetExpItem.Large, 100);
            Assert.AreEqual(0, c.UsePetExpItems(PetExpItem.Large, 1, out _), "no worn pet");
            c.Equip(pet.Uid);
            Assert.AreEqual(1, c.UsePetExpItems(PetExpItem.Large, 1, out int levels));
            Assert.AreEqual(4, levels);
            Assert.AreEqual(5, pet.Level, "3,000 EXP: Lv.1 → 5 (300+600+900+1,200)");
            int used = c.UsePetExpItems(PetExpItem.Large, 100, out _);
            Assert.IsTrue(pet.IsMaxLevel);
            Assert.AreEqual(30, pet.Level);
            Assert.AreEqual(100 - 1 - used, c.PetExpItemCount(PetExpItem.Large), "stops at MAX — the rest are kept");
            Assert.Less(used, 99);
            Assert.AreEqual(0, c.UsePetExpItems(PetExpItem.Large, 1, out _), "nothing spent on a MAX pet");
        }

        [Test]
        public void Transcend_NeedsMaxLevelAndASecondCopy_AndGivesTheSameSpeciesOneGradeUp()
        {
            var c = new CosmeticCollection();
            string owlId = CosmeticCatalog.PetOf(PetSpecies.StarOwl, ItemGrade.Rare).Id;
            var main = c.Add(owlId);
            c.Equip(main.Uid);
            StringAssert.Contains("Lv.30", c.TranscendBlocker(main.Uid));
            c.GainPetExp(1_000_000);
            StringAssert.Contains("하나 더", c.TranscendBlocker(main.Uid));
            c.Add(CosmeticCatalog.PetOf(PetSpecies.StarOwl, ItemGrade.Heroic).Id); // other grade: not a partner
            c.Add(CosmeticCatalog.PetOf(PetSpecies.ShardFox, ItemGrade.Rare).Id); // other species: not a partner
            Assert.IsNotNull(c.TranscendBlocker(main.Uid));
            var partner = c.Add(owlId);
            Assert.IsNull(c.TranscendBlocker(main.Uid));

            var result = c.Transcend(main.Uid);
            Assert.IsNotNull(result);
            Assert.AreEqual(PetSpecies.StarOwl, result.Def.Species);
            Assert.AreEqual(ItemGrade.Heroic, result.Def.Grade);
            Assert.AreEqual(1, result.Level);
            Assert.IsNull(c.Find(main.Uid));
            Assert.IsNull(c.Find(partner.Uid));
            Assert.AreEqual(result.Uid, c.Pet, "the new pet takes the worn slot");

            var mythic = c.Add(CosmeticCatalog.PetOf(PetSpecies.StarOwl, ItemGrade.Mythic).Id);
            StringAssert.Contains("신화", c.TranscendBlocker(mythic.Uid));
        }

        [Test]
        public void WornLooks_AddStats_AndTheMountSpeedIsSeparate()
        {
            var c = new CosmeticCollection();
            var weapon = c.Add("cw_2_a");
            var body = c.Add("cb_2_b");
            var mount = c.Add("mt_3_a");
            foreach (var i in new[] { weapon, body, mount }) c.Equip(i.Uid);

            var bonus = new StatBonus();
            c.AddBonusTo(ref bonus);
            Assert.AreEqual(165f, bonus[ItemStat.Attack], 1e-3f);
            Assert.AreEqual(78f, bonus[ItemStat.AttackSpeedPct], 1e-3f);
            Assert.AreEqual(0f, bonus[ItemStat.BasicAttackPower], "design #0: 공격력 (one of three)");
            Assert.AreEqual(32.5f, bonus[ItemStat.ExpGainPct], 1e-3f);
            Assert.AreEqual(165f, bonus[ItemStat.Defense], 1e-3f);
            Assert.AreEqual(165f + CosmeticCatalog.MountEvasion[3], bonus[ItemStat.Evasion], 1e-3f, "전신 회피 + 탈것 회피");
            Assert.AreEqual(0f, bonus[ItemStat.MoveSpeedPct], "riding speed is not a permanent stat");
            Assert.AreEqual(CosmeticCatalog.MountSpeedByGrade[3], c.MountSpeed, 1e-4f);

            c.Unequip(CosmeticKind.Mount);
            Assert.AreEqual(0f, c.MountSpeed);
            Assert.IsFalse(c.HasMount);
        }

        [Test]
        public void Collection_SurvivesTheSaveFile_AndSanitizeDropsBrokenEntries()
        {
            var data = new SaveData();
            var c = data.Cosmetics;
            c.AddCrystals(1234);
            c.AddTickets(GachaBanner.Costume, 5);
            var pet = c.Add(CosmeticCatalog.PetOf(PetSpecies.MossTurtle, ItemGrade.Heroic).Id);
            c.Equip(pet.Uid);
            c.GainPetExp(CosmeticRules.PetExpToNext(1) + 7);

            var back = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data)).Cosmetics;
            back.Sanitize();
            Assert.AreEqual(1234, back.Crystals);
            Assert.AreEqual(5, back.Tickets(GachaBanner.Costume));
            var loadedPet = back.Equipped(CosmeticKind.Pet);
            Assert.IsNotNull(loadedPet);
            Assert.AreEqual(2, loadedPet.Level);
            Assert.AreEqual(7, loadedPet.Exp);

            back.Owned.Add(new CosmeticInstance { Uid = 99, DefId = "removed_look" });
            back.Mount = 99;
            back.Sanitize();
            Assert.IsNull(back.Find(99));
            Assert.AreEqual(0, back.Mount);
            Assert.AreEqual(99, back.LastUid, "uids never reused");

            var old = JsonUtility.FromJson<SaveData>("{\"Version\":4}");
            Assert.IsNotNull(old.Cosmetics, "saves from before 외형 load with an empty collection");
        }
    }
}
