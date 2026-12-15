using System.Collections.Generic;
using NUnit.Framework;
using ProjectJ.Gameplay;
using UnityEngine;

namespace ProjectJ.Tests.EditMode
{
    /// <summary>Generated world layout: random but fixed-seed spots, irregular outlines, level flow, towns clear of everything.</summary>
    public class HuntingLayoutTests
    {
        private static readonly HuntingLayout.ZoneSpec[] Specs =
        {
            new HuntingLayout.ZoneSpec(new Vector2(-660f, -655f), 1, 30, 215f, new[] { 1, 10, 20 }),
            new HuntingLayout.ZoneSpec(new Vector2(940f, -655f), 31, 50, 255f, new[] { 31, 41, 50 }),
            new HuntingLayout.ZoneSpec(new Vector2(2540f, -655f), 51, 70, 255f, new[] { 51, 61, 70 }),
            new HuntingLayout.ZoneSpec(new Vector2(4140f, -655f), 71, 90, 255f, new[] { 71, 81, 90 }),
        };

        private static HuntingLayout Make(bool grid = false, int seed = HuntingLayout.Seed) => HuntingLayout.Generate(Specs, 30f, grid, seed);

        private static LayoutSpot Spot(HuntingLayout l, int level) => l.Spots[level - 1];

        [Test]
        public void OneSpotPerLevel_InOrder_InsideTheirZoneOutline()
        {
            var l = Make();
            Assert.AreEqual(90, l.Spots.Length);
            for (int i = 0; i < l.Spots.Length; i++)
            {
                Assert.AreEqual(i + 1, l.Spots[i].Level);
                var zone = l.Zones[i < 30 ? 0 : (i - 30) / 20 + 1];
                Assert.IsTrue(zone.Contains(l.Spots[i].Position, l.Spots[i].Radius), $"Lv.{i + 1} sticks out of its zone");
            }
        }

        [Test]
        public void Spots_NeverOverlap_AndKeepTheirDistance_AndNoneIsLonely()
        {
            var l = Make();
            float min1 = float.MaxValue, minOthers = float.MaxValue, maxNearest = 0f;
            for (int i = 0; i < l.Spots.Length; i++)
            {
                float nearest = float.MaxValue;
                for (int j = 0; j < l.Spots.Length; j++)
                {
                    if (i == j) continue;
                    float d = (l.Spots[i].Position - l.Spots[j].Position).magnitude;
                    Assert.Greater(d, l.Spots[i].Radius + l.Spots[j].Radius + 40f, $"Lv.{i + 1} / Lv.{j + 1} too close");
                    nearest = Mathf.Min(nearest, d);
                }
                if (i < 30) min1 = Mathf.Min(min1, nearest); else minOthers = Mathf.Min(minOthers, nearest);
                maxNearest = Mathf.Max(maxNearest, nearest);
            }
            Debug.Log($"[Layout] nearest-neighbour: zone1 min {min1:F0} m, zones 2~4 min {minOthers:F0} m, largest {maxNearest:F0} m");
            Assert.GreaterOrEqual(min1, 195f);
            Assert.GreaterOrEqual(minOthers, 245f);
            Assert.LessOrEqual(maxNearest, 400f, "a spot far from all others = a gap in the spread");
        }

        [Test]
        public void SameSeed_SameLayout_OtherSeed_OtherLayout()
        {
            var a = Make();
            var b = Make();
            var c = Make(false, 7);
            bool differs = false;
            for (int i = 0; i < a.Spots.Length; i++)
            {
                Assert.AreEqual(a.Spots[i].Position, b.Spots[i].Position);
                Assert.AreEqual(a.Spots[i].Shape.MinRadius, b.Spots[i].Shape.MinRadius);
                Assert.AreEqual(a.Spots[i].Shape.MaxRadius, b.Spots[i].Shape.MaxRadius);
                Assert.AreEqual(a.Spots[i].Shape.RadiusAt(1.234f), b.Spots[i].Shape.RadiusAt(1.234f));
                if (a.Spots[i].Position != c.Spots[i].Position) differs = true;
            }
            Assert.IsTrue(differs);
        }

        [Test]
        public void SpotOutlines_KeepGapAndStayInZones_ForOtherSeeds()
        {
            foreach (int seed in new[] { 7, 123, 2024 })
            {
                var l = Make(false, seed);
                for (int i = 0; i < l.Spots.Length; i++)
                {
                    var a = l.Spots[i];
                    var zone = l.Zones[i < 30 ? 0 : (i - 30) / 20 + 1];
                    for (int j = i + 1; j < l.Spots.Length; j++)
                    {
                        var b = l.Spots[j];
                        if ((a.Position - b.Position).magnitude > a.Radius + b.Radius + 60f) continue;
                        float gap = float.MaxValue;
                        for (int k = 0; k < 48; k++)
                        {
                            float ang = k * Mathf.PI * 2f / 48f;
                            var dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                            gap = Mathf.Min(gap, a.Shape.SignedDistance(b.Position + dir * b.Shape.RadiusAt(ang) - a.Position));
                            gap = Mathf.Min(gap, b.Shape.SignedDistance(a.Position + dir * a.Shape.RadiusAt(ang) - b.Position));
                        }
                        Assert.Greater(gap, 0f, $"seed {seed}: Lv.{a.Level} and Lv.{b.Level} outlines overlap");
                    }
                    for (int k = 0; k < 48; k++)
                    {
                        float ang = k * Mathf.PI * 2f / 48f;
                        var p = a.Position + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * a.Shape.RadiusAt(ang);
                        Assert.IsTrue(zone.Contains(p), $"seed {seed}: Lv.{a.Level} outline outside its zone");
                    }
                }
            }
        }

