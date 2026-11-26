using System;
using NUnit.Framework;
using ProjectJ.Core.Cosmetics;
using ProjectJ.Core.Missions;

namespace ProjectJ.Tests.EditMode
{
    /// <summary>일일 과제 (3개 중 1개 선택, 뽑기권 1장) · 주간 과제 (과제마다 1장).</summary>
    public class MissionTests
    {
        private static readonly DateTime Wed = new DateTime(2026, 11, 25, 10, 0, 0); // a Wednesday

        [Test]
        public void DailyOffers_ThreeDistinct_OneOfEachTicket_StableForTheDay()
        {
            for (int d = 0; d < 30; d++)
            {
                var b = new MissionBoard();
                b.Roll(Wed.AddDays(d));
                var defs = new int[3];
                var banners = new bool[3];
                for (int i = 0; i < 3; i++)
                {
                    banners[(int)b.DailyBanner(i)] = true;
                    defs[i] = Array.IndexOf(MissionRules.DailyPool, b.DailyOffer(i));
                }
                Assert.IsTrue(banners[0] && banners[1] && banners[2], "코스튬 · 탈것 · 펫 뽑기권 하나씩");
                Assert.AreNotEqual(defs[0], defs[1]);
                Assert.AreNotEqual(defs[1], defs[2]);
                Assert.AreNotEqual(defs[0], defs[2]);

                var again = new MissionBoard();
                again.Roll(Wed.AddDays(d).AddHours(5));
                for (int i = 0; i < 3; i++)
                {
                    Assert.AreEqual(b.DailyOffer(i).Name, again.DailyOffer(i).Name, "같은 날은 같은 과제");
                    Assert.AreEqual(b.DailyBanner(i), again.DailyBanner(i));
                }
            }
        }

        [Test]
        public void Daily_ChooseOne_ProgressOnlyThatOne_ClaimOneTicket_Once()
        {
            var b = new MissionBoard();
            b.Roll(Wed);
            var wallet = new CosmeticCollection();
            Assert.AreEqual(ClaimResult.NotChosen, b.ClaimDaily(wallet));

            var def = b.DailyOffer(1);
            var banner = b.DailyBanner(1);
            Assert.IsTrue(b.ChooseDaily(1));
            Assert.IsFalse(b.ChooseDaily(0), "하루에 하나만 고른다");
            Assert.AreEqual(1, b.DailyChosen);

            var other = def.Goal == MissionGoal.Raid ? MissionGoal.Enhance : MissionGoal.Raid;
            b.Record(other, 100);
            Assert.AreEqual(0, b.DailyProgress, "고른 과제만 진행");

            b.Record(def.Goal, def.Target - 1);
            Assert.IsFalse(b.DailyDone);
            Assert.AreEqual(ClaimResult.NotDone, b.ClaimDaily(wallet));
            b.Record(def.Goal, 5);
            Assert.AreEqual(def.Target, b.DailyProgress, "목표에서 멈춤");
            Assert.IsTrue(b.HasClaimable);

            Assert.AreEqual(ClaimResult.Claimed, b.ClaimDaily(wallet));
            Assert.AreEqual(MissionRules.TicketReward, wallet.Tickets(banner));
            Assert.AreEqual(1, wallet.Tickets(GachaBanner.Costume) + wallet.Tickets(GachaBanner.Mount) + wallet.Tickets(GachaBanner.Pet), "1장만");
            Assert.AreEqual(ClaimResult.AlreadyClaimed, b.ClaimDaily(wallet));
            Assert.AreEqual(1, b.WeeklyProgress[2], "일일 과제 완료가 주간 과제로 집계");
        }

        [Test]
        public void Weekly_EachPaysOneTicketOfItsKind()
        {
            var b = new MissionBoard();
            b.Roll(Wed);
            var wallet = new CosmeticCollection();
            Assert.AreEqual(3, MissionRules.Weekly.Length);
            b.Record(MissionGoal.KillMonsters, MissionRules.Weekly[0].Target);
            b.Record(MissionGoal.Raid, MissionRules.Weekly[1].Target);
            Assert.AreEqual(ClaimResult.Claimed, b.ClaimWeekly(0, wallet));
            Assert.AreEqual(ClaimResult.Claimed, b.ClaimWeekly(1, wallet));
            Assert.AreEqual(ClaimResult.NotDone, b.ClaimWeekly(2, wallet));
            Assert.AreEqual(ClaimResult.AlreadyClaimed, b.ClaimWeekly(0, wallet));
            Assert.AreEqual(1, wallet.Tickets(GachaBanner.Costume));
            Assert.AreEqual(1, wallet.Tickets(GachaBanner.Mount));
            Assert.AreEqual(0, wallet.Tickets(GachaBanner.Pet));
        }

        [Test]
        public void Reset_DailyAtMidnight_WeeklyOnMonday()
        {
            var b = new MissionBoard();
            b.Roll(Wed);
            b.ChooseDaily(0);
            b.Record(MissionGoal.KillMonsters, 50);
            int weekly = b.WeeklyProgress[0];

            b.Roll(Wed.AddDays(1).Date.AddMinutes(1)); // Thursday 00:01
            Assert.AreEqual(-1, b.DailyChosen, "일일: 자정 초기화");
            Assert.AreEqual(0, b.DailyProgress);
            Assert.AreEqual(weekly, b.WeeklyProgress[0], "주간은 유지");

            b.Roll(new DateTime(2026, 11, 30, 0, 0, 1)); // next Monday
            Assert.AreEqual(0, b.WeeklyProgress[0], "주간: 월요일 0시 초기화");
            Assert.AreEqual(new DateTime(2026, 11, 30), MissionRules.NextWeek(Wed));
        }

        [Test]
        public void DailyPool_FinishesWithinFifteenMinutes()
        {
            const double minutes = 15.0;
            double kills = minutes * 60.0 / ProjectJ.Core.Growth.GrowthPace.SecondsPerKill;
            foreach (var def in MissionRules.DailyPool)
            {
                if (def.Goal == MissionGoal.KillMonsters) Assert.LessOrEqual(def.Target, kills, def.Name);
                if (def.Goal == MissionGoal.Dismantle) Assert.LessOrEqual(def.Target, kills * new ProjectJ.Core.Items.LootTable().ItemChance, def.Name);
            }
        }

        [Test]
        public void Events_ReachSubscribers()
        {
            MissionGoal got = MissionGoal.Raid;
            int amount = 0;
            void On(MissionGoal g, int n)
            {
                got = g;
                amount = n;
            }
            MissionEvents.Reported += On;
            try
            {
                MissionEvents.Report(MissionGoal.Dismantle, 3);
                MissionEvents.Report(MissionGoal.Enhance, 0); // ignored
            }
            finally
            {
                MissionEvents.Reported -= On;
            }
            Assert.AreEqual(MissionGoal.Dismantle, got);
            Assert.AreEqual(3, amount);
        }
    }
}
