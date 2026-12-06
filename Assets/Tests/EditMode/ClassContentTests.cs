using System.Linq;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Growth;
using ProjectJ.Gameplay;
using UnityEngine;

namespace ProjectJ.Tests.EditMode
{
    /// <summary>Sanity checks on the default 5-class content so tuning mistakes fail fast.</summary>
    public class ClassContentTests
    {
        private static IEnumerable<ClassId> AllClasses => DefaultContent.AllClasses;

        [Test]
        public void FiveDistinctClasses()
        {
            var classes = DefaultContent.CreateAllClasses();
            Assert.AreEqual(5, classes.Length);
            var ids = new HashSet<ClassId>();
            foreach (var c in classes) Assert.IsTrue(ids.Add(c.Id), $"duplicate {c.Id}");
            foreach (var c in classes) Object.DestroyImmediate(c);
        }

        [TestCaseSource(nameof(AllClasses))]
        public void EachClass_HasTenSkills_UnlockingAt1_5_10_15_20_30_40_50_60_70_WithUniqueIds(ClassId id)
        {
            var c = DefaultContent.CreateClass(id);
            // 직업당 10개 (방벽수 60 = 도발의 함성). Array order = unlock order. 30 · 50 = 각성 스킬.
            CollectionAssert.AreEqual(new[] { 1, 5, 10, 15, 20, 30, 40, 50, 60, 70 }, System.Array.ConvertAll(c.Skills, s => s.UnlockLevel));
            CollectionAssert.AreEqual(new[] { 0, 0, 0, 0, 0, 1, 0, 2, 0, 0 }, System.Array.ConvertAll(c.Skills, s => s.AwakeningStage));
            var all = new HashSet<string>();
            foreach (var other in DefaultContent.AllClasses)
                foreach (var s in DefaultContent.CreateClass(other).Skills)
                    Assert.IsTrue(all.Add(s.Id), $"duplicate skill id {s.Id}");
        }

        /// <summary>상태이상(기절·둔화·속박)은 Lv.40 스킬에만 — 추적자 약점 표식만 예외. 클래스마다 Lv.40 상태이상 스킬 1개.</summary>
        [TestCaseSource(nameof(AllClasses))]
        public void CrowdControl_OnlyOnLv40Skills_ExceptWeakMark(ClassId id)
        {
            int lv40Control = 0;
            foreach (var s in DefaultContent.CreateClass(id).Skills)
            {
                bool control = s.Status == StatusKind.Stun || s.Status == StatusKind.Slow || s.Status == StatusKind.Root;
                if (s.UnlockLevel != 40 && !s.IsAwakening) // 각성 스킬 may carry 둔화 · 도발
                {
                    Assert.IsFalse(control, $"{s.DisplayName} (Lv.{s.UnlockLevel}) has {s.Status}");
                    Assert.IsTrue(s.Status == StatusKind.None || s.Status == StatusKind.Mark || s.Status == StatusKind.AttackUp ||
                                  (s.Status == StatusKind.Taunt && id == ClassId.Bulwark) ||
                                  (s.Status == StatusKind.Knockback && s.Id == "as_galaxy_burst"), s.DisplayName); // 별자리술사 Lv.70 밀쳐내기
                }
                else if (control && s.UnlockLevel == 40) lv40Control++;
            }
            Assert.AreEqual(1, lv40Control);
        }

        [TestCase(1, 0)]
        [TestCase(5, 1000)]
        [TestCase(10, 2000)]
        [TestCase(15, 5000)]
        [TestCase(20, 10000)]
        [TestCase(40, 50000)]
        [TestCase(60, 500000)]
        [TestCase(70, 10000000)]
        public void SkillBookPrice_ByUnlockLevel(int unlock, int price)
        {
            var skill = ScriptableObject.CreateInstance<SkillData>();
            skill.UnlockLevel = unlock;
            Assert.AreEqual(price, TownServices.SkillBookPrice(skill));
            Object.DestroyImmediate(skill);
        }

        [TestCase(2, false)] // book bought before the old level: new level applies
        [TestCase(3, true)]
        [TestCase(4, true)]
        [TestCase(5, false)] // already at the new level: nothing to waive
        public void UnlockMove_ExemptsOnlySkillsAlreadyUsable(int level, bool exempt)
        {
            var progress = new CharacterProgress { Level = level };
            progress.Learn("bw_bastion"); // old Lv.3 → new Lv.5
            SkillUnlockMigration.KeepUsableSkills(progress, DefaultContent.CreateBulwarkSkills());
            SkillUnlockMigration.KeepUsableSkills(progress, DefaultContent.CreateBulwarkSkills());
            Assert.AreEqual(exempt ? 1 : 0, progress.LevelExempt.Count);
            Assert.AreEqual(exempt || level >= 5, progress.MeetsLevel("bw_bastion", 5));
        }