        [Test]
        public void Zones_AreIrregular_Within1500Squares_WithSlightlyDifferentSizes()
        {
            var l = Make();
            var areas = new List<float>();
            for (int z = 0; z < 4; z++)
            {
                var zone = l.Zones[z];
                float min = float.MaxValue, max = 0f;
                for (int i = 0; i < ZoneShape.OutlinePoints; i++)
                {
                    float r = (zone.Outline[i] - zone.Center).magnitude;
                    min = Mathf.Min(min, r);
                    max = Mathf.Max(max, r);
                    Assert.LessOrEqual(Mathf.Abs(zone.Outline[i].x - zone.Center.x), 750f + 0.1f);
                    Assert.LessOrEqual(Mathf.Abs(zone.Outline[i].y - zone.Center.y), 750f + 0.1f);
                }
                Assert.Greater(max / min, 1.1f, $"zone {z + 1} outline is too regular");
                float area = 0f;
                for (int i = 0; i < ZoneShape.OutlinePoints; i++)
                {
                    var p = zone.Outline[i] - zone.Center;
                    var q = zone.Outline[(i + 1) % ZoneShape.OutlinePoints] - zone.Center;
                    area += (p.x * q.y - q.x * p.y) * 0.5f;
                }
                areas.Add(area);
            }
            float lo = Mathf.Min(areas.ToArray()), hi = Mathf.Max(areas.ToArray());
            Debug.Log($"[Layout] zone areas {string.Join(", ", areas.ConvertAll(a => a.ToString("F0")))}");
            Assert.Greater(hi / lo, 1.005f, "sizes should differ a little");
            Assert.Less(hi / lo, 1.15f, "…but only a little");
        }

        [Test]
        public void Levels_FormAWalk_NeighbouringLevelsAreNear_AndRegionsAreClusters()
        {
            var l = Make();
            float worstStep = 0f, sum = 0f;
            for (int lv = 1; lv < 90; lv++)
            {
                if (lv == 30 || lv == 50 || lv == 70) continue; // between zones
                float d = (Spot(l, lv).Position - Spot(l, lv + 1).Position).magnitude;
                worstStep = Mathf.Max(worstStep, d);
                sum += d;
            }
            Debug.Log($"[Layout] level-to-next-level: mean {sum / 86f:F0} m, worst {worstStep:F0} m");
            Assert.LessOrEqual(worstStep, 600f);
            Assert.LessOrEqual(sum / 86f, 330f);
            // Levels climb from the zone's west to its east: the first third lies west of the last third.
            for (int z = 0; z < 4; z++)
            {
                int first = z == 0 ? 1 : 11 + z * 20, last = z == 0 ? 30 : 10 + (z + 1) * 20;
                float west = 0f, east = 0f;
                for (int k = 0; k < 6; k++)
                {
                    west += Spot(l, first + k).Position.x;
                    east += Spot(l, last - k).Position.x;
                }
                Assert.Less(west, east, $"zone {z + 1}: low levels are not west of the high ones");
            }
        }

        [Test]
        public void Towns_ClearOfSpotsAndEachOther_InsideTheirZone_NearTheirSpot()
        {
            var l = Make();
            Assert.AreEqual(12, l.Towns.Length);
            for (int i = 0; i < l.Towns.Length; i++)
            {
                var t = l.Towns[i];
                Assert.IsTrue(l.Zones[t.Zone].Contains(t.Position, 12f), $"town {i} outside zone");
                foreach (var s in l.Spots)
                    Assert.Greater((s.Position - t.Position).magnitude, s.Radius + 12f + 30f, $"town {i} touches Lv.{s.Level}");
                for (int j = i + 1; j < l.Towns.Length; j++)
                    Assert.Greater((l.Towns[j].Position - t.Position).magnitude, 150f, $"towns {i}/{j} too close");
                float toSpot = (Spot(l, t.TargetLevel).Position - t.Position).magnitude;
                Assert.LessOrEqual(toSpot, 330f, $"town {i} is far from its spot");
                Assert.AreEqual(1f, t.Gate.magnitude, 0.01f);
            }
        }

        [Test]
        public void GridMode_IsTheOldSquareLayout()
        {
            var l = Make(true);
            Assert.AreEqual(30f, Spot(l, 1).Radius);
            for (int i = 1; i < 90; i++)
                for (int j = i + 1; j <= 90; j++)
                    Assert.Greater((Spot(l, i).Position - Spot(l, j).Position).magnitude, 60f);
            var columns = new HashSet<float>();
            for (int lv = 1; lv <= 30; lv++) columns.Add(Mathf.Round(Spot(l, lv).Position.x));
            Assert.AreEqual(6, columns.Count, "zone 1 = six columns of a grid");
        }
    }
}
