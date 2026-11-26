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

            int gold = _boot.Bag.Gold;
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