        [Test]
        public void UnlockMove_NeedsTheBook_AndKnowsEveryOldSkill()
        {
            var progress = new CharacterProgress { Level = 30 };
            SkillUnlockMigration.KeepUsableSkills(progress, DefaultContent.CreateBulwarkSkills());
            Assert.IsEmpty(progress.LevelExempt, "unlearned skills are not waived");
            progress.Learn("bw_taunt");
            progress.Learn("bw_subjugate");
            SkillUnlockMigration.KeepUsableSkills(progress, DefaultContent.CreateBulwarkSkills());
            CollectionAssert.AreEqual(new[] { "bw_taunt" }, progress.LevelExempt, "성채 진압 (old Lv.50) was never usable at 30");

            foreach (var id in AllClasses)
                foreach (var s in DefaultContent.CreateClass(id).Skills)
                {
                    bool added = s.IsAwakening || s.UnlockLevel == 70 || s.Id == "bd_afterimage" || s.Id == "as_starlight_veil" ||
                                 s.Id == "tr_retreat_shot" || s.Id == "wk_droplet_chain" || s.Id == "bd_petal_dance" ||
                                 s.Id == "as_meteor_shower" || s.Id == "tr_sky_barrage" || s.Id == "wk_tidal_wave"; // ③ new skills
                    Assert.AreEqual(!added && s.UnlockLevel > 1, SkillUnlockMigration.OldUnlockLevel(s.Id) > 0, s.Id);
                }
        }

        [TestCaseSource(nameof(AllClasses))]
        public void EachClass_GrowsStrongerWithLevel(ClassId id)
        {
            var profile = DefaultContent.CreateClass(id).ToProfile();
            var lv1 = StatFormula.Derive(profile, 1);
            var lv30 = StatFormula.Derive(profile, 30);
            Assert.Greater(lv1.MaxHealth, 0f);
            Assert.Greater(lv1.Attack, 0f);
            Assert.Greater(lv30.MaxHealth, lv1.MaxHealth * 1.5f);
            Assert.Greater(lv30.Attack, lv1.Attack * 1.5f);
        }

        [Test]
        public void Wellkeeper_HasOneAllyHeal_OnePartyHeal_RestAttacks_WellEmpowered()
        {
            var skills = DefaultContent.CreateClass(ClassId.Wellkeeper).Skills;
            Assert.AreEqual(1, skills.Count(s => s.Shape == SkillShape.HealingWell), "아군 회복 1개");
            Assert.AreEqual(1, skills.Count(s => s.Shape == SkillShape.Blessing), "파티 전체 회복 1개");
            var attacks = skills.Where(s => s.Shape != SkillShape.HealingWell && s.Shape != SkillShape.Blessing).ToArray();
            Assert.AreEqual(8, attacks.Length, "기본 4 (정화의 빛 · 물살 창 · 심연의 소용돌이 · 심판의 사슬) + ③ 4 (샘의 화신 · 대해일 · 물방울 연쇄 · 생명의 물결)");
            Assert.IsTrue(attacks.All(s => s.DamageMultiplier > 0f));
            Assert.AreEqual(3, attacks.Count(s => s.WellEmpowered), "물살 창 · 심연의 소용돌이 · 심판의 사슬 use the wells");
            var wk = DefaultContent.CreateClass(ClassId.Wellkeeper);
            foreach (var other in DefaultContent.AllClasses)
                if (other != ClassId.Wellkeeper)
                    Assert.Greater(wk.HealPowerPerLevel, DefaultContent.CreateClass(other).HealPowerPerLevel, "샘지기 회복량 grows fastest");
            float wk90 = StatFormula.HealPower(wk.ToProfile(), 90);
            float bw90 = StatFormula.HealPower(DefaultContent.CreateClass(ClassId.Bulwark).ToProfile(), 90);
            Assert.LessOrEqual(wk90, bw90 * 3f, "샘지기 회복량 ≤ 방벽수 × 3 at Lv.90");
            Assert.Greater(wk90, bw90 * 2.8f);
        }

