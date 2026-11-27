using NUnit.Framework;
using ProjectJ.Core.Combat;

namespace ProjectJ.Tests.EditMode
{
    public class PvpTests
    {
        [Test]
        public void DamageScale_PvpAttackRaises_PvpDefenseLowers_WithFloor()
        {
            Assert.AreEqual(1f, PvpRules.DamageScale(0f, 0f), 1e-5f);
            Assert.AreEqual(1.06f, PvpRules.DamageScale(0.06f, 0f), 1e-5f, "신화 펫 PvP 공격력 6%");
            Assert.AreEqual(0.94f, PvpRules.DamageScale(0f, 0.06f), 1e-5f, "신화 펫 PvP 방어력 6%");
            Assert.AreEqual(1f, PvpRules.DamageScale(0.06f, 0.06f), 1e-5f, "같은 수치면 상쇄");
            Assert.AreEqual(PvpRules.MinScale, PvpRules.DamageScale(0f, 5f), 1e-5f);
        }

        [Test]
        public void IsPvp_OnlyBetweenCharactersOfDifferentSides()
        {
            Assert.IsTrue(PvpRules.IsPvp(true, true, false));
            Assert.IsFalse(PvpRules.IsPvp(true, true, true), "same side");
            Assert.IsFalse(PvpRules.IsPvp(true, false, false), "vs monster");
            Assert.IsFalse(PvpRules.IsPvp(false, true, false), "monster attacking");
        }

        [Test]
        public void DamageScale_IsClamped()
        {
            Assert.AreEqual(0.3f, PvpRules.DamageScale(0f, 0.9f), 1e-5f);
            Assert.AreEqual(2.0f, PvpRules.DamageScale(3f, 0f), 1e-5f);
        }

        [Test]
        public void SpotGrade_SafeBelowLevelThirty()
        {
            Assert.IsFalse(PvpRules.SpotAllowsPvp(29));
            Assert.IsTrue(PvpRules.SpotAllowsPvp(30));
        }

        [Test]
        public void Identity_IsFixedPerSpotAndSide()
        {
            var a = FieldPlayerIdentity.For(12, true, 5);
            var b = FieldPlayerIdentity.For(12, true, 5);
            Assert.AreEqual("rival:12", a.Id);
            Assert.AreEqual(a.Nickname, b.Nickname);
            Assert.AreEqual(a.ClassSlot, b.ClassSlot);
            Assert.AreNotEqual(a.Id, FieldPlayerIdentity.For(12, false, 5).Id);
            Assert.AreNotEqual(a.Id, FieldPlayerIdentity.For(13, true, 5).Id);
        }

        [Test]
        public void Invasion_TimeoutIsIgnore_AndAHitAsksAgainWithoutHolding()
        {
            var p = new InvasionPrompt();
            p.Tick("rival:12", 0f);
            Assert.IsTrue(p.Visible && p.HoldsAutoHunt);
            p.Tick("rival:12", 9.9f);
            Assert.IsTrue(p.HoldsAutoHunt);
            p.Tick("rival:12", 10f);
            Assert.IsFalse(p.Visible || p.HoldsAutoHunt, "10초 무응답 = 무시");

            p.Hit(11f);
            Assert.IsTrue(p.Visible);
            Assert.IsFalse(p.HoldsAutoHunt, "재경고는 반격을 막지 않음");
            p.Ignore(12f);
            p.Hit(13f);
            Assert.IsFalse(p.Visible, "두 번 무시하면 한동안 조용");
            p.Hit(12f + PvpRules.InvasionRewarnSeconds);
            Assert.IsTrue(p.Visible);
        }

        [Test]
        public void Invasion_ComingBackSoon_DoesNotAskAgain()
        {
            var p = new InvasionPrompt();
            p.Tick("rival:10", 0f);
            p.Tick(null, 3f); // crossed the border
            Assert.IsFalse(p.Visible || p.HoldsAutoHunt);
            p.Tick("rival:10", 23f);
            Assert.IsFalse(p.Visible);
            p.Tick("rival:11", 24f);
            Assert.IsTrue(p.Visible, "다른 상대는 경고");
            p.Tick(null, 25f);
            p.Tick("rival:10", PvpRules.InvasionRewarnSeconds);
            Assert.IsTrue(p.Visible, "시간이 지나면 다시 경고");
        }

        [Test]
        public void Invasion_FightStaysQuiet_FleeAsksAgainOnHit()
        {
            var fight = new InvasionPrompt();
            fight.Tick("rival:12", 0f);
            fight.Fight(1f);
            fight.Hit(2f);
            Assert.IsFalse(fight.Visible);

            var flee = new InvasionPrompt();
            flee.Tick("rival:12", 0f);
            flee.Flee();
            Assert.IsFalse(flee.Visible || flee.HoldsAutoHunt);
            flee.Hit(1f);
            Assert.IsTrue(flee.Visible, "귀환이 끊기면 다시 경고");
        }

        [Test]
        public void RepeatDeath_TwoBySameOpponentInTenMinutes_ProtectsThatSpot()
        {
            var g = new RepeatDeathGuard();
            Assert.IsFalse(g.RecordDeath("rival:32", 32, 0f));
            Assert.IsFalse(g.RecordDeath("rival:33", 32, 1f), "다른 상대");
            Assert.IsTrue(g.RecordDeath("rival:32", 32, 599f));
            Assert.AreEqual(PvpRules.ProtectionSeconds, g.Remaining(32, 599f), 1e-3f);
            Assert.AreEqual(0f, g.Remaining(33, 599f), "그 사냥터만");
            Assert.AreEqual(1f, g.Remaining(32, 898f), 1e-3f);
            Assert.AreEqual(0f, g.Remaining(32, 899f));
            Assert.IsFalse(g.AnyActive(899f));
            Assert.IsFalse(g.RecordDeath("rival:32", 32, 900f), "보호 뒤에는 처음부터");
        }

        [Test]
        public void RepeatDeath_OutsideWindowOrUnknownKiller_NotCounted()
        {
            var g = new RepeatDeathGuard();
            g.RecordDeath("rival:32", 32, 0f);
            Assert.IsFalse(g.RecordDeath("rival:32", 32, PvpRules.RepeatDeathWindowSeconds));
            Assert.IsFalse(g.RecordDeath(null, 32, 700f));
            Assert.IsFalse(g.RecordDeath(null, 32, 701f));
        }

        [Test]
        public void Invasion_AfterDeath_WarnsTheSameOpponentAgain()
        {
            var p = new InvasionPrompt();
            p.Tick("rival:32", 0f);
            p.Ignore(1f);
            p.Reset();
            p.Tick("rival:32", 45f);
            Assert.IsTrue(p.Visible && p.HoldsAutoHunt);
        }

        [Test]
        public void Hostiles_OnlyFromLevelThirty()
        {
            Assert.IsFalse(PvpRules.SpotHasHostile(1));
            Assert.IsFalse(PvpRules.SpotHasHostile(29));
            Assert.IsTrue(PvpRules.SpotHasHostile(30));
            Assert.IsTrue(PvpRules.SpotHasHostile(90));
        }
    }
}
