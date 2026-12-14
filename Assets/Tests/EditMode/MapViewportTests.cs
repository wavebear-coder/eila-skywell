using System.Collections.Generic;
using NUnit.Framework;
using ProjectJ.Gameplay;
using UnityEngine;

namespace ProjectJ.Tests.EditMode
{
    /// <summary>World map pan / zoom maths: zoom limits, bounds, centring, tap-vs-drag, spot hit test, popup placement.</summary>
    public class MapViewportTests
    {
        private static readonly Vector2 Size = new Vector2(1400f, 800f);

        private static MapViewport NewView() =>
            new MapViewport(HuntingGrounds.WorldRect, HuntingGrounds.ZoneBounds(0), Size, HuntingGrounds.SpotRadius);

        [Test]
        public void MinZoom_ShowsAllOfZoneOne_MaxZoom_OneSpotFillsTheView()
        {
            var v = NewView();
            var zone = HuntingGrounds.ZoneBounds(0);
            Assert.AreEqual(Mathf.Min(Size.x / zone.width, Size.y / zone.height), v.MinScale, 1e-4f);
            Assert.AreEqual(Size.y * MapViewport.SpotFill / (2f * HuntingGrounds.SpotRadius), v.MaxScale, 1e-3f);
            v.ShowAll();
            // All of zone 1 is on screen at the minimum zoom.
            Assert.LessOrEqual(zone.height * v.Scale, Size.y + 0.01f);
            Assert.LessOrEqual(zone.width * v.Scale, Size.x + 0.01f);
            Assert.AreEqual(HuntingGrounds.ZoneBounds(0).center.y, v.Focus.y, 0.01f);
            // Zooming past the limits clamps.
            v.ZoomAt(Vector2.zero, 1000f);
            Assert.AreEqual(v.MaxScale, v.Scale, 1e-4f);
            v.ZoomAt(Vector2.zero, 0.0001f);
            Assert.AreEqual(v.MinScale, v.Scale, 1e-4f);
        }

        [Test]
        public void Pan_StaysInsideTheWorld_OnEveryEdge()
        {
            var v = NewView();
            v.CenterOn(HuntingGrounds.ZoneBounds(0).center, v.MaxScale);
            float hx = Size.x * 0.5f / v.Scale, hz = Size.y * 0.5f / v.Scale;
            var w = HuntingGrounds.WorldRect;
            foreach (var d in new[] { new Vector2(1e6f, 0f), new Vector2(-1e6f, 0f), new Vector2(0f, 1e6f), new Vector2(0f, -1e6f) })
            {
                v.Pan(d);
                Assert.GreaterOrEqual(v.Focus.x, w.xMin + hx - 0.01f);
                Assert.LessOrEqual(v.Focus.x, w.xMax - hx + 0.01f);
                Assert.GreaterOrEqual(v.Focus.y, w.yMin + hz - 0.01f);
                Assert.LessOrEqual(v.Focus.y, w.yMax - hz + 0.01f);
            }
        }

        [Test]
        public void ZoomAt_KeepsThePointUnderTheFingerStill()
        {
            var v = NewView();
            v.CenterOn(HuntingGrounds.ZoneBounds(0).center, 2f);
            var finger = new Vector2(300f, -120f);
            Vector2 before = v.ToWorld(finger);
            v.ZoomAt(finger, 4f);
            Assert.AreEqual(before.x, v.ToWorld(finger).x, 0.05f);
            Assert.AreEqual(before.y, v.ToWorld(finger).y, 0.05f);
        }

        [Test]
        public void CenterOn_CentresInTheMiddle_KeepsPlayerOnScreenAtEdges()
        {
            var v = NewView();
            var p = new Vector2(HuntingGrounds.WorldRect.xMin + 40f, HuntingGrounds.WorldRect.yMax - 40f); // north-west corner area
            v.CenterOn(p, 2.4f);
            // Near a world edge the view is held inside the world: the player is on screen but not necessarily dead centre.
            Vector2 onScreen = v.ToView(p);
            Assert.LessOrEqual(Mathf.Abs(onScreen.x), Size.x * 0.5f);
            Assert.LessOrEqual(Mathf.Abs(onScreen.y), Size.y * 0.5f);
            // In the middle of the zone it is exactly centred.
            var mid = HuntingGrounds.ZoneBounds(0).center;
            v.CenterOn(mid);
            Assert.AreEqual(0f, v.ToView(mid).magnitude, 0.01f);
        }

