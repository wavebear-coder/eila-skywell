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
        public void Hostiles_OnlyFromLevelTen()
        {
            Assert.IsFalse(PvpRules.SpotHasHostile(1));
            Assert.IsFalse(PvpRules.SpotHasHostile(9));
            Assert.IsTrue(PvpRules.SpotHasHostile(10));
            Assert.IsTrue(PvpRules.SpotHasHostile(90));
        }
    }
}
