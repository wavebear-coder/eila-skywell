using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectJ.Core.Combat;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProjectJ.Tests.PlayMode
{
    /// <summary>자동 추적: 대상과 일직선상의 장애물에 막혀도 옆으로 돌아 도달한다.</summary>
    public class AutoChaseTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            foreach (var go in _spawned) if (go != null) Object.Destroy(go);
            _spawned.Clear();
        }

        private GameObject Track(GameObject go)
        {
            _spawned.Add(go);
            return go;
        }

        private static void Setup(Combatant c, Team team)
        {
            c.Initialize(null, team);
            c.SetStats(new CombatStats
            {
                MaxHealth = 100000f, Attack = 1f, CritMultiplier = 1.5f, MoveSpeed = 4f, AttackRange = 1.7f, AttackInterval = 1f,
            });
        }

        [UnityTest]
        public IEnumerator BodyStraightAhead_IsSteppedAround()
        {
            Time.captureDeltaTime = 0.05f;
            var origin = new Vector3(HuntingGrounds.PvpZonesFromX + 100f, 0f, 100f);
            var ground = Track(GameObject.CreatePrimitive(PrimitiveType.Plane));
            ground.transform.position = origin;
            var blocker = Track(GameObject.CreatePrimitive(PrimitiveType.Capsule));
            blocker.transform.position = origin + new Vector3(0f, 1f, 1f);

            var target = Track(new GameObject("Target")).AddComponent<Combatant>();
            target.transform.position = origin + new Vector3(0f, 0f, 5f);
            Setup(target, Team.Monster);

            var go = Track(new GameObject("Player"));
            go.transform.position = origin;
            var body = go.AddComponent<CharacterController>();
            body.center = new Vector3(0f, 1f, 0f);
            var player = go.AddComponent<PlayerController>();
            Setup(player.Self, Team.Player);
            yield return null;
            Assert.IsTrue(player.Engage(target));

            for (float t = 0f; t < 6f && CombatantRegistry.FlatDistance(go.transform.position, target.transform.position) > 1.7f; t += Time.deltaTime)
                yield return null;

            Assert.LessOrEqual(CombatantRegistry.FlatDistance(go.transform.position, target.transform.position), 1.7f);
        }
    }
}
