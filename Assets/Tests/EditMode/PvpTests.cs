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
        public void SpotGrade_SafeBelowLevelTen()
        {
            Assert.IsFalse(PvpRules.SpotAllowsPvp(9));
            Assert.IsTrue(PvpRules.SpotAllowsPvp(10));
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
        public void Hostiles_OnlyFromLevelTen()
        {
            Assert.IsFalse(PvpRules.SpotHasHostile(1));
            Assert.IsFalse(PvpRules.SpotHasHostile(9));
            Assert.IsTrue(PvpRules.SpotHasHostile(10));
            Assert.IsTrue(PvpRules.SpotHasHostile(90));
        }
    }
}
