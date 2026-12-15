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
        public IEnumerator WorldMap_ShowAll_ShowsEveryZoneName()
        {
            var boot = new GameObject("Boot").AddComponent<PrototypeBootstrap>();
            boot.MonsterCount = 0;
            boot.UseWorldTowns = true;
            boot.FieldSpecies = DefaultContent.CreateFieldSpecies();
            var start = HuntingGrounds.Towns[0].Position;
            boot.PlayerSpawn = start + HuntingGrounds.GateDirection(start) * 4f;
            yield return null;

            // A town name outranks a zone name in a label overlap, so no zone name may sit on a town name (that hid 2구역).
            int zoneCount = 0;
            foreach (var area in boot.MapAreas())
            {
                if (!area.IsZoneName) continue;
                zoneCount++;
                foreach (var town in boot.Towns)
                    Assert.IsFalse(Mathf.Abs(town.Center.x - area.Center.x) < PrototypeBootstrap.ZoneNameClearX && Mathf.Abs(town.Center.z - area.Center.z) < 80f,
                        $"zone name '{area.Name}' sits on the town '{town.DisplayName}'");
            }
            Assert.AreEqual(HuntingGrounds.Zones.Length, zoneCount);

            new GameObject("HUD").AddComponent<ProjectJ.UI.PrototypeHud>();
            for (int i = 0; i < 3; i++) yield return null;

            var world = FindInactive("WorldMap");
            GameObject.Find("MiniMapFrame").GetComponent<Button>().onClick.Invoke();
            for (int i = 0; i < 3; i++) yield return new WaitForSecondsRealtime(0.12f);
            GameObject.Find("WorldMapAll").GetComponent<Button>().onClick.Invoke();
            yield return new WaitForSecondsRealtime(1f);

            var map = (RectTransform)world.transform.Find("Map");
            var corners = new Vector3[4];
            map.GetWorldCorners(corners);
            var visible = new List<(string name, Rect rect)>();
            var zoneNames = new Dictionary<int, Rect>();
            foreach (var text in map.GetComponentsInChildren<Text>(true))
            {
                if (text.name != "Label") continue;
                bool zone = text.text.Length > 3 && text.text[1] == '구' && char.IsDigit(text.text[0]);
                if (!text.gameObject.activeInHierarchy)
                {
                    Assert.IsFalse(zone, $"zone label '{text.text}' is hidden");
                    continue;
                }
                var centre = text.rectTransform.TransformPoint(text.rectTransform.rect.center);
                var size = new Vector2(text.preferredWidth * text.rectTransform.lossyScale.x, text.preferredHeight * text.rectTransform.lossyScale.y);
                var r = new Rect((Vector2)centre - size * 0.5f, size);
                if (zone)
                {
                    // Edge cut is not asserted: in batch mode (no real screen) the canvas scale is degenerate, so on-map
                    // geometry is only checked on the emulator (screenshots).
                    zoneNames[text.text[0] - '0'] = r;
                }
                visible.Add((text.text, r));
            }
            for (int z = 1; z <= HuntingGrounds.Zones.Length; z++) Assert.IsTrue(zoneNames.ContainsKey(z), $"zone {z} label missing");
            foreach (var kv in zoneNames)
                foreach (var (name, rect) in visible)
                    if (rect != kv.Value) Assert.IsFalse(rect.Overlaps(kv.Value), $"zone {kv.Key} label overlaps '{name}'");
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

            // Full-screen popup: the map itself takes nearly the whole canvas (thin margins + header / legend rows only).
            var canvasCorners = new Vector3[4];
            canvas.GetWorldCorners(canvasCorners);
            Assert.GreaterOrEqual((mapCorners[2].x - mapCorners[0].x) / (canvasCorners[2].x - canvasCorners[0].x), 0.96f, "map width share");
            Assert.GreaterOrEqual((mapCorners[2].y - mapCorners[0].y) / (canvasCorners[2].y - canvasCorners[0].y), 0.85f, "map height share");

            // Whole zone on screen: visible labels never overlap each other and none is cut by the map edge.
            GameObject.Find("WorldMapAll").GetComponent<Button>().onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.25f);
            var rects = new List<Rect>();
            foreach (var text in map.GetComponentsInChildren<Text>(false))
            {
                if (text.name != "Label") continue;
                var centre = text.rectTransform.TransformPoint(text.rectTransform.rect.center);
                var size = new Vector2(text.preferredWidth * text.rectTransform.lossyScale.x, text.preferredHeight * text.rectTransform.lossyScale.y);
                var r = new Rect((Vector2)centre - size * 0.5f, size);
                if (mapCorners[0].x > r.xMin || mapCorners[2].x < r.xMax || mapCorners[0].y > r.yMin || mapCorners[2].y < r.yMax)
                {
                    // allowed only when the label's centre is itself outside the map (it is clipped there, not cut)
                    Assert.IsFalse(map.rect.Contains(map.InverseTransformPoint(centre)), $"label '{text.text}' is cut by the map edge");
                    continue;
                }
                foreach (var other in rects) Assert.IsFalse(r.Overlaps(other), $"label '{text.text}' overlaps another label");
                rects.Add(r);
            }
            Assert.Greater(rects.Count, 0);

            // Closing brings the lists back.
            GameObject.Find("WorldMapClose").GetComponent<Button>().onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.15f);
            Assert.IsFalse(world.activeSelf);
            Assert.IsTrue(FindInactive("MissionTracker").activeInHierarchy);
            GameSettings.HudSideTab = tabBefore;
        }
    }
}
