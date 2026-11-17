using System;
using NUnit.Framework;
using ProjectJ.Core.Combat;

namespace ProjectJ.Tests.EditMode
{
    public class DamageCalculatorTests
    {
        /// <summary>Returns queued values in order: first = crit roll, second = variance roll.</summary>
        private sealed class FixedRandom : IRandomSource
        {
            private readonly float[] _values;
            private int _i;
            public FixedRandom(params float[] values) => _values = values;
            public float NextFloat() => _values[_i++ % _values.Length];
        }

        private static CombatStats Attacker(float attack = 100f, float critChance = 0f, float critMult = 2f)
        {
            var s = CombatStats.Default;
            s.Attack = attack;
            s.CritChance = critChance;
            s.CritMultiplier = critMult;
            return s;
        }

        private static CombatStats Defender(float defense)
        {
            var s = CombatStats.Default;
            s.Defense = defense;
            return s;
        }

        // variance roll 0.5 -> 0.95 + 0.1*0.5 = 1.0 exactly
        private const float NeutralVariance = 0.5f;
        private const float NoCrit = 0.99f;

        [Test]
        public void NoDefense_NoCrit_DealsAttackTimesMultiplier()
        {
            var r = DamageCalculator.Calculate(Attacker(100f), Defender(0f), 1.5f, new FixedRandom(NoCrit, NeutralVariance));
            Assert.AreEqual(150, r.Amount);
            Assert.IsFalse(r.IsCritical);
        }

        [Test]
        public void Defense100_HalvesDamage()
        {
            var r = DamageCalculator.Calculate(Attacker(100f), Defender(100f), 1f, new FixedRandom(NoCrit, NeutralVariance));
            Assert.AreEqual(50, r.Amount);
        }

        [Test]
        public void CritRollBelowChance_AppliesCritMultiplier()
        {
            var r = DamageCalculator.Calculate(Attacker(100f, critChance: 0.5f, critMult: 2f), Defender(0f), 1f,
                new FixedRandom(0.1f, NeutralVariance));
            Assert.IsTrue(r.IsCritical);
            Assert.AreEqual(200, r.Amount);
        }

        [TestCase(0f, 95)]
        [TestCase(0.999999f, 105)]
        public void Variance_StaysWithinFivePercent(float roll, int expected)
        {
            var r = DamageCalculator.Calculate(Attacker(100f), Defender(0f), 1f, new FixedRandom(NoCrit, roll));
            Assert.AreEqual(expected, r.Amount);
        }

        [Test]
        public void TinyDamage_IsClampedToMinimumOne()
        {
            var r = DamageCalculator.Calculate(Attacker(0.1f), Defender(10000f), 1f, new FixedRandom(NoCrit, NeutralVariance));
            Assert.AreEqual(DamageCalculator.MinimumDamage, r.Amount);
        }

        [Test]
        public void NegativeDefense_TreatedAsZero()
        {
            Assert.AreEqual(1f, DamageCalculator.DefenseFactor(-50f), 1e-6f);
        }

        [Test]
        public void NullRandom_Throws()
        {
            Assert.Throws<ArgumentNullException>(() =>
                DamageCalculator.Calculate(Attacker(), Defender(0f), 1f, null));
        }
    }
}
