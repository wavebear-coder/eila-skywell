using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ProjectJ.Tests.PlayMode
{
    public class PrototypeCombatTests
    {
        private HashSet<GameObject> _preexisting;
        private PrototypeBootstrap _boot;
        private bool _autoCombatBefore;

        [SetUp]
        public void SetUp()
        {
            _preexisting = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            _autoCombatBefore = GameSettings.AutoCombat;
            GameSettings.AutoCombat = true;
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

        private IEnumerator Boot(int monsters)
        {
            _boot = new GameObject("Boot").AddComponent<PrototypeBootstrap>();
            _boot.MonsterCount = monsters;
            yield return null; // Start runs
        }

        private Vector3 PlayerPos => PrototypeBootstrap.Player.transform.position;

        /// <summary>Levels the player to 5 so every skill slot is unlocked.</summary>
        private static void UnlockAllSkills() => PrototypeBootstrap.Player.GetComponent<PlayerProgression>().GainExp(ProjectJ.Core.Growth.LevelCurve.ExpToNext(1) + ProjectJ.Core.Growth.LevelCurve.ExpToNext(2) + ProjectJ.Core.Growth.LevelCurve.ExpToNext(3) + ProjectJ.Core.Growth.LevelCurve.ExpToNext(4));

        [UnityTest]
        public IEnumerator Bootstrap_SpawnsPlayerMonstersAndCamera()
        {
            yield return Boot(3);
            Assert.IsNotNull(PrototypeBootstrap.Player);
            Assert.IsNotNull(PrototypeBootstrap.Player.GetComponent<SkillCaster>());
            Assert.AreEqual(3, _boot.Spawner.Units.Count);
            Assert.IsNotNull(Camera.main);
            Assert.AreEqual(PrototypeBootstrap.Player.transform, Camera.main.GetComponent<QuarterViewCamera>().Target);
        }

        [UnityTest]
        public IEnumerator Player_AutoAttacksAdjacentMonster()
        {
            yield return Boot(0);
            var monster = _boot.Spawner.SpawnAt(PlayerPos + new Vector3(1.2f, 0f, 0f));
            float start = monster.Health;
            yield return new WaitForSeconds(1.5f);
            Assert.Less(monster.Health, start);
        }

        [UnityTest]
        public IEnumerator Player_AutoChasesMonsterWithinRange()
        {
            yield return Boot(0);
            var monster = _boot.Spawner.SpawnAt(PlayerPos + new Vector3(5f, 0f, 0f));
            monster.GetComponent<MonsterController>().enabled = false; // stand still
            yield return new WaitForSeconds(1.5f);
            float d = CombatantRegistry.FlatDistance(PlayerPos, monster.transform.position);
            Assert.LessOrEqual(d, PrototypeBootstrap.Player.Self.Stats.AttackRange + 0.3f);
        }

        private static bool AnySkillOnCooldown(SkillCaster caster)
        {
            for (int i = 0; i < caster.Skills.Count; i++)
                if (caster.CooldownFraction(i) > 0f) return true;
            return false;
        }

        [Test]
        public void AutoCombatButton_CyclesAuto_ThenBasicOnly_ThenOff()
        {
            var before = GameSettings.AutoCombatMode;
            try
            {
                GameSettings.AutoCombatMode = AutoCombatMode.Off;
                var seen = new List<AutoCombatMode>();
                for (int i = 0; i < 3; i++)
                {
                    GameSettings.AutoCombatMode = GameSettings.NextAutoCombatMode(GameSettings.AutoCombatMode);
                    seen.Add(GameSettings.AutoCombatMode);
                }
                CollectionAssert.AreEqual(new[] { AutoCombatMode.Full, AutoCombatMode.BasicOnly, AutoCombatMode.Off }, seen);
                GameSettings.AutoCombatMode = AutoCombatMode.Full;
                Assert.IsTrue(GameSettings.AutoCombat);
                Assert.IsTrue(GameSettings.AutoSkills);
                GameSettings.AutoCombatMode = AutoCombatMode.BasicOnly;
                Assert.IsTrue(GameSettings.AutoCombat);
                Assert.IsFalse(GameSettings.AutoSkills);
            }
            finally
            {
                GameSettings.AutoCombatMode = before;
            }
        }

        [UnityTest]
        public IEnumerator AutoMode_CastsReadySkills_BasicOnlyMode_DoesNot()
        {
            GameSettings.AutoCombatMode = AutoCombatMode.BasicOnly;
            yield return Boot(0);
            UnlockAllSkills();
            var caster = PrototypeBootstrap.Player.GetComponent<SkillCaster>();
            var monster = _boot.Spawner.SpawnAt(PlayerPos + new Vector3(1.2f, 0f, 0f));
            monster.GetComponent<MonsterController>().enabled = false;
            var tough = monster.Stats;
            tough.MaxHealth = 100000f;
            monster.SetStats(tough);
            monster.Revive();
            yield return new WaitForSeconds(1.5f);
            Assert.Less(monster.Health, monster.Stats.MaxHealth, "평타만: still basic-attacks");
            Assert.IsFalse(AnySkillOnCooldown(caster), "평타만: no automatic skills");

            GameSettings.AutoCombatMode = AutoCombatMode.Full;
            yield return new WaitForSeconds(1.5f);
            Assert.IsTrue(AnySkillOnCooldown(caster), "AUTO: casts skills when ready");
        }

        [UnityTest]
        public IEnumerator Player_WithAutoCombatOff_NeitherChasesNorAttacks()
        {
            GameSettings.AutoCombat = false;
            yield return Boot(0);
            Vector3 start = PlayerPos;
            var near = _boot.Spawner.SpawnAt(PlayerPos + new Vector3(1.2f, 0f, 0f));
            var far = _boot.Spawner.SpawnAt(PlayerPos + new Vector3(-5f, 0f, 0f));
            near.GetComponent<MonsterController>().enabled = false;
            far.GetComponent<MonsterController>().enabled = false;
            yield return new WaitForSeconds(1.5f);

            Assert.AreEqual(near.Stats.MaxHealth, near.Health);
            Assert.Less(CombatantRegistry.FlatDistance(start, PlayerPos), 0.05f);
            Assert.IsNull(PrototypeBootstrap.Player.CurrentTarget);

            // Skills still work manually.
            UnlockAllSkills();
            Assert.AreEqual(CastResult.Success, PrototypeBootstrap.Player.GetComponent<SkillCaster>().TryCast(1));
            Assert.Less(near.Health, near.Stats.MaxHealth);
        }

        [UnityTest]
        public IEnumerator AttackButtonHeld_WithAutoCombatOff_ChasesAndAttacks()
        {
            GameSettings.AutoCombat = false;
            yield return Boot(0);
            var monster = _boot.Spawner.SpawnAt(PlayerPos + new Vector3(4f, 0f, 0f));
            monster.GetComponent<MonsterController>().enabled = false;
            var player = PrototypeBootstrap.Player;

            player.AttackOverride = true;
            yield return new WaitForSeconds(1.5f);
            Assert.Less(monster.Health, monster.Stats.MaxHealth);

            player.AttackOverride = false;
            yield return null;
            float hp = monster.Health;
            Vector3 pos = PlayerPos;
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(hp, monster.Health, "released button must stop attacking");
            Assert.Less(CombatantRegistry.FlatDistance(pos, PlayerPos), 0.05f);
        }

        [UnityTest]
        public IEnumerator CircleSkill_HitsMonsterInRadius_AndStartsCooldown()
        {
            yield return Boot(0);
            var monster = _boot.Spawner.SpawnAt(PlayerPos + new Vector3(1.5f, 0f, 0f));
            monster.GetComponent<MonsterController>().enabled = false;
            var caster = PrototypeBootstrap.Player.GetComponent<SkillCaster>();
            UnlockAllSkills();
            float start = monster.Health;

            Assert.AreEqual(CastResult.Success, caster.TryCast(1));
            Assert.Less(monster.Health, start);
            Assert.AreEqual(CastResult.OnCooldown, caster.TryCast(1));
        }

        [UnityTest]
        public IEnumerator Finisher_WithNoTarget_FailsWithoutCooldown()
        {
            yield return Boot(0);
            var caster = PrototypeBootstrap.Player.GetComponent<SkillCaster>();
            UnlockAllSkills();
            Assert.AreEqual(CastResult.NoTarget, caster.TryCast(2));
            Assert.AreEqual(0f, caster.CooldownFraction(2));
        }

        [UnityTest]
        public IEnumerator DashSkill_MovesPlayerAndHitsMonsterOnPath()
        {
            yield return Boot(0);
            var player = PrototypeBootstrap.Player;
            var monster = _boot.Spawner.SpawnAt(PlayerPos + new Vector3(0f, 0f, 2.5f));
            monster.GetComponent<MonsterController>().enabled = false;
            player.Self.Facing = Vector3.forward;
            Vector3 before = PlayerPos;
            float start = monster.Health;

            Assert.AreEqual(CastResult.Success, player.GetComponent<SkillCaster>().TryCast(0));
            yield return new WaitForSeconds(0.4f);

            Assert.Greater(CombatantRegistry.FlatDistance(before, PlayerPos), 1f);
            Assert.Less(monster.Health, start);
        }

        [UnityTest]
        public IEnumerator Monster_RespawnsAfterDeath()
        {
            yield return Boot(0);
            _boot.Spawner.RespawnDelay = 0.2f;
            var monster = _boot.Spawner.SpawnAt(PlayerPos + new Vector3(20f, 0f, 0f));
            monster.ReceiveDamage(new ProjectJ.Core.Combat.DamageResult(99999, false), null);
            Assert.IsTrue(monster.IsDead);
            yield return new WaitForSeconds(0.5f);
            Assert.IsFalse(monster.IsDead);
            Assert.AreEqual(monster.Stats.MaxHealth, monster.Health);
        }
    }
}
