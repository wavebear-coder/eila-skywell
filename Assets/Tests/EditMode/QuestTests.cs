using System.Collections.Generic;
using NUnit.Framework;
using ProjectJ.Core.Growth;
using ProjectJ.Core.Quests;
using ProjectJ.Core.Save;
using ProjectJ.Gameplay;
using UnityEngine;

namespace ProjectJ.Tests.EditMode
{
    /// <summary>
    /// GDD §6.4 퀘스트: the main chain (a town step + one hunting step per level for each region), its EXP share of the
    /// growth pace, sub quests, progress rules (level lock, matching, auto-finish), catch-up start and saving.
    /// </summary>
    public class QuestTests
    {
        private static QuestBook Book => QuestCatalog.Book;

        [Test]
        public void MainChain_TownThenOneHuntPerLevel_ForEveryRegion()
        {
            var main = Book.Main;
            Assert.AreEqual(QuestGoal.VisitTown, main[0].Goal);
            Assert.AreEqual(0, main[0].Param, "starts in 해오름 마을");
            Assert.AreEqual(1, main[0].Level);

            int towns = 0;
            var huntLevels = new List<int>();
            var ids = new HashSet<string>();
            foreach (var q in main)
            {
                Assert.IsTrue(ids.Add(q.Id), $"unique id {q.Id}");
                Assert.AreEqual(QuestKind.Main, q.Kind);
                Assert.IsFalse(string.IsNullOrEmpty(q.Title));
                Assert.IsFalse(string.IsNullOrEmpty(q.Objective));
                if (q.Goal == QuestGoal.VisitTown) towns++;
                else
                {
                    Assert.AreEqual(QuestGoal.KillMonsters, q.Goal);
                    huntLevels.Add(q.Level);
                }
            }
            Assert.AreEqual(HuntingGrounds.Regions.Length, towns, "one town step per region");
            Assert.AreEqual(LevelCurve.MaxLevel - 1, huntLevels.Count, "one hunting step per level Lv.1–89");
            for (int i = 0; i < huntLevels.Count; i++) Assert.AreEqual(i + 1, huntLevels[i], "levels in order");

            for (int i = 1; i < main.Count; i++)
                Assert.GreaterOrEqual(main[i].Level, main[i - 1].Level, "the chain never asks for a lower level later");
        }

        [Test]
        public void TownSteps_PointAtTheTownBeforeEachRegion()
        {
            var towns = HuntingGrounds.Towns;
            var expected = new[] { "해오름 마을", "이끼골 마을", "가시울 마을", "물안개 나루", "늪지기 마을", "서리꽃 마을", "얼음샘 마을", "옛돌 마을", "유적지기 마을" };
            int r = 0;
            foreach (var q in Book.Main)
            {
                if (q.Goal != QuestGoal.VisitTown) continue;
                Assert.AreEqual(expected[r], towns[q.Param].Name, $"region {r}");
                Assert.AreEqual(HuntingGrounds.Regions[r].MinLevel, q.Level);
                Assert.AreEqual(HuntingGrounds.Towns[q.Param].Zone, HuntingGrounds.Regions[r].Zone, "town in the region's zone");
                r++;
            }
        }

        [Test]
        public void HuntSteps_PayTheQuestShareOfTheLevel_AndFitInIt()
        {
            foreach (var q in Book.Main)
            {
                if (q.Goal != QuestGoal.KillMonsters) continue;
                double share = q.Level < 30 ? 0.2 : 0.15;
                Assert.AreEqual(System.Math.Round(LevelCurve.ExpToNext(q.Level) * share), q.Reward.Exp, 1.0, $"Lv.{q.Level} EXP");
                Assert.AreEqual(System.Math.Max(1, q.Level - 3), q.Param, "counts monsters up to 3 levels below");
                Assert.That(q.Target, Is.InRange(QuestRules.MinKills, QuestRules.MaxKills));
                Assert.AreEqual(0, q.Target % 5);
                double huntKills = GrowthPace.KillsPerLevel(q.Level) * GrowthPace.HuntShare;
                if (q.Target > QuestRules.MinKills)
                    Assert.LessOrEqual(q.Target, huntKills * 0.5 + 2.5, $"Lv.{q.Level}: the kills fit inside the level's own hunting");
            }
            Assert.AreEqual(5, QuestRules.KillTarget(1), "Lv.1 is a quick start");
            Assert.AreEqual(QuestRules.MaxKills, QuestRules.KillTarget(89));
        }

        [Test]
        public void SubQuests_PayNoExp_AndCoverEveryRaid()
        {
            var ids = new HashSet<string>();
            foreach (var q in Book.Sub)
            {
                Assert.IsTrue(ids.Add(q.Id));
                Assert.AreEqual(QuestKind.Sub, q.Kind);
                Assert.AreEqual(0, q.Reward.Exp, $"{q.Id}: the growth pace leaves EXP to main quests");
                Assert.IsFalse(q.Reward.IsEmpty, q.Id);
            }
            Assert.IsTrue(Book.Main[0].Reward.IsEmpty, "the starting town step pays nothing");
            Assert.AreEqual(10, Book.Main.Find(q => q.Id == "main_r1_town").Reward.HpPotions);
            foreach (var raid in RaidCatalog.All)
                Assert.IsTrue(Book.Sub.Exists(q => q.Goal == QuestGoal.ClearRaid && q.Param == raid.Level && q.Level == raid.Level),
                    $"raid Lv.{raid.Level}");
        }

