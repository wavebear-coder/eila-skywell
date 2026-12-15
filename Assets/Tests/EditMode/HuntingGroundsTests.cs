using System.Collections.Generic;
using NUnit.Framework;
using ProjectJ.Core.Growth;
using ProjectJ.Gameplay;
using UnityEngine;

namespace ProjectJ.Tests.EditMode
{
    /// <summary>
    /// GDD §6 사냥터: one spot per level (Lv.1–90) in nine regions over four zones (1~30 / 31~50 / 51~70 / 71~90) with
    /// three towns each, open-ground routing across the continent, species per third, monster level curve.
    /// </summary>
    public class HuntingGroundsTests
    {
        [Test]
        public void OneSpotPerLevel_NineRegions_FourZones()
        {
            var spots = HuntingGrounds.Spots;
            Assert.AreEqual(90, spots.Count);
            Assert.AreEqual(90, LevelCurve.MaxLevel);
            var levels = new HashSet<int>();
            foreach (var s in spots) Assert.IsTrue(levels.Add(s.Level));
            Assert.AreEqual(9, HuntingGrounds.Regions.Length);
            Assert.AreEqual((1, 9), (HuntingGrounds.Regions[0].MinLevel, HuntingGrounds.Regions[0].MaxLevel));
            Assert.AreEqual((20, 30), (HuntingGrounds.Regions[2].MinLevel, HuntingGrounds.Regions[2].MaxLevel));
            Assert.AreEqual((81, 90), (HuntingGrounds.Regions[8].MinLevel, HuntingGrounds.Regions[8].MaxLevel));
            int[,] zones = { { 1, 30 }, { 31, 50 }, { 51, 70 }, { 71, 90 } };
            for (int z = 0; z < 4; z++)
                Assert.AreEqual((zones[z, 0], zones[z, 1]), (HuntingGrounds.Zones[z].MinLevel, HuntingGrounds.Zones[z].MaxLevel));
            for (int r = 1; r < HuntingGrounds.Regions.Length; r++)
                Assert.AreEqual(HuntingGrounds.Regions[r - 1].MaxLevel + 1, HuntingGrounds.Regions[r].MinLevel, "regions are contiguous");
            foreach (var s in spots)
            {
                var r = HuntingGrounds.Regions[s.Region];
                var zone = HuntingGrounds.Zones[r.Zone];
                Assert.That(s.Level, Is.InRange(r.MinLevel, r.MaxLevel));
                Assert.That(s.Level, Is.InRange(zone.MinLevel, zone.MaxLevel), $"Lv.{s.Level} in its zone");
                Assert.AreEqual(s.Region, HuntingGrounds.RegionAt(s.Position), $"Lv.{s.Level} lies in its region");
                Assert.AreEqual(r.Zone, HuntingGrounds.ZoneAt(s.Position), $"Lv.{s.Level} lies in its zone strip");
            }
        }

        [Test]
        public void ThreeTownsPerZone_AwayFromSpots_InsideTheWorld_GateTowardsTheirSpot()
        {
            var towns = HuntingGrounds.Towns;
            Assert.AreEqual(12, towns.Count);
            Assert.AreEqual("해오름 마을", towns[0].Name);
            var names = new HashSet<string>();
            for (int z = 0; z < 4; z++)
            {
                int count = 0;
                foreach (var t in towns) if (t.Zone == z) count++;
                Assert.AreEqual(3, count, $"zone {z + 1}");
            }
            var world = HuntingGrounds.WorldRect;
            foreach (var t in towns)
            {
                Assert.IsTrue(names.Add(t.Name));
                Assert.IsTrue(world.Contains(new Vector2(t.Position.x, t.Position.z)), t.Name);
                Assert.IsTrue(HuntingGrounds.Layout.Zones[t.Zone].Contains(new Vector2(t.Position.x, t.Position.z), HuntingGrounds.TownRadius), $"{t.Name} inside its zone");
                foreach (var s in HuntingGrounds.Spots)
                    Assert.Greater(CombatantRegistry.FlatDistance(t.Position, s.Position), HuntingGrounds.TownRadius + HuntingGrounds.RadiusOf(s.Level) + 12f,
                        $"{t.Name} vs Lv.{s.Level}");
                var gate = HuntingGrounds.GateOf(t.Position, HuntingGrounds.TownRadius);
                Assert.AreEqual(HuntingGrounds.TownRadius + 1.5f, CombatantRegistry.FlatDistance(gate, t.Position), 0.01f);
            }
        }

