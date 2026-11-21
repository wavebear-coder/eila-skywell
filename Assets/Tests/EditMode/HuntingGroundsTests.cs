using System.Collections.Generic;
using NUnit.Framework;
using ProjectJ.Core.Growth;
using ProjectJ.Gameplay;
using UnityEngine;

namespace ProjectJ.Tests.EditMode
{
    /// <summary>GDD §6 사냥터: one spot per level (Lv.1–29) in three regions, species per third, monster level curve.</summary>
    public class HuntingGroundsTests
    {
        [Test]
        public void OneSpotPerLevel_InThreeRegions_1to9_10to19_20to29()
        {
            var spots = HuntingGrounds.Spots;
            Assert.AreEqual(29, spots.Count);
            var levels = new HashSet<int>();
            foreach (var s in spots) Assert.IsTrue(levels.Add(s.Level));
            Assert.AreEqual(3, HuntingGrounds.Regions.Length);
            Assert.AreEqual((1, 9), (HuntingGrounds.Regions[0].MinLevel, HuntingGrounds.Regions[0].MaxLevel));
            Assert.AreEqual((10, 19), (HuntingGrounds.Regions[1].MinLevel, HuntingGrounds.Regions[1].MaxLevel));
            Assert.AreEqual((20, 29), (HuntingGrounds.Regions[2].MinLevel, HuntingGrounds.Regions[2].MaxLevel));
            foreach (var s in spots)
            {
                var r = HuntingGrounds.Regions[s.Region];
                Assert.That(s.Level, Is.InRange(r.MinLevel, r.MaxLevel));
                Assert.AreEqual(s.Region, HuntingGrounds.RegionAt(s.Position), $"Lv.{s.Level} lies in its region band");
            }
        }

        [Test]
        public void Spots_DoNotOverlap_StayInsideTheWorld_AndSouthOfTown()
        {
            var spots = HuntingGrounds.Spots;
            float r = HuntingGrounds.SpotRadius;
            for (int i = 0; i < spots.Count; i++)
            {
                var p = spots[i].Position;
                Assert.LessOrEqual(Mathf.Abs(p.x) + r, 50f, $"Lv.{spots[i].Level} x");
                Assert.Greater(p.z - r, -110f, $"Lv.{spots[i].Level} z");
                Assert.Less(p.z + r, 52f - 12f, "south of the town fence");
                for (int j = i + 1; j < spots.Count; j++)
                    Assert.GreaterOrEqual(Vector3.Distance(p, spots[j].Position), r * 2f + 2f, $"Lv.{spots[i].Level} vs Lv.{spots[j].Level}");
            }
            // Next level is always close (snake layout): a neighbour in the row, or the next row / region (≤ 31 m).
            for (int lv = 1; lv < 29; lv++)
                Assert.LessOrEqual(Vector3.Distance(HuntingGrounds.PositionOf(lv), HuntingGrounds.PositionOf(lv + 1)), 31f, $"Lv.{lv} → {lv + 1}");
        }

        /// <summary>Map travel never walks through another level's spot: town ↔ every spot, and spot → spot.</summary>
        [Test]
        public void TravelRoutes_UseLanes_AndNeverCrossOtherSpots()
        {
            var gate = new Vector3(0f, 0f, 52f - 12f - 1.5f);
            var town = new Vector3(0f, 0f, 48f);
            void Check(Vector3 from, Vector3 to, string what)
            {
                var points = new List<Vector3> { from };
                points.AddRange(HuntingGrounds.Route(from, to, gate));
                Assert.Less(Vector3.Distance(points[points.Count - 1], to), 0.01f, $"{what} ends at the target");
                for (int i = 1; i < points.Count; i++)
                    for (float t = 0f; t <= 1f; t += 0.02f)
                    {
                        var p = Vector3.Lerp(points[i - 1], points[i], t);
                        foreach (var s in HuntingGrounds.Spots)
                        {
                            bool endpoint = Vector3.Distance(s.Position, from) < 0.1f || Vector3.Distance(s.Position, to) < 0.1f;
                            if (endpoint) continue;
                            Assert.GreaterOrEqual(Vector3.Distance(p, s.Position), HuntingGrounds.SpotRadius, $"{what}: crosses Lv.{s.Level}");
                        }
                    }
            }
            foreach (var s in HuntingGrounds.Spots)
            {
                Check(town, s.Position, $"town → Lv.{s.Level}");
                Check(s.Position, town, $"Lv.{s.Level} → town");
            }
            Check(HuntingGrounds.PositionOf(5), HuntingGrounds.PositionOf(23), "Lv.5 → Lv.23");
            Check(HuntingGrounds.PositionOf(29), HuntingGrounds.PositionOf(1), "Lv.29 → Lv.1");
            Assert.IsTrue(HuntingGrounds.OnLane(new Vector3(HuntingGrounds.LaneX, 0f, -20f), 1f));
        }

        [Test]
        public void Species_ThirdsOfEachRegion_MatchTheirBaseLevel()
        {
            int[] expected = { 0, 0, 0, 1, 1, 1, 2, 2, 2, 3, 3, 3, 3, 4, 4, 4, 5, 5, 5, 6, 6, 6, 6, 7, 7, 7, 8, 8, 8 };
            for (int lv = 1; lv <= 29; lv++) Assert.AreEqual(expected[lv - 1], HuntingGrounds.SpeciesIndex(lv), $"Lv.{lv}");

            var species = DefaultContent.CreateFieldSpecies();
            Assert.AreEqual(HuntingGrounds.SpeciesCount, species.Length);
            var names = new HashSet<string>();
            for (int i = 0; i < species.Length; i++)
            {
                Assert.IsTrue(names.Add(species[i].DisplayName));
                int firstLevel = System.Array.IndexOf(expected, i) + 1;
                Assert.AreEqual(firstLevel, species[i].Level, species[i].DisplayName);
                Assert.IsNotNull(species[i].LootTable, species[i].DisplayName);
            }
            foreach (var s in species) Object.DestroyImmediate(s);
        }

        [Test]
        public void MonsterCurve_GrowsWithLevel_AndAtLevelScalesSpecies()
        {
            for (int lv = 2; lv <= 60; lv++)
            {
                Assert.Greater(MonsterCurve.Health(lv), MonsterCurve.Health(lv - 1));
                Assert.Greater(MonsterCurve.Attack(lv), MonsterCurve.Attack(lv - 1));
                Assert.Greater(MonsterCurve.Defense(lv), MonsterCurve.Defense(lv - 1));
                if (lv < 60) Assert.Greater(MonsterCurve.Exp(lv), MonsterCurve.Exp(lv - 1));
            }
            Assert.AreEqual(120f, MonsterCurve.Health(1));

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
        /// 40+ hits, and a level takes at most 20 same-level kills.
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
                Assert.LessOrEqual(LevelCurve.ExpToNext(lv) / (float)m.ExpReward, 20f, $"Lv.{lv} 처치 수");
            }
        }
    }
}
