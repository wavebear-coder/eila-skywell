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
        /// <summary>EXP inside the current level (long: late levels need tens of billions; old int saves load as-is).</summary>
        public long Exp;
        /// <summary>Skill ids learned from skill books (스킬서).</summary>
        public List<string> LearnedSkills = new List<string>();
        /// <summary>HUD 스킬 칸 1~5: skill id per slot ("" = empty). Empty list = default (first five skills).</summary>
        public List<string> Hotbar = new List<string>();
        /// <summary>Skills whose 자동 사용 is switched off in the 스킬 window (default: every skill is on).</summary>
        public List<string> AutoOff = new List<string>();
        /// <summary>Skill ids usable below their unlock level: kept from before the unlock levels moved.</summary>
        public List<string> LevelExempt = new List<string>();
        /// <summary>각성 단계 (0 = 없음, 1 = 1차 Lv.30, 2 = 2차 Lv.50). 각성 스킬은 이 단계 이상에서만 쓴다. 획득 경로는 각성 퀘스트(④).</summary>
        public int Awakening;
        /// <summary>순례 단련 단계 (0~100, v7). 필드 몬스터 대상 공격력 · 방어력 · 최대 HP +0.1%/단계. See <see cref="PilgrimTraining"/>.</summary>
        public int Training;

        public const int MaxAwakening = 2;

        /// <summary>AI characters (레이드 동료 · 필드 플레이어) have no quests: they count as awakened once their level allows it.</summary>
        public static int AwakeningForLevel(int level) => level >= 50 ? 2 : level >= 30 ? 1 : 0;

        public bool Knows(string skillId) => LearnedSkills != null && LearnedSkills.Contains(skillId);

        public bool MeetsLevel(string skillId, int unlockLevel) =>
            Level >= unlockLevel || (LevelExempt != null && LevelExempt.Contains(skillId));

        /// <summary>False if already known.</summary>
        public bool Learn(string skillId)
        {
            if (string.IsNullOrEmpty(skillId) || Knows(skillId)) return false;
            (LearnedSkills ??= new List<string>()).Add(skillId);
            return true;
        }

        public bool IsMaxLevel => Level >= LevelCurve.MaxLevel;
        public long ExpToNext => LevelCurve.ExpToNext(Level);
        public float ExpFraction => IsMaxLevel ? 1f : (float)((double)Exp / Math.Max(1L, ExpToNext));

        /// <summary>Adds EXP, levelling up as many times as it covers. Returns levels gained.</summary>
        public int AddExp(long amount)
        {
            if (amount <= 0 || IsMaxLevel) return 0;
            long exp = Exp + Math.Min(amount, long.MaxValue / 4);
            int gained = 0;
            while (!IsMaxLevel && exp >= ExpToNext)
            {
                exp -= ExpToNext;
                Level++;
                gained++;
            }
            Exp = IsMaxLevel ? 0 : exp;
            return gained;
        }
    }
}