        [Test]
        public void Spots_DoNotOverlap_StayInsideTheirZone_AndKeepTheirDistance()
        {
            var spots = HuntingGrounds.Spots;
            for (int i = 0; i < spots.Count; i++)
            {
                var p = spots[i].Position;
                float r = HuntingGrounds.RadiusOf(spots[i].Level);
                if (!HuntingGrounds.GridLayout) // the grid baseline fills the square's corners, which the sampled outline rounds off
                    Assert.IsTrue(HuntingGrounds.Layout.Zones[HuntingGrounds.ZoneOf(spots[i].Level)].Contains(new Vector2(p.x, p.z), r), $"Lv.{spots[i].Level}");
                for (int j = i + 1; j < spots.Count; j++)
                    Assert.GreaterOrEqual(Vector3.Distance(p, spots[j].Position), r + HuntingGrounds.RadiusOf(spots[j].Level) + 40f,
                        $"Lv.{spots[i].Level} vs Lv.{spots[j].Level}");
            }
            // The next level is a short walk away; the end of a zone is next to the start of the next one.
            for (int lv = 1; lv < 90; lv++)
                Assert.LessOrEqual(Vector3.Distance(HuntingGrounds.PositionOf(lv), HuntingGrounds.PositionOf(lv + 1)), 1100f, $"Lv.{lv} → {lv + 1}");
        }

        [Test]
        public void Zones_AreSquaresOf1500_SideBySide_ZoneOneKeepsItsEastAndNorthEdge()
        {
            for (int z = 0; z < 4; z++)
            {
                var b = HuntingGrounds.ZoneBounds(z);
                Assert.LessOrEqual(b.width, 1500f + 0.01f, $"zone {z + 1} width");
                Assert.LessOrEqual(b.height, 1500f + 0.01f, $"zone {z + 1} depth");
                Assert.Greater(b.width, 1300f, $"zone {z + 1} isn't a small blob");
                Assert.LessOrEqual(b.yMax, HuntingGrounds.ZoneNorth + 0.01f, "north edge kept");
                if (z > 0) Assert.Greater(b.xMin, HuntingGrounds.ZoneBounds(z - 1).xMax, "zones don't overlap");
            }
            Assert.LessOrEqual(HuntingGrounds.ZoneBounds(0).xMax, HuntingGrounds.Zone1East + 0.01f);
        }

        [Test]
        public void EverySpot_HasSixPacks_18mApart_InsideTheCircle()
        {
            var packs = HuntingGrounds.PackOffsets(1);
            Assert.AreEqual(6, packs.Length);
            Assert.AreEqual(Vector3.zero, packs[0], "the centre pack is where the player arrives");
            float nearest = float.MaxValue;
            for (int i = 0; i < packs.Length; i++)
                for (int j = i + 1; j < packs.Length; j++) nearest = Mathf.Min(nearest, Vector3.Distance(packs[i], packs[j]));
            Assert.AreEqual(18f, nearest, 0.01f);
            for (int lv = HuntingGrounds.MinLevel; lv <= HuntingGrounds.MaxLevel; lv++)
            {
                Assert.AreEqual(6, HuntingGrounds.PackOffsets(lv).Length, $"Lv.{lv}");
                foreach (var pack in HuntingGrounds.PackOffsets(lv))
                    Assert.LessOrEqual(pack.magnitude + HuntingGrounds.PackRadius, HuntingGrounds.RadiusOf(lv), $"Lv.{lv} packs stay inside the circle");
            }
        }

