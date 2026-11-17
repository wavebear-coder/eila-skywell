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

        [SetUp]
        public void SetUp()
        {
            _preexisting = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = new Vector3(5f, 1f, 5f);
        }

        [TearDown]
        public void TearDown()
        {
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

        [UnityTest]
        public IEnumerator CircleSkill_HitsMonsterInRadius_AndStartsCooldown()
        {
            yield return Boot(0);
            var monster = _boot.Spawner.SpawnAt(PlayerPos + new Vector3(1.5f, 0f, 0f));
            monster.GetComponent<MonsterController>().enabled = false;
            var caster = PrototypeBootstrap.Player.GetComponent<SkillCaster>();
            float start = monster.Health;

            Assert.AreEqual(CastResult.Success, caster.TryCast(1));
            Assert.Less(monster.Health, start);
            Assert.AreEqual(CastResult.OnCooldown, caster.TryCast(1));
            Assert.AreEqual(1, caster.ComboStage);
        }

        [UnityTest]
        public IEnumerator Finisher_WithNoTarget_FailsWithoutCooldown()
        {
            yield return Boot(0);
            var caster = PrototypeBootstrap.Player.GetComponent<SkillCaster>();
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