        /// <summary>명중 · 회피 growth stays close across classes (Lv.90 within 15%).</summary>
        [Test]
        public void GrowthPerLevel_MatchesReworkValues_InRange()
        {
            // 2026-12 직업 개편: 공격 성장 6.5~8.0, 방어 성장 3.8~5.0
            var expected = new Dictionary<ClassId, (float atk, float def)>
            {
                { ClassId.Bulwark, (6.8f, 5.0f) }, { ClassId.BladeDancer, (7.5f, 4.2f) }, { ClassId.Astromancer, (7.8f, 3.8f) },
                { ClassId.Tracker, (7.7f, 3.8f) }, { ClassId.Wellkeeper, (7.3f, 4.2f) },
            };
            foreach (var id in AllClasses)
            {
                var c = DefaultContent.CreateClass(id);
                Assert.AreEqual(expected[id].atk, c.AttackPerLevel, 1e-4, $"{id} attack growth");
                Assert.AreEqual(expected[id].def, c.DefensePerLevel, 1e-4, $"{id} defense growth");
                Assert.That(c.AttackPerLevel, Is.InRange(6.5f, 8.0f), id.ToString());
                Assert.That(c.DefensePerLevel, Is.InRange(3.8f, 5.0f), id.ToString());
                Object.DestroyImmediate(c);
            }
        }

        [Test]
        public void AttackInterval_MatchesReworkValues_InRange()
        {
            var expected = new Dictionary<ClassId, float>
            {
                { ClassId.Bulwark, 0.9f }, { ClassId.BladeDancer, 0.9f }, { ClassId.Astromancer, 1.0f },
                { ClassId.Tracker, 0.9f }, { ClassId.Wellkeeper, 1.0f },
            };
            foreach (var id in AllClasses)
            {
                var c = DefaultContent.CreateClass(id);
                float interval = c.ToProfile().BaseCombat.AttackInterval;
                Assert.AreEqual(expected[id], interval, 1e-4, id.ToString());
                Assert.That(interval, Is.InRange(0.9f, 1.2f), id.ToString());
                Object.DestroyImmediate(c);
            }
        }

        [Test]
        public void Bulwark_AttackSkillMultipliers_ArePlus35Percent_UtilityUnchanged()
        {
            var skills = DefaultContent.CreateBulwarkSkills().ToDictionary(s => s.Id, s => s.DamageMultiplier);
            Assert.AreEqual(1.55f, skills["bw_shield_bash"], 1e-4);
            Assert.AreEqual(1.76f, skills["bw_retribution"], 1e-4);
            Assert.AreEqual(1.82f, skills["bw_earthquake"], 1e-4);
            Assert.AreEqual(2.43f, skills["bw_rampart_charge"], 1e-4);
            Assert.AreEqual(2.16f, skills["bw_subjugate"], 1e-4);
            Assert.AreEqual(0.15f, skills["bw_bastion"], 1e-4, "수호의 벽 unchanged");
            Assert.AreEqual(1.2f, skills["bw_taunt"], 1e-4, "도발의 함성 0.3 → 1.2");
        }

        [Test]
        public void AccuracyAndEvasionGrowth_AreSimilarAcrossClasses()
        {
            var acc = DefaultContent.AllClasses.Select(c => DefaultContent.CreateClass(c).AccuracyPerLevel).ToArray();
            var eva = DefaultContent.AllClasses.Select(c => DefaultContent.CreateClass(c).EvasionPerLevel).ToArray();
            Assert.LessOrEqual(acc.Max() / acc.Min(), 1.15f);
            Assert.LessOrEqual(eva.Max() / eva.Min(), 1.15f);
        }

        [TestCase(ClassId.Bulwark, 420f, 20f)]
        [TestCase(ClassId.BladeDancer, 320f, 28f)]
        [TestCase(ClassId.Astromancer, 240f, 30f)]
        [TestCase(ClassId.Tracker, 270f, 26f)]
        [TestCase(ClassId.Wellkeeper, 280f, 25f)]
        public void Level1_MatchesDesignTargets(ClassId id, float hp, float attack)
        {
            var profile = DefaultContent.CreateClass(id).ToProfile();
            var s = StatFormula.Derive(profile, 1);
            Assert.AreEqual(hp, s.MaxHealth, hp * 0.05f);
            Assert.AreEqual(attack, s.Attack, attack * 0.05f);
        }

        [Test]
        public void RolesAreDistinct_TankHasMostHp_RangedClassesOutrangeMelee()
        {
            float Hp(ClassId id)
            {
                var p = DefaultContent.CreateClass(id).ToProfile();
                return StatFormula.Derive(p, 1).MaxHealth;
            }
            foreach (var id in DefaultContent.AllClasses)
                if (id != ClassId.Bulwark) Assert.Greater(Hp(ClassId.Bulwark), Hp(id));

            float meleeRange = DefaultContent.CreateClass(ClassId.BladeDancer).Body.Stats.AttackRange;
            foreach (var id in new[] { ClassId.Astromancer, ClassId.Tracker, ClassId.Wellkeeper })
            {
                var c = DefaultContent.CreateClass(id);
                Assert.IsTrue(c.RangedBasicAttack);
                Assert.Greater(c.Body.Stats.AttackRange, meleeRange * 3f);
            }
        }
    }
}