        [Test]
        public void Instances_LieOutsideTheField()
        {
            var world = HuntingGrounds.WorldRect;
            var raid = new GameObject("r").AddComponent<RaidController>();
            var trial = new GameObject("t").AddComponent<AwakeningTrialController>();
            var dungeon = new GameObject("d").AddComponent<PetDungeonController>();
            foreach (var p in new[] { raid.ArenaCenter, trial.ArenaCenter, dungeon.Origin })
                Assert.Greater(p.z - world.yMax, 100f, $"{p} is far north of the field");
            Object.DestroyImmediate(raid.gameObject);
            Object.DestroyImmediate(trial.gameObject);
            Object.DestroyImmediate(dungeon.gameObject);
        }

        private static float RouteLength(Vector3 from, Vector3 to, List<HuntingGrounds.RouteTown> towns)
        {
            var last = from;
            float length = 0f;
            foreach (var p in HuntingGrounds.Route(from, to, towns))
            {
                length += Vector3.Distance(last, p);
                last = p;
            }
            return length;
        }

        /// <summary>
        /// 마을 → 사냥터 walking distance per zone (nearest of the zone's three towns; at 4 m/s a walk takes length / 4 seconds),
        /// logged for the measurement report — for the generated layout and, as the baseline, the old grid layout.
        /// </summary>
        [Test]
        public void WalkFromNearestTown_PerZone_NaturalVsGrid()
        {
            bool before = HuntingGrounds.GridLayout;
            try
            {
                foreach (bool grid in new[] { true, false })
                {
                    HuntingGrounds.GridLayout = grid;
                    var towns = new List<HuntingGrounds.RouteTown>();
                    foreach (var t in HuntingGrounds.Towns) towns.Add(new HuntingGrounds.RouteTown(t.Position, HuntingGrounds.TownRadius));
                    var report = new List<string>();
                    for (int z = 0; z < 4; z++)
                    {
                        float min = float.MaxValue, max = 0f, sum = 0f;
                        int count = 0;
                        for (int lv = HuntingGrounds.Zones[z].MinLevel; lv <= HuntingGrounds.Zones[z].MaxLevel; lv++, count++)
                        {
                            float best = float.MaxValue;
                            for (int i = z * 3; i < z * 3 + 3; i++)
                            {
                                var from = towns[i].Center + HuntingGrounds.GateDirection(towns[i].Center) * 4f;
                                best = Mathf.Min(best, RouteLength(from, HuntingGrounds.ArrivalOf(lv), towns));
                            }
                            min = Mathf.Min(min, best);
                            max = Mathf.Max(max, best);
                            sum += best;
                        }
                        report.Add($"zone{z + 1} min {min:0}m/{min / 4f:0}s avg {sum / count:0}m/{sum / count / 4f:0}s max {max:0}m/{max / 4f:0}s");
                        if (!grid) Assert.Less(max, 1500f, $"zone {z + 1} (natural)"); // the grid baseline is only measured
                    }
                    Debug.Log($"[MapWalk {(grid ? "GRID" : "NATURAL")}] {string.Join(" | ", report)}");
                }
            }
            finally
            {
                HuntingGrounds.GridLayout = before;
            }
        }

