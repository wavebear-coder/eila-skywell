using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectJ.Core.Growth;
using ProjectJ.Core.Items;
using ProjectJ.Core.Quests;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ProjectJ.Tests.PlayMode
{
    /// <summary>
    /// 퀘스트 at runtime: the first step finishes in the starting town and pays, kills count and pay EXP, locked steps
    /// refuse 자동 이동, unlocked town steps walk there, and sub quests hear 강화 · 레이드 events.
    /// </summary>
    public class QuestFlowTests
    {
        private HashSet<GameObject> _preexisting;
        private PrototypeBootstrap _boot;
        private bool _autoBefore, _potionBefore;
        private int? _tabBefore;

        private static PlayerController Player => PrototypeBootstrap.Player;

        [SetUp]
        public void SetUp()
        {
            _preexisting = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            _autoBefore = GameSettings.AutoCombat;
            _potionBefore = GameSettings.AutoPotion;
            GameSettings.AutoCombat = false;
            GameSettings.AutoPotion = false;
            var world = HuntingGrounds.WorldRect;
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = new Vector3(world.width / 10f, 1f, world.height / 10f);
            ground.transform.position = new Vector3(world.center.x, 0f, world.center.y);
        }

        [TearDown]
        public void TearDown()
        {
            GameSettings.AutoCombat = _autoBefore;
            GameSettings.AutoPotion = _potionBefore;
            if (_tabBefore.HasValue) GameSettings.HudSideTab = _tabBefore.Value;
            _tabBefore = null;
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!_preexisting.Contains(go)) Object.Destroy(go);
        }

        private IEnumerator Boot()
        {
            _boot = new GameObject("Boot").AddComponent<PrototypeBootstrap>();
            _boot.MonsterCount = 0;
            _boot.UseWorldTowns = true;
            var start = HuntingGrounds.Towns[0].Position;
            _boot.PlayerSpawn = start + HuntingGrounds.GateDirection(start) * 4f;
            yield return null;
        }

        [UnityTest]
        public IEnumerator FirstStep_FinishesInTown_ThenKillsPayExp()
        {
            yield return Boot();
            var finished = new List<QuestDef>();
            _boot.QuestCompleted += finished.Add;
            Assert.IsTrue(_boot.Quests.Started);
            yield return new WaitForSeconds(0.7f);
            Assert.AreEqual(1, _boot.Quests.MainIndex, "해오름 마을 step done on arrival");
            Assert.IsTrue(_boot.QuestBook.Main[0].Reward.IsEmpty, "the starting town pays nothing (it would skew item counts)");

            var step = _boot.Quests.CurrentMain(_boot.QuestBook);
            Assert.AreEqual(QuestGoal.KillMonsters, step.Goal);
            var progression = Player.GetComponent<PlayerProgression>();
            long expBefore = progression.Progress.Exp;
            for (int i = 0; i < step.Target; i++) _boot.RecordQuest(QuestGoal.KillMonsters, 1);
            Assert.AreEqual(2, _boot.Quests.MainIndex);
            Assert.AreEqual(step.Id, finished[finished.Count - 1].Id, "QuestCompleted fires");
            Assert.IsTrue(progression.Level > 1 || progression.Progress.Exp >= expBefore + step.Reward.Exp, "hunting step pays EXP");
        }

        [UnityTest]
        public IEnumerator LockedStep_RefusesTravel_UnlockedTownStepWalksThere()
        {
            yield return Boot();
            var book = _boot.QuestBook;
            int index = book.Main.FindIndex(q => q.Id == "main_r1_town");
            _boot.Quests.MainIndex = index;
            _boot.Quests.MainProgress = 0;
            Assert.IsFalse(_boot.TravelToQuest(out var message));
            StringAssert.Contains("Lv.10", message);

            var progression = Player.GetComponent<PlayerProgression>();
            long need = 0;
            for (int lv = 1; lv < 10; lv++) need += LevelCurve.ExpToNext(lv);
            progression.GainExp(need);
            Assert.AreEqual(10, progression.Level);
            Assert.IsTrue(_boot.TravelToQuest(out message), message);
            Assert.IsTrue(Player.IsTraveling);

            // Arriving counts: put the player in 이끼골 마을.
            Player.CancelTravel();
            int potions = _boot.Bag.CountOf(ConsumableCatalog.HpPotion);
            Player.Teleport(_boot.TownArrivalPoint(_boot.Towns[1]));
            yield return new WaitForSeconds(0.7f);
            Assert.AreEqual(index + 1, _boot.Quests.MainIndex);
            Assert.AreEqual(potions + 10, _boot.Bag.CountOf(ConsumableCatalog.HpPotion), "town steps pay HP 물약 10");
            Assert.AreEqual(QuestGoal.KillMonsters, _boot.Quests.CurrentMain(book).Goal);
        }

        [UnityTest]
        public IEnumerator QuestWindow_SortsSubsByLevel_Scrolls_AndFitsTheText()
        {
            yield return Boot();
            new GameObject("HUD").AddComponent<ProjectJ.UI.PrototypeHud>();
            yield return null;
            var book = _boot.QuestBook;
            _boot.Quests.Sanitize(book);
            LevelTo(LevelCurve.MaxLevel); // every sub open, so every 설명 is on screen
            _boot.Quests.SubDone[book.Sub.FindIndex(q => q.Id == "sub_z1_towns")] = true;
            foreach (var b in Resources.FindObjectsOfTypeAll<UnityEngine.UI.Button>())
                if (b.name == "QuestMenuButton") b.onClick.Invoke();
            yield return null;

            var scroll = System.Array.Find(Object.FindObjectsByType<UnityEngine.UI.ScrollRect>(FindObjectsSortMode.None),
                s => s.name == "SubView");
            var content = scroll.content;
            var sorted = new List<QuestDef>(book.Sub);
            // stable sort: general subs by level, then the raid group by level
            int Key(QuestDef q) => (q.Goal == QuestGoal.ClearRaid ? 1000 : 0) + q.Level;
            for (int i = 1; i < sorted.Count; i++)
                for (int j = i; j > 0 && Key(sorted[j - 1]) > Key(sorted[j]); j--)
                    (sorted[j - 1], sorted[j]) = (sorted[j], sorted[j - 1]);
            for (int i = 0; i < sorted.Count; i++)
            {
                var row = content.Find($"Sub{i}");
                var text = row.Find("Text").GetComponent<UnityEngine.UI.Text>();
                StringAssert.Contains(sorted[i].Title, text.text, $"row {i}");
                Assert.AreEqual(sorted[i].Id == "sub_z1_towns", row.Find("State").GetComponent<UnityEngine.UI.Text>().text.Contains("완료"),
                    $"done state follows the quest, row {i}");
                StringAssert.Contains(sorted[i].Story, text.text, $"설명, row {i}");
                Assert.AreEqual(HorizontalWrapMode.Wrap, text.horizontalOverflow, "wraps instead of running out of the row");
                Assert.LessOrEqual(text.preferredHeight, text.rectTransform.rect.height + 0.5f, $"{sorted[i].Id} fits its row");
                var rowSettings = text.GetGenerationSettings(text.rectTransform.rect.size);
                float Height(string s) => text.cachedTextGeneratorForLayout.GetPreferredHeight($"<size=18>{s}</size>", rowSettings) / text.pixelsPerUnit;
                Assert.LessOrEqual(Height(sorted[i].Story), Height("가") * 2.6f, $"{sorted[i].Id}: 설명 at most two lines");
            }
            Assert.Greater(content.rect.height, scroll.viewport.rect.height, "needs scrolling");
            scroll.verticalNormalizedPosition = 0f;
            Assert.AreEqual(content.rect.height - scroll.viewport.rect.height, content.anchoredPosition.y, 1f, "reaches the last row");

            var story = System.Array.Find(Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsSortMode.None),
                t => t.name == "Story");
            var settings = story.GetGenerationSettings(story.rectTransform.rect.size);
            float lineHeight = story.cachedTextGeneratorForLayout.GetPreferredHeight("가", settings) / story.pixelsPerUnit;
            foreach (var q in book.Main)
            {
                float height = story.cachedTextGeneratorForLayout.GetPreferredHeight(q.Story, settings) / story.pixelsPerUnit;
                Assert.LessOrEqual(height, lineHeight * 2.6f, $"{q.Id}: at most two lines");
                Assert.LessOrEqual(height, story.rectTransform.rect.height, $"{q.Id}: not cut off");
            }
        }

        [UnityTest]
        public IEnumerator RaidSubs_AreGroupedUnderATitle_HigherClearsCount_AndDoneStays()
        {
            yield return Boot();
            new GameObject("HUD").AddComponent<ProjectJ.UI.PrototypeHud>();
            yield return null;
            var book = _boot.QuestBook;
            _boot.Quests.Sanitize(book);
            _boot.Quests.SubDone[book.Sub.FindIndex(q => q.Id == "sub_raid90")] = true; // done before the grouping
            LevelTo(60);
            QuestEvents.Report(QuestGoal.ClearRaid, 60); // 하르그림 first: 모르겐 · 이셀다 count too
            foreach (var b in Resources.FindObjectsOfTypeAll<UnityEngine.UI.Button>())
                if (b.name == "QuestMenuButton") b.onClick.Invoke();
            yield return null;
            var content = System.Array.Find(Object.FindObjectsByType<UnityEngine.UI.ScrollRect>(FindObjectsSortMode.None),
                s => s.name == "SubView").content;
            var header = (RectTransform)content.Find("RaidHeader");
            StringAssert.Contains("레이드", header.GetComponent<UnityEngine.UI.Text>().text);

            string[] bosses = { "모르겐", "이셀다", "하르그림", "아크라온", "벨자르" };
            bool[] done = { true, true, true, false, true };
            bool[] shows = { true, true, true, false, true }; // 아크라온 waits for Lv.75; 벨자르 is already done
            int first = book.Sub.Count - bosses.Length;
            RectTransform Row(int i) => (RectTransform)content.Find($"Sub{i}");
            float Top(RectTransform rt) => -rt.anchoredPosition.y;
            float Bottom(RectTransform rt) => Top(rt) + rt.rect.height;
            for (int i = 0; i < bosses.Length; i++)
            {
                var row = Row(first + i);
                Assert.AreEqual(shows[i], row.gameObject.activeSelf, bosses[i]);
                if (!shows[i]) continue;
                StringAssert.Contains($"{bosses[i]} 토벌", row.Find("Text").GetComponent<UnityEngine.UI.Text>().text);
                string state = row.Find("State").GetComponent<UnityEngine.UI.Text>().text;
                Assert.AreEqual(done[i], state.Contains("완료"), $"{bosses[i]}: {state}");
            }
            Assert.LessOrEqual(Bottom(Row(first - 1)), Top(header), "title below the general subs");
            Assert.LessOrEqual(Bottom(header), Top(Row(first)), "title above the raid subs");
            Assert.AreEqual(Bottom(Row(book.Sub.Count - 1)), content.rect.height, 6.5f, "scroll height counts the title");
        }

        [UnityTest]
        public IEnumerator RaidSubs_AppearAtTheRaidLevel_WhileTheWindowIsOpen()
        {
            yield return Boot();
            new GameObject("HUD").AddComponent<ProjectJ.UI.PrototypeHud>();
            yield return null;
            var book = _boot.QuestBook;
            LevelTo(29);
            QuestEvents.Report(QuestGoal.ClearRaid, 90); // below every raid level: no credit
            Assert.AreEqual(0, _boot.Quests.SubCompleted());
            foreach (var b in Resources.FindObjectsOfTypeAll<UnityEngine.UI.Button>())
                if (b.name == "QuestMenuButton") b.onClick.Invoke();
            yield return null;
            var content = System.Array.Find(Object.FindObjectsByType<UnityEngine.UI.ScrollRect>(FindObjectsSortMode.None),
                s => s.name == "SubView").content;
            var header = content.Find("RaidHeader").gameObject;
            int raids = book.Sub.FindAll(q => q.Goal == QuestGoal.ClearRaid).Count;
            int general = book.Sub.Count - raids;

            void Check(int shown)
            {
                Assert.AreEqual(shown > 0, header.activeSelf, "title");
                for (int i = 0; i < raids; i++)
                    Assert.AreEqual(i < shown, content.Find($"Sub{general + i}").gameObject.activeSelf, $"raid row {i}");
                var last = (RectTransform)content.Find($"Sub{general + shown - 1}");
                Assert.AreEqual(-last.anchoredPosition.y + last.rect.height, content.rect.height, 6.5f, "scroll height");
                Assert.IsTrue(System.Array.Exists(Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsSortMode.None),
                    t => t.name == "SubHeader" && t.text.Contains($"/ {general + shown} ")), $"count of {general + shown}");
            }

            Check(0);
            LevelTo(30); // the window stays open
            yield return null;
            yield return null;
            Check(1);
            Assert.AreEqual(0, _boot.Quests.SubCompleted(), "the earlier clear stays uncounted");
            LevelTo(90);
            yield return null;
            yield return null;
            Check(raids);
        }

        private static void LevelTo(int level)
        {
            var progression = Player.GetComponent<PlayerProgression>();
            long need = 0;
            for (int lv = progression.Level; lv < level; lv++) need += LevelCurve.ExpToNext(lv);
            progression.GainExp(need);
            Assert.AreEqual(level, progression.Level);
        }

        [UnityTest]
        public IEnumerator LockedSubs_HideTheirStory_UntilTheLevelIsReached()
        {
            yield return Boot();
            new GameObject("HUD").AddComponent<ProjectJ.UI.PrototypeHud>();
            yield return null;
            var book = _boot.QuestBook;
            var buttons = Resources.FindObjectsOfTypeAll<UnityEngine.UI.Button>();
            var open = System.Array.Find(buttons, b => b.name == "QuestMenuButton");
            open.onClick.Invoke();
            yield return null;
            var content = System.Array.Find(Object.FindObjectsByType<UnityEngine.UI.ScrollRect>(FindObjectsSortMode.None),
                s => s.name == "SubView").content;

            Transform Row(QuestDef q)
            {
                for (int i = 0; i < book.Sub.Count; i++)
                {
                    var row = content.Find($"Sub{i}");
                    string t = row.Find("Text").GetComponent<UnityEngine.UI.Text>().text;
                    if (t.StartsWith($"{q.Title}  <size") || t.StartsWith($"<color=#888888>{q.Title}</color>")) return row;
                }
                Assert.Fail($"no row for {q.Id}");
                return null;
            }

            string TextOf(QuestDef q) => Row(q).Find("Text").GetComponent<UnityEngine.UI.Text>().text;

            foreach (var q in book.Sub) // Lv.1: all locked
            {
                if (q.Goal == QuestGoal.ClearRaid) continue; // not created yet
                StringAssert.DoesNotContain(q.Story, TextOf(q), q.Id);
                StringAssert.Contains(q.Objective, TextOf(q), q.Id);
                StringAssert.Contains(QuestCatalog.RewardText(q.Reward), TextOf(q), q.Id);
                StringAssert.Contains($"Lv.{q.Level}", Row(q).Find("State").GetComponent<UnityEngine.UI.Text>().text, q.Id);
            }

            LevelTo(75);
            open.onClick.Invoke(); // reopening refreshes
            yield return null;
            foreach (var q in book.Sub)
            {
                if (q.Goal == QuestGoal.ClearRaid && q.Level > 75) continue;
                if (q.Level <= 75) StringAssert.Contains(q.Story, TextOf(q), q.Id);
                else StringAssert.DoesNotContain(q.Story, TextOf(q), q.Id);
            }
        }

        [UnityTest]
        public IEnumerator FinishedMain_SaysTheLastRaidRemains_UntilItIsDone()
        {
            yield return Boot();
            new GameObject("HUD").AddComponent<ProjectJ.UI.PrototypeHud>();
            yield return null;
            var book = _boot.QuestBook;
            _boot.Quests.Sanitize(book);
            _boot.Quests.MainIndex = book.Main.Count;
            foreach (var b in Resources.FindObjectsOfTypeAll<UnityEngine.UI.Button>())
                if (b.name == "QuestMenuButton") b.onClick.Invoke();
            yield return null;
            var story = System.Array.Find(Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsSortMode.None),
                t => t.name == "Story");
            StringAssert.Contains("마지막 문이 열렸습니다. 남은 것은 심연 군주 벨자르입니다.", story.text);

            LevelTo(90);
            QuestEvents.Report(QuestGoal.ClearRaid, 90); // finished while the window stays open
            Assert.IsTrue(_boot.Quests.SubDone[book.Sub.FindIndex(q => q.Id == "sub_raid90")]);
            yield return null;
            yield return null;
            StringAssert.Contains("균열의 근원을 끊었습니다", story.text);
        }

        [UnityTest]
        public IEnumerator HudTracker_FitsTheLongestStepTitle()
        {
            yield return Boot();
            _tabBefore = GameSettings.HudSideTab;
            GameSettings.HudSideTab = 1; // 과제 tab
            new GameObject("HUD").AddComponent<ProjectJ.UI.PrototypeHud>();
            yield return new WaitForSecondsRealtime(0.7f);
            var tracker = System.Array.Find(Resources.FindObjectsOfTypeAll<RectTransform>(), t => t.name == "MissionTracker");
            Assert.IsTrue(tracker.gameObject.activeInHierarchy);
            var row = tracker.Find("Row0/Text").GetComponent<UnityEngine.UI.Text>();

            // The title shows while the step waits for its level; pick the widest one a Lv.1 character can be shown.
            var main = _boot.QuestBook.Main;
            var settings = row.GetGenerationSettings(row.rectTransform.rect.size);
            int widest = 0;
            float best = 0f;
            for (int i = 0; i < main.Count; i++)
            {
                if (main[i].Level <= 1) continue;
                float w = row.cachedTextGeneratorForLayout.GetPreferredWidth($"{main[i].Title}  Lv.{main[i].Level}", settings);
                if (w > best) { best = w; widest = i; }
            }
            _boot.Quests.MainIndex = widest;
            _boot.Quests.MainProgress = 0;
            yield return new WaitForSecondsRealtime(0.7f);
            StringAssert.Contains(main[widest].Title, row.text);
            Assert.LessOrEqual(row.preferredWidth, row.rectTransform.rect.width, $"{main[widest].Title}: {row.text}");
        }

        [UnityTest]
        public IEnumerator SubQuests_HearEnhanceAndRaidEvents()
        {
            yield return Boot();
            var book = _boot.QuestBook;
            int enhance = book.Sub.FindIndex(q => q.Id == "sub_enhance3");
            int raid = book.Sub.FindIndex(q => q.Id == "sub_raid30");
            var progression = Player.GetComponent<PlayerProgression>();
            long need = 0;
            for (int lv = 1; lv < 30; lv++) need += LevelCurve.ExpToNext(lv);
            progression.GainExp(need);

            long gold = _boot.Bag.Gold;
            for (int i = 0; i < 3; i++) ProjectJ.Core.Missions.MissionEvents.Report(ProjectJ.Core.Missions.MissionGoal.Enhance);
            Assert.IsTrue(_boot.Quests.SubDone[enhance]);
            Assert.AreEqual(gold + book.Sub[enhance].Reward.Gold, _boot.Bag.Gold);

            int tickets = _boot.Cosmetics.Tickets(ProjectJ.Core.Cosmetics.GachaBanner.Mount);
            QuestEvents.Report(QuestGoal.ClearRaid, 30);
            Assert.IsTrue(_boot.Quests.SubDone[raid]);
            Assert.AreEqual(tickets + 1, _boot.Cosmetics.Tickets(ProjectJ.Core.Cosmetics.GachaBanner.Mount));
            yield return null;
        }
    }
}
