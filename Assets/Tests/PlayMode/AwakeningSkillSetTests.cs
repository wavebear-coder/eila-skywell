using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Growth;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ProjectJ.Tests.PlayMode
{
    /// <summary>각성 · 스킬 확장 ③: 각성 스킬 gating, 복합 효과, 자동 사용 순서, 동료 AI 시전 (real class skills).</summary>
    public class AwakeningSkillSetTests
    {
        private sealed class NoLuck : IRandomSource
        {
            public float NextFloat() => 0.999999f;
        }

        private HashSet<GameObject> _preexisting;
        private PrototypeBootstrap _boot;
        private AutoCombatMode _modeBefore;
        private IRandomSource _randomBefore;

        [SetUp]
        public void SetUp()
        {
            _preexisting = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            _modeBefore = GameSettings.AutoCombatMode;
            _randomBefore = CombatService.Random;
            GameSettings.AutoCombatMode = AutoCombatMode.Off;
            CombatService.Random = new NoLuck();
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = new Vector3(5f, 1f, 5f);
        }

        [TearDown]
        public void TearDown()
        {
            GameSettings.AutoCombatMode = _modeBefore;
            CombatService.Random = _randomBefore;
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!_preexisting.Contains(go)) Object.Destroy(go);
        }

        private IEnumerator Boot(ClassId cls)
        {
            _boot = new GameObject("Boot").AddComponent<PrototypeBootstrap>();
            _boot.MonsterCount = 0;
            _boot.StartingClass = cls;
            yield return null;
        }

        private static PlayerController Player => PrototypeBootstrap.Player;
        private static PlayerProgression Progression => Player.GetComponent<PlayerProgression>();
        private static SkillCaster Caster => Player.GetComponent<SkillCaster>();
        private static Vector3 P => Player.transform.position;

        private static void ReachLevel(int level)
        {
            while (Progression.Level < level) Progression.GainExp(LevelCurve.ExpToNext(Progression.Level));
        }

        private static SkillData Real(ClassId cls, string id) =>
            System.Array.Find(DefaultContent.CreateClass(cls).Skills, s => s.Id == id);

        private Combatant Monster(Vector3 offset, float health = 1000000f)
        {
            var m = _boot.Spawner.SpawnAt(P + offset);
            m.GetComponent<MonsterController>().enabled = false;
            var stats = m.Stats;
            stats.MaxHealth = health;
            m.SetStats(stats);
            return m;
        }

        private static bool Has(Combatant c, StatusKind kind) => c.Status.Has(kind, Time.time);
        private static float Mag(Combatant c, StatusKind kind) => c.Status.Magnitude(kind, Time.time);

        // ---------- 각성 단계 ----------

        [UnityTest]
        public IEnumerator AwakeningSkill_StaysLocked_UntilTheSavedStageReachesIt_NoBookNeeded()
        {
            yield return Boot(ClassId.Bulwark);
            var stage1 = Real(ClassId.Bulwark, "bw_castle_descent");
            var stage2 = Real(ClassId.Bulwark, "bw_guardian_judgement");
            Caster.SetSkills(new[] { stage1, stage2 });
            ReachLevel(50);
            Caster.RefillMana();

            Assert.IsFalse(Caster.IsUnlocked(0), "Lv.50 but not awakened");
            Assert.AreEqual(CastResult.Locked, Caster.TryCast(0));

            Progression.Progress.Awakening = 1;
            Assert.IsTrue(Caster.IsUnlocked(0), "1차 각성: no skill book needed");
            Assert.IsFalse(Caster.IsUnlocked(1), "2차 skill still locked at stage 1");

            Progression.Progress.Awakening = 2;
            Assert.IsTrue(Caster.IsUnlocked(1));
        }

        [UnityTest]
        public IEnumerator AwakeningSkill_NeedsItsLevelToo()
        {
            yield return Boot(ClassId.Bulwark);
            Caster.SetSkills(new[] { Real(ClassId.Bulwark, "bw_castle_descent") });
            Progression.Progress.Awakening = 2;
            Assert.IsFalse(Caster.IsUnlocked(0), "Lv.1 < 30");
            ReachLevel(30);
            Assert.IsTrue(Caster.IsUnlocked(0));
        }

        [UnityTest]
        public IEnumerator AwakeningRequirement_AppliesEvenWithoutSkillBooks()
        {
            yield return Boot(ClassId.Bulwark);
            Progression.RequireSkillBooks = false;
            var skill = Real(ClassId.Bulwark, "bw_castle_descent");
            ReachLevel(30);
            Assert.IsFalse(Progression.IsUnlocked(skill));
            Assert.IsTrue(Progression.IsUnlocked(Real(ClassId.Bulwark, "bw_earth_rift")) == false, "Lv.70 skill still level-locked");
        }

        // ---------- 자동 사용 순서 ----------

        [UnityTest]
        public IEnumerator AutoOrder_PutsAwakeningSkillsFirst_RestKeepSlotOrder()
        {
            yield return Boot(ClassId.Tracker);
            Caster.SetSkills(DefaultContent.CreateClass(ClassId.Tracker).Skills);
            CollectionAssert.AreEqual(new[] { 5, 7, 0, 1, 2, 3, 4, 6, 8, 9 }, new List<int>(Caster.AutoOrder));
        }

        // ---------- 복합 효과 ----------

        [UnityTest]
        public IEnumerator CastleDescent_TauntsMonsters_AndCutsTheCastersDamageTaken()
        {
            yield return Boot(ClassId.Bulwark);
            var skill = Real(ClassId.Bulwark, "bw_castle_descent");
            Caster.SetSkills(new[] { skill });
            ReachLevel(30);
            Progression.Progress.Awakening = 1;
            Caster.RefillMana();
            var monster = Monster(new Vector3(2f, 0f, 0f));
            float before = monster.Health;

            Assert.AreEqual(CastResult.Success, Caster.TryCast(0));
            Assert.Less(monster.Health, before, "4.0 hit");
            Assert.IsTrue(Has(monster, StatusKind.Taunt));
            Assert.AreEqual(0.2f, Mag(Player.Self, StatusKind.DamageDown), 1e-4f);
            Assert.IsFalse(Has(monster, StatusKind.DamageDown), "the buff is the caster's");
            yield return null;
        }

        [UnityTest]
        public IEnumerator GuardianJudgement_GivesTheCasterReflect()
        {
            yield return Boot(ClassId.Bulwark);
            Caster.SetSkills(new[] { Real(ClassId.Bulwark, "bw_guardian_judgement") });
            ReachLevel(50);
            Progression.Progress.Awakening = 2;
            Caster.RefillMana();
            Monster(new Vector3(2f, 0f, 0f));
            Assert.AreEqual(CastResult.Success, Caster.TryCast(0));
            Assert.AreEqual(0.2f, Mag(Player.Self, StatusKind.Reflect), 1e-4f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Bloom_RaisesTheCastersAttackSpeed()
        {
            yield return Boot(ClassId.BladeDancer);
            Caster.SetSkills(new[] { Real(ClassId.BladeDancer, "bd_bloom") });
            ReachLevel(30);
            Progression.Progress.Awakening = 1;
            Caster.RefillMana();
            Monster(new Vector3(2f, 0f, 0f));
            float plain = CombatService.AttackInterval(Player.Self);
            Assert.AreEqual(CastResult.Success, Caster.TryCast(0));
            Assert.AreEqual(plain / 1.2f, CombatService.AttackInterval(Player.Self), 1e-4f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator StarEye_CutsCooldowns_ButNotItsOwn()
        {
            yield return Boot(ClassId.Astromancer);
            var eye = Real(ClassId.Astromancer, "as_star_eye");
            var probe = Real(ClassId.Astromancer, "as_meteor"); // 7 s
            Caster.SetSkills(new[] { eye, probe });
            ReachLevel(30);
            Progression.Progress.Awakening = 1;
            Caster.RefillMana();
            Monster(new Vector3(0f, 0f, 4f));

            Assert.AreEqual(CastResult.Success, Caster.TryCast(0));
            Assert.AreEqual(25f, Caster.CooldownRemaining(0), 0.3f, "its own cooldown is the plain 25 s");
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(CastResult.Success, Caster.TryCast(1));
            Assert.AreEqual(7f * 0.7f, Caster.CooldownRemaining(1), 0.3f, "later skills: −30%");
        }

        [UnityTest]
        public IEnumerator HunterInstinct_RaisesCritChance()
        {
            yield return Boot(ClassId.Tracker);
            Caster.SetSkills(new[] { Real(ClassId.Tracker, "tr_hunter_instinct") });
            ReachLevel(30);
            Progression.Progress.Awakening = 1;
            Caster.RefillMana();
            Monster(new Vector3(0f, 0f, 4f));
            float plain = CombatService.EffectiveAttack(Player.Self, null).CritChance;
            Assert.AreEqual(CastResult.Success, Caster.TryCast(0));
            Assert.AreEqual(plain + 0.15f, CombatService.EffectiveAttack(Player.Self, null).CritChance, 1e-4f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator WellAvatar_LeavesAFollowingWell_ForTwelveSeconds()
        {
            yield return Boot(ClassId.Wellkeeper);
            Caster.SetSkills(new[] { Real(ClassId.Wellkeeper, "wk_well_avatar") });
            ReachLevel(30);
            Progression.Progress.Awakening = 1;
            Caster.RefillMana();
            Monster(new Vector3(2f, 0f, 0f));

            Assert.AreEqual(CastResult.Success, Caster.TryCast(0));
            Assert.AreEqual(1, Caster.ActiveWells);
            Player.Teleport(P + new Vector3(8f, 0f, 0f));
            yield return null;
            yield return null;
            var zones = Object.FindObjectsByType<HealingWellZone>(FindObjectsSortMode.None);
            Assert.AreEqual(1, zones.Length);
            Assert.Less(CombatantRegistry.FlatDistance(zones[0].transform.position, P), 0.1f, "the well came along");
        }

        [UnityTest]
        public IEnumerator WellAvatar_WellHealsAllies_ByItsOwnMultiplier_NotTheDamageOne()
        {
            yield return Boot(ClassId.Wellkeeper);
            Caster.SetSkills(new[] { Real(ClassId.Wellkeeper, "wk_well_avatar") });
            ReachLevel(30);
            Progression.Progress.Awakening = 1;
            Caster.RefillMana();
            Monster(new Vector3(2f, 0f, 0f));
            float max = Player.Self.Stats.MaxHealth;
            Player.Self.ReceiveDamage(new DamageResult(Mathf.RoundToInt(max * 0.5f), false), null);
            CombatService.Heal(Player.Self, Player.Self, 0.25f); // measure one 0.25 heal
            float unit = Player.Self.Health - (max * 0.5f);
            float hurt = Player.Self.Health;
            Assert.Greater(unit, 0f);

            Caster.TryCast(0);
            yield return new WaitForSeconds(1.1f);
            float healed = Player.Self.Health - hurt;
            Assert.Greater(healed, unit * 0.9f, "the well heals");
            Assert.Less(healed, unit * 4f, "≈ 3 pulses of 0.25 — not the 3.0 damage multiplier");
        }

        [UnityTest]
        public IEnumerator TidalWave_HealsAlliesInsideTheWave()
        {
            yield return Boot(ClassId.Wellkeeper);
            Caster.SetSkills(new[] { Real(ClassId.Wellkeeper, "wk_tidal_wave") });
            ReachLevel(50);
            Progression.Progress.Awakening = 2;
            Caster.RefillMana();
            Monster(new Vector3(0f, 0f, 4f));
            float max = Player.Self.Stats.MaxHealth;
            Player.Self.ReceiveDamage(new DamageResult(Mathf.RoundToInt(max * 0.6f), false), null);
            float hurt = Player.Self.Health;
            Assert.AreEqual(CastResult.Success, Caster.TryCast(0));
            Assert.AreEqual(hurt + max * 0.15f, Player.Self.Health, 1.5f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator LifeWave_HealsTwentyPercent()
        {
            yield return Boot(ClassId.Wellkeeper);
            Caster.SetSkills(new[] { Real(ClassId.Wellkeeper, "wk_life_wave") });
            ReachLevel(70);
            Caster.RefillMana();
            Monster(new Vector3(2f, 0f, 0f));
            float max = Player.Self.Stats.MaxHealth;
            Player.Self.ReceiveDamage(new DamageResult(Mathf.RoundToInt(max * 0.6f), false), null);
            float hurt = Player.Self.Health;
            Assert.AreEqual(CastResult.Success, Caster.TryCast(0));
            Assert.AreEqual(hurt + max * 0.2f, Player.Self.Health, 1.5f);
            yield return null;
        }

        // ---------- 새 스킬 한 번씩 (실제 데이터) ----------

        [UnityTest]
        public IEnumerator GalaxyBurst_PushesNormalMonsters_ThreeMetres()
        {
            yield return Boot(ClassId.Astromancer);
            Caster.SetSkills(new[] { Real(ClassId.Astromancer, "as_galaxy_burst") });
            ReachLevel(70);
            Caster.RefillMana();
            var monster = Monster(new Vector3(0f, 0f, 2f));
            Vector3 from = monster.transform.position;
            Assert.AreEqual(CastResult.Success, Caster.TryCast(0));
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(3f, CombatantRegistry.FlatDistance(from, monster.transform.position), 0.4f);
        }

        [UnityTest]
        public IEnumerator StarlightVeil_BlinksAwayAndShields()
        {
            yield return Boot(ClassId.Astromancer);
            Caster.SetSkills(new[] { Real(ClassId.Astromancer, "as_starlight_veil") });
            ReachLevel(60);
            Caster.RefillMana();
            Monster(new Vector3(0f, 0f, 2f));
            Vector3 start = P;
            Assert.AreEqual(CastResult.Success, Caster.TryCast(0));
            Assert.AreEqual(6f, CombatantRegistry.FlatDistance(start, P), 0.3f);
            Assert.Greater(Player.Self.ShieldAmount, 0f);
            yield return null;
        }

        // ---------- 동료 AI 실제 시전 경로 ----------

        private Combatant Companion(ClassId cls, Vector3 at, params SkillData[] skills)
        {
            var data = DefaultContent.CreateClass(cls);
            var member = CharacterFactory.Create(data.Body, Team.Player, at, "동료");
            var progression = member.gameObject.AddComponent<PlayerProgression>();
            progression.EarnsExp = false;
            progression.Setup(data, new CharacterProgress { Level = 70, Awakening = CharacterProgress.AwakeningForLevel(70) });
            var ai = member.gameObject.AddComponent<CompanionController>();
            ai.Role = CompanionController.RoleFor(cls);
            ai.RangedBasicAttack = data.RangedBasicAttack;
            var caster = member.gameObject.AddComponent<SkillCaster>();
            caster.ReadKeyboard = false;
            caster.Mechanic = data.Mechanic;
            caster.SetSkills(skills.Length > 0 ? skills : data.Skills);
            caster.RefillMana();
            return member;
        }

        /// <summary>CompanionController → IsUsefulAgainst → TryCast: a 추적자 동료 with an enemy up close shoots and backs off (후방 돌진).</summary>
        [UnityTest]
        public IEnumerator Companion_CastsTheNewBackDash_ThroughItsOwnAI()
        {
            yield return Boot(ClassId.Bulwark);
            var shot = Real(ClassId.Tracker, "tr_retreat_shot");
            Vector3 at = new Vector3(20f, 0f, 0f);
            var archer = Companion(ClassId.Tracker, at, shot);
            var monster = _boot.Spawner.SpawnAt(at + new Vector3(0f, 0f, 3f));
            monster.GetComponent<MonsterController>().enabled = false;
            var stats = monster.Stats;
            stats.MaxHealth = 1000000f;
            monster.SetStats(stats);
            float before = monster.Health;
            yield return null;
            Vector3 start = archer.transform.position;

            yield return new WaitForSeconds(0.6f);

            var caster = archer.GetComponent<SkillCaster>();
            Assert.Greater(caster.CooldownRemaining(0), 5f, "the AI cast 후퇴 사격 (12 s cooldown running)");
            Assert.Less(monster.Health, before, "the shot landed");
            Assert.Greater(CombatantRegistry.FlatDistance(archer.transform.position, monster.transform.position), 5f, "and it backed away");
            Assert.Less(archer.transform.position.z, start.z - 2f, "away from the monster (south)");
        }

        /// <summary>A companion with the full 별자리술사 list opens with its 각성 스킬 (자동 사용 order), not the first slot.</summary>
        [UnityTest]
        public IEnumerator Companion_OpensWithItsAwakeningSkill()
        {
            yield return Boot(ClassId.Bulwark);
            Vector3 at = new Vector3(-20f, 0f, 0f);
            var mage = Companion(ClassId.Astromancer, at);
            var monster = _boot.Spawner.SpawnAt(at + new Vector3(0f, 0f, 4f));
            monster.GetComponent<MonsterController>().enabled = false;
            var stats = monster.Stats;
            stats.MaxHealth = 1000000f;
            monster.SetStats(stats);
            yield return new WaitForSeconds(0.25f);

            var caster = mage.GetComponent<SkillCaster>();
            int eye = System.Array.FindIndex(DefaultContent.CreateClass(ClassId.Astromancer).Skills, s => s.Id == "as_star_eye");
            Assert.Greater(caster.CooldownRemaining(eye), 20f, "별의 눈 (각성 1차) came first");
            Assert.AreEqual(0f, caster.CooldownRemaining(0), 0.01f, "별 새기기 (slot 1) waits");
            Assert.AreEqual(0.3f, Mag(mage, StatusKind.CooldownDown), 1e-4f);
        }

        /// <summary>샘지기 평타 사거리(5.5m) > 샘의 화신 반경(3.5m): 적이 5.5m에 있어도 자동 시전.</summary>
        [UnityTest]
        public IEnumerator Companion_Wellkeeper_CastsWellAvatar_WithEnemyAtBasicAttackRange()
        {
            yield return Boot(ClassId.Bulwark);
            Vector3 at = new Vector3(-20f, 0f, 0f);
            var keeper = Companion(ClassId.Wellkeeper, at);
            var monster = _boot.Spawner.SpawnAt(at + new Vector3(0f, 0f, 5.5f));
            monster.GetComponent<MonsterController>().enabled = false;
            var stats = monster.Stats;
            stats.MaxHealth = 1000000f;
            monster.SetStats(stats);
            yield return new WaitForSeconds(0.4f);

            var caster = keeper.GetComponent<SkillCaster>();
            int avatar = System.Array.FindIndex(DefaultContent.CreateClass(ClassId.Wellkeeper).Skills, s => s.Id == "wk_well_avatar");
            Assert.Greater(caster.CooldownRemaining(avatar), 20f, "샘의 화신 cast at 5.5m");
        }
    }
}