        /// <summary>Map travel never walks through another level's spot or a town: town ↔ spots, spot → spot, across zones.</summary>
        [Test]
        public void TravelRoutes_AreOpenGround_AndNeverCrossOtherSpotsOrTowns()
        {
            var towns = new List<HuntingGrounds.RouteTown>();
            foreach (var t in HuntingGrounds.Towns) towns.Add(new HuntingGrounds.RouteTown(t.Position, HuntingGrounds.TownRadius));
            void Check(Vector3 from, Vector3 to, string what)
            {
                var points = new List<Vector3> { from };
                points.AddRange(HuntingGrounds.Route(from, to, towns));
                Assert.Less(Vector3.Distance(points[points.Count - 1], to), 0.01f, $"{what} ends at the target");
                for (int i = 1; i < points.Count; i++)
                    for (float t = 0f; t <= 1f; t += 0.02f)
                    {
                        var p = Vector3.Lerp(points[i - 1], points[i], t);
                        foreach (var s in HuntingGrounds.Spots)
                        {
                            bool endpoint = Vector3.Distance(s.Position, from) < HuntingGrounds.RadiusOf(s.Level)
                                            || Vector3.Distance(s.Position, to) < HuntingGrounds.RadiusOf(s.Level);
                            if (endpoint) continue;
                            Assert.GreaterOrEqual(Vector3.Distance(p, s.Position), HuntingGrounds.RadiusOf(s.Level), $"{what}: crosses Lv.{s.Level}");
                        }
                        foreach (var town in HuntingGrounds.Towns)
                        {
                            bool endpoint = Vector3.Distance(town.Position, from) < HuntingGrounds.TownRadius
                                            || Vector3.Distance(town.Position, to) < HuntingGrounds.TownRadius;
                            if (endpoint) continue;
                            Assert.GreaterOrEqual(Vector3.Distance(p, town.Position), HuntingGrounds.TownRadius, $"{what}: walks through {town.Name}");
                        }
                    }
            }
            var start = HuntingGrounds.Towns[0].Position + Vector3.right * 4f;
            foreach (var s in HuntingGrounds.Spots)
            {
                Check(start, HuntingGrounds.ArrivalOf(s.Level), $"해오름 마을 → Lv.{s.Level}");
                Check(HuntingGrounds.ArrivalOf(s.Level), start, $"Lv.{s.Level} → 해오름 마을");
            }
            foreach (var t in HuntingGrounds.Towns)
                Check(HuntingGrounds.ArrivalOf(45), t.Position + Vector3.right * 4f, $"Lv.45 → {t.Name}");
            Check(HuntingGrounds.ArrivalOf(5), HuntingGrounds.ArrivalOf(23), "Lv.5 → Lv.23");
            Check(HuntingGrounds.ArrivalOf(30), HuntingGrounds.ArrivalOf(31), "Lv.30 → Lv.31 (next zone)");
            Check(HuntingGrounds.ArrivalOf(90), HuntingGrounds.ArrivalOf(1), "Lv.90 → Lv.1");
            Check(HuntingGrounds.ArrivalOf(62), HuntingGrounds.ArrivalOf(77), "Lv.62 → Lv.77");
            for (int a = 0; a < 12; a += 3)
            {
                var townA = HuntingGrounds.Towns[a].Position + Vector3.right * 4f;
                foreach (var t in HuntingGrounds.Towns) Check(townA, t.Position + Vector3.right * 4f, $"{HuntingGrounds.Towns[a].Name} → {t.Name}");
                foreach (var s in HuntingGrounds.Spots)
                {
                    Check(townA, HuntingGrounds.ArrivalOf(s.Level), $"{HuntingGrounds.Towns[a].Name} → Lv.{s.Level}");
                    Check(HuntingGrounds.ArrivalOf(s.Level), townA, $"Lv.{s.Level} → {HuntingGrounds.Towns[a].Name}");
                }
            }
        }

        // ---- irregular spot shapes (GDD §6.2) -----------------------------------------------------------------

