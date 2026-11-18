using System;

namespace ProjectJ.Core.Growth
{
    /// <summary>
    /// One character's growth state: level, EXP, free stat points and points spent per stat.
    /// Pure data + rules; the save system (Phase 6) serializes this.
    /// </summary>
    [Serializable]
    public sealed class CharacterProgress
    {
        public int Level = 1;
        public int Exp;
        public int FreePoints;
        public PrimaryStats Allocated;

        public bool IsMaxLevel => Level >= LevelCurve.MaxLevel;
        public int ExpToNext => LevelCurve.ExpToNext(Level);
        public float ExpFraction => IsMaxLevel ? 1f : (float)Exp / Math.Max(1, ExpToNext);

        /// <summary>Adds EXP, levelling up as many times as it covers. Returns levels gained.</summary>
        public int AddExp(int amount)
        {
            if (amount <= 0 || IsMaxLevel) return 0;
            Exp += amount;
            int gained = 0;
            while (!IsMaxLevel && Exp >= ExpToNext)
            {
                Exp -= ExpToNext;
                Level++;
                FreePoints += LevelCurve.StatPointsPerLevel;
                gained++;
            }
            if (IsMaxLevel) Exp = 0;
            return gained;
        }

        public bool TryAllocate(PrimaryStat stat)
        {
            if (FreePoints <= 0) return false;
            FreePoints--;
            Allocated[stat] += 1f;
            return true;
        }

        public void ResetAllocation()
        {
            int spent = (int)Math.Round(Allocated.Strength + Allocated.Agility + Allocated.Intelligence +
                                        Allocated.Vitality + Allocated.Spirit + Allocated.Luck);
            FreePoints += spent;
            Allocated = default;
        }
    }
}
