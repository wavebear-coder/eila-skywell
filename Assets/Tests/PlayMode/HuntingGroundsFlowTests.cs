using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ProjectJ.Tests.PlayMode
{
    /// <summary>GDD §6 사냥터 at runtime: 90 level spots, monsters at the spot level, teleports, location label, sleeping spots.</summary>
    public class HuntingGroundsFlowTests
    {
        private HashSet<GameObject> _preexisting;
        private PrototypeBootstrap _boot;
        private bool _autoBefore;

        [SetUp]
        public void SetUp()
        {
            _preexisting = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            _autoBefore = GameSettings.AutoCombat;
            GameSettings.AutoCombat = false;
            var world = HuntingGrounds.WorldRect; // the whole Lv.1–90 continent
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = new Vector3(world.width / 10f, 1f, world.height / 10f);
            ground.transform.position = new Vector3(world.center.x, 0f, world.center.y);
        }

        [TearDown]
        public void TearDown()
        {
            GameSettings.AutoCombat = _autoBefore;
            Time.timeScale = 1f;
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!_preexisting.Contains(go)) Object.Destroy(go);
        }

        private IEnumerator Boot(float activeRange = 0f)
        {
            _boot = new GameObject("Boot").AddComponent<PrototypeBootstrap>();
            _boot.MonsterCount = 0;
            _boot.FieldSpecies = DefaultContent.CreateFieldSpecies();
            _boot.MonstersPerSpot = 2;
            _boot.SpotActiveRange = activeRange;
            _boot.PlayerSpawn = new Vector3(0f, 0f, 45f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator SpotsSpawn_MonstersAtTheirLevel_WithRegionSpecies()
        {
            yield return Boot();
            Assert.IsTrue(_boot.HasHuntingGrounds);
            Assert.AreEqual(90, _boot.SpotSpawners.Count);
            for (int i = 0; i < _boot.SpotSpawners.Count; i++)
            {
                var spawner = _boot.SpotSpawners[i];
                int level = i + 1;
                Assert.AreEqual(12, spawner.Units.Count, $"Lv.{level}: every spot has 6 packs");
                foreach (var (unit, _) in spawner.Units)
                {
                    Assert.AreEqual(level, unit.Data.Level);
                    Assert.LessOrEqual(Vector3.Distance(unit.transform.position, HuntingGrounds.PositionOf(level)), HuntingGrounds.RadiusOf(level) + 0.5f);
                    Assert.LessOrEqual(HuntingGrounds.EdgeOvershoot(unit.transform.position, level), -1.5f, $"Lv.{level} monsters stand inside the irregular outline");
                }
            }
            var lv5 = _boot.SpotSpawners[4].Units[0].unit;
            var lv6 = _boot.SpotSpawners[5].Units[0].unit;
            Assert.AreEqual(lv5.Data.DisplayName, lv6.Data.DisplayName, "Lv.4~6 share a species");
            Assert.Greater(lv6.Stats.MaxHealth, lv5.Stats.MaxHealth, "and grow with the level");
            Assert.AreNotEqual(_boot.SpotSpawners[9].Units[0].unit.Data.DisplayName, _boot.SpotSpawners[8].Units[0].unit.Data.DisplayName,
                "a new region brings new monsters");
        }

        [UnityTest]
        public IEnumerator Teleports_OnePerRegion_AndLocationNamesTheSpot()
        {
            yield return Boot();
            var dests = _boot.TeleportDestinations();
            Assert.AreEqual(9, dests.Count, "one per region (no world towns in this test)");
            CollectionAssert.AreEqual(new[] { 1, 10, 20, 31, 41, 51, 61, 71, 81 }, dests.ConvertAll(d => d.RecommendedLevel));
            StringAssert.Contains("Lv.10~19", dests[1].Name);
            StringAssert.Contains("균열의 심연", dests[8].Name);
            foreach (var d in dests)
                Assert.AreEqual(TownServices.InstantTravelCost(CombatantRegistry.FlatDistance(PrototypeBootstrap.Player.transform.position, d.Position)),
                    d.Price, $"{d.Name}: distance × gold");

            Assert.AreEqual("가시 덤불 Lv.14", _boot.DescribeLocation(HuntingGrounds.PositionOf(14), out bool safe));
            Assert.IsFalse(safe);
            var between = (HuntingGrounds.PositionOf(21) + HuntingGrounds.PositionOf(22)) * 0.5f;
            StringAssert.StartsWith("수정 협곡", _boot.DescribeLocation(between, out _));

            int labels = 0;
            foreach (var a in _boot.MapAreas())
            {
                if (!a.Name.StartsWith("Lv.")) continue;
                labels++;
                Assert.IsNotNull(a.Detail, $"{a.Name} is tappable");
            }
            Assert.AreEqual(90, labels, "every spot is drawn on the map");
            StringAssert.StartsWith("심연의 감시자", _boot.SpotDetail(90).Split('—')[1].Trim());
            Assert.AreEqual("가시 덤불 Lv.14 — 덤불 늑대 Lv.14 ×12", _boot.SpotDetail(14), "tapping a spot names its monsters and level");
        }

        /// <summary>Map "이동": leaves the town by its gate (towards the zone lane), walks to the spot, stops on joystick input.</summary>
        [UnityTest]
        public IEnumerator MapTravel_WalksFromTownToTheSpot_AndJoystickCancels()
        {
            _boot = new GameObject("Boot").AddComponent<PrototypeBootstrap>();
            _boot.MonsterCount = 0;
            _boot.FieldSpecies = DefaultContent.CreateFieldSpecies();
            _boot.MonstersPerSpot = 0; // nothing to fight on the way
            _boot.TownRadius = 12f;
            _boot.TownCenter = HuntingGrounds.Towns[0].Position; // the start town, a short walk from the Lv.1 spot
            _boot.PlayerSpawn = _boot.TownCenter + new Vector3(0f, 0f, 4f);
            yield return null;
            var player = PrototypeBootstrap.Player;
            bool? ended = null;
            player.TravelEnded += arrived => ended = arrived;

            var target = HuntingGrounds.PositionOf(1);
            Assert.IsTrue(_boot.BeginTravel(target, "이끼 들판 Lv.1", out var message));
            StringAssert.Contains("이끼 들판 Lv.1", message);
            Assert.IsTrue(player.IsTraveling);
            Assert.AreEqual(target.z, player.TravelDestination.z, 0.01f);
            Time.timeScale = 4f;
            float until = Time.time + 90f; // ~80 m from the start town to the Lv.1 spot
            while (ended == null && Time.time < until) yield return null;
            Time.timeScale = 1f;
            Assert.AreEqual(true, ended, "arrived");
            Assert.Less(CombatantRegistry.FlatDistance(player.transform.position, target), 1.5f);
            Assert.IsFalse(player.IsTraveling);

            ended = null;
            Assert.IsTrue(_boot.BeginTravel(HuntingGrounds.PositionOf(29), "수정 협곡 Lv.29", out _));
            yield return new WaitForSeconds(0.3f);
            player.InputOverride = Vector2.right;
            yield return null;
            yield return null;
            player.InputOverride = null;
            Assert.IsFalse(player.IsTraveling, "the joystick takes over");
            Assert.AreEqual(false, ended);
        }

        [UnityTest]
        public IEnumerator Zone1Monsters_AreCreatedOnApproach_AndReused()
        {
            yield return Boot(activeRange: 55f);
            yield return new WaitForSeconds(0.7f);
            var spot = _boot.SpotSpawners[20]; // Lv.21, hundreds of metres away
            Assert.AreEqual(0, spot.Units.Count, "not created yet");

            PrototypeBootstrap.Player.Teleport(HuntingGrounds.PositionOf(21));
            yield return new WaitForSeconds(0.7f);
            Assert.AreEqual(12, spot.Units.Count);
            var first = spot.Units[0].unit;

            PrototypeBootstrap.Player.Teleport(HuntingGrounds.PositionOf(1));
            yield return new WaitForSeconds(0.7f);
            Assert.IsFalse(first.gameObject.activeSelf);
            PrototypeBootstrap.Player.Teleport(HuntingGrounds.PositionOf(21));
            yield return new WaitForSeconds(0.7f);
            Assert.AreEqual(12, spot.Units.Count);
            Assert.AreSame(first, spot.Units[0].unit);
            Assert.IsTrue(first.gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator Decor_OnlyTheChunksAroundThePlayerAreActive()
        {
            var decor = new GameObject("Decor").AddComponent<FieldDecor>();
            var here = new Vector3(-700f, 0f, -700f);
            decor.Show(here);
            Assert.AreEqual(9, decor.Chunks.Count);
            var home = decor.Chunks[FieldDecor.ChunkOf(here)];
            Assert.Greater(home.transform.childCount, 20);
            foreach (Transform prop in home.transform) Assert.IsTrue(FieldDecor.Allowed(new Vector3(prop.position.x, 0f, prop.position.z)), prop.name);

            decor.Show(new Vector3(300f, 0f, -100f));
            Assert.IsFalse(home.activeSelf);
            int active = 0;
            foreach (var chunk in decor.Chunks.Values) if (chunk.activeSelf) active++;
            Assert.AreEqual(9, active);
            decor.Show(here);
            Assert.AreSame(home, decor.Chunks[FieldDecor.ChunkOf(here)], "reused");
            Assert.IsTrue(home.activeSelf);
            yield return null;
        }

        [UnityTest]
        public IEnumerator FarSpots_Sleep_AndWakeWhenThePlayerArrives()
        {
            yield return Boot(activeRange: 30f);
            yield return new WaitForSeconds(0.7f);
            // The spot of zone 1 farthest from where the player starts, and the one nearest to it.
            int farLevel = 1, nearLevel = 1;
            float farDistance = 0f, nearDistance = float.MaxValue;
            for (int lv = 1; lv <= 30; lv++)
            {
                float d = CombatantRegistry.FlatDistance(HuntingGrounds.PositionOf(lv), _boot.PlayerSpawn);
                if (d > farDistance) { farDistance = d; farLevel = lv; }
                if (d < nearDistance) { nearDistance = d; nearLevel = lv; }
            }
            var far = _boot.SpotSpawners[farLevel - 1];
            Assert.IsFalse(far.IsAwake);
            foreach (var (unit, _) in far.Units) Assert.IsFalse(unit.gameObject.activeSelf);

            PrototypeBootstrap.Player.Teleport(HuntingGrounds.PositionOf(farLevel) + new Vector3(0f, 0f, HuntingGrounds.RadiusOf(farLevel) * 0.5f)); // arrival point inside the spot
            yield return new WaitForSeconds(0.7f);
            Assert.IsTrue(far.IsAwake);
            foreach (var (unit, _) in far.Units) Assert.IsTrue(unit.gameObject.activeSelf);
            yield return new WaitForSeconds(1.5f); // a spot falls asleep a little after the player left
            Assert.IsFalse(_boot.SpotSpawners[nearLevel - 1].IsAwake, $"Lv.{nearLevel} now sleeps");
        }
    }
}
