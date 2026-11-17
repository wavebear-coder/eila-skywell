using NUnit.Framework;
using ProjectJ.Core.Combat;

namespace ProjectJ.Tests.EditMode
{
    public class ComboTrackerTests
    {
        [Test]
        public void DifferentBuilders_RaiseStage()
        {
            var c = new ComboTracker(maxStage: 3, window: 3f);
            c.RegisterBuilder("a", 0f);
            c.RegisterBuilder("b", 1f);
            Assert.AreEqual(2, c.GetStage(1f));
        }

        [Test]
        public void SameBuilderTwice_DoesNotRaiseStage()
        {
            var c = new ComboTracker();
            c.RegisterBuilder("a", 0f);
            c.RegisterBuilder("a", 1f);
            Assert.AreEqual(1, c.GetStage(1f));
        }

        [Test]
        public void Stage_IsCappedAtMax()
        {
            var c = new ComboTracker(maxStage: 2);
            c.RegisterBuilder("a", 0f);
            c.RegisterBuilder("b", 0.5f);
            c.RegisterBuilder("a", 1f);
            Assert.AreEqual(2, c.GetStage(1f));
        }

        [Test]
        public void Stage_ExpiresAfterWindow()
        {
            var c = new ComboTracker(window: 3f);
            c.RegisterBuilder("a", 0f);
            Assert.AreEqual(1, c.GetStage(3f));
            Assert.AreEqual(0, c.GetStage(3.01f));
        }

        [Test]
        public void Finisher_ReturnsBonusAndClears()
        {
            var c = new ComboTracker(maxStage: 3, window: 3f, bonusPerStage: 0.5f);
            c.RegisterBuilder("a", 0f);
            c.RegisterBuilder("b", 1f);
            Assert.AreEqual(2f, c.ConsumeFinisher(1.5f), 1e-5f);
            Assert.AreEqual(0, c.GetStage(1.5f));
        }

        [Test]
        public void Finisher_WithNoCombo_ReturnsOne()
        {
            Assert.AreEqual(1f, new ComboTracker().ConsumeFinisher(0f), 1e-5f);
        }
    }
}
