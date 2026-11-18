using System;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Growth;

namespace ProjectJ.Core.Items
{
    /// <summary>Summed equipment stats, applied on top of the growth formula.</summary>
    public struct StatBonus
    {
        private float[] _values;

        public float this[ItemStat stat] => _values == null ? 0f : _values[(int)stat];

        public void Add(ItemStat stat, float value)
        {
            if (_values == null) _values = new float[ItemStats.Count];
            _values[(int)stat] += value;
        }

        public PrimaryStats Primary => new PrimaryStats(
            this[ItemStat.Strength], this[ItemStat.Agility], this[ItemStat.Intelligence],
            this[ItemStat.Vitality], this[ItemStat.Spirit], this[ItemStat.Luck]);

        /// <summary>Applies the flat / percent bonuses (primary-stat bonuses are applied before deriving).</summary>
        public CombatStats ApplyTo(CombatStats s)
        {
            s.Attack += this[ItemStat.Attack];
            s.Defense += this[ItemStat.Defense];
            s.MaxHealth += this[ItemStat.MaxHealth];
            s.CritChance = Math.Min(StatFormula.MaxCritChance, s.CritChance + this[ItemStat.CritPct] / 100f);
            s.AttackInterval /= 1f + Math.Max(0f, this[ItemStat.AttackSpeedPct]) / 100f;
            s.MoveSpeed *= 1f + Math.Max(0f, this[ItemStat.MoveSpeedPct]) / 100f;
            return s;
        }
    }
}
