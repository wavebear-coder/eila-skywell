using System;
using System.Collections.Generic;
using ProjectJ.Core.Growth;

namespace ProjectJ.Core.Quests
{
    /// <summary>What a quest step counts. <see cref="QuestDef.Param"/> narrows it (see each value).</summary>
    public enum QuestGoal
    {
        /// <summary>Kill monsters of Lv.<see cref="QuestDef.Param"/> or higher.</summary>
        KillMonsters = 0,
        /// <summary>Stand in town index <see cref="QuestDef.Param"/> (<c>HuntingGrounds.Towns</c> order).</summary>
        VisitTown = 1,
        /// <summary>Clear a raid of Lv.<see cref="QuestDef.Param"/> or higher.</summary>
        ClearRaid = 2,
        /// <summary>Enhancement attempts.</summary>
        Enhance = 3,
        /// <summary>Equipment dismantled.</summary>
        Dismantle = 4,
        /// <summary>펫 경험치 던전 clears.</summary>
        PetDungeon = 5,
    }

    public enum QuestKind
    {
        /// <summary>메인: one chain, one step at a time.</summary>
        Main = 0,
        /// <summary>서브: one-off side quests, all open at once (each from its level).</summary>
        Sub = 1,
    }

    /// <summary>What finishing a quest pays. Quests finish (and pay) on their own — no claim button.</summary>
    [Serializable]
    public struct QuestReward
    {
        public long Exp;
        public int Gold;
        public int Shards;
        public int HpPotions;
        /// <summary>뽑기권 of every kind (코스튬 · 탈것 · 펫).</summary>
        public int TicketsEach;
        /// <summary>펫 뽑기권 only.</summary>
        public int PetTickets;

        public bool IsEmpty => Exp <= 0 && Gold <= 0 && Shards <= 0 && HpPotions <= 0 && TicketsEach <= 0 && PetTickets <= 0;
    }

    public sealed class QuestDef
    {
        /// <summary>Stable id (never reused: saves keep sub quest state by position, ids are for tests and logs).</summary>
        public string Id;
        public QuestKind Kind;
        /// <summary>Main chain chapter title (e.g. "1장 첫 순례"); empty for sub quests.</summary>
        public string Chapter = "";
        public string Title;
        /// <summary>One or two lines of story / instruction.</summary>
        public string Story = "";
        public QuestGoal Goal;
        public int Param;
        public int Target = 1;
        /// <summary>Character level needed before progress counts.</summary>
        public int Level = 1;
        public QuestReward Reward;

        /// <summary>Short goal text with the target, e.g. "Lv.7 이상 몬스터 30마리 처치".</summary>
        public string Objective;

        /// <summary>
        /// Main steps longer than this are split into 구간 of this many counts; each pays its part of the EXP when it is
        /// cleared (the step still advances only at <see cref="Target"/>). 0 = not split.
        /// </summary>
        public int StageSize;

        /// <summary>Set on the copy <see cref="QuestLog.Record"/> returns for a cleared 구간 that does not finish the step.</summary>
        public bool IsStagePayout;
        public int StageCleared;

        public int Stages => StageSize > 0 && Target > StageSize ? (Target + StageSize - 1) / StageSize : 1;

        /// <summary>EXP already paid by the 구간 cleared at <paramref name="progress"/> (the whole reward at the target).</summary>
        public long StagedExp(int progress)
        {
            if (progress >= Target) return Reward.Exp;
            return Stages <= 1 ? 0 : Reward.Exp * (progress / StageSize * StageSize) / Target;
        }

        /// <summary>A copy paying only <paramref name="exp"/> of the reward.</summary>
        public QuestDef Paying(long exp, int stageCleared, bool stageOnly)
        {
            var copy = (QuestDef)MemberwiseClone();
            copy.Reward.Exp = exp;
            copy.StageCleared = stageCleared;
            copy.IsStagePayout = stageOnly;
            return copy;
        }
    }

    /// <summary>The main chain and the sub list. Built once by the game layer (it knows regions, towns and raids).</summary>
    public sealed class QuestBook
    {
        public readonly List<QuestDef> Main = new List<QuestDef>();
        public readonly List<QuestDef> Sub = new List<QuestDef>();
    }

