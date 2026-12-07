using System;

namespace ProjectJ.Core.Combat
{
    /// <summary>Temporary damage absorption (방벽수). New shields stack in amount and extend the expiry.</summary>
    public sealed class ShieldPool
    {
        private float _amount, _until;

        public float Current(float now) => now < _until ? _amount : 0f;

        public void Add(float amount, float now, float duration)
        {
            if (amount <= 0f || duration <= 0f) return;
            float current = Current(now);
            _amount = current + amount;
            // A depleted/expired shield must not lend its old expiry to the new one.
            _until = current > 0f ? Math.Max(_until, now + duration) : now + duration;
        }

        /// <summary>Absorbs as much of <paramref name="damage"/> as possible; returns the damage left over.</summary>
        public int Absorb(int damage, float now)
        {
            float shield = Current(now);
            if (shield <= 0f || damage <= 0) return damage;
            float absorbed = Math.Min(shield, damage);
            _amount = shield - absorbed;
            return damage - (int)Math.Round(absorbed, MidpointRounding.AwayFromZero);
        }

        /// <summary>Multiplies what is left of the current shield.</summary>
        public void Scale(float factor, float now)
        {
            if (Current(now) > 0f) _amount *= factor;
        }

        public void Clear() => _amount = _until = 0f;
    }

    /// <summary>
    /// 방벽수 핵심 메커니즘: damage taken (and absorbed) fills a 0..1 gauge; skills consume it for bonus power.
    /// A hit worth <see cref="FillPerMaxHealth"/>⁻¹ of max HP fills the whole gauge.
    /// </summary>
    public sealed class GuardGauge
    {
        public const float FillPerMaxHealth = 4f; // 25% of max HP taken = full gauge

        public float Value { get; private set; }
        public bool IsFull => Value >= 1f;

        public void AddFromDamage(float damage, float maxHealth)
        {
            if (damage <= 0f || maxHealth <= 0f) return;
            Value = Math.Min(1f, Value + damage / maxHealth * FillPerMaxHealth);
        }

        /// <summary>Empties the gauge, returning how full it was (0..1).</summary>
        public float Consume()
        {
            float v = Value;
            Value = 0f;
            return v;
        }
    }
}