        [Test]
        public void SpotShapes_AreLumpy_DifferPerSpot_AndKeepTheCircleArea()
        {
            var signatures = new HashSet<string>();
            float areaSum = 0f, circleSum = 0f;
            for (int lv = 1; lv <= 90; lv++)
            {
                var shape = HuntingGrounds.ShapeOf(lv);
                float circle = Mathf.PI * shape.AreaRadius * shape.AreaRadius;
                Assert.AreEqual(circle, shape.Area, circle * 0.01f, $"Lv.{lv} area = circle of {shape.AreaRadius:0.0} m");
                Assert.That(shape.AreaRadius, Is.InRange(HuntingGrounds.SpotRadius * 0.9f - 0.01f, HuntingGrounds.SpotRadius * 1.12f + 0.01f), $"Lv.{lv} base radius as before");
                Assert.GreaterOrEqual(shape.MinRadius, 20f, $"Lv.{lv}: narrow enough to still hold the packs");
                Assert.GreaterOrEqual(shape.MaxRadius / shape.MinRadius, 1.15f, $"Lv.{lv} is not a circle");
                Assert.AreEqual(shape.MaxRadius, HuntingGrounds.RadiusOf(lv), 0.001f, "bounding radius");
                signatures.Add($"{shape.MinRadius:0.0}/{shape.MaxRadius:0.0}/{shape.RadiusAt(0f):0.0}/{shape.RadiusAt(2f):0.0}");
                areaSum += shape.Area;
                circleSum += circle;
            }
            Assert.AreEqual(90, signatures.Count, "every spot has its own shape");
            Assert.AreEqual(circleSum, areaSum, circleSum * 0.005f, "total hunting ground area unchanged");
            Debug.Log($"[SpotShape] mean area {areaSum / 90f:0} m² (circle {circleSum / 90f:0})");
        }

        [Test]
        public void SpotShapes_NeverOverlap_KeepTheirGap_StayInZones_AndAwayFromTowns()
        {
            var spots = HuntingGrounds.Spots;
            var outlines = new Vector2[spots.Count][];
            for (int i = 0; i < spots.Count; i++) outlines[i] = HuntingGrounds.OutlineOf(spots[i].Level);
            for (int i = 0; i < spots.Count; i++)
            {
                var a = HuntingGrounds.ShapeOf(spots[i].Level);
                var ca = new Vector2(spots[i].Position.x, spots[i].Position.z);
                foreach (var v in outlines[i])
                    Assert.IsTrue(HuntingGrounds.Layout.Zones[HuntingGrounds.ZoneOf(spots[i].Level)].Contains(v), $"Lv.{spots[i].Level} outline inside its zone");
                for (int j = i + 1; j < spots.Count; j++)
                {
                    var b = HuntingGrounds.ShapeOf(spots[j].Level);
                    var cb = new Vector2(spots[j].Position.x, spots[j].Position.z);
                    float gap = float.MaxValue;
                    foreach (var v in outlines[j]) gap = Mathf.Min(gap, a.SignedDistance(v - ca));
                    foreach (var v in outlines[i]) gap = Mathf.Min(gap, b.SignedDistance(v - cb));
                    Assert.GreaterOrEqual(gap, 40f, $"Lv.{spots[i].Level} vs Lv.{spots[j].Level} (outline gap)");
                }
                foreach (var t in HuntingGrounds.Towns)
                {
                    float edge = a.SignedDistance(new Vector2(t.Position.x, t.Position.z) - ca) - HuntingGrounds.TownRadius;
                    Assert.GreaterOrEqual(edge, 39.5f, $"{t.Name} vs Lv.{spots[i].Level}: town edge ≥ 40 m from the spot's edge");
                }
            }
        }

