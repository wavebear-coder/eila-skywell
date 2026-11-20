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
    }
}
