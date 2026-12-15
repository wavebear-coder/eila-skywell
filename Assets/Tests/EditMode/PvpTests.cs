using NUnit.Framework;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Save;

namespace ProjectJ.Tests.EditMode
{
    public class PvpTests
    {
        [Test]
        public void DamageScale_PvpAttackRaises_PvpDefenseLowers_WithFloor()
        {
            Assert.AreEqual(1f, PvpRules.DamageScale(0f, 0f), 1e-5f);
            Assert.AreEqual(1.06f, PvpRules.DamageScale(0.06f, 0f), 1e-5f, "신화 펫 PvP 공격력 6%");
            Assert.AreEqual(0.94f, PvpRules.DamageScale(0f, 0.06f), 1e-5f, "신화 펫 PvP 방어력 6%");
            Assert.AreEqual(1f, PvpRules.DamageScale(0.06f, 0.06f), 1e-5f, "같은 수치면 상쇄");
            Assert.AreEqual(PvpRules.MinScale, PvpRules.DamageScale(0f, 5f), 1e-5f);
        }

        [Test]
        public void IsPvp_OnlyBetweenCharactersOfDifferentSides()
        {
            Assert.IsTrue(PvpRules.IsPvp(true, true, false));
            Assert.IsFalse(PvpRules.IsPvp(true, true, true), "same side");
            Assert.IsFalse(PvpRules.IsPvp(true, false, false), "vs monster");
            Assert.IsFalse(PvpRules.IsPvp(false, true, false), "monster attacking");
        }

        [Test]
        public void DamageScale_IsClamped()
        {
            Assert.AreEqual(0.3f, PvpRules.DamageScale(0f, 0.9f), 1e-5f);
            Assert.AreEqual(2.0f, PvpRules.DamageScale(3f, 0f), 1e-5f);
        }

        [Test]
        public void SpotGrade_SafeBelowLevelThirty()
        {
            Assert.IsFalse(PvpRules.SpotAllowsPvp(29));
            Assert.IsTrue(PvpRules.SpotAllowsPvp(30));
        }

        [Test]
        public void Identity_IsFixedPerSpotAndSide()
        {
            var a = FieldPlayerIdentity.For(12, true, 5);
            var b = FieldPlayerIdentity.For(12, true, 5);
            Assert.AreEqual("rival:12", a.Id);
            Assert.AreEqual(a.Nickname, b.Nickname);
            Assert.AreEqual(a.ClassSlot, b.ClassSlot);
            Assert.AreNotEqual(a.Id, FieldPlayerIdentity.For(12, false, 5).Id);
            Assert.AreNotEqual(a.Id, FieldPlayerIdentity.For(13, true, 5).Id);
        }

        [Test]
        public void Invasion_TimeoutIsIgnore_AndAHitAsksAgainWithoutHolding()
        {
            var p = new InvasionPrompt();
            p.Tick("rival:12", 0f);
            Assert.IsTrue(p.Visible && p.HoldsAutoHunt);
            p.Tick("rival:12", 9.9f);
            Assert.IsTrue(p.HoldsAutoHunt);
            p.Tick("rival:12", 10f);
            Assert.IsFalse(p.Visible || p.HoldsAutoHunt, "10초 무응답 = 무시");

            p.Hit(11f);
            Assert.IsTrue(p.Visible);
            Assert.IsFalse(p.HoldsAutoHunt, "재경고는 반격을 막지 않음");
            p.Ignore(12f);
            p.Hit(13f);
            Assert.IsFalse(p.Visible, "두 번 무시하면 한동안 조용");
            p.Hit(12f + PvpRules.InvasionRewarnSeconds);
            Assert.IsTrue(p.Visible);
        }

        [Test]
        public void Invasion_ComingBackSoon_DoesNotAskAgain()
        {
            var p = new InvasionPrompt();
            p.Tick("rival:10", 0f);
            p.Tick(null, 3f); // crossed the border
            Assert.IsFalse(p.Visible || p.HoldsAutoHunt);
            p.Tick("rival:10", 23f);
            Assert.IsFalse(p.Visible);
            p.Tick("rival:11", 24f);
            Assert.IsTrue(p.Visible, "다른 상대는 경고");
            p.Tick(null, 25f);
            p.Tick("rival:10", PvpRules.InvasionRewarnSeconds);
            Assert.IsTrue(p.Visible, "시간이 지나면 다시 경고");
        }

        [Test]
        public void Invasion_FightStaysQuiet_FleeAsksAgainOnHit()
        {
            var fight = new InvasionPrompt();
            fight.Tick("rival:12", 0f);
            fight.Fight(1f);
            fight.Hit(2f);
            Assert.IsFalse(fight.Visible);

            var flee = new InvasionPrompt();
            flee.Tick("rival:12", 0f);
            flee.Flee();
            Assert.IsFalse(flee.Visible || flee.HoldsAutoHunt);
            flee.Hit(1f);
            Assert.IsTrue(flee.Visible, "귀환이 끊기면 다시 경고");
        }

