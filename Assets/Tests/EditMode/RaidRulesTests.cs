using System;
using NUnit.Framework;
using ProjectJ.Core.AI;
using ProjectJ.Core.Items;
using ProjectJ.Core.Raid;

namespace ProjectJ.Tests.EditMode
{
    public class RaidRulesTests
    {
        private sealed class Unit
        {
            public bool Alive = true;
        }

        // ---------- threat ----------

        [Test]
        public void RaidSetGrades_LegendaryOrMythicOnly_MythicOddsPerRaid()
        {
            float[] mythic = { 35f, 30f, 25f, 20f, 10f };
            var raids = ProjectJ.Gameplay.RaidCatalog.All;
            Assert.AreEqual(mythic.Length, raids.Length);
            for (int i = 0; i < raids.Length; i++)
            {
                var w = raids[i].SetGradeWeights;
                Assert.AreEqual(0f, w[0] + w[1] + w[2] + w[3], $"raid {i}: 전설 이상만");
                Assert.AreEqual(mythic[i], w[5], $"raid {i} 신화");
                Assert.AreEqual(100f, w[4] + w[5], 1e-4, $"raid {i}");
            }
            Assert.AreEqual(3, ProjectJ.Gameplay.RaidController.SetItemsPerClear);
        }

        [Test]
        public void Threat_TopIsHighestValidCandidate()
        {
            var t = new ThreatTable<Unit>();
            Unit tank = new Unit(), dps = new Unit();
            t.Add(tank, 100f);
            t.Add(dps, 150f);
            Assert.AreSame(dps, t.Top(u => u.Alive));
            t.Add(tank, 60f);
            Assert.AreSame(tank, t.Top(u => u.Alive));
            tank.Alive = false;
            Assert.AreSame(dps, t.Top(u => u.Alive));
            Assert.IsNull(new ThreatTable<Unit>().Top(null));
        }

        [Test]
        public void Threat_TargetSwitchesOnlyPast30PercentMore()
        {
            var t = new ThreatTable<Unit>();
            Unit tank = new Unit(), dps = new Unit();
            t.Add(tank, 1000f);
            t.Add(dps, 1200f); // top, but only 20% more
            Assert.AreSame(tank, t.PickTarget(tank, u => u.Alive, 1.3f), "keeps the current target");
            t.Add(dps, 150f); // 1350 = 35% more
            Assert.AreSame(dps, t.PickTarget(tank, u => u.Alive, 1.3f), "pulled");
            tank.Alive = false;
            Assert.AreSame(dps, t.PickTarget(tank, u => u.Alive, 1.3f), "dead target: straight to the top");
            Assert.AreSame(dps, t.PickTarget(null, u => u.Alive, 1.3f));
        }

        [Test]
        public void Threat_RaiseToOnlyGoesUp()
        {
            var t = new ThreatTable<Unit>();
            Unit tank = new Unit(), dps = new Unit();
            t.Add(dps, 1000f);
            t.RaiseTo(tank, t.TopThreat(u => u.Alive) * 1.3f);
            Assert.AreEqual(1300f, t[tank], 1e-3);
            t.RaiseTo(tank, 10f);
            Assert.AreEqual(1300f, t[tank], 1e-3);
        }

        // ---------- phases ----------

        [TestCase(1.0f, BossPhase.One)]
        [TestCase(0.71f, BossPhase.One)]
        [TestCase(0.70f, BossPhase.Two)]
        [TestCase(0.36f, BossPhase.Two)]
        [TestCase(0.35f, BossPhase.Three)]
        [TestCase(0.01f, BossPhase.Three)]
        public void Phase_FollowsHealthThresholds(float hp, BossPhase expected)
        {
            Assert.AreEqual(expected, BossPhaseRules.PhaseFor(hp, BossPhase.One));
        }