    /// <summary>
    /// GDD §5.1 · §6.4 quest rules. Main quests carry the non-raid part of the 20% of EXP the growth pace leaves to
    /// raids and quests: every level's kill step pays <see cref="MainExpShare"/> of that level's EXP.
    /// </summary>
    public static class QuestRules
    {
        /// <summary>Before raids (Lv.30) quests carry the whole non-hunting share.</summary>
        public const double EarlyShare = 1.0 - GrowthPace.HuntShare;
        /// <summary>From Lv.30 raids take ~5% (3 clears × 3 hunting hours a week ≈ 6.4% of hunting EXP), quests the rest.</summary>
        public const double LateShare = 0.15;
        /// <summary>Kill step size: this part of the level's own same-level kills.</summary>
        public const double KillShare = 0.5;
        public const int MinKills = 5;
        /// <summary>One 구간 of a kill step (about 50 minutes); longer steps are split into several.</summary>
        public const int StageKills = 300;
        /// <summary>Cap on a step's 구간 (20 ≈ 17 hours of hunting); above it the step falls short of the design share.</summary>
        public const int MaxStages = 20;
        public const int MaxKills = StageKills * MaxStages;
        /// <summary>Kill steps count monsters up to this many levels below the step (the EXP penalty starts after it).</summary>
        public const int KillLevelSlack = 3;

        public static double MainExpShare(int level) => level < GrowthPace.FastLevel ? EarlyShare : LateShare;

        public static long MainExp(int level) =>
            (long)Math.Round(LevelCurve.ExpToNext(level) * MainExpShare(level), MidpointRounding.AwayFromZero);

        /// <summary>The design size of a level's kill step before rounding and the cap: <see cref="GrowthPace.HuntShare"/> × <see cref="KillShare"/> (40%) of the level's kills.</summary>
        public static double DesignKills(int level) => GrowthPace.KillsPerLevel(level) * GrowthPace.HuntShare * KillShare;

        /// <summary>Kills for a level's main step: <see cref="DesignKills"/> rounded to 5, within 5..<see cref="MaxKills"/>.</summary>
        public static int KillTarget(int level)
        {
            int n = (int)Math.Round(Math.Min(DesignKills(level), MaxKills) / 5.0, MidpointRounding.AwayFromZero) * 5;
            return Math.Max(MinKills, Math.Min(MaxKills, n));
        }

        public static bool Matches(QuestDef def, QuestGoal goal, int param)
        {
            if (def == null || def.Goal != goal) return false;
            switch (goal)
            {
                case QuestGoal.KillMonsters:
                case QuestGoal.ClearRaid:
                    return param >= def.Param;
                case QuestGoal.VisitTown:
                    return param == def.Param;
                default:
                    return true;
            }
        }
    }

    /// <summary>
    /// A character's quest progress (saved in the character file — quests are per character, unlike the account's 과제).
    /// Call <see cref="Record"/> for game events; finished quests advance at once and are returned so the game can pay them.
    /// </summary>
    [Serializable]
    public sealed class QuestLog
    {
        /// <summary>Current main step (== book.Main.Count when the chain is done).</summary>
        public int MainIndex;
        public int MainProgress;
        /// <summary>Sub quest progress / done flags by position in <see cref="QuestBook.Sub"/>.</summary>
        public int[] SubProgress = new int[0];
        public bool[] SubDone = new bool[0];

        /// <summary>False in saves from before quests: <see cref="Begin"/> then starts at the character's chapter.</summary>
        public bool Started;

        [field: NonSerialized] public event Action Changed;

        /// <summary>
        /// First run only: a new character starts at step 0; one that already levelled (save from before quests)
        /// starts at the chapter of its level (the start of the chapter whose first step it can do).
        /// </summary>
        public bool Begin(QuestBook book, int level)
        {
            if (Started || book == null) return false;
            Started = true;
            MainIndex = 0;
            MainProgress = 0;
            for (int i = 0; i < book.Main.Count; i++)
            {
                var def = book.Main[i];
                if (def.Level > level) break;
                if (def.Goal == QuestGoal.VisitTown) MainIndex = i;
            }
            Sanitize(book);
            Changed?.Invoke();
            return true;
        }

