using NUnit.Framework;
using ProjectJ.Core.Combat;
using ProjectJ.Gameplay;
using UnityEngine;

namespace ProjectJ.Tests.EditMode
{
    /// <summary>
    /// SkillShape and StatusKind are saved by number in skill assets: new values only ever go on the end, and a freshly made
    /// skill keeps the old behaviour (the new fields default to "off").
    /// </summary>
    public class AwakeningSerializationTests
    {
        [TestCase(SkillShape.Dash, 0)]
        [TestCase(SkillShape.Constellation, 7)]
        [TestCase(SkillShape.Trap, 8)]
        [TestCase(SkillShape.Blessing, 10)]
        [TestCase(SkillShape.ChainDash, 11)]
        [TestCase(SkillShape.MultiFall, 12)]
        [TestCase(SkillShape.Blink, 13)]
        [TestCase(SkillShape.Chain, 14)]
        [TestCase(SkillShape.BackDash, 15)]
        [TestCase(SkillShape.SingleBlast, 16)]
        [TestCase(SkillShape.SelfBuff, 17)]
        public void SkillShape_ValuesOnlyGrowAtTheEnd(SkillShape shape, int value) => Assert.AreEqual(value, (int)shape);

        [TestCase(StatusKind.None, 0)]
        [TestCase(StatusKind.Slow, 1)]
        [TestCase(StatusKind.Taunt, 10)]
        [TestCase(StatusKind.Knockback, 11)]
        [TestCase(StatusKind.DamageDown, 12)]
        [TestCase(StatusKind.AttackSpeedUp, 13)]
        [TestCase(StatusKind.CooldownDown, 14)]
        [TestCase(StatusKind.CritUp, 15)]
        [TestCase(StatusKind.Reflect, 16)]
        public void StatusKind_ValuesOnlyGrowAtTheEnd(StatusKind kind, int value) => Assert.AreEqual(value, (int)kind);

        [Test]
        public void NewSkillFields_DefaultToOff()
        {
            var skill = ScriptableObject.CreateInstance<SkillData>();
            Assert.AreEqual(1, skill.Count);
            Assert.AreEqual(0f, skill.MoveDistance);
            Assert.AreEqual(0f, skill.EchoDelay);
            Assert.AreEqual(0f, skill.EchoMultiplier);
            Assert.AreEqual(0f, skill.AllyHealFraction);
            Assert.IsFalse(skill.FollowOwner);
            Object.DestroyImmediate(skill);
        }

        [Test]
        public void StatusSet_HoldsEveryKind_IncludingTheNewOnes()
        {
            var set = new StatusSet();
            foreach (StatusKind kind in System.Enum.GetValues(typeof(StatusKind)))
            {
                if (kind == StatusKind.None) continue;
                set.Apply(kind, 0f, 5f, 0.25f);
                Assert.IsTrue(set.Has(kind, 1f), kind.ToString());
                Assert.AreEqual(0.25f, set.Magnitude(kind, 1f), 1e-6, kind.ToString());
            }
            Assert.IsTrue(set.CanMove(1f) == false, "Root and Stun still block movement");
        }
    }
}
