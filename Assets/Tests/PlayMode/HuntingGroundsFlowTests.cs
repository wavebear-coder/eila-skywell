using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ProjectJ.Tests.PlayMode
{
    /// <summary>GDD §6 사냥터 at runtime: 29 level spots, monsters at the spot level, teleports, location label, sleeping spots.</summary>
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
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = new Vector3(10f, 1f, 19f);
            ground.transform.position = new Vector3(0f, 0f, -15f);
        }

        [TearDown]
        public void TearDown()
        {
            GameSettings.AutoCombat = _autoBefore;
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
            Assert.AreEqual(29, _boot.SpotSpawners.Count);
            for (int i = 0; i < _boot.SpotSpawners.Count; i++)
            {
                var spawner = _boot.SpotSpawners[i];
                int level = i + 1;
                Assert.AreEqual(2, spawner.Units.Count);
                foreach (var (unit, _) in spawner.Units)
                {
                    Assert.AreEqual(level, unit.Data.Level);
                    Assert.LessOrEqual(Vector3.Distance(unit.transform.position, HuntingGrounds.PositionOf(level)), HuntingGrounds.SpotRadius + 0.5f);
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
            Assert.AreEqual(3, dests.Count);
            CollectionAssert.AreEqual(new[] { 1, 10, 20 }, dests.ConvertAll(d => d.RecommendedLevel));
            StringAssert.Contains("Lv.10~19", dests[1].Name);

            Assert.AreEqual("가시 덤불 Lv.14", _boot.DescribeLocation(HuntingGrounds.PositionOf(14), out bool safe));
            Assert.IsFalse(safe);
            var between = (HuntingGrounds.PositionOf(21) + HuntingGrounds.PositionOf(22)) * 0.5f;
            StringAssert.StartsWith("수정 협곡", _boot.DescribeLocation(between, out _));

            int labels = 0;
            foreach (var a in _boot.MapAreas()) if (a.Name.StartsWith("Lv.")) labels++;
            Assert.AreEqual(29, labels, "every spot is drawn on the map");
        }

        [UnityTest]
        public IEnumerator FarSpots_Sleep_AndWakeWhenThePlayerArrives()
        {
            yield return Boot(activeRange: 30f);
            yield return new WaitForSeconds(0.7f);
            var far = _boot.SpotSpawners[28]; // Lv.29, ~130 m south
            Assert.IsFalse(far.IsAwake);
            foreach (var (unit, _) in far.Units) Assert.IsFalse(unit.gameObject.activeSelf);

            PrototypeBootstrap.Player.Teleport(HuntingGrounds.PositionOf(29) + new Vector3(0f, 0f, HuntingGrounds.SpotRadius + 2f));
            yield return new WaitForSeconds(0.7f);
            Assert.IsTrue(far.IsAwake);
            foreach (var (unit, _) in far.Units) Assert.IsTrue(unit.gameObject.activeSelf);
            Assert.IsFalse(_boot.SpotSpawners[0].IsAwake, "Lv.1 now sleeps");
        }
    }
}