        private static QuestBook SmallBook()
        {
            var book = new QuestBook();
            book.Main.Add(new QuestDef { Id = "m0", Goal = QuestGoal.VisitTown, Param = 0, Level = 1, Title = "a", Objective = "a" });
            book.Main.Add(new QuestDef { Id = "m1", Goal = QuestGoal.KillMonsters, Param = 2, Target = 3, Level = 5, Title = "b", Objective = "b", Reward = new QuestReward { Exp = 100 } });
            book.Main.Add(new QuestDef { Id = "m2", Goal = QuestGoal.VisitTown, Param = 1, Level = 10, Title = "c", Objective = "c" });
            book.Sub.Add(new QuestDef { Id = "s0", Kind = QuestKind.Sub, Goal = QuestGoal.Enhance, Target = 2, Level = 3, Title = "d", Objective = "d", Reward = new QuestReward { Gold = 5 } });
            book.Sub.Add(new QuestDef { Id = "s1", Kind = QuestKind.Sub, Goal = QuestGoal.ClearRaid, Param = 30, Target = 1, Level = 30, Title = "e", Objective = "e", Reward = new QuestReward { Gold = 5 } });
            return book;
        }

        [Test]
        public void Record_CountsMatchingEvents_LocksByLevel_AndAdvances()
        {
            var book = SmallBook();
            var log = new QuestLog();
            log.Sanitize(book);
            int changes = 0;
            log.Changed += () => changes++;

            Assert.IsEmpty(log.Record(book, QuestGoal.VisitTown, 1, 1, 1), "wrong town");
            var done = log.Record(book, QuestGoal.VisitTown, 0, 1, 1);
            Assert.AreEqual(new[] { "m0" }, done.ConvertAll(d => d.Id).ToArray());
            Assert.AreEqual(1, log.MainIndex);
            Assert.AreEqual(0, log.MainProgress);

            Assert.IsEmpty(log.Record(book, QuestGoal.KillMonsters, 9, 1, 4), "Lv.4 < step Lv.5: locked");
            Assert.AreEqual(0, log.MainProgress);
            Assert.IsTrue(log.MainLocked(book, 4));
            log.Record(book, QuestGoal.KillMonsters, 1, 1, 5);
            Assert.AreEqual(0, log.MainProgress, "monster below the step's minimum level");
            log.Record(book, QuestGoal.KillMonsters, 2, 2, 5);
            Assert.AreEqual(2, log.MainProgress);
            done = log.Record(book, QuestGoal.KillMonsters, 7, 5, 5);
            Assert.AreEqual("m1", done[0].Id, "overshoot finishes once");
            Assert.AreEqual(2, log.MainIndex);
            Assert.AreEqual(0, log.MainProgress);

            Assert.IsEmpty(log.Record(book, QuestGoal.Enhance, 0, 1, 2), "sub locked under Lv.3");
            log.Record(book, QuestGoal.Enhance, 0, 1, 3);
            done = log.Record(book, QuestGoal.Enhance, 0, 1, 3);
            Assert.AreEqual("s0", done[0].Id);
            Assert.IsTrue(log.SubDone[0]);
            Assert.IsEmpty(log.Record(book, QuestGoal.Enhance, 0, 1, 3), "a finished sub quest stays finished");
            Assert.AreEqual(1, log.SubCompleted());

            Assert.IsEmpty(log.Record(book, QuestGoal.ClearRaid, 45, 1, 29));
            Assert.AreEqual("s1", log.Record(book, QuestGoal.ClearRaid, 45, 1, 45)[0].Id, "a higher raid counts");

            log.Record(book, QuestGoal.VisitTown, 1, 1, 10);
            Assert.IsTrue(log.MainFinished(book));
            Assert.IsNull(log.CurrentMain(book));
            Assert.Greater(changes, 0);
        }

        [Test]
        public void Begin_NewCharacterAtStart_OldCharacterAtItsChapter()
        {
            var fresh = new QuestLog();
            Assert.IsTrue(fresh.Begin(Book, 1));
            Assert.AreEqual(0, fresh.MainIndex);
            Assert.IsFalse(fresh.Begin(Book, 50), "only once");

            var old = new QuestLog();
            old.Begin(Book, 35);
            var step = Book.Main[old.MainIndex];
            Assert.AreEqual(QuestGoal.VisitTown, step.Goal);
            Assert.AreEqual(31, step.Level, "Lv.35 starts at the 안개 늪 chapter");

            var max = new QuestLog();
            max.Begin(Book, 90);
            Assert.AreEqual(81, Book.Main[max.MainIndex].Level);
        }

        [Test]
        public void SaveRoundTrip_KeepsProgress_AndSanitizesOldSaves()
        {
            var data = new SaveData();
            data.Quests.Begin(Book, 1);
            data.Quests.Record(Book, QuestGoal.VisitTown, 0, 1, 1);
            data.Quests.Record(Book, QuestGoal.KillMonsters, 1, 2, 1);
            data.Quests.Record(Book, QuestGoal.Enhance, 0, 2, 3);
            var copy = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data));
            copy.Quests.Sanitize(Book);
            Assert.IsTrue(copy.Quests.Started);
            Assert.AreEqual(1, copy.Quests.MainIndex);
            Assert.AreEqual(2, copy.Quests.MainProgress);
            Assert.AreEqual(Book.Sub.Count, copy.Quests.SubProgress.Length);
            Assert.AreEqual(2, copy.Quests.SubProgress[0]);

            var legacy = JsonUtility.FromJson<SaveData>("{\"Version\":4}");
            Assert.IsNotNull(legacy.Quests);
            Assert.IsFalse(legacy.Quests.Started, "saves from before quests start at their chapter");
            legacy.Quests.MainIndex = 9999;
            legacy.Quests.Sanitize(Book);
            Assert.AreEqual(Book.Main.Count, legacy.Quests.MainIndex);
            Assert.AreEqual(Book.Sub.Count, legacy.Quests.SubDone.Length);
        }
    }
}
