using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ProjectJ.Tests.PlayMode
{
    /// <summary>World map overlay: opens from the minimap, hides the side lists, keeps its parts inside the screen.</summary>
    public class MapUiFlowTests
    {
        private HashSet<GameObject> _preexisting;

        [SetUp]
        public void SetUp()
        {
            _preexisting = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = new Vector3(6f, 1f, 6f);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!_preexisting.Contains(go)) Object.Destroy(go);
        }

        private static GameObject FindInactive(string name)
        {
            foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
                if (t.name == name && t.gameObject.scene.IsValid()) return t.gameObject;
            return null;
        }

        [UnityTest]
        public IEnumerator WorldMap_Opens_HidesSideLists_AndKeepsHeaderAboveTheMap()
        {
            int tabBefore = GameSettings.HudSideTab;
            GameSettings.HudSideTab = 1; // mission tracker would show
            var boot = new GameObject("Boot").AddComponent<PrototypeBootstrap>();
            boot.MonsterCount = 0;
            boot.TownRadius = 4f;
            boot.TownCenter = Vector3.zero;
            boot.PlayerSpawn = Vector3.zero;
            new GameObject("HUD").AddComponent<ProjectJ.UI.PrototypeHud>();
            for (int i = 0; i < 3; i++) yield return null;

            var world = FindInactive("WorldMap");
            Assert.IsNotNull(world);
            Assert.IsFalse(world.activeSelf);
            GameObject.Find("MiniMapFrame").GetComponent<Button>().onClick.Invoke();
            for (int i = 0; i < 3; i++) yield return new WaitForSecondsRealtime(0.12f);
            Assert.IsTrue(world.activeSelf);

            // The detection list / mission tracker don't bleed through the map; they return once it closes.
            Assert.IsFalse(FindInactive("Detection").activeInHierarchy);
            Assert.IsFalse(FindInactive("MissionTracker").activeInHierarchy);

            // The map and its header / legend rows are all fully inside the 1920x1080 reference canvas.
            var canvas = (RectTransform)world.transform;
            var map = (RectTransform)world.transform.Find("Map");
            foreach (var name in new[] { "Map", "Title", "SpotInfo", "WorldMapClose", "WorldMapAll", "WorldMapMine", "Legend", "Coords" })
            {
                var rt = (RectTransform)world.transform.Find(name);
                Assert.IsNotNull(rt, name);
                var corners = new Vector3[4];
                rt.GetWorldCorners(corners);
                var c = new Vector3[4];
                canvas.GetWorldCorners(c);
                Assert.GreaterOrEqual(corners[0].x, c[0].x - 0.5f, name + " left");
                Assert.LessOrEqual(corners[2].x, c[2].x + 0.5f, name + " right");
                Assert.GreaterOrEqual(corners[0].y, c[0].y - 0.5f, name + " bottom");
                Assert.LessOrEqual(corners[2].y, c[2].y + 0.5f, name + " top");
            }
            // A tap on the map is handled by the map itself; it must not bubble to the backdrop's close button.
            Assert.AreEqual(map.gameObject,
                UnityEngine.EventSystems.ExecuteEvents.GetEventHandler<UnityEngine.EventSystems.IPointerClickHandler>(map.gameObject));

            // Header sits above the map instead of over its top rows.
            var title = (RectTransform)world.transform.Find("Title");
            var mapCorners = new Vector3[4];
            var titleCorners = new Vector3[4];
            map.GetWorldCorners(mapCorners);
            title.GetWorldCorners(titleCorners);
            Assert.GreaterOrEqual(titleCorners[0].y, mapCorners[1].y - 0.5f);

            // Closing brings the lists back.
            GameObject.Find("WorldMapClose").GetComponent<Button>().onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.15f);
            Assert.IsFalse(world.activeSelf);
            Assert.IsTrue(FindInactive("MissionTracker").activeInHierarchy);
            GameSettings.HudSideTab = tabBefore;
        }
    }
}
