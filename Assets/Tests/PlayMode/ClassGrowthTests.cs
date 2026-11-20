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
    public class ClassGrowthTests
    {
        private HashSet<GameObject> _preexisting;
        private PrototypeBootstrap _boot;
        private bool _autoCombatBefore;

        [SetUp]
        public void SetUp()
        {
            _preexisting = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            _autoCombatBefore = GameSettings.AutoCombat;
            GameSettings.AutoCombat = false; // keep the player still so tests control every action
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = new Vector3(5f, 1f, 5f);
        }

        [TearDown]
        public void TearDown()
        {
            GameSettings.AutoCombat = _autoCombatBefore;
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!_preexisting.Contains(go)) Object.Destroy(go);
        }

        private IEnumerator Boot(ClassId cls)
        {
            _boot = new GameObject("Boot").AddComponent<PrototypeBootstrap>();
            _boot.MonsterCount = 0;
            _boot.StartingClass = cls;
            yield return null; // Start runs
        }

        private static PlayerController Player => PrototypeBootstrap.Player;
        private static PlayerProgression Progression => Player.GetComponent<PlayerProgression>();
        private static SkillCaster Caster => Player.GetComponent<SkillCaster>();
        private static Vector3 PlayerPos => Player.transform.position;
        /// <summary>Levels up until every skill (Lv.1/3/5/8/12) is unlocked.</summary>
        /// <summary>Lv.12: every skill except the Lv.50 crowd-control one.</summary>
        private static void UnlockAllSkills() => ReachLevel(12);

        private static void ReachLevel(int level)
        {
            while (Progression.Level < level) Progression.GainExp(ProjectJ.Core.Growth.LevelCurve.ExpToNext(Progression.Level));
        }

        /// <summary>A still monster that survives high-level hits (status checks need it alive).</summary>
        private Combatant TankyMonster(Vector3 offset)
        {
            var m = StillMonster(offset);
            var stats = m.Stats;
            stats.MaxHealth = 1000000f;
            m.SetStats(stats);
            return m;
        }

        private Combatant StillMonster(Vector3 offset)
        {
            var m = _boot.Spawner.SpawnAt(PlayerPos + offset);
            m.GetComponent<MonsterController>().enabled = false;
            return m;
        }

        // ---------- growth ----------

        [UnityTest]
        public IEnumerator KillingMonster_GrantsExp()
        {
            yield return Boot(ClassId.BladeDancer);
            var monster = StillMonster(new Vector3(2f, 0f, 0f));
            CombatService.Hit(Player.Self, monster, 1000f);
            Assert.IsTrue(monster.IsDead);
            Assert.AreEqual(1, Progression.Level);
            Assert.AreEqual(monster.Data.ExpReward, Progression.Progress.Exp);
        }

        [UnityTest]
        public IEnumerator LevelUp_RaisesStats_HealsAndGrantsPoints()
        {
            yield return Boot(ClassId.BladeDancer);
            var before = Player.Self.Stats;
            Player.Self.ReceiveDamage(new DamageResult(100, false), null);
            int levelsUp = 0;
            Progression.LevelUp += _ => levelsUp++;

            Progression.GainExp(LevelCurve.ExpToNext(1));

            Assert.AreEqual(2, Progression.Level);
            Assert.AreEqual(1, levelsUp);
            Assert.Greater(Player.Self.Stats.MaxHealth, before.MaxHealth);
            Assert.Greater(Player.Self.Stats.Attack, before.Attack);
            Assert.AreEqual(Player.Self.Stats.MaxHealth, Player.Self.Health);
            Assert.AreEqual(LevelCurve.StatPointsPerLevel, Progression.Progress.FreePoints);
        }

        [UnityTest]
        public IEnumerator AllocatingStrength_RaisesAttack()
        {
            yield return Boot(ClassId.BladeDancer);
            Progression.GainExp(LevelCurve.ExpToNext(1));
            float attack = Player.Self.Stats.Attack;
            Assert.IsTrue(Progression.TryAllocate(PrimaryStat.Strength));
            Assert.Greater(Player.Self.Stats.Attack, attack);
        }

        [UnityTest]
        public IEnumerator LockedSkill_ReturnsLocked_WithoutCooldown()
        {
            yield return Boot(ClassId.BladeDancer);
            StillMonster(new Vector3(1.5f, 0f, 0f));
            Assert.IsFalse(Caster.IsUnlocked(2));
            Assert.AreEqual(CastResult.Locked, Caster.TryCast(2));
            Assert.AreEqual(0f, Caster.CooldownFraction(2));
        }

        [UnityTest]
        public IEnumerator SwitchClass_SpawnsNewClass_AndKeepsEachClassLevel()
        {
            yield return Boot(ClassId.BladeDancer);
            Progression.GainExp(LevelCurve.ExpToNext(1)); // BD → Lv.2
            var oldPlayer = Player;
            PlayerController spawned = null;
            PrototypeBootstrap.PlayerSpawned += p => spawned = p;

            _boot.SwitchClass(ClassId.Tracker);
            yield return null;

            Assert.AreSame(Player, spawned);
            Assert.AreNotSame(oldPlayer, Player);
            Assert.IsTrue(oldPlayer == null, "old player destroyed");
            Assert.AreEqual(ClassId.Tracker, Progression.Class.Id);
            Assert.AreEqual(1, Progression.Level);
            Assert.IsTrue(Player.RangedBasicAttack);
            Assert.AreEqual(1, CountPlayers());

            _boot.SwitchClass(ClassId.BladeDancer);
            yield return null;
            Assert.AreEqual(2, Progression.Level);
        }

        private static int CountPlayers()
        {
            int n = 0;
            foreach (var c in CombatantRegistry.Combatants) if (c.Team == Team.Player) n++;
            return n;
        }

        // ---------- 방벽수 ----------

        [UnityTest]
        public IEnumerator Bulwark_ShieldBash_NoStun_Lv50SubjugateStuns()
        {
            yield return Boot(ClassId.Bulwark);
            var monster = TankyMonster(new Vector3(1.5f, 0f, 0f));
            Assert.AreEqual(CastResult.Success, Caster.TryCast(0));
            Assert.IsFalse(monster.Status.Has(StatusKind.Stun, Time.time), "Lv.1 방패강타 has no stun any more");
            Assert.Less(monster.Health, monster.Stats.MaxHealth);

            Assert.AreEqual(CastResult.Locked, Caster.TryCast(5), "성채 진압 needs Lv.50");
            ReachLevel(50);
            Assert.AreEqual(CastResult.Success, Caster.TryCast(5));
            Assert.IsTrue(monster.Status.Has(StatusKind.Stun, Time.time));
        }

        [UnityTest]
        public IEnumerator Bulwark_Shield_AbsorbsDamage()
        {
            yield return Boot(ClassId.Bulwark);
            UnlockAllSkills();
            var monster = StillMonster(new Vector3(1.5f, 0f, 0f));
            Assert.AreEqual(CastResult.Success, Caster.TryCast(1));
            float shield = Player.Self.ShieldAmount;
            Assert.Greater(shield, 0f);

            float hp = Player.Self.Health;
            CombatService.Hit(monster, Player.Self, 1f);
            Assert.AreEqual(hp, Player.Self.Health, "shield should soak a small hit");
            Assert.Less(Player.Self.ShieldAmount, shield);
        }

        [UnityTest]
        public IEnumerator Bulwark_DamageFillsGuard_RetributionConsumesIt()
        {
            yield return Boot(ClassId.Bulwark);
            UnlockAllSkills();
            var monster = StillMonster(new Vector3(1.5f, 0f, 0f));
            Player.Self.ReceiveDamage(new DamageResult(60, false), monster);
            Assert.Greater(Caster.Guard.Value, 0f);

            Assert.AreEqual(CastResult.Success, Caster.TryCast(2));
            Assert.AreEqual(0f, Caster.Guard.Value);
            Assert.Less(monster.Health, monster.Stats.MaxHealth);
        }

        // ---------- 별자리술사 ----------

        [UnityTest]
        public IEnumerator Astromancer_ConstellationNeedsTwoStars_ThenHitsAndClears()
        {
            yield return Boot(ClassId.Astromancer);
            UnlockAllSkills();
            var monster = StillMonster(new Vector3(4f, 0f, 0f));

            Assert.AreEqual(CastResult.NoTarget, Caster.TryCast(2));
            Assert.AreEqual(CastResult.Success, Caster.TryCast(0));
            Assert.AreEqual(1, Caster.Stars.Count);
            Assert.AreEqual(CastResult.Success, Caster.TryCast(1));
            Assert.AreEqual(2, Caster.Stars.Count);

            // The star skills may have killed the first monster (crit); use a fresh one on the star spot.
            var target = StillMonster(new Vector3(4f, 0f, 0f));
            Assert.AreEqual(CastResult.Success, Caster.TryCast(2));
            Assert.Less(target.Health, target.Stats.MaxHealth);
            Assert.AreEqual(0, Caster.Stars.Count);
        }

        // ---------- 추적자 ----------

        [UnityTest]
        public IEnumerator Tracker_Mark_IsAppliedBySelf()
        {
            yield return Boot(ClassId.Tracker);
            var monster = StillMonster(new Vector3(5f, 0f, 0f));
            Assert.AreEqual(CastResult.Success, Caster.TryCast(0));
            Assert.AreSame(Player.Self, monster.Status.Source(StatusKind.Mark, Time.time));
            float baseCrit = Player.Self.Stats.CritChance;
            Assert.Greater(CombatService.EffectiveAttack(Player.Self, monster).CritChance, baseCrit);
        }

        [UnityTest]
        public IEnumerator Tracker_Trap_Springs_OnlyLv50SnareRoots()
        {
            yield return Boot(ClassId.Tracker);
            UnlockAllSkills();
            var monster = TankyMonster(new Vector3(4f, 0f, 0f));
            Assert.AreEqual(CastResult.Success, Caster.TryCast(1));
            Assert.AreEqual(1, Caster.ActiveTraps);
            yield return new WaitForSeconds(0.5f); // arm delay 0.3s
            Assert.Less(monster.Health, monster.Stats.MaxHealth);
            Assert.IsFalse(monster.Status.Has(StatusKind.Root, Time.time), "가시 덫 only damages");
            Assert.AreEqual(0, Caster.ActiveTraps);

            ReachLevel(50);
            Assert.AreEqual(CastResult.Success, Caster.TryCast(5));
            yield return new WaitForSeconds(0.5f);
            Assert.IsTrue(monster.Status.Has(StatusKind.Root, Time.time), "속박 올가미 roots");
        }

        [UnityTest]
        public IEnumerator Tracker_PiercingShot_HitsMonstersInLine()
        {
            yield return Boot(ClassId.Tracker);
            UnlockAllSkills();
            var near = StillMonster(new Vector3(2f, 0f, 0f));
            var far = StillMonster(new Vector3(6f, 0f, 0f));
            Assert.AreEqual(CastResult.Success, Caster.TryCast(2));
            Assert.Less(near.Health, near.Stats.MaxHealth);
            Assert.Less(far.Health, far.Stats.MaxHealth);
        }

        // ---------- 샘지기 ----------

        [UnityTest]
        public IEnumerator Wellkeeper_Well_HealsAllyInside()
        {
            yield return Boot(ClassId.Wellkeeper);
            UnlockAllSkills();
            Player.Self.ReceiveDamage(new DamageResult(150, false), null);
            float hp = Player.Self.Health;
            Assert.AreEqual(CastResult.Success, Caster.TryCast(1));
            yield return new WaitForSeconds(0.6f);
            Assert.Greater(Player.Self.Health, hp);
            Assert.AreEqual(1, Caster.ActiveWells);
        }

        [UnityTest]
        public IEnumerator Wellkeeper_Blessing_HealsAndBuffsAttack()
        {
            yield return Boot(ClassId.Wellkeeper);
            UnlockAllSkills();
            Player.Self.ReceiveDamage(new DamageResult(100, false), null);
            float hp = Player.Self.Health;
            int blessing = -1;
            for (int i = 0; i < Caster.Skills.Count; i++) if (Caster.Skills[i].Id == "wk_blessing") blessing = i;
            Assert.GreaterOrEqual(blessing, 0);
            Assert.AreEqual(CastResult.Success, Caster.TryCast(blessing));
            Assert.Greater(Player.Self.Health, hp);
            Assert.IsTrue(Player.Self.Status.Has(StatusKind.AttackUp, Time.time));
            Assert.Greater(CombatService.EffectiveAttack(Player.Self, null).Attack, Player.Self.Stats.Attack);
        }

        // ---------- shared ----------

        [UnityTest]
        public IEnumerator RootedMonster_DoesNotMove()
        {
            yield return Boot(ClassId.BladeDancer);
            var monster = _boot.Spawner.SpawnAt(PlayerPos + new Vector3(4f, 0f, 0f)); // AI on: would chase
            monster.Status.Apply(StatusKind.Root, Time.time, 5f);
            Vector3 start = monster.transform.position;
            yield return new WaitForSeconds(0.5f);
            Assert.Less(CombatantRegistry.FlatDistance(start, monster.transform.position), 0.05f);
        }
    }
}
