using System;

namespace ProjectJ.Core.Growth
{
    public enum PrimaryStat
    {
        Strength,
        Agility,
        Intelligence,
        Vitality,
        Spirit,
        Luck,
    }

    /// <summary>GDD §5: 힘 / 민첩 / 지능 / 체력 / 정신 / 행운. Fractional so per-level growth can accumulate.</summary>
    [Serializable]
    public struct PrimaryStats
    {
        public const int Count = 6;

        public float Strength;
        public float Agility;
        public float Intelligence;
        public float Vitality;
        public float Spirit;
        public float Luck;

        public PrimaryStats(float str, float agi, float intel, float vit, float spi, float luk)
        {
            Strength = str;
            Agility = agi;
            Intelligence = intel;
            Vitality = vit;
            Spirit = spi;
            Luck = luk;
        }

        public float this[PrimaryStat stat]
        {
            get
            {
                switch (stat)
                {
                    case PrimaryStat.Strength: return Strength;
                    case PrimaryStat.Agility: return Agility;
                    case PrimaryStat.Intelligence: return Intelligence;
                    case PrimaryStat.Vitality: return Vitality;
                    case PrimaryStat.Spirit: return Spirit;
                    case PrimaryStat.Luck: return Luck;
                    default: throw new ArgumentOutOfRangeException(nameof(stat), stat, null);
                }
            }
            set
            {
                switch (stat)
                {
                    case PrimaryStat.Strength: Strength = value; break;
                    case PrimaryStat.Agility: Agility = value; break;
                    case PrimaryStat.Intelligence: Intelligence = value; break;
                    case PrimaryStat.Vitality: Vitality = value; break;
                    case PrimaryStat.Spirit: Spirit = value; break;
                    case PrimaryStat.Luck: Luck = value; break;
                    default: throw new ArgumentOutOfRangeException(nameof(stat), stat, null);
                }
            }
        }

        public static PrimaryStats operator +(PrimaryStats a, PrimaryStats b) => new PrimaryStats(
            a.Strength + b.Strength, a.Agility + b.Agility, a.Intelligence + b.Intelligence,
            a.Vitality + b.Vitality, a.Spirit + b.Spirit, a.Luck + b.Luck);

        public static PrimaryStats operator *(PrimaryStats a, float k) => new PrimaryStats(
            a.Strength * k, a.Agility * k, a.Intelligence * k, a.Vitality * k, a.Spirit * k, a.Luck * k);

        /// <summary>Whole points only (what the player sees and what formulas use).</summary>
        public PrimaryStats Floor() => new PrimaryStats(
            (float)Math.Floor(Strength), (float)Math.Floor(Agility), (float)Math.Floor(Intelligence),
            (float)Math.Floor(Vitality), (float)Math.Floor(Spirit), (float)Math.Floor(Luck));
    }
}