        [Test]
        public void SpotShapes_HoldPacksAndMonsters_AndAreaQueriesFollowTheOutline()
        {
            for (int lv = 1; lv <= 90; lv++)
            {
                var shape = HuntingGrounds.ShapeOf(lv);
                foreach (var pack in HuntingGrounds.PackOffsets(lv))
                    Assert.IsTrue(shape.Contains(new Vector2(pack.x, pack.z), 2f), $"Lv.{lv} pack centre inside");
                var rng = new System.Random(lv);
                for (int k = 0; k < 40; k++) // spawn points around any pack are pulled back inside
                {
                    var wild = new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 100f;
                    Assert.IsTrue(shape.Contains(shape.Clamp(wild, 2f), 1.99f), $"Lv.{lv} clamp {wild}");
                }
                var c = HuntingGrounds.PositionOf(lv);
                // Every direction: just inside the edge is the spot, just outside is not; 휴식 ring follows the edge.
                for (int a = 0; a < 360; a += 15)
                {
                    float angle = a * Mathf.Deg2Rad, edge = shape.RadiusAt(angle);
                    var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    Assert.IsTrue(HuntingGrounds.TryFindSpot(c + dir * (edge - 1f), out var inside) && inside.Level == lv, $"Lv.{lv} {a}° just inside");
                    Assert.IsFalse(HuntingGrounds.TryFindSpot(c + dir * (edge + 3f), out _), $"Lv.{lv} {a}° just outside");
                    var rest = HuntingGrounds.RestPointNear(c + dir * 2f);
                    Assert.AreEqual(edge + HuntingGrounds.RestMargin, CombatantRegistry.FlatDistance(rest, c), 1.5f, $"Lv.{lv} {a}° rest ring follows the outline");
                }
            }
            int pvp = ProjectJ.Core.Combat.PvpRules.MinHostileLevel;
            var pc = HuntingGrounds.PositionOf(pvp);
            var ps = HuntingGrounds.ShapeOf(pvp);
            for (int a = 0; a < 360; a += 30)
            {
                float angle = a * Mathf.Deg2Rad, edge = ps.RadiusAt(angle);
                var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Assert.IsTrue(HuntingGrounds.InPvpArea(pc + dir * (edge + HuntingGrounds.PvpSpotMargin - 0.5f)), $"PvP {a}° inside");
                Assert.IsFalse(HuntingGrounds.InPvpArea(pc + dir * (edge + HuntingGrounds.PvpSpotMargin + 1.5f)), $"PvP {a}° outside");
            }
        }

        [Test]
        public void InstantTravel_CostsOneGoldPerMetre()
        {
            Assert.AreEqual(1, TownServices.GoldPerMeter);
            Assert.AreEqual(1, TownServices.InstantTravelCost(0f), "never free");
            Assert.AreEqual(250, TownServices.InstantTravelCost(250f));
            Assert.AreEqual(251, TownServices.InstantTravelCost(250.2f), "rounded up");
        }

        [Test]
        public void Species_ThirdsOfEachRegion_MatchTheirBaseLevel()
        {
            int[] expected = { 0, 0, 0, 1, 1, 1, 2, 2, 2, 3, 3, 3, 3, 4, 4, 4, 5, 5, 5, 6, 6, 6, 6, 7, 7, 7, 7, 8, 8, 8 };
            for (int lv = 1; lv <= 30; lv++) Assert.AreEqual(expected[lv - 1], HuntingGrounds.SpeciesIndex(lv), $"Lv.{lv}");
            Assert.AreEqual(9, HuntingGrounds.SpeciesIndex(31));
            Assert.AreEqual(26, HuntingGrounds.SpeciesIndex(90));

            var species = DefaultContent.CreateFieldSpecies();
            Assert.AreEqual(27, species.Length);
            Assert.AreEqual(HuntingGrounds.SpeciesCount, species.Length);
            var names = new HashSet<string>();
            for (int i = 0; i < species.Length; i++)
            {
                Assert.IsTrue(names.Add(species[i].DisplayName));
                Assert.AreEqual(HuntingGrounds.SpeciesBaseLevel(i), species[i].Level, species[i].DisplayName);
                Assert.IsNotNull(species[i].LootTable, species[i].DisplayName);
            }
            Assert.Greater(species[26].LootTable.GoldMax, species[8].LootTable.GoldMax, "deeper regions drop more gold");
            foreach (var s in species) Object.DestroyImmediate(s);
        }

