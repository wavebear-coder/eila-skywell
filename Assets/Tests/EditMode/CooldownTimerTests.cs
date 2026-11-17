using NUnit.Framework;
using ProjectJ.Core.Combat;

namespace ProjectJ.Tests.EditMode
{
    public class CooldownTimerTests
    {
        [Test]
        public void NewTimer_IsReady()
        {
            Assert.IsTrue(new CooldownTimer(2f).IsReady(0f));
        }

        [Test]
        public void AfterTrigger_NotReadyUntilDurationElapses()
        {
            var t = new CooldownTimer(2f);
            Assert.IsTrue(t.TryTrigger(10f));
            Assert.IsFalse(t.IsReady(11.9f));
            Assert.AreEqual(1f, t.Remaining(11f), 1e-5f);
            Assert.AreEqual(0.5f, t.RemainingFraction(11f), 1e-5f);
            Assert.IsTrue(t.IsReady(12f));
        }

        [Test]
        public void TryTrigger_WhileCoolingDown_ReturnsFalseAndDoesNotExtend()
        {
            var t = new CooldownTimer(2f);
            t.TryTrigger(0f);
            Assert.IsFalse(t.TryTrigger(1f));
            Assert.IsTrue(t.IsReady(2f));
        }

        [Test]
        public void Reset_MakesReadyImmediately()
        {
            var t = new CooldownTimer(5f);
            t.TryTrigger(0f);
            t.Reset();
            Assert.IsTrue(t.IsReady(0.1f));
        }
    }
}
