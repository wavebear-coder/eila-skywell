using System.Collections.Generic;
using NUnit.Framework;
using ProjectJ.Core.Growth;
using ProjectJ.Gameplay;
using UnityEngine;

namespace ProjectJ.Tests.EditMode
{
    /// <summary>
    /// GDD §6 사냥터: one spot per level (Lv.1–90) in nine regions over four zones (1~30 / 31~50 / 51~70 / 71~90) with
    /// three towns each, lane routing across the continent, species per third, monster level curve.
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
                Assert.AreEqual(s.Region, HuntingGrounds.RegionAt(s.Position), $"Lv.{s.Level} lies in its region band");
                Assert.AreEqual(r.Zone, HuntingGrounds.ZoneAt(s.Position), $"Lv.{s.Level} lies in its zone strip");
            }
        }

        [Test]
        public void ThreeTownsPerZone_AwayFromSpots_InsideTheWorld()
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
                foreach (var s in HuntingGrounds.Spots)
                    Assert.Greater(CombatantRegistry.FlatDistance(t.Position, s.Position), HuntingGrounds.TownRadius + HuntingGrounds.RadiusOf(s.Level) + 12f,
                        $"{t.Name} vs Lv.{s.Level}");
                var gate = HuntingGrounds.GateOf(t.Position, HuntingGrounds.TownRadius);
                Assert.Greater(gate.x, t.Position.x, $"{t.Name}: the gate faces the zone lane (east)");
            }
        }

        [Test]
        public void Spots_DoNotOverlap_StayInsideTheWorld_AndAreWiderApart()
        {
            var spots = HuntingGrounds.Spots;
            float r = HuntingGrounds.SpotRadius;
            var world = HuntingGrounds.WorldRect;
            Assert.GreaterOrEqual(HuntingGrounds.SpotSpacing, 30f, "a wider map than the old 18 m spacing");
            for (int i = 0; i < spots.Count; i++)
            {
                var p = spots[i].Position;
                Assert.IsTrue(world.Contains(new Vector2(p.x - r, p.z - r)) && world.Contains(new Vector2(p.x + r, p.z + r)), $"Lv.{spots[i].Level}");
                for (int j = i + 1; j < spots.Count; j++)
                    Assert.GreaterOrEqual(Vector3.Distance(p, spots[j].Position), r * 2f + 10f, $"Lv.{spots[i].Level} vs Lv.{spots[j].Level}");
            }
            // Next level is close inside a region (snake layout); zone ends meet across the highway.
            for (int lv = 1; lv < 90; lv++)
            {
                if (HuntingGrounds.RegionOf(lv) != HuntingGrounds.RegionOf(lv + 1)) continue;
                float next = HuntingGrounds.ZoneOf(lv) == 0 ? HuntingGrounds.Zone1RowSpacing : 31f;
                Assert.LessOrEqual(Vector3.Distance(HuntingGrounds.PositionOf(lv), HuntingGrounds.PositionOf(lv + 1)), next, $"Lv.{lv} → {lv + 1}");
            }
            Assert.Less(Vector3.Distance(HuntingGrounds.PositionOf(30), HuntingGrounds.PositionOf(31)), 260f, "zone 1 ends next to zone 2's start");
        }

        [Test]
        public void Zone1_Is1500Square_SixByFive_GrownWestAndSouth()
        {
            var land = HuntingGrounds.Zone1Rect;
            Assert.AreEqual(1500f, land.width, 0.01f);
            Assert.AreEqual(1500f, land.height, 0.01f);
            Assert.AreEqual(HuntingGrounds.NorthHighwayZ + 20f, land.yMax, 0.01f, "north edge kept");
            var xs = new SortedSet<float>();
            var zs = new SortedSet<float>();
            var cells = new HashSet<(float, float)>();
            for (int lv = 1; lv <= 30; lv++)
            {
                var p = HuntingGrounds.PositionOf(lv);
                xs.Add(p.x);
                zs.Add(p.z);
                Assert.IsTrue(cells.Add((p.x, p.z)), $"Lv.{lv} has its own cell");
                Assert.AreEqual(HuntingGrounds.RegionOf(lv), HuntingGrounds.RegionAt(p + new Vector3(100f, 0f, -120f)), $"Lv.{lv} cell");
            }
            Assert.AreEqual(6, xs.Count);
            Assert.AreEqual(5, zs.Count);
            Assert.AreEqual(250f * 5f, xs.Max - xs.Min, 0.01f);
            Assert.AreEqual(300f * 4f, zs.Max - zs.Min, 0.01f);
            // Zones 2~4 did not move.
            Assert.AreEqual(new Vector3(120f, 0f, -255f), HuntingGrounds.PositionOf(31));
            Assert.AreEqual(new Vector3(135f, 0f, -300f), HuntingGrounds.Towns[3].Position);
        }

        [Test]
        public void Zone1Spots_HaveSixPacks_18mApart_InsideTheCircle()
        {
            var packs = HuntingGrounds.PackOffsets(1);
            Assert.AreEqual(6, packs.Length);
            Assert.AreEqual(Vector3.zero, packs[0], "the centre pack is where the player arrives");
            float nearest = float.MaxValue;
            for (int i = 0; i < packs.Length; i++)
            {
                Assert.LessOrEqual(packs[i].magnitude + HuntingGrounds.SpotRadius - 1f, HuntingGrounds.Zone1SpotRadius);
                for (int j = i + 1; j < packs.Length; j++) nearest = Mathf.Min(nearest, Vector3.Distance(packs[i], packs[j]));
            }
            Assert.AreEqual(18f, nearest, 0.01f);
            Assert.AreEqual(1, HuntingGrounds.PackOffsets(31).Length);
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

        /// <summary>마을 → 사냥터 walking time of zone 1 from the nearest town (logged for the measurement report).</summary>
        [Test]
        public void Zone1_WalkFromNearestTown()
        {
            var towns = new List<HuntingGrounds.RouteTown>();
            foreach (var t in HuntingGrounds.Towns) towns.Add(new HuntingGrounds.RouteTown(t.Position, HuntingGrounds.TownRadius));
            float min = float.MaxValue, max = 0f, sum = 0f;
            for (int lv = 1; lv <= 30; lv++)
            {
                float best = float.MaxValue;
                for (int i = 0; i < 3; i++)
                {
                    var from = towns[i].Center + HuntingGrounds.GateDirection(towns[i].Center) * 4f;
                    var last = from;
                    float length = 0f;
                    foreach (var p in HuntingGrounds.Route(from, PrototypeBootstrap.SpotArrivalPoint(lv), towns))
                    {
                        length += Vector3.Distance(last, p);
                        last = p;
                    }
                    best = Mathf.Min(best, length);
                }
                min = Mathf.Min(min, best);
                max = Mathf.Max(max, best);
                sum += best;
            }
            Debug.Log($"[MapWalk] min {min:0} m · avg {sum / 30f:0} m · max {max:0} m");
            Assert.Less(max, 1300f);
        }

        /// <summary>Map travel never walks through another level's spot or a town: town ↔ spots, spot → spot, across zones.</summary>
        [Test]
        public void TravelRoutes_UseLanes_AndNeverCrossOtherSpots()
        {
            var towns = new List<HuntingGrounds.RouteTown>();
            foreach (var t in HuntingGrounds.Towns) towns.Add(new HuntingGrounds.RouteTown(t.Position, HuntingGrounds.TownRadius));
            void Check(Vector3 from, Vector3 to, string what)
            {
                var points = new List<Vector3> { from };
                points.AddRange(HuntingGrounds.Route(from, to, towns));
                Assert.Less(Vector3.Distance(points[points.Count - 1], to), 0.01f, $"{what} ends at the target");
                for (int i = 1; i < points.Count; i++)
                    for (float t = 0f; t <= 1f; t += 0.01f)
                    {
                        var p = Vector3.Lerp(points[i - 1], points[i], t);
                        foreach (var s in HuntingGrounds.Spots)
                        {
                            bool endpoint = Vector3.Distance(s.Position, from) < 0.1f || Vector3.Distance(s.Position, to) < 0.1f;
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
                Check(start, s.Position, $"해오름 마을 → Lv.{s.Level}");
                Check(s.Position, start, $"Lv.{s.Level} → 해오름 마을");
            }
            foreach (var t in HuntingGrounds.Towns)
                Check(HuntingGrounds.PositionOf(45), t.Position + Vector3.right * 4f, $"Lv.45 → {t.Name}");
            Check(HuntingGrounds.PositionOf(5), HuntingGrounds.PositionOf(23), "Lv.5 → Lv.23");
            Check(HuntingGrounds.PositionOf(30), HuntingGrounds.PositionOf(31), "Lv.30 → Lv.31 (next zone)");
            Check(HuntingGrounds.PositionOf(90), HuntingGrounds.PositionOf(1), "Lv.90 → Lv.1");
            Check(HuntingGrounds.PositionOf(62), HuntingGrounds.PositionOf(77), "Lv.62 → Lv.77");
            for (int a = 0; a < 3; a++)
            {
                var townA = HuntingGrounds.Towns[a].Position + Vector3.right * 4f;
                foreach (var t in HuntingGrounds.Towns) Check(townA, t.Position + Vector3.right * 4f, $"{HuntingGrounds.Towns[a].Name} → {t.Name}");
                foreach (var s in HuntingGrounds.Spots)
                {
                    Check(townA, s.Position, $"{HuntingGrounds.Towns[a].Name} → Lv.{s.Level}");
                    Check(s.Position, townA, $"Lv.{s.Level} → {HuntingGrounds.Towns[a].Name}");
                }
            }
            Assert.IsTrue(HuntingGrounds.OnLane(new Vector3(HuntingGrounds.LaneXOf(2), 0f, -20f), 1f));
            Assert.IsTrue(HuntingGrounds.OnLane(new Vector3(250f, 0f, HuntingGrounds.SouthHighwayZ), 1f));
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

        /// <summary>휴식 자리 is out of reach of every spot: past spawn radius + 4 m aggro and the 12 m leash.</summary>
        [Test]
        public void RestPoints_AreFarFromEverySpot()
        {
            foreach (var spot in HuntingGrounds.Spots)
            {
                var rest = HuntingGrounds.RestPointNear(spot.Position + new Vector3(1f, 0f, 1f));
                foreach (var other in HuntingGrounds.Spots)
                    Assert.Greater(CombatantRegistry.FlatDistance(rest, other.Position), HuntingGrounds.RadiusOf(other.Level) + 2.9f,
                        $"rest near Lv.{spot.Level} vs Lv.{other.Level}");
            }
        }

        [Test]
        public void Zone1Routes_FromOpenGround_UseTheNorthLane_AndGoAroundTowns()
        {
            var spot = HuntingGrounds.PositionOf(1);
            var route = HuntingGrounds.Route(spot + new Vector3(-60f, 0f, -20f), HuntingGrounds.PositionOf(29));
            Assert.AreEqual(spot.z + 60f, route[0].z, 0.01f, "south half of a row leaves by the north lane");

            var town = HuntingGrounds.Towns[0].Position;
            var from = town + new Vector3(-40f, 0f, 2f);
            var points = new List<Vector3> { from };
            points.AddRange(HuntingGrounds.Route(from, HuntingGrounds.PositionOf(31)));
            for (int i = 1; i < points.Count; i++)
                for (float t = 0f; t <= 1f; t += 0.01f)
                    Assert.Greater(CombatantRegistry.FlatDistance(Vector3.Lerp(points[i - 1], points[i], t), town),
                        HuntingGrounds.TownRadius, "around the town");
        }
    }
}
