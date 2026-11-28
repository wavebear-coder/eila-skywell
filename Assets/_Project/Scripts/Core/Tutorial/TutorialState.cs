using System;

namespace ProjectJ.Core.Tutorial
{
    /// <summary>First-run steps in play order (<see cref="Done"/> = finished or skipped).</summary>
    public enum TutorialStep { Move, Hunt, AutoCombat, Skill, Potion, Equip, Quest, Wrap, Done }

    /// <summary>Situational tips, each shown once. Saved as bit positions: only append.</summary>
    public enum TutorialHint { Enhance, SkillBook, Raid, Pvp, PetDungeon }

    /// <summary>
    /// 튜토리얼 progress of one character (saved in its own file). Saves from before the tutorial load as not
    /// started, and <see cref="Begin"/> then closes it for a character that already played.
    /// </summary>
    [Serializable]
    public sealed class TutorialState
    {
        public bool Started;
        public int Step;
        public int HintsSeen;

        [field: NonSerialized] public event Action Changed;

        public TutorialStep Current => (TutorialStep)Math.Max(0, Math.Min(Step, (int)TutorialStep.Done));

        /// <summary>Step guide running.</summary>
        public bool Active => Started && Current != TutorialStep.Done;

        /// <summary>First spawn only. An existing character gets neither the steps nor the tips.</summary>
        public bool Begin(bool newCharacter)
        {
            if (Started) return false;
            Started = true;
            Step = newCharacter ? 0 : (int)TutorialStep.Done;
            HintsSeen = newCharacter ? 0 : ~0;
            Changed?.Invoke();
            return true;
        }

        /// <summary>Advances only when <paramref name="step"/> is the one being taught.</summary>
        public bool Complete(TutorialStep step)
        {
            if (!Active || step != Current) return false;
            Step++;
            Changed?.Invoke();
            return true;
        }

        public void Skip()
        {
            if (!Active) return;
            Step = (int)TutorialStep.Done;
            Changed?.Invoke();
        }

        /// <summary>설정 ▸ 안내 다시 보기.</summary>
        public void Replay()
        {
            Started = true;
            Step = 0;
            HintsSeen = 0;
            Changed?.Invoke();
        }

        public bool HintSeen(TutorialHint hint) => (HintsSeen & (1 << (int)hint)) != 0;

        public void MarkHint(TutorialHint hint)
        {
            if (HintSeen(hint)) return;
            HintsSeen |= 1 << (int)hint;
            Changed?.Invoke();
        }
    }
}
