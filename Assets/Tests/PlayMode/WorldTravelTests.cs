using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ProjectJ.Tests.PlayMode
{
    /// <summary>
    /// The Lv.1–90 continent at runtime: twelve towns with their NPCs, 즉시 이동 for distance × gold, 귀환 to the nearest
    /// town, the last town entered as the respawn point, and 자동 보급 walking to the nearest shop.
    /// </summary>
    public class WorldTravelTests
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
            _boot.RecallTime = 0.2f;
            var start = HuntingGrounds.Towns[0].Position;
            _boot.PlayerSpawn = start + HuntingGrounds.GateDirection(start) * 4f;
            yield return null;
        }

        [UnityTest]
        public IEnumerator TwelveTowns_EachWithFourNpcs_AndTheGameStartsInTheFirst()
        {
            yield return Boot();
            Assert.AreEqual(12, _boot.Towns.Count);
            Assert.AreEqual(48, TownNpc.All.Count, "잡화상 · 스킬서 상인 · 창고지기 · 텔레포터 in every town");
            for (int i = 0; i < 12; i++)
            {
                Assert.AreEqual(HuntingGrounds.Towns[i].Name, _boot.Towns[i].DisplayName);
                int shops = 0;
                foreach (var npc in TownNpc.All)
                    if (npc.Role == NpcRole.Shop && _boot.Towns[i].Contains(npc.transform.position)) shops++;
                Assert.AreEqual(1, shops, $"{_boot.Towns[i].DisplayName} has its own shop");
                Assert.IsTrue(_boot.Towns[i].Contains(_boot.TownArrivalPoint(_boot.Towns[i])));
            }
            Assert.AreSame(_boot.Towns[0], _boot.TownAt(Player.transform.position), "starts in 해오름 마을");

            var dests = _boot.TeleportDestinations();
            Assert.AreEqual(11, dests.Count, "every other town (no hunting spots in this test)");
            foreach (var d in dests)
                Assert.AreEqual(Mathf.CeilToInt(CombatantRegistry.FlatDistance(Player.transform.position, d.Position)), d.Price, d.Name);
        }

        [UnityTest]
        public IEnumerator InstantTravel_PaysOneGoldPerMetre_AndAppearsThereAtOnce()
        {
            yield return Boot();
            var target = _boot.TownArrivalPoint(_boot.Towns[7]);
            int cost = _boot.InstantTravelCost(target);
            Assert.AreEqual(Mathf.CeilToInt(CombatantRegistry.FlatDistance(Player.transform.position, target)), cost);
            Assert.Greater(cost, 300, "far across the continent");

            Assert.IsFalse(_boot.InstantTravel(target, "얼음샘 마을", out string message), "no gold");
            StringAssert.Contains("골드가 부족", message);
            Assert.AreSame(_boot.Towns[0], _boot.TownAt(Player.transform.position));

            _boot.Bag.AddCurrency(cost + 50, 0);
            Assert.IsTrue(_boot.InstantTravel(target, "얼음샘 마을", out message), message);
            Assert.AreEqual(50, _boot.Bag.Gold, "exactly distance × 1 gold");
            Assert.AreSame(_boot.Towns[7], _boot.TownAt(Player.transform.position));
            yield return null;
            Assert.AreEqual(7, _boot.SaveState.LastTown, "the town you are in becomes the respawn town");
        }

        [UnityTest]
        public IEnumerator Recall_GoesToTheNearestTown_AndDeathRespawnsInTheLastTownEntered()
        {
            yield return Boot();
            // Field next to 늪지기 마을 (zone 2, between its regions), on the zone lane.
            var swamp = _boot.Towns[4];
            Player.Teleport(swamp.Center + new Vector3(HuntingGrounds.LaneOffsetX - HuntingGrounds.TownOffsetX, 0f, 0f));
            Assert.IsNull(_boot.TownAt(Player.transform.position));
            Assert.IsTrue(_boot.BeginRecall());
            yield return new WaitForSeconds(0.5f);
            Assert.AreSame(swamp, _boot.TownAt(Player.transform.position), "귀환 = nearest town");
            yield return new WaitForSeconds(0.6f);
            Assert.AreEqual(4, _boot.SaveState.LastTown);

            Player.Teleport(_boot.TownArrivalPoint(_boot.Towns[9]) + new Vector3(60f, 0f, 0f)); // field in zone 4
            Player.Self.ReceiveDamage(new ProjectJ.Core.Combat.DamageResult(999999, false), null);
            Assert.IsTrue(Player.Self.IsDead);
            Assert.IsTrue(Player.RespawnInTown());
            Assert.AreSame(swamp, _boot.TownAt(Player.transform.position), "respawn in the last town entered, not the nearest");
        }

        [UnityTest]
        public IEnumerator SupplyWalk_GoesToTheShopOfTheTownYouAreIn()
        {
            yield return Boot();
            var town = _boot.Towns[6];
            Player.Teleport(_boot.TownArrivalPoint(town));
            Assert.IsTrue(_boot.TravelToNpc(NpcRole.Shop, out _));
            yield return new WaitForSeconds(4f);
            var near = TownNpc.NearestTo(Player.transform.position, 3f);
            Assert.IsNotNull(near, "arrived next to an NPC");
            Assert.AreEqual(NpcRole.Shop, near.Role);
            Assert.IsTrue(town.Contains(near.transform.position), "the shop of this town, not 해오름 마을's");
        }
    }
}