        [Test]
        public void Phase_NeverGoesBack_AndEnrageNeedsTimeInPhaseThree()
        {
            Assert.AreEqual(BossPhase.Three, BossPhaseRules.PhaseFor(0.9f, BossPhase.Three));
            Assert.IsFalse(BossPhaseRules.IsEnraged(BossPhase.Three, BossPhaseRules.EnrageAfter - 1f));
            Assert.IsTrue(BossPhaseRules.IsEnraged(BossPhase.Three, BossPhaseRules.EnrageAfter));
            Assert.IsFalse(BossPhaseRules.IsEnraged(BossPhase.Two, 999f));
        }

        // ---------- weekly lockout ----------

        [Test]
        public void WeekStart_IsMondayMidnight()
        {
            Assert.AreEqual(new DateTime(2026, 11, 16), WeeklyLockout.WeekStart(new DateTime(2026, 11, 18, 15, 0, 0))); // Wed
            Assert.AreEqual(new DateTime(2026, 11, 16), WeeklyLockout.WeekStart(new DateTime(2026, 11, 16, 0, 0, 0))); // Mon
            Assert.AreEqual(new DateTime(2026, 11, 16), WeeklyLockout.WeekStart(new DateTime(2026, 11, 22, 23, 59, 0))); // Sun
        }

        [Test]
        public void Lockout_LimitsClearsPerWeek_AndResetsOnMonday()
        {
            var now = new DateTime(2026, 11, 18);
            var store = new MemoryLockoutStore();
            var lockout = new WeeklyLockout(store, () => now, clearsPerWeek: 2);

            Assert.AreEqual(2, lockout.Remaining);
            Assert.IsTrue(lockout.TryConsume());
            Assert.IsTrue(lockout.TryConsume());
            Assert.IsFalse(lockout.TryConsume());
            Assert.AreEqual(0, lockout.Remaining);
            Assert.AreEqual(new DateTime(2026, 11, 23), lockout.NextReset);

            now = new DateTime(2026, 11, 22, 23, 59, 0); // still the same week
            Assert.AreEqual(0, lockout.Remaining);
            now = new DateTime(2026, 11, 23, 0, 0, 1); // Monday
            Assert.AreEqual(2, lockout.Remaining);
        }

        // ---------- companion tactics ----------

        [Test]
        public void HealTarget_IsLowestLivingBelowThreshold()
        {
            var hp = new[] { 0.9f, 0.5f, 0.2f, 0.6f };
            var alive = new[] { true, true, false, true };
            Assert.AreEqual(1, CompanionTactics.PickHealTarget(hp, alive));
            Assert.AreEqual(-1, CompanionTactics.PickHealTarget(new[] { 0.9f, 1f }, new[] { true, true }));
        }

        [Test]
        public void GroupHeal_WhenTwoHurtOrOneInDanger()
        {
            Assert.IsTrue(CompanionTactics.ShouldGroupHeal(new[] { 0.6f, 0.65f, 1f }, new[] { true, true, true }));
            Assert.IsTrue(CompanionTactics.ShouldGroupHeal(new[] { 0.3f, 1f }, new[] { true, true }));
            Assert.IsFalse(CompanionTactics.ShouldGroupHeal(new[] { 0.6f, 1f, 1f }, new[] { true, true, true }));
            Assert.IsFalse(CompanionTactics.ShouldGroupHeal(new[] { 0.1f, 1f }, new[] { false, true }));
        }

        [Test]
        public void Roles_TanksAndHealersIgnoreAdds_RangedKeepsDistance()
        {
            Assert.IsFalse(CompanionTactics.PrefersAdds(CompanionRole.Tank));
            Assert.IsFalse(CompanionTactics.PrefersAdds(CompanionRole.Healer));
            Assert.IsTrue(CompanionTactics.PrefersAdds(CompanionRole.RangedDamage));
            Assert.Greater(CompanionTactics.PreferredDistance(CompanionRole.RangedDamage, 7f), 5f);
            Assert.Less(CompanionTactics.PreferredDistance(CompanionRole.Tank, 1.7f), 1.7f);
        }

