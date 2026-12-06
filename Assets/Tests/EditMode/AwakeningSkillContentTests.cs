using System.Linq;
using NUnit.Framework;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Growth;
using ProjectJ.Core.Save;
using ProjectJ.Gameplay;
using UnityEngine;

namespace ProjectJ.Tests.EditMode
{
    /// <summary>각성 · 스킬 확장 ③: the 19 new skills (draft §3 values), 각성 단계 field and rules.</summary>
    public class AwakeningSkillContentTests
    {
        // id, class, unlock, shape, cooldown, multiplier, stage
        private static readonly object[][] Table =
        {
            new object[] { "bw_castle_descent", ClassId.Bulwark, 30, SkillShape.Circle, 25f, 4.0f, 1 },
            new object[] { "bw_guardian_judgement", ClassId.Bulwark, 50, SkillShape.Circle, 30f, 5.5f, 2 },
            new object[] { "bw_earth_rift", ClassId.Bulwark, 70, SkillShape.Line, 12f, 3.0f, 0 },
            new object[] { "bd_bloom", ClassId.BladeDancer, 30, SkillShape.Circle, 25f, 4.0f, 1 },
            new object[] { "bd_petal_dance", ClassId.BladeDancer, 50, SkillShape.ChainDash, 30f, 2.0f, 2 },
            new object[] { "bd_afterimage", ClassId.BladeDancer, 60, SkillShape.Line, 9f, 2.6f, 0 },
            new object[] { "bd_storm_dance", ClassId.BladeDancer, 70, SkillShape.Circle, 16f, 3.8f, 0 },
            new object[] { "as_star_eye", ClassId.Astromancer, 30, SkillShape.GroundCircle, 25f, 3.5f, 1 },
            new object[] { "as_meteor_shower", ClassId.Astromancer, 50, SkillShape.MultiFall, 30f, 1.5f, 2 },
            new object[] { "as_starlight_veil", ClassId.Astromancer, 60, SkillShape.Blink, 18f, 0.15f, 0 },
            new object[] { "as_galaxy_burst", ClassId.Astromancer, 70, SkillShape.Circle, 15f, 3.5f, 0 },
            new object[] { "tr_hunter_instinct", ClassId.Tracker, 30, SkillShape.SingleTarget, 25f, 3.2f, 1 },
            new object[] { "tr_sky_barrage", ClassId.Tracker, 50, SkillShape.GroundCircle, 30f, 5.0f, 2 },
            new object[] { "tr_retreat_shot", ClassId.Tracker, 60, SkillShape.BackDash, 12f, 1.6f, 0 },
            new object[] { "tr_blast_arrow", ClassId.Tracker, 70, SkillShape.SingleBlast, 10f, 2.8f, 0 },
            new object[] { "wk_well_avatar", ClassId.Wellkeeper, 30, SkillShape.Circle, 25f, 3.0f, 1 },
            new object[] { "wk_tidal_wave", ClassId.Wellkeeper, 50, SkillShape.Line, 30f, 5.5f, 2 },
            new object[] { "wk_droplet_chain", ClassId.Wellkeeper, 60, SkillShape.Chain, 10f, 1.6f, 0 },
            new object[] { "wk_life_wave", ClassId.Wellkeeper, 70, SkillShape.Circle, 18f, 2.8f, 0 },
        };

        private static SkillData Find(ClassId cls, string id) =>
            System.Array.Find(DefaultContent.CreateClass(cls).Skills, s => s.Id == id);

        [Test]
        public void NineteenNewSkills_AreInTheTable()
        {
            Assert.AreEqual(19, Table.Length);
            Assert.AreEqual(3, Table.Count(r => (ClassId)r[1] == ClassId.Bulwark), "방벽수 3 (60 = 기존 도발의 함성)");
            foreach (var cls in new[] { ClassId.BladeDancer, ClassId.Astromancer, ClassId.Tracker, ClassId.Wellkeeper })
                Assert.AreEqual(4, Table.Count(r => (ClassId)r[1] == cls), cls.ToString());
        }

        [Test]
        public void EverySkill_MatchesTheDraft()
        {
            foreach (var r in Table)
            {
                var s = Find((ClassId)r[1], (string)r[0]);
                Assert.IsNotNull(s, (string)r[0]);
                Assert.AreEqual((int)r[2], s.UnlockLevel, s.Id);
                Assert.AreEqual((SkillShape)r[3], s.Shape, s.Id);
                Assert.AreEqual((float)r[4], s.Cooldown, 1e-4f, s.Id);
                Assert.AreEqual((float)r[5], s.DamageMultiplier, 1e-4f, s.Id);
                Assert.AreEqual((int)r[6], s.AwakeningStage, s.Id);
            }
        }

        [Test]
        public void AwakeningSkills_Lv30Stage1_Lv50Stage2_CooldownTwentyFiveToThirty()
        {
            foreach (var cls in DefaultContent.AllClasses)
            {
                var awakening = DefaultContent.CreateClass(cls).Skills.Where(s => s.IsAwakening).ToArray();
                Assert.AreEqual(2, awakening.Length, cls.ToString());
                Assert.AreEqual(1, awakening[0].AwakeningStage);
                Assert.AreEqual(30, awakening[0].UnlockLevel);
                Assert.AreEqual(2, awakening[1].AwakeningStage);
                Assert.AreEqual(50, awakening[1].UnlockLevel);
                foreach (var s in awakening) Assert.That(s.Cooldown, Is.InRange(25f, 30f), s.Id);
            }
        }

