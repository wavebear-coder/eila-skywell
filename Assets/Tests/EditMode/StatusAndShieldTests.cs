using NUnit.Framework;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Spatial;

namespace ProjectJ.Tests.EditMode
{
    public class StatusAndShieldTests
    {
        [Test]
        public void Status_ExpiresAfterDuration()
        {
            var s = new StatusSet();
            s.Apply(StatusKind.Root, now: 0f, duration: 2f);
            Assert.IsTrue(s.Has(StatusKind.Root, 1.9f));
            Assert.IsFalse(s.CanMove(1.9f));
            Assert.IsTrue(s.CanAct(1.9f));
            Assert.IsFalse(s.Has(StatusKind.Root, 2f));
        }

        [Test]
        public void Status_ReapplyKeepsLongerDurationAndStrongerMagnitude()
        {
            var s = new StatusSet();
            s.Apply(StatusKind.Slow, 0f, 5f, 0.2f);
            s.Apply(StatusKind.Slow, 1f, 1f, 0.5f);
            Assert.AreEqual(4f, s.Remaining(StatusKind.Slow, 1f), 1e-5);
            Assert.AreEqual(0.5f, s.Magnitude(StatusKind.Slow, 1f), 1e-5);
            Assert.AreEqual(0.5f, s.SpeedFactor(1f), 1e-5);
        }

        [Test]
        public void Status_StunBlocksActing_MarkKeepsSource()
        {
            var s = new StatusSet();
            var source = new object();
            s.Apply(StatusKind.Stun, 0f, 1f);
            s.Apply(StatusKind.Mark, 0f, 3f, 0.3f, source);
            Assert.IsFalse(s.CanAct(0.5f));
            Assert.AreSame(source, s.Source(StatusKind.Mark, 2f));
            Assert.IsNull(s.Source(StatusKind.Mark, 3.5f));
        }

        [Test]
        public void Shield_AbsorbsThenPassesRemainder_AndExpires()
        {
            var sh = new ShieldPool();
            sh.Add(30f, now: 0f, duration: 5f);
            Assert.AreEqual(0, sh.Absorb(20, 1f));
            Assert.AreEqual(10, sh.Absorb(20, 1f));
            Assert.AreEqual(0f, sh.Current(1f), 1e-5);

            sh.Add(50f, 2f, 1f);
            Assert.AreEqual(40, sh.Absorb(40, 3.5f)); // expired
        }

        [Test]
        public void GuardGauge_FillsFromDamage_AndConsumes()
        {
            var g = new GuardGauge();
            g.AddFromDamage(25f, 1000f); // 2.5% × 4 = 0.1
            Assert.AreEqual(0.1f, g.Value, 1e-5);
            g.AddFromDamage(1000f, 1000f);
            Assert.IsTrue(g.IsFull);
            Assert.AreEqual(1f, g.Consume(), 1e-5);
            Assert.AreEqual(0f, g.Value);
        }

        [Test]
        public void PointInPolygon_Triangle()
        {
            float[] xs = { 0f, 4f, 0f };
            float[] zs = { 0f, 0f, 4f };
            Assert.IsTrue(Geometry2D.PointInPolygon(1f, 1f, xs, zs, 3));
            Assert.IsFalse(Geometry2D.PointInPolygon(3f, 3f, xs, zs, 3));
            Assert.IsFalse(Geometry2D.PointInPolygon(1f, 1f, xs, zs, 2)); // not a polygon
        }
    }
}