        public void Sanitize(QuestBook book)
        {
            int subs = book != null ? book.Sub.Count : 0;
            if (SubProgress == null) SubProgress = new int[0];
            if (SubDone == null) SubDone = new bool[0];
            if (SubProgress.Length != subs) Array.Resize(ref SubProgress, subs);
            if (SubDone.Length != subs) Array.Resize(ref SubDone, subs);
            int mains = book != null ? book.Main.Count : 0;
            MainIndex = Math.Max(0, Math.Min(MainIndex, mains));
            MainProgress = Math.Max(0, MainProgress);
            if (MainIndex < mains) MainProgress = Math.Min(MainProgress, book.Main[MainIndex].Target);
        }

        public QuestDef CurrentMain(QuestBook book) => book != null && MainIndex < book.Main.Count ? book.Main[MainIndex] : null;

        public bool MainFinished(QuestBook book) => book == null || MainIndex >= book.Main.Count;

        /// <summary>True when <paramref name="level"/> is too low for the current main step.</summary>
        public bool MainLocked(QuestBook book, int level)
        {
            var def = CurrentMain(book);
            return def != null && level < def.Level;
        }

        public bool SubLocked(QuestBook book, int index, int level) => level < book.Sub[index].Level;

        /// <summary>
        /// A raid quest does not exist until the character reaches the raid's level (other subs show as locked).
        /// A finished one always stays. Derived from the level, so nothing is saved.
        /// </summary>
        public bool SubHidden(QuestBook book, int index, int level) =>
            book.Sub[index].Goal == QuestGoal.ClearRaid && !(index < SubDone.Length && SubDone[index]) &&
            SubLocked(book, index, level);

        /// <summary>
        /// Counts <paramref name="amount"/> toward the current main step and every open sub quest matching the event.
        /// Steps whose level is above <paramref name="level"/> do not count. Returns the quests finished by this event
        /// (main steps chain on: one event finishes at most the current main step). A split main step also returns a
        /// <see cref="QuestDef.IsStagePayout"/> copy for the 구간 the event cleared.
        /// </summary>
        public List<QuestDef> Record(QuestBook book, QuestGoal goal, int param, int amount, int level)
        {
            var done = new List<QuestDef>();
            if (book == null || amount <= 0) return done;
            Sanitize(book);
            bool changed = false;

            var main = CurrentMain(book);
            if (main != null && level >= main.Level && QuestRules.Matches(main, goal, param))
            {
                long paid = main.StagedExp(MainProgress);
                MainProgress = Math.Min(main.Target, MainProgress + amount);
                changed = true;
                if (MainProgress >= main.Target)
                {
                    done.Add(main.Stages > 1 ? main.Paying(main.Reward.Exp - paid, main.Stages, false) : main);
                    MainIndex++;
                    MainProgress = 0;
                }
                else if (main.StagedExp(MainProgress) > paid)
                    done.Add(main.Paying(main.StagedExp(MainProgress) - paid, MainProgress / main.StageSize, true));
            }

            for (int i = 0; i < book.Sub.Count; i++)
            {
                var sub = book.Sub[i];
                if (SubDone[i] || level < sub.Level || !QuestRules.Matches(sub, goal, param)) continue;
                SubProgress[i] = Math.Min(sub.Target, SubProgress[i] + amount);
                changed = true;
                if (SubProgress[i] < sub.Target) continue;
                SubDone[i] = true;
                done.Add(sub);
            }

            if (changed) Changed?.Invoke();
            return done;
        }

        /// <summary>Finished main steps out of all (for the chapter bar).</summary>
        public int MainCompleted(QuestBook book) => book == null ? 0 : Math.Min(MainIndex, book.Main.Count);

        public int SubCompleted()
        {
            int n = 0;
            if (SubDone != null) foreach (bool d in SubDone) if (d) n++;
            return n;
        }
    }

    /// <summary>Quest-only game events (raid level, town index …); the running game forwards them to the character's log.</summary>
    public static class QuestEvents
    {
        public static event Action<QuestGoal, int, int> Reported;

        public static void Report(QuestGoal goal, int param, int amount = 1)
        {
            if (amount > 0) Reported?.Invoke(goal, param, amount);
        }
    }
}