        /// <summary>The scene spawns the .asset files while the balance tools read <see cref="DefaultContent"/>.</summary>
        [Test]
        public void SpeciesAssets_MatchDefaultContentStats()
        {
            foreach (var d in DefaultContent.CreateFieldSpecies())
            {
                var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<CharacterData>($"Assets/_Project/Data/Monsters/{d.name}.asset");
                Assert.IsNotNull(asset, d.name);
                Assert.AreEqual(d.Stats.MaxHealth, asset.Stats.MaxHealth, 0.01f, $"{d.name} HP");
                Assert.AreEqual(d.Stats.Attack, asset.Stats.Attack, 0.01f, $"{d.name} 공격");
                Assert.AreEqual(d.Stats.Defense, asset.Stats.Defense, 0.01f, $"{d.name} 방어");
                Object.DestroyImmediate(d);
            }
        }

        [Test]
        public void MonsterCurve_GrowsWithLevel_AndAtLevelScalesSpecies()
        {
            for (int lv = 2; lv <= 90; lv++)
            {
                Assert.Greater(MonsterCurve.Health(lv), MonsterCurve.Health(lv - 1));
                Assert.Greater(MonsterCurve.Attack(lv), MonsterCurve.Attack(lv - 1));
                Assert.Greater(MonsterCurve.Defense(lv), MonsterCurve.Defense(lv - 1));
                if (lv < 90) Assert.Greater(MonsterCurve.Exp(lv), MonsterCurve.Exp(lv - 1));
            }
            Assert.AreEqual(100f, MonsterCurve.Health(1));

            var moss = DefaultContent.CreateMossBlob();
            var lv3 = HuntingGrounds.AtLevel(moss, 3);
            Assert.AreEqual(3, lv3.Level);
            Assert.AreEqual(moss.Stats.MaxHealth * MonsterCurve.Health(3) / MonsterCurve.Health(1), lv3.Stats.MaxHealth, 0.01f);
            Assert.AreEqual(MonsterCurve.Exp(3), lv3.ExpReward);
            Assert.AreSame(moss.LootTable, lv3.LootTable, "drops still use the region loot table");
            Assert.AreEqual(1, moss.Level, "the source asset is untouched");
            Object.DestroyImmediate(lv3);
            Object.DestroyImmediate(moss);
        }

        /// <summary>
        /// Soft tuning bounds with 고급 field gear: a same-level monster dies in 1–8 s of basic attacks, the hunter survives
        /// 40+ hits, and hunting a level takes the kills <see cref="GrowthPace"/> plans for it (±10%).
        /// </summary>
        [Test]
        public void Balance_EverySpot_KillTime_Survival_AndPace()
        {
            for (int lv = HuntingGrounds.MinLevel; lv <= HuntingGrounds.MaxLevel; lv++)
            {
                float ttk = GearBalance.SecondsToKill(ClassId.BladeDancer, lv);
                Assert.That(ttk, Is.InRange(1f, 8f), $"Lv.{lv} 칼날무희 처치 시간");
                Assert.GreaterOrEqual(GearBalance.HitsToDie(ClassId.BladeDancer, lv), 40f, $"Lv.{lv} 칼날무희 생존");
                Assert.That(GearBalance.SecondsToKill(ClassId.Bulwark, lv), Is.LessThan(20f), $"Lv.{lv} 방벽수 처치 시간");
                var m = GearBalance.SpotMonster(lv);
                if (lv >= LevelCurve.MaxLevel) continue; // no next level at 90
                double hunted = LevelCurve.ExpToNext(lv) * GrowthPace.HuntShare / (m.ExpReward * (1.0 + GrowthPace.ExpBonusAt(lv)));
                Assert.That(hunted / GrowthPace.KillsPerLevel(lv), Is.InRange(0.9, 1.1), $"Lv.{lv} 처치 수");
            }
        }