        [Test]
        public void SmallWorld_IsCentredAndFitted()
        {
            var small = new Rect(-50f, -50f, 100f, 100f);
            var v = new MapViewport(small, small, Size, 30f);
            v.ShowAll();
            Assert.AreEqual(0f, v.Focus.x, 0.01f);
            v.Pan(new Vector2(500f, 500f));
            Assert.AreEqual(0f, v.Focus.x, 0.01f);
        }

        [Test]
        public void IsTap_SeparatesTapFromDrag()
        {
            Assert.IsTrue(MapViewport.IsTap(new Vector2(100f, 100f), new Vector2(104f, 103f), 16f));
            Assert.IsTrue(MapViewport.IsTap(new Vector2(100f, 100f), new Vector2(100f, 116f), 16f)); // right on the slop
            Assert.IsFalse(MapViewport.IsTap(new Vector2(100f, 100f), new Vector2(100f, 117f), 16f));
            Assert.IsFalse(MapViewport.IsTap(new Vector2(100f, 100f), new Vector2(160f, 100f), 16f));
        }

        [Test]
        public void HitTest_PicksTheNearestTappableSpot_AndForgivesSmallOnes()
        {
            var areas = new List<MapArea>
            {
                new MapArea("A", new Vector3(0f, 0f, 0f), 30f, 0f, Color.red, false, "A — info"),
                new MapArea("B", new Vector3(100f, 0f, 0f), 30f, 0f, Color.red, false, "B — info"),
                new MapArea("ring", new Vector3(0f, 0f, 0f), 500f, 400f, Color.blue, false, "ring — info"), // region ring: never a target
                new MapArea("label", new Vector3(200f, 0f, 0f), 30f, 0f, Color.red, false),                  // no detail: not tappable
            };
            var v = NewView();
            v.ShowAll(); // 0.53 UI/m: the 24-unit reach is ~45 m
            Assert.AreEqual(0, v.HitTest(areas, new Vector2(5f, 5f)));
            Assert.AreEqual(1, v.HitTest(areas, new Vector2(95f, 0f)));
            Assert.AreEqual(0, v.HitTest(areas, new Vector2(45f, 0f)));    // inside reach of both edges, nearer to A
            Assert.AreEqual(-1, v.HitTest(areas, new Vector2(300f, 300f)));
            Assert.AreEqual(-1, v.HitTest(areas, new Vector2(200f, 0f)));
        }

        [Test]
        public void PlacePopup_StaysFullyInsideTheViewport_AtEveryEdge()
        {
            var popup = new Vector2(520f, 160f);
            var half = Size * 0.5f;
            var spots = new[]
            {
                new Vector2(0f, 0f), new Vector2(-half.x, 0f), new Vector2(half.x, 0f), // left / right edge (cut-off left button)
                new Vector2(0f, half.y), new Vector2(0f, -half.y),                        // top / bottom edge (cut-off rows)
                new Vector2(-half.x, half.y), new Vector2(half.x, -half.y),
            };
            foreach (var c in spots)
            {
                var p = MapViewport.PlacePopup(c, 16f, popup, Size);
                Assert.GreaterOrEqual(p.x, -half.x, $"{c} left");
                Assert.LessOrEqual(p.x + popup.x, half.x, $"{c} right");
                Assert.GreaterOrEqual(p.y, -half.y, $"{c} bottom");
                Assert.LessOrEqual(p.y + popup.y, half.y, $"{c} top");
            }
            // Room above → above; near the top → flips under the area.
            Assert.GreaterOrEqual(MapViewport.PlacePopup(Vector2.zero, 16f, popup, Size).y, 16f);
            Assert.Less(MapViewport.PlacePopup(new Vector2(0f, half.y - 20f), 16f, popup, Size).y, half.y - 20f);
        }
    }
}