        [Test]
        public void RepeatDeath_TwoBySameOpponentInTenMinutes_ProtectsAgainstThatOpponent()
        {
            var g = new RepeatDeathGuard();
            Assert.IsFalse(g.RecordDeath("rival:32", 0f));
            Assert.IsFalse(g.RecordDeath("rival:33", 1f), "다른 상대");
            Assert.IsTrue(g.RecordDeath("rival:32", 599f));
            Assert.AreEqual(PvpRules.ProtectionSeconds, g.Remaining("rival:32", 599f), 1e-3f);
            Assert.AreEqual(0f, g.Remaining("rival:33", 599f), "그 상대만");
            Assert.AreEqual(1f, g.Remaining("rival:32", 898f), 1e-3f);
            Assert.AreEqual(0f, g.Remaining("rival:32", 899f));
            Assert.IsFalse(g.AnyActive(899f));
            Assert.IsFalse(g.RecordDeath("rival:32", 900f), "보호 뒤에는 처음부터");
            Assert.IsTrue(g.RecordDeath("rival:32", 901f), "재발동 대기 없음");
        }

        [Test]
        public void RepeatDeath_OutsideWindowOrUnknownKiller_NotCounted()
        {
            var g = new RepeatDeathGuard();
            g.RecordDeath("rival:32", 0f);
            Assert.IsFalse(g.RecordDeath("rival:32", PvpRules.RepeatDeathWindowSeconds));
            Assert.IsFalse(g.RecordDeath(null, 700f));
            Assert.IsFalse(g.RecordDeath(null, 701f));
        }

        [Test]
        public void Invasion_AfterDeath_WarnsTheSameOpponentAgain()
        {
            var p = new InvasionPrompt();
            p.Tick("rival:32", 0f);
            p.Ignore(1f);
            p.Reset();
            p.Tick("rival:32", 45f);
            Assert.IsTrue(p.Visible && p.HoldsAutoHunt);
        }

        [Test]
        public void Honor_ByLevelDifference_AtLeastOne()
        {
            Assert.AreEqual(10, HonorRules.Reward(40, 40));
            Assert.AreEqual(15, HonorRules.Reward(45, 40));
            Assert.AreEqual(1, HonorRules.Reward(30, 90));
        }

        [Test]
        public void Honor_ThreePerOpponentPerHour_UnknownOpponentNothing()
        {
            var bag = new ProjectJ.Core.Items.Inventory();
            const HonorSource arena = HonorSource.Arena;
            for (int i = 0; i < 3; i++) Assert.AreEqual(10, bag.AwardHonor(arena, "rival:32", 32, 32, 1000 + i));
            Assert.AreEqual(0, bag.AwardHonor(arena, "rival:32", 32, 32, 1100), "1시간 3회");
            Assert.AreEqual(10, bag.AwardHonor(arena, "rival:33", 33, 33, 1100), "다른 상대");
            Assert.AreEqual(10, bag.AwardHonor(arena, "rival:32", 32, 32, 1000 + HonorRules.WindowSeconds), "첫 지급 후 1시간");
            Assert.AreEqual(0, bag.AwardHonor(arena, null, 32, 32, 9999));
            Assert.AreEqual(50, bag.Honor);
            Assert.IsFalse(bag.TrySpendHonor(51));
            Assert.IsTrue(bag.TrySpendHonor(50));
        }

        [Test]
        public void Save_V4ToV5_KeepsEverythingAndStartsHonorEmpty()
        {
            var data = new ProjectJ.Core.Save.SaveData { Version = 4 };
            data.Bag.Gold = 1234;
            data.Bag.HonorLog = null; // a v4 file has no such field
            Assert.AreEqual(ProjectJ.Core.Save.SaveCheck.Ok, ProjectJ.Core.Save.SaveRules.Migrate(data));
            ProjectJ.Core.Save.SaveRules.Sanitize(data);
            Assert.AreEqual(SaveData.CurrentVersion, data.Version);
            Assert.AreEqual(1234, data.Bag.Gold);
            Assert.AreEqual(0, data.Bag.Honor);
            Assert.IsNotNull(data.Bag.HonorLog);
            Assert.AreEqual(0, data.Bag.HonorLog.Count);
        }

        [Test]
        public void Save_V5_HonorSurvivesJsonRoundTrip()
        {
            var data = new ProjectJ.Core.Save.SaveData();
            data.Bag.AwardHonor(HonorSource.Arena, "rival:32", 32, 30, 5000);
            var back = UnityEngine.JsonUtility.FromJson<ProjectJ.Core.Save.SaveData>(UnityEngine.JsonUtility.ToJson(data));
            ProjectJ.Core.Save.SaveRules.Migrate(back);
            ProjectJ.Core.Save.SaveRules.Sanitize(back);
            Assert.AreEqual(12, back.Bag.Honor);
            Assert.AreEqual("rival:32", back.Bag.HonorLog[0].OpponentId);
            Assert.AreEqual(5000, back.Bag.HonorLog[0].At);
        }

