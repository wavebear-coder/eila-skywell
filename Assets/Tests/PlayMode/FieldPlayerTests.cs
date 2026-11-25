using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectJ.Core.Detection;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ProjectJ.Tests.PlayMode
{
    /// <summary>PvP 기초: AI 적대 · 호의 플레이어 at hunting spots, detection kinds and 지정 대상.</summary>
    public class FieldPlayerTests
    {
        private HashSet<GameObject> _preexisting;
        private PrototypeBootstrap _boot;
        private bool _autoCombatBefore;

        [SetUp]
        public void SetUp()
        {
            _preexisting = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            _autoCombatBefore = GameSettings.AutoCombat;
            GameSettings.AutoCombat = false;
        }

        [TearDown]
        public void TearDown()
        {
            GameSettings.AutoCombat = _autoCombatBefore;
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!_preexisting.Contains(go)) Object.Destroy(go);
        }

        private IEnumerator Boot()
        {
            _boot = new GameObject("Boot").AddComponent<PrototypeBootstrap>();
            _boot.MonsterCount = 0;
            _boot.FieldSpecies = DefaultContent.CreateFieldSpecies();
            _boot.MonstersPerSpot = 1;
            _boot.TownRadius = 6f;
            _boot.PlayerSpawn = _boot.TownCenter;
            _boot.SpawnFieldPlayers = true;
            yield return null;
        }

        private static void Ground(Vector3 at)
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.position = at;
            ground.transform.localScale = new Vector3(6f, 1f, 6f);
        }

        private static List<Combatant> FieldPlayersNear(Vector3 at)
        {
            var list = new List<Combatant>();
            foreach (var c in CombatantRegistry.Combatants)
                if (c != null && c.GetComponent<FieldPlayer>() != null && CombatantRegistry.FlatDistance(c.transform.position, at) < 20f)
                    list.Add(c);
            return list;
        }

        [UnityTest]
        public IEnumerator SpotFromLevelTen_HasHostileAndFriendly_DetectedAndTargetable()
        {
            yield return Boot();
            Assert.IsNotNull(_boot.FieldPlayers);
            var spot = HuntingGrounds.PositionOf(12);
            Ground(spot);
            PrototypeBootstrap.Player.Teleport(spot);
            _boot.FieldPlayers.Tick();

            var near = FieldPlayersNear(spot);
            Assert.AreEqual(2, near.Count);
            Combatant hostile = null, friendly = null;
            foreach (var c in near)
                if (c.GetComponent<FieldPlayer>().Hostile) hostile = c;
                else friendly = c;
            Assert.IsNotNull(hostile);
            Assert.IsNotNull(friendly);
            Assert.AreEqual(Team.Rival, hostile.Team);
            Assert.AreEqual(Team.Player, friendly.Team);
            Assert.AreEqual(DetectKind.HostilePlayer, NearbyDetector.KindOf(hostile));
            Assert.AreEqual(DetectKind.FriendlyPlayer, NearbyDetector.KindOf(friendly));
            StringAssert.Contains("Lv.12", NearbyDetector.NameOf(hostile));
            Assert.IsTrue(hostile.IsEnemyOf(friendly), "호의 플레이어 fights 적대 플레이어");

            Assert.IsTrue(PrototypeBootstrap.Player.Engage(hostile), "적대 플레이어 can be targeted");
            Assert.IsFalse(PrototypeBootstrap.Player.Engage(friendly), "호의 플레이어 can't");

            var scan = NearbyDetector.Scan(PrototypeBootstrap.Player.Self);
            bool sawHostile = false;
            foreach (var e in scan) if (e.Kind == DetectKind.HostilePlayer) sawHostile = true;
            Assert.IsTrue(sawHostile, "근처 탐지 lists the 적대 플레이어");
        }

        [UnityTest]
        public IEnumerator KillingHostilePlayer_GivesNoExpOrLoot()
        {
            yield return Boot();
            var spot = HuntingGrounds.PositionOf(12);
            Ground(spot);
            var player = PrototypeBootstrap.Player;
            player.Teleport(spot);
            _boot.FieldPlayers.Tick();
            Combatant hostile = null;
            foreach (var c in FieldPlayersNear(spot)) if (c.GetComponent<FieldPlayer>().Hostile) hostile = c;
            Assert.IsNotNull(hostile);

            var prog = player.GetComponent<PlayerProgression>();
            long expBefore = prog.Progress.Exp;
            int levelBefore = prog.Progress.Level;
            int pickupsBefore = Object.FindObjectsByType<LootPickup>(FindObjectsSortMode.None).Length;
            hostile.ReceiveDamage(new ProjectJ.Core.Combat.DamageResult(1_000_000, false), player.Self);
            yield return null;
            Assert.IsTrue(hostile.IsDead);
            Assert.AreEqual(levelBefore, prog.Progress.Level);
            Assert.AreEqual(expBefore, prog.Progress.Exp, "적대 플레이어 처치: 경험치 없음");
            Assert.AreEqual(pickupsBefore, Object.FindObjectsByType<LootPickup>(FindObjectsSortMode.None).Length, "보상 없음");
        }

        [UnityTest]
        public IEnumerator LowSpot_OnlyFriendly()
        {
            yield return Boot();
            var spot = HuntingGrounds.PositionOf(3);
            Ground(spot);
            PrototypeBootstrap.Player.Teleport(spot);
            _boot.FieldPlayers.Tick();
            var near = FieldPlayersNear(spot);
            Assert.AreEqual(1, near.Count);
            Assert.IsFalse(near[0].GetComponent<FieldPlayer>().Hostile, "초보 사냥터에는 적대 플레이어 없음");
        }
    }
}