        /// <summary>
        /// 평타만 · 물약 없이 사냥 가능 with the region's 매직 gear (stats fixed at the region's first level, so the end of each
        /// region is the hardest): two monsters at once cost under 40% HP for the weapon classes and under 55% for the casters
        /// (별자리술사 · 샘지기, weak basic attacks by design — worst at the end of 이끼 들판 / 가시 덤불 / 수정 협곡); four at
        /// once isn't certain death for the weapon classes.
        /// </summary>
        [Test]
        public void BasicAttackHunting_TwoMonsterPacks_AreSurvivable_ForEveryClass()
        {
            var problems = new List<string>();
            foreach (ClassId cls in System.Enum.GetValues(typeof(ClassId)))
            {
                bool caster = cls == ClassId.Astromancer || cls == ClassId.Wellkeeper;
                float limit = caster ? 0.55f : 0.4f;
                for (int lv = HuntingGrounds.MinLevel; lv <= HuntingGrounds.MaxLevel; lv++)
                {
                    var (_, two) = GearBalance.PackFight(cls, lv, lv, 2, ProjectJ.Core.Items.ItemGrade.Magic, 2);
                    if (two >= limit) problems.Add($"{cls} Lv.{lv}: 2 monsters {two:P1} (≥ {limit:P0})");
                    if (caster) continue;
                    var (_, four) = GearBalance.PackFight(cls, lv, lv, 4, ProjectJ.Core.Items.ItemGrade.Magic, 2);
                    if (four >= 1f) problems.Add($"{cls} Lv.{lv}: 4 monsters is a certain death");
                }
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        /// <summary>휴식 자리 is out of reach of every spot: past spawn radius + 4 m aggro and the 12 m leash — and not in a town.</summary>
        [Test]
        public void RestPoints_AreFarFromEverySpot_AndOutsideTowns()
        {
            foreach (var spot in HuntingGrounds.Spots)
            {
                var rest = HuntingGrounds.RestPointNear(spot.Position + new Vector3(1f, 0f, 1f));
                foreach (var other in HuntingGrounds.Spots)
                    Assert.Greater(HuntingGrounds.EdgeOvershoot(rest, other.Level), 2.9f,
                        $"rest near Lv.{spot.Level} vs Lv.{other.Level}");
                foreach (var town in HuntingGrounds.Towns)
                    Assert.Greater(CombatantRegistry.FlatDistance(rest, town.Position), HuntingGrounds.TownRadius, $"rest near Lv.{spot.Level} is inside {town.Name}");
            }
        }

        [Test]
        public void RoutesFromNextToATown_GoAroundIt()
        {
            var town = HuntingGrounds.Towns[0].Position;
            var from = town + new Vector3(-40f, 0f, 2f);
            var points = new List<Vector3> { from };
            points.AddRange(HuntingGrounds.Route(from, HuntingGrounds.PositionOf(31)));
            for (int i = 1; i < points.Count; i++)
                for (float t = 0f; t <= 1f; t += 0.01f)
                    Assert.Greater(CombatantRegistry.FlatDistance(Vector3.Lerp(points[i - 1], points[i], t), town),
                        HuntingGrounds.TownRadius, "around the town");
        }

        [Test]
        public void Route_FromSpotMarginBand_HasFewWaypoints()
        {
            // Standing just outside a spot's circle (inside the route margin band) must not zigzag around it.
            for (int level = 1; level <= 90; level += 7)
            {
                float r = HuntingGrounds.RadiusOf(level);
                var from = HuntingGrounds.PositionOf(level) + new Vector3(0f, 0f, r + 3f);
                var to = HuntingGrounds.PositionOf(level < 90 ? level + 1 : level - 1);
                var route = HuntingGrounds.Route(from, to);
                Assert.LessOrEqual(route.Count, 8, $"Lv.{level} waypoints");
            }
        }
    }
}
