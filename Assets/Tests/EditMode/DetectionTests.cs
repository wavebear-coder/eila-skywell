using System.Collections.Generic;
using NUnit.Framework;
using ProjectJ.Core.Detection;

namespace ProjectJ.Tests.EditMode
{
    public class DetectionTests
    {
        private static DetectCandidate C(DetectKind kind, string name, float x, float z) => new DetectCandidate(kind, name, x, z);

        [Test]
        public void Select_NearestFirst_WithinRange_AtMostTen()
        {
            var list = new List<DetectCandidate>();
            for (int i = 0; i < 15; i++) list.Add(C(DetectKind.Monster, "m" + i, 2f * (15 - i), 0f)); // 30, 28, …, 2 m
            list.Add(C(DetectKind.Npc, "far", 40f, 0f));
            var result = DetectRules.Select(list, 0f, 0f, _ => true);
            Assert.AreEqual(DetectRules.MaxEntries, result.Count, "근처 10개만");
            Assert.AreEqual(2f, result[0].Distance, 1e-4f);
            for (int i = 1; i < result.Count; i++) Assert.LessOrEqual(result[i - 1].Distance, result[i].Distance);
            Assert.IsFalse(result.Exists(e => e.Name == "far"), $"{DetectRules.Range}m 밖은 제외");
        }

        [Test]
        public void Select_SkipsDisabledKinds()
        {
            var list = new List<DetectCandidate>
            {
                C(DetectKind.Monster, "slime", 1f, 0f),
                C(DetectKind.Npc, "모라", 2f, 0f),
                C(DetectKind.Companion, "동료", 3f, 0f),
                C(DetectKind.Boss, "boss", 4f, 0f),
            };
            var result = DetectRules.Select(list, 0f, 0f, k => k != DetectKind.Npc && k != DetectKind.Companion);
            CollectionAssert.AreEqual(new[] { "slime", "boss" }, result.ConvertAll(e => e.Name));
        }

        [Test]
        public void Select_NoReservedSlots_AllEnabledKindsShareTheTen()
        {
            var list = new List<DetectCandidate>();
            for (int i = 0; i < 12; i++) list.Add(C(DetectKind.Monster, "m" + i, 1f + i, 0f)); // 1 … 12 m
            list.Add(C(DetectKind.HostilePlayer, "적대", 20f, 0f));
            list.Add(C(DetectKind.FriendlyPlayer, "호의", 3.5f, 0f));
            var result = DetectRules.Select(list, 0f, 0f, _ => true);
            Assert.AreEqual(DetectRules.MaxEntries, result.Count);
            Assert.AreEqual("호의", result[3].Name, "종류 상관없이 가까운 순");
            Assert.IsFalse(result.Exists(e => e.Name == "적대"), "플레이어 전용 칸 없음 — 멀면 빠진다");
        }

        [Test]
        public void Scanner_Auto_EveryThreeSeconds_OffStops_ManualOnlyOnTap()
        {
            var s = new DetectScanner(DetectMode.Auto, true);
            Assert.IsTrue(s.ShouldScan(0f), "first frame scans");
            Assert.IsFalse(s.ShouldScan(1f));
            Assert.IsFalse(s.ShouldScan(2.9f));
            Assert.IsTrue(s.ShouldScan(3f), "자동: 3초마다");
            Assert.IsFalse(s.ShouldScan(4f));

            s.SetAutoOn(false);
            Assert.IsFalse(s.Active);
            Assert.IsFalse(s.ShouldScan(10f), "자동 OFF: 탐지 안 함");
            s.SetAutoOn(true);
            Assert.IsTrue(s.ShouldScan(10.1f), "다시 ON: 즉시 탐지");

            s.SetMode(DetectMode.Manual);
            Assert.IsTrue(s.ShouldScan(11f), "방식을 바꾸면 한 번 탐지");
            Assert.IsFalse(s.ShouldScan(20f), "수동: 시간이 지나도 재탐지 안 함");
            s.ScanNow();
            Assert.IsTrue(s.ShouldScan(21f), "수동: 누르면 재탐지");
            Assert.IsFalse(s.ShouldScan(30f));

            s.SetMode(DetectMode.Auto);
            Assert.IsTrue(s.AutoOn, "자동을 고르면 ON");
            Assert.AreEqual(DetectRules.AutoInterval, s.Interval);
        }
    }
}