        [Test]
        public void HonorShop_SellsPotionsOnly_AndSpendsOnlyWhenItFits()
        {
            foreach (var o in ProjectJ.Core.Items.HonorShop.Offers)
            {
                var def = ProjectJ.Core.Items.ConsumableCatalog.Find(o.ConsumableId);
                Assert.IsNotNull(def, o.ConsumableId);
                Assert.IsTrue(def.Grade == 0 || def.Grade >= 3, "2 · 1등급은 레이드 전용");
            }
            var offer = ProjectJ.Core.Items.HonorShop.Offers[0];
            var bag = new ProjectJ.Core.Items.Inventory { Honor = offer.Price - 1 };
            Assert.IsFalse(ProjectJ.Core.Items.HonorShop.TryBuy(bag, offer));
            bag.Honor = offer.Price;
            Assert.IsTrue(ProjectJ.Core.Items.HonorShop.TryBuy(bag, offer));
            Assert.AreEqual(0, bag.Honor);
            Assert.AreEqual(offer.Count, bag.CountOf(offer.ConsumableId));

            bag.Honor = offer.Price;
            bag.AddConsumable(offer.ConsumableId, ProjectJ.Core.Items.ConsumableStack.MaxStack);
            Assert.IsFalse(ProjectJ.Core.Items.HonorShop.TryBuy(bag, offer), "가득 참");
            Assert.AreEqual(offer.Price, bag.Honor);
        }

        [Test]
        public void Revenge_KeepsTenNewest_SameOpponentOnce_AndSurvivesSave()
        {
            var data = new ProjectJ.Core.Save.SaveData();
            for (int i = 0; i < 12; i++) data.Revenge.Record(new RevengeEntry { OpponentId = "rival:" + (30 + i), Level = 30 + i });
            Assert.AreEqual(RevengeList.MaxEntries, data.Revenge.Entries.Count);
            Assert.AreEqual("rival:41", data.Revenge.Entries[0].OpponentId);
            data.Revenge.Record(new RevengeEntry { OpponentId = "rival:35", Nickname = "흑철", Level = 35 });
            data.Revenge.Record(new RevengeEntry { OpponentId = null });
            Assert.AreEqual(RevengeList.MaxEntries, data.Revenge.Entries.Count);
            Assert.AreEqual("rival:35", data.Revenge.Entries[0].OpponentId);

            var back = UnityEngine.JsonUtility.FromJson<ProjectJ.Core.Save.SaveData>(UnityEngine.JsonUtility.ToJson(data));
            ProjectJ.Core.Save.SaveRules.Sanitize(back);
            Assert.AreEqual("흑철", back.Revenge.Entries[0].Nickname);
            Assert.AreEqual(RevengeList.MaxEntries, back.Revenge.Entries.Count);
        }

        [Test]
        public void Honor_FieldPkPaysNothing_ContentSourcesPay_SavedHonorStays()
        {
            Assert.IsFalse(HonorRules.Pays(HonorSource.FieldPk));
            Assert.IsTrue(HonorRules.Pays(HonorSource.Arena));
            Assert.IsTrue(HonorRules.Pays(HonorSource.GuildWar));
            Assert.IsFalse(HonorRules.Pays((HonorSource)99), "허용 목록에 없는 출처");

            var bag = new ProjectJ.Core.Items.Inventory { Honor = 40 }; // earned before the change
            Assert.AreEqual(0, bag.AwardHonor(HonorSource.FieldPk, "rival:32", 90, 1, 1000));
            Assert.AreEqual(40, bag.Honor);
            Assert.AreEqual(0, bag.HonorLog.Count, "필드 처치는 지급 횟수에도 넣지 않음");
            Assert.AreEqual(10, bag.AwardHonor(HonorSource.GuildWar, "rival:32", 32, 32, 1000));
            Assert.AreEqual(50, bag.Honor);
        }

        [Test]
        public void Invasion_UnansweredThenLeft_StaysQuietOnReturn_ButAHitAsksAgain()
        {
            var p = new InvasionPrompt();
            p.Tick("rival:32", 0f);
            p.Tick(null, 3f); // left the PvP area without answering
            p.Tick("rival:32", 23f);
            Assert.IsFalse(p.Visible || p.HoldsAutoHunt);
            p.Hit(24f);
            Assert.IsTrue(p.Visible);
            Assert.IsFalse(p.HoldsAutoHunt);
        }

        [Test]
        public void Hostiles_OnlyFromLevelThirty()
        {
            Assert.IsFalse(PvpRules.SpotHasHostile(1));
            Assert.IsFalse(PvpRules.SpotHasHostile(29));
            Assert.IsTrue(PvpRules.SpotHasHostile(30));
            Assert.IsTrue(PvpRules.SpotHasHostile(90));
        }
    }
}