        // ---------- sets ----------

        private static ItemInstance SetPiece(ItemSlotType slot) => new ItemInstance
        {
            Uid = ItemUid.Next(), SlotType = slot, MainStat = ItemStat.Defense, MainValue = 1f, SetId = ItemSets.RiftLord,
        };

        [Test]
        public void SetBonus_ActivatesAtTwoAndFourPieces()
        {
            var worn = new ItemInstance[EquipmentSet.SlotCount];
            worn[(int)EquipSlot.Helmet] = SetPiece(ItemSlotType.Helmet);

            var one = new StatBonus();
            ItemSets.AddBonuses(worn, ref one);
            Assert.AreEqual(0f, one[ItemStat.Crit]);

            worn[(int)EquipSlot.Armor] = SetPiece(ItemSlotType.Armor);
            var two = new StatBonus();
            ItemSets.AddBonuses(worn, ref two);
            Assert.AreEqual(50f, two[ItemStat.Crit], "치명타 50 = +5%");
            Assert.AreEqual(0f, two[ItemStat.AttackSpeedPct]);

            worn[(int)EquipSlot.Gloves] = SetPiece(ItemSlotType.Gloves);
            worn[(int)EquipSlot.Boots] = SetPiece(ItemSlotType.Boots);
            var four = new StatBonus();
            ItemSets.AddBonuses(worn, ref four);
            Assert.AreEqual(50f, four[ItemStat.Crit], "2-piece still counted once");
            Assert.AreEqual(10f, four[ItemStat.AttackSpeedPct]);
            Assert.AreEqual(200f, four[ItemStat.MaxHealth]);
        }

        [Test]
        public void EquipmentSet_IncludesSetBonus()
        {
            var bag = new Inventory();
            var set = new EquipmentSet();
            var a = SetPiece(ItemSlotType.Helmet);
            var b = SetPiece(ItemSlotType.Armor);
            bag.TryAdd(a);
            bag.TryAdd(b);
            set.Equip(bag, a.Uid, 1);
            set.Equip(bag, b.Uid, 1);
            Assert.AreEqual(50f, set.ComputeBonus()[ItemStat.Crit]);
        }
    
        [Test]
        public void Raids_EveryFifteenLevelsFrom30_WithOwnBossPatternAndRewards()
        {
            var raids = ProjectJ.Gameplay.RaidCatalog.All;
            Assert.AreEqual(5, raids.Length);
            for (int i = 0; i < raids.Length; i++)
            {
                Assert.AreEqual(i, raids[i].Index);
                Assert.AreEqual(30 + 15 * i, raids[i].Level);
                Assert.AreEqual(raids[i].Level, ProjectJ.Gameplay.DefaultContent.RaidLevel(i));
                var boss = ProjectJ.Gameplay.DefaultContent.CreateRaidBoss(i);
                var add = ProjectJ.Gameplay.DefaultContent.CreateRaidAdd(i);
                Assert.AreEqual(raids[i].Level, boss.Level, boss.DisplayName);
                Assert.AreEqual(raids[i].Level, add.Level, add.DisplayName);
                if (i > 0)
                {
                    var prev = ProjectJ.Gameplay.DefaultContent.CreateRaidBoss(i - 1);
                    Assert.Greater(boss.Stats.MaxHealth, prev.Stats.MaxHealth, $"{boss.DisplayName} is tougher");
                    Assert.Greater(boss.Stats.Attack, prev.Stats.Attack);
                    Assert.Greater(raids[i].Gold, raids[i - 1].Gold);
                    Assert.Greater(raids[i].Exp, raids[i - 1].Exp);
                    Assert.Less(raids[i].SetGradeWeights[5], raids[i - 1].SetGradeWeights[5], "higher raids: rarer 신화 (35 → 10%)");
                    Assert.AreNotEqual(ProjectJ.Gameplay.RaidSpecial.None, raids[i].Special, "each new boss has its own pattern");
                    Assert.IsFalse(string.IsNullOrEmpty(raids[i].SpecialName));
                    UnityEngine.Object.DestroyImmediate(prev);
                }
                UnityEngine.Object.DestroyImmediate(boss);
                UnityEngine.Object.DestroyImmediate(add);
            }
            var specials = new System.Collections.Generic.HashSet<ProjectJ.Gameplay.RaidSpecial>();
            for (int i = 1; i < raids.Length; i++) Assert.IsTrue(specials.Add(raids[i].Special), "patterns differ");
            Assert.AreEqual(0, ProjectJ.Gameplay.RaidCatalog.HighestFor(44));
            Assert.AreEqual(4, ProjectJ.Gameplay.RaidCatalog.HighestFor(90));
            Assert.AreEqual(-1, ProjectJ.Gameplay.RaidCatalog.HighestFor(29));
        }