        [Test]
        public void AwakeningEffects_MatchTheSpec()
        {
            var castle = Find(ClassId.Bulwark, "bw_castle_descent");
            Assert.AreEqual(StatusKind.Taunt, castle.Status);
            Assert.AreEqual((StatusKind.DamageDown, 8f, 0.2f), (castle.SelfStatus, castle.SelfStatusDuration, castle.SelfStatusMagnitude));
            var judge = Find(ClassId.Bulwark, "bw_guardian_judgement");
            Assert.AreEqual((StatusKind.Reflect, 6f, 0.2f), (judge.SelfStatus, judge.SelfStatusDuration, judge.SelfStatusMagnitude));
            var bloom = Find(ClassId.BladeDancer, "bd_bloom");
            Assert.AreEqual((StatusKind.AttackSpeedUp, 10f, 0.2f), (bloom.SelfStatus, bloom.SelfStatusDuration, bloom.SelfStatusMagnitude));
            var eye = Find(ClassId.Astromancer, "as_star_eye");
            Assert.AreEqual((StatusKind.CooldownDown, 10f, 0.3f), (eye.SelfStatus, eye.SelfStatusDuration, eye.SelfStatusMagnitude));
            var instinct = Find(ClassId.Tracker, "tr_hunter_instinct");
            Assert.AreEqual((StatusKind.CritUp, 10f, 0.15f), (instinct.SelfStatus, instinct.SelfStatusDuration, instinct.SelfStatusMagnitude));
            var avatar = Find(ClassId.Wellkeeper, "wk_well_avatar");
            Assert.IsTrue(avatar.FollowOwner);
            Assert.AreEqual(12f, avatar.Duration);
            Assert.Greater(avatar.WellHeal, 0f);
            Assert.AreEqual(0.15f, Find(ClassId.Wellkeeper, "wk_tidal_wave").AllyHealFraction, 1e-4f);
            Assert.AreEqual(0.2f, Find(ClassId.Wellkeeper, "wk_life_wave").AllyHealFraction, 1e-4f);
            var barrage = Find(ClassId.Tracker, "tr_sky_barrage");
            Assert.AreEqual((StatusKind.Slow, 3f, 0.3f), (barrage.Status, barrage.StatusDuration, barrage.StatusMagnitude));
        }

        [Test]
        public void FormSkills_CarryTheirShapeParameters()
        {
            var dash = Find(ClassId.BladeDancer, "bd_petal_dance");
            Assert.AreEqual((3, 4f), (dash.Count, dash.Range), "3회 · 4m");
            var fall = Find(ClassId.Astromancer, "as_meteor_shower");
            Assert.AreEqual((4, 2f), (fall.Count, fall.Duration), "4회 · 2초");
            var veil = Find(ClassId.Astromancer, "as_starlight_veil");
            Assert.AreEqual((6f, 4f, 0.15f), (veil.MoveDistance, veil.Duration, veil.DamageMultiplier), "6m · 보호막 4초 · HP 15%");
            var burst = Find(ClassId.Astromancer, "as_galaxy_burst");
            Assert.AreEqual(StatusKind.Knockback, burst.Status);
            Assert.AreEqual(3f, burst.StatusMagnitude, "밀쳐내기 3m");
            var echo = Find(ClassId.BladeDancer, "bd_afterimage");
            Assert.AreEqual((0.5f, 0.3f), (echo.EchoDelay, echo.EchoMultiplier));
            Assert.AreEqual(8f, echo.Range);
            var back = Find(ClassId.Tracker, "tr_retreat_shot");
            Assert.AreEqual(5f, back.MoveDistance);
            Assert.AreEqual(2f, Find(ClassId.Tracker, "tr_blast_arrow").Radius, "폭발 반경 2m");
            var chain = Find(ClassId.Wellkeeper, "wk_droplet_chain");
            Assert.AreEqual(2, chain.Count, "주변 2명");
            Assert.AreEqual(2f, Find(ClassId.Wellkeeper, "wk_tidal_wave").Radius, "반폭 2m");
        }

        [Test]
        public void Awakening_IsSaved_AndClampedToTheKnownStages()
        {
            var data = new SaveData();
            data.GetOrAddClass(0).Progress.Awakening = 2;
            data.GetOrAddClass(1).Progress.Awakening = 9;
            data.GetOrAddClass(2).Progress.Awakening = -3;
            var back = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data));
            Assert.AreEqual(SaveCheck.Ok, SaveRules.Migrate(back));
            SaveRules.Sanitize(back);
            Assert.AreEqual(2, back.FindClass(0).Progress.Awakening);
            Assert.AreEqual(CharacterProgress.MaxAwakening, back.FindClass(1).Progress.Awakening);
            Assert.AreEqual(0, back.FindClass(2).Progress.Awakening);
        }

        [Test]
        public void OldSaveWithoutTheField_LoadsAsNotAwakened()
        {
            var progress = JsonUtility.FromJson<CharacterProgress>("{\"Level\":40}");
            Assert.AreEqual(0, progress.Awakening);
        }

        [TestCase(1, 0)]
        [TestCase(29, 0)]
        [TestCase(30, 1)]
        [TestCase(49, 1)]
        [TestCase(50, 2)]
        [TestCase(70, 2)]
        public void AiCharacters_CountAsAwakenedByLevel(int level, int stage) =>
            Assert.AreEqual(stage, CharacterProgress.AwakeningForLevel(level));

        [Test]
        public void AwakeningSkills_HaveNoBook_NotBuyable()
        {
            var skill = Find(ClassId.Bulwark, "bw_castle_descent");
            Assert.IsFalse(TownServices.BuySkillBook(null, ClassId.Bulwark, skill, out _));
        }
    }
}
