using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectJ.Core.Combat;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProjectJ.Tests.PlayMode
{
    /// <summary>순례 단련: 공격력 · 방어력 · 최대 HP +x%는 필드 몬스터 상대로만 — 보스 · PvP에는 적용되지 않는다.</summary>
    public class TrainingFieldTests
    {
        private sealed class FixedRandom : IRandomSource
        {
            public float NextFloat() => 0.5f; // no variance swing, no crit, no miss
        }

        private readonly List<GameObject> _spawned = new List<GameObject>();
        private IRandomSource _randomBefore;

        [SetUp]
        public void SetUp()
        {
            _randomBefore = CombatService.Random;
            CombatService.Random = new FixedRandom();
        }

        [TearDown]
        public void TearDown()
        {
            CombatService.Random = _randomBefore;
            foreach (var go in _spawned) if (go != null) Object.Destroy(go);
            _spawned.Clear();
        }

        private Combatant Make(Team team, float z, float attack, float defense)
        {
            var go = new GameObject(team.ToString());
            _spawned.Add(go);
            go.transform.position = new Vector3(HuntingGrounds.PvpZonesFromX + 10f, 0f, z);
            var c = go.AddComponent<Combatant>();
            c.Initialize(null, team);
            c.IsFieldMonster = team == Team.Monster;
            c.SetStats(new CombatStats
            {
                MaxHealth = 1_000_000f, Attack = attack, Defense = defense, CritMultiplier = 1.5f, MoveSpeed = 4f, AttackRange = 2f, AttackInterval = 1f,
            });
            return c;
        }

        private static int Dealt(Combatant attacker, Combatant target)
        {
            target.HealToFull();
            float before = target.Health;
            CombatService.Hit(attacker, target, 1f, HitKind.Basic);
            return Mathf.RoundToInt(before - target.Health);
        }

        [UnityTest]
        public IEnumerator TrainedAttack_BoostsOnlyNonBossMonsters()
        {
            yield return null;
            var me = Make(Team.Player, 0f, 1000f, 0f);
            var monster = Make(Team.Monster, 1f, 10f, 0f);
            var boss = Make(Team.Monster, 2f, 10f, 0f);
            boss.IsBoss = true;
            var rival = Make(Team.Rival, 3f, 10f, 0f);

            int baseMonster = Dealt(me, monster), baseBoss = Dealt(me, boss), baseRival = Dealt(me, rival);
            Assert.Greater(baseMonster, 0);

            me.SetFieldTraining(100);
            Assert.AreEqual(0.1f, me.TrainBonus, 1e-5f);
            int trained = Dealt(me, monster);
            Assert.AreEqual(baseMonster * 1.1f, trained, baseMonster * 0.01f, "+10% vs 필드 몬스터");
            Assert.AreEqual(baseBoss, Dealt(me, boss), "보스 제외");
            Assert.AreEqual(baseRival, Dealt(me, rival), "PvP 제외");
        }

        [UnityTest]
        public IEnumerator TrainedDefenseAndHp_ReduceDamageOnlyFromNonBossMonsters()
        {
            yield return null;
            var me = Make(Team.Player, 0f, 10f, 200f);
            var monster = Make(Team.Monster, 1f, 1000f, 0f);
            var boss = Make(Team.Monster, 2f, 1000f, 0f);
            boss.IsBoss = true;
            var rival = Make(Team.Rival, 3f, 1000f, 0f);

            int baseMonster = Dealt(monster, me), baseBoss = Dealt(boss, me), baseRival = Dealt(rival, me);
            Assert.Greater(baseMonster, 0);

            me.SetFieldTraining(100);
            int trained = Dealt(monster, me);
            Assert.Less(trained, baseMonster * 0.92f, "방어력 +10%와 최대 HP +10%가 합쳐 8% 넘게 줄인다");
            Assert.Greater(trained, baseMonster * 0.7f, "과도한 감소 방지");
            Assert.AreEqual(baseBoss, Dealt(boss, me), "보스 제외");
            Assert.AreEqual(baseRival, Dealt(rival, me), "PvP 제외");
        }

        [UnityTest]
        public IEnumerator Training_DoesNotApplyToInstanceMonsters_RaidAddsAndDungeon()
        {
            yield return null;
            var me = Make(Team.Player, 0f, 1000f, 200f);
            var field = Make(Team.Monster, 1f, 1000f, 0f);
            var instance = Make(Team.Monster, 2f, 1000f, 0f);
            instance.IsFieldMonster = false; // 레이드 쫄 · 펫 던전 일반 몬스터와 같은 상태

            int atkField = Dealt(me, field), atkInstance = Dealt(me, instance);
            int defField = Dealt(field, me), defInstance = Dealt(instance, me);
            me.SetFieldTraining(100);
            Assert.Greater(Dealt(me, field), atkField, "필드 몬스터는 강화");
            Assert.AreEqual(atkInstance, Dealt(me, instance), "인스턴스 몬스터 공격 보정 제외");
            Assert.Less(Dealt(field, me), defField, "필드 몬스터 피해는 감소");
            Assert.AreEqual(defInstance, Dealt(instance, me), "인스턴스 몬스터 피해 보정 제외");
        }

        [UnityTest]
        public IEnumerator Training_Zero_ChangesNothing_AndIsClamped()
        {
            yield return null;
            var me = Make(Team.Player, 0f, 1000f, 0f);
            var monster = Make(Team.Monster, 1f, 10f, 0f);
            int baseMonster = Dealt(me, monster);
            me.SetFieldTraining(0);
            Assert.AreEqual(baseMonster, Dealt(me, monster));
            me.SetFieldTraining(9999);
            Assert.AreEqual(0.1f, me.TrainBonus, 1e-5f, "단계 100에서 멈춤");
        }
    }
}