        /// <summary>
        /// Every class set tier and the accessory set: 공격 · 방어 · 최대 HP never go down from one raid to the next.
        /// A missing line counts as 0.
        /// </summary>
        [Test]
        public void SetBonuses_FlatStats_NeverShrinkFromRaidToRaid()
        {
            var stats = new[] { ItemStat.Attack, ItemStat.Defense, ItemStat.MaxHealth };
            var broken = new System.Collections.Generic.List<string>();
            int sets = ItemSets.ClassSets.Length + 1;
            string Id(int raid, int i) => i < ItemSets.ClassSets.Length ? ItemSets.ClassSetsOf(raid)[i] : ItemSets.AccessorySetOf(raid);
            float Value(ItemSets.Tier tier, ItemStat stat) => System.Linq.Enumerable.Sum(
                System.Linq.Enumerable.Where(tier.Bonuses, o => o.Stat == stat), o => o.Value);

            for (int raid = 1; raid < ItemSets.RaidCount; raid++)
                for (int i = 0; i < sets; i++)
                {
                    var now = ItemSets.Find(Id(raid, i));
                    var before = ItemSets.Find(Id(raid - 1, i));
                    for (int t = 0; t < now.Tiers.Length; t++)
                        foreach (var stat in stats)
                            if (Value(now.Tiers[t], stat) < Value(before.Tiers[t], stat))
                                broken.Add($"{now.Id} {now.Tiers[t].Pieces}세트 {stat} {Value(now.Tiers[t], stat)} < {Value(before.Tiers[t], stat)}");
                }
            Assert.IsEmpty(broken, string.Join("; ", broken));
        }

        /// <summary>
        /// 전설 풀세트 beats the same pieces without set effects by 10~15% against that raid's boss, every raid and class.
        /// The 2-piece band (3~9%) is held at Lv.60 · 75.
        /// </summary>
        [Test]
        public void FullSet_BeatsPlainPieces_By10To15Percent([Range(0, 4)] int raid)
        {
            int level = ProjectJ.Gameplay.DefaultContent.RaidLevel(raid);
            foreach (var cls in ProjectJ.Gameplay.DefaultContent.AllClasses)
            {
                float Power(int classPieces, int commonPieces) => ProjectJ.Gameplay.GearBalance.Evaluate(cls,
                    ProjectJ.EditorTools.BalanceReview.RaidLoadout(cls, raid, ItemGrade.Legendary, classPieces, commonPieces), level, raid).Power;
                float plain = Power(0, 0);
                Assert.That(Power(6, 3) / plain - 1f, Is.InRange(0.10f, 0.15f), $"Lv.{level} {cls} 풀세트");
                if (raid == 2 || raid == 3)
                    Assert.That(Power(2, 0) / plain - 1f, Is.InRange(0.03f, 0.09f), $"Lv.{level} {cls} 2세트");
            }
        }

