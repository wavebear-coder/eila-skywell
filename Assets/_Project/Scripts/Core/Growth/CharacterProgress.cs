using System;
using System.Collections.Generic;

namespace ProjectJ.Core.Growth
{
    /// <summary>
    /// One character's growth state: level, EXP and learned skill books (stats grow automatically — GDD §5).
    /// Pure data + rules; the save system (Phase 6) serializes this.
    /// </summary>
    [Serializable]
    public sealed class CharacterProgress
    {
        public int Level = 1;
        public int Exp;
        /// <summary>Skill ids learned from skill books (스킬서).</summary>
        public List<string> LearnedSkills = new List<string>();
        /// <summary>HUD 스킬 칸 1~5: skill id per slot ("" = empty). Empty list = default (first five skills).</summary>
        public List<string> Hotbar = new List<string>();
        /// <summary>Skills whose 자동 사용 is switched off in the 스킬 window (default: every skill is on).</summary>
        public List<string> AutoOff = new List<string>();

        public bool Knows(string skillId) => LearnedSkills != null && LearnedSkills.Contains(skillId);

        /// <summary>False if already known.</summary>
        public bool Learn(string skillId)
        {
            if (string.IsNullOrEmpty(skillId) || Knows(skillId)) return false;
            (LearnedSkills ??= new List<string>()).Add(skillId);
            return true;
        }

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
                gained++;
            }
            if (IsMaxLevel) Exp = 0;
            return gained;
        }
    }
}
