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
            Assert.AreEqual(5, QuestRules.MaxStages);
            Assert.AreEqual(1500, QuestRules.KillTarget(89), "capped at 5 구간 of 300");
        }

        [Test]
        public void LongHuntSteps_AreSplit_AndPayTheSameExpInTotal()
        {
            foreach (var q in Book.Main)
            {
                if (q.Goal != QuestGoal.KillMonsters) continue;
                Assert.LessOrEqual(q.Stages, QuestRules.MaxStages);
                var book = new QuestBook();
                book.Main.Add(q);
                var log = new QuestLog();
                long paid = 0;
                int stagePayouts = 0;
                while (!log.MainFinished(book))
                    foreach (var d in log.Record(book, QuestGoal.KillMonsters, q.Level, 7, q.Level))
                    {
                        paid += d.Reward.Exp;
                        if (d.IsStagePayout) stagePayouts++;
                    }
                Assert.AreEqual(q.Reward.Exp, paid, q.Id);
                Assert.AreEqual(q.Stages - 1, stagePayouts, q.Id);
            }
        }

        /// <summary>Progress saved under the old 300-kill cap stays, and the step still pays its whole EXP.</summary>
        [Test]
        public void SaveFromBeforeTheSplit_KeepsStepAndProgress_AndPaysInFull()
        {
            int index = Book.Main.FindIndex(q => q.Id == "main_lv89");
            var step = Book.Main[index];
            var data = JsonUtility.FromJson<SaveData>(
                "{\"Version\":5,\"Quests\":{\"Started\":true,\"MainIndex\":" + index + ",\"MainProgress\":299}}");
            data.Quests.Sanitize(Book);
            Assert.AreEqual(index, data.Quests.MainIndex);
            Assert.AreEqual(299, data.Quests.MainProgress);

            var done = data.Quests.Record(Book, QuestGoal.KillMonsters, 89, 1, 89);
            Assert.AreEqual(1, done.Count, "the first 구간 ends at 300");
            Assert.IsTrue(done[0].IsStagePayout);
            Assert.AreEqual(step.Reward.Exp * 300 / step.Target, done[0].Reward.Exp);
            Assert.AreEqual(index, data.Quests.MainIndex, "no longer finished at 300");

            long first = done[0].Reward.Exp;
            done = data.Quests.Record(Book, QuestGoal.KillMonsters, 89, step.Target, 89);
            Assert.AreEqual(step.Reward.Exp, first + done[0].Reward.Exp);
            Assert.IsFalse(done[0].IsStagePayout);
            Assert.AreEqual(index + 1, data.Quests.MainIndex);
            Assert.AreEqual(5, SaveData.CurrentVersion, "save format unchanged");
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

        [Test]
        public void SubQuests_OldNineKeepTheirPlaces_NewOnesFollow()
        {
            var expected = new[]
            {
                "sub_enhance3", "sub_dismantle5", "sub_petdungeon", "sub_enhance30",
                "sub_raid30", "sub_raid45", "sub_raid60", "sub_raid75", "sub_raid90",
                "sub_z1_towns", "sub_z1_hunt", "sub_z1_smith", "sub_z1_end",
                "sub_z2_camp", "sub_z2_hunt", "sub_z2_smith", "sub_z2_pet",
                "sub_z3_camp", "sub_z3_hunt", "sub_z3_smith",
                "sub_z4_watch", "sub_z4_hunt", "sub_z4_last",
            };
            CollectionAssert.AreEqual(expected, Book.Sub.ConvertAll(q => q.Id));
        }

        [Test]
        public void NewSubQuests_GoalsTownsAndRewards()
        {
            // id, level, goal, param, target, shards, potions
            var table = new (string, int, QuestGoal, int, int, int, int)[]
            {
                ("sub_z1_towns", 10, QuestGoal.VisitTown, 2, 1, 0, 20),
                ("sub_z1_hunt", 15, QuestGoal.KillMonsters, 12, 100, 3, 0),
                ("sub_z1_smith", 20, QuestGoal.Dismantle, 0, 20, 5, 0),
                ("sub_z1_end", 30, QuestGoal.KillMonsters, 28, 200, 8, 30),
                ("sub_z2_camp", 40, QuestGoal.VisitTown, 5, 1, 0, 30),
                ("sub_z2_hunt", 40, QuestGoal.KillMonsters, 37, 300, 8, 0),
                ("sub_z2_smith", 45, QuestGoal.Enhance, 0, 20, 8, 0),
                ("sub_z2_pet", 45, QuestGoal.PetDungeon, 0, 5, 10, 0),
                ("sub_z3_camp", 60, QuestGoal.VisitTown, 8, 1, 0, 40),
                ("sub_z3_hunt", 60, QuestGoal.KillMonsters, 57, 500, 12, 0),
                ("sub_z3_smith", 65, QuestGoal.Enhance, 0, 50, 15, 0),
                ("sub_z4_watch", 85, QuestGoal.VisitTown, 11, 1, 0, 50),
                ("sub_z4_hunt", 80, QuestGoal.KillMonsters, 77, 1000, 20, 0),
                ("sub_z4_last", 85, QuestGoal.Dismantle, 0, 200, 25, 0),
            };
            foreach (var (id, level, goal, param, target, shards, potions) in table)
            {
                var q = Book.Sub.Find(s => s.Id == id);
                Assert.AreEqual(level, q.Level, id);
                Assert.AreEqual(goal, q.Goal, id);
                Assert.AreEqual(param, q.Param, id);
                Assert.AreEqual(target, q.Target, id);
                Assert.AreEqual(new QuestReward { Shards = shards, HpPotions = potions }, q.Reward, id);
            }
            Assert.AreEqual("가시울 마을", HuntingGrounds.Towns[2].Name);
            Assert.AreEqual("잿바람 마을", HuntingGrounds.Towns[5].Name);
            Assert.AreEqual("불씨 마을", HuntingGrounds.Towns[8].Name);
            Assert.AreEqual("심연 감시탑", HuntingGrounds.Towns[11].Name);
        }

        [Test]
        public void StoryText_ChaptersAndBundles()
        {
            var main = Book.Main;
            Assert.AreEqual(98, main.Count);
            QuestDef Step(string id) => main.Find(q => q.Id == id);
            Assert.AreEqual("1장 첫 순례", Step("main_r0_town").Chapter);
            Assert.AreEqual("8장 깨어난 수호자", Step("main_lv78").Chapter);
            Assert.AreEqual("울타리의 이끼방울 (1/3)", Step("main_lv1").Title);
            Assert.AreEqual("제단으로 가는 길 (3/3)", Step("main_lv30").Title);
            Assert.AreEqual("늪 두꺼비 (1/4)", Step("main_lv31").Title);
            Assert.AreEqual("옛 순례단의 비문 (3/3)", Step("main_lv80").Title);
            Assert.AreEqual("심연의 감시자 (2/2)", Step("main_lv89").Title);
            foreach (var q in main) Assert.IsFalse(string.IsNullOrEmpty(q.Story), q.Id);
        }

        [Test]
        public void SaveWithNineSubs_KeepsDoneFlags_AndGrows()
        {
            var data = JsonUtility.FromJson<SaveData>(
                "{\"Version\":5,\"Quests\":{\"Started\":true,\"MainIndex\":12," +
                "\"SubProgress\":[3,0,0,7,1,0,0,0,0],\"SubDone\":[true,false,false,false,true,false,false,false,false]}}");
            data.Quests.Sanitize(Book);
            Assert.AreEqual(23, data.Quests.SubDone.Length);
            Assert.AreEqual(23, data.Quests.SubProgress.Length);
            Assert.AreEqual(12, data.Quests.MainIndex);
            Assert.AreEqual(2, data.Quests.SubCompleted());
            Assert.IsTrue(data.Quests.SubDone[0] && data.Quests.SubDone[4]);
            Assert.AreEqual(7, data.Quests.SubProgress[3]);
            for (int i = 9; i < 23; i++) Assert.AreEqual(0, data.Quests.SubProgress[i]);
            Assert.AreEqual(5, SaveData.CurrentVersion, "save format unchanged");
        }

        [Test]
        public void StoryScript_HasOneLinePerHuntingStep()
        {
            var regions = HuntingGrounds.Regions;
            Assert.AreEqual(regions.Length, QuestScript.Chapters.Length, "one chapter per region");
            for (int r = 0; r < regions.Length; r++)
            {
                string chapter = $"{r + 1}장 ";
                int steps = Book.Main.FindAll(q => q.Goal == QuestGoal.KillMonsters && q.Chapter.StartsWith(chapter)).Count;
                int lines = 0;
                foreach (var bundle in QuestScript.Chapters[r].Bundles) lines += bundle.Lines.Length;
                Assert.AreEqual(steps, lines, $"chapter {r + 1}: too few lines breaks the book, extra lines are silently dropped");
            }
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
        public void RaidSubs_ExistOnlyFromTheRaidLevel_OrOnceDone()
        {
            var log = JsonUtility.FromJson<SaveData>("{\"Version\":4}").Quests; // a character loaded from an old save
            log.Sanitize(Book);

            string[] Raids(int level)
            {
                var ids = new System.Collections.Generic.List<string>();
                for (int i = 0; i < Book.Sub.Count; i++)
                    if (Book.Sub[i].Goal == QuestGoal.ClearRaid && !log.SubHidden(Book, i, level)) ids.Add(Book.Sub[i].Id);
                return ids.ToArray();
            }

            Assert.IsEmpty(Raids(29));
            CollectionAssert.AreEqual(new[] { "sub_raid30" }, Raids(30));
            CollectionAssert.AreEqual(new[] { "sub_raid30", "sub_raid45", "sub_raid60", "sub_raid75" }, Raids(89));
            Assert.AreEqual(5, Raids(90).Length);
            Assert.AreEqual(0, log.MainIndex);
            for (int i = 0; i < Book.Sub.Count; i++)
                if (Book.Sub[i].Goal != QuestGoal.ClearRaid)
                    Assert.IsFalse(log.SubHidden(Book, i, 1), $"{Book.Sub[i].Id}: general subs show as locked");

            Assert.IsEmpty(log.Record(Book, QuestGoal.ClearRaid, 90, 1, 29), "no credit before the quest exists");
            Assert.IsEmpty(Raids(29));
            Assert.AreEqual("sub_raid30", log.Record(Book, QuestGoal.ClearRaid, 30, 1, 30)[0].Id);
            CollectionAssert.AreEqual(new[] { "sub_raid30" }, Raids(1), "a finished raid quest always shows");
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
