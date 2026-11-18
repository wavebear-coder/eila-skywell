using System.Collections.Generic;
using NUnit.Framework;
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
        public void EachClass_HasThreeSkills_UnlockingAt1_3_5_WithUniqueIds(ClassId id)
        {
            var c = DefaultContent.CreateClass(id);
            Assert.AreEqual(3, c.Skills.Length);
            CollectionAssert.AreEqual(new[] { 1, 3, 5 }, System.Array.ConvertAll(c.Skills, s => s.UnlockLevel));
            var all = new HashSet<string>();
            foreach (var other in DefaultContent.AllClasses)
                foreach (var s in DefaultContent.CreateClass(other).Skills)
                    Assert.IsTrue(all.Add(s.Id), $"duplicate skill id {s.Id}");
        }

        [TestCaseSource(nameof(AllClasses))]
        public void EachClass_GrowsStrongerWithLevel(ClassId id)
        {
            var profile = DefaultContent.CreateClass(id).ToProfile();
            var lv1 = StatFormula.Derive(profile, 1, StatFormula.PrimaryAt(profile, 1, default));
            var lv30 = StatFormula.Derive(profile, 30, StatFormula.PrimaryAt(profile, 30, default));
            Assert.Greater(lv1.MaxHealth, 0f);
            Assert.Greater(lv1.Attack, 0f);
            Assert.Greater(lv30.MaxHealth, lv1.MaxHealth * 1.5f);
            Assert.Greater(lv30.Attack, lv1.Attack * 1.5f);
        }

        [TestCase(ClassId.Bulwark, 420f, 20f)]
        [TestCase(ClassId.BladeDancer, 320f, 28f)]
        [TestCase(ClassId.Astromancer, 240f, 30f)]
        [TestCase(ClassId.Tracker, 270f, 26f)]
        [TestCase(ClassId.Wellkeeper, 280f, 18f)]
        public void Level1_MatchesDesignTargets(ClassId id, float hp, float attack)
        {
            var profile = DefaultContent.CreateClass(id).ToProfile();
            var s = StatFormula.Derive(profile, 1, StatFormula.PrimaryAt(profile, 1, default));
            Assert.AreEqual(hp, s.MaxHealth, hp * 0.05f);
            Assert.AreEqual(attack, s.Attack, attack * 0.05f);
        }

        [Test]
        public void RolesAreDistinct_TankHasMostHp_RangedClassesOutrangeMelee()
        {
            float Hp(ClassId id)
            {
                var p = DefaultContent.CreateClass(id).ToProfile();
                return StatFormula.Derive(p, 1, StatFormula.PrimaryAt(p, 1, default)).MaxHealth;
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