        /// <summary>Armour and accessories only: both sides hold the newer raid's weapon and offhand.</summary>
        [Test]
        public void FullSet_BeatsThePreviousRaidsFullSet_AtItsOwnLevel([Range(1, 4)] int raid)
        {
            int level = ProjectJ.Gameplay.DefaultContent.RaidLevel(raid);
            var weaker = new System.Collections.Generic.List<string>();
            foreach (var cls in ProjectJ.Gameplay.DefaultContent.AllClasses)
            {
                ItemInstance[] Full(int r) => ProjectJ.EditorTools.BalanceReview.RaidLoadout(cls, r, ItemGrade.Legendary, 6, 3);
                float Power(ItemInstance[] worn) => ProjectJ.Gameplay.GearBalance.Evaluate(cls, worn, level, raid).Power;

                var now = Full(raid);
                var before = Full(raid - 1);
                for (int i = 0; i < before.Length; i++)
                    if (now[i] != null && (now[i].SlotType == ItemSlotType.Weapon || now[i].SlotType == ItemSlotType.Offhand))
                        before[i] = now[i];

                float ratio = Power(now) / Power(before);
                if (ratio <= 1f) weaker.Add($"[SetOrder] Lv.{level} {cls} {ratio:0.000}");
            }
            Assert.IsEmpty(weaker, string.Join("; ", weaker));
        }

        [Test]
        public void EveryRaid_HasItsOwnClassSetsAndAccessorySet_StrongerEachTime()
        {
            var items = ProjectJ.Gameplay.DefaultContent.CreateRaidSetItems();
            var ids = new System.Collections.Generic.HashSet<string>();
            foreach (var i in items) Assert.IsTrue(ids.Add(i.Id), $"unique id {i.Id}");
            for (int raid = 0; raid < ItemSets.RaidCount; raid++)
            {
                var classSets = ItemSets.ClassSetsOf(raid);
                for (int c = 0; c < classSets.Length; c++)
                {
                    var def = ItemSets.Find(classSets[c]);
                    Assert.IsNotNull(def, classSets[c]);
                    Assert.AreEqual(6, def.PieceCount);
                    int pieces = 0;
                    foreach (var i in items)
                    {
                        if (i.SetId != classSets[c]) continue;
                        pieces++;
                        Assert.IsTrue(i.ClassExclusive);
                        Assert.AreEqual(c, (int)i.RequiredClass, i.Id);
                        Assert.AreEqual(ProjectJ.Gameplay.DefaultContent.RaidTierMultipliers[raid], i.TierMultiplier, 1e-5, i.Id);
                    }
                    Assert.AreEqual(6, pieces, classSets[c]);
                    if (raid > 0)
                    {
                        var older = ItemSets.Find(ItemSets.ClassSetsOf(raid - 1)[c]);
                        Assert.Greater(def.Tiers[0].Bonuses[0].Value, older.Tiers[0].Bonuses[0].Value, $"{def.Name} 2세트 > {older.Name}");
                        Assert.AreEqual(older.Tiers[2].Effect, def.Tiers[2].Effect, "same 6-piece effect");
                        Assert.Greater(ProjectJ.Gameplay.DefaultContent.RaidTierMultipliers[raid], ProjectJ.Gameplay.DefaultContent.RaidTierMultipliers[raid - 1]);
                    }
                }
                string acc = ItemSets.AccessorySetOf(raid);
                Assert.IsNotNull(ItemSets.Find(acc), acc);
                int accPieces = 0;
                foreach (var i in items) if (i.SetId == acc) accPieces++;
                Assert.AreEqual(3, accPieces, acc);
            }
            Assert.AreEqual("늪지 방벽", ItemSets.SetNamesOf(1)[0]);
            Assert.AreEqual("군주의 왕관석", ItemSets.SetNamesOf(4)[5]);
            Assert.AreEqual(4 + 5 * (5 * 6 + 3), items.Length, "legacy 4 + five raids × (5 class sets × 6 + 3 accessories)");
        }
}
}
