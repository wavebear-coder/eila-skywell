using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectJ.Core.Combat;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProjectJ.Tests.PlayMode
{
    /// <summary>직업 보정: 방벽수 · 샘지기의 몬스터 대상 피해 배율과 PvP 중 회복 · 보호막 감소.</summary>
    public class ClassBalanceTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _spawned) if (go != null) Object.Destroy(go);
            _spawned.Clear();
        }

        private Combatant Make(Team team, float z)
        {
            var go = new GameObject(team.ToString());
            _spawned.Add(go);
            go.transform.position = new Vector3(HuntingGrounds.PvpZonesFromX + 10f, 0f, z);
            var c = go.AddComponent<Combatant>();
            c.Initialize(null, team);
            c.SetStats(new CombatStats
            {
                MaxHealth = 10000f, Attack = 100f, CritMultiplier = 1.5f, MoveSpeed = 4f, AttackRange = 2f, AttackInterval = 1f,
            });
            return c;
        }

        private static int Taken(Combatant target, Combatant source)
        {
            float before = target.Health;
            target.ReceiveDamage(new DamageResult(1000, false), source);
            return Mathf.RoundToInt(before - target.Health);
        }

        [UnityTest]
        public IEnumerator MonsterDamage_ByClassAndLevel_NeverAgainstCharacters()
        {
            yield return null;
            var me = Make(Team.Player, 0f);
            var monster = Make(Team.Monster, 1f);
            var rival = Make(Team.Rival, 2f);

            me.SetClassBalance(ClassId.Bulwark, 30);
            Assert.AreEqual(1000, Taken(monster, me));
            me.SetClassBalance(ClassId.Bulwark, 31);
            Assert.AreEqual(1400, Taken(monster, me));
            monster.IsBoss = true;
            Assert.AreEqual(1250, Taken(monster, me), "보스");
            monster.IsBoss = false;
            Assert.AreEqual(700, Taken(rival, me), "PvP");
            me.SetClassBalance(ClassId.Wellkeeper, 20);
            Assert.AreEqual(1000, Taken(monster, me));
            Assert.AreEqual(700, Taken(rival, me), "PvP 전 레벨");
            me.SetClassBalance(ClassId.Wellkeeper, 21);
            Assert.AreEqual(1200, Taken(monster, me));
            me.SetClassBalance(ClassId.Tracker, 90);
            Assert.AreEqual(1000, Taken(monster, me));
            Assert.AreEqual(1000, Taken(rival, me), "other classes");
            me.SetClassBalance(ClassId.Bulwark, 90);
            rival.Execute(me);
            Assert.IsTrue(rival.IsDead, "즉사 is not scaled");
        }

        [UnityTest]
        public IEnumerator PvpSustain_CutsHealingAndShields_ButNotPotions()
        {
            yield return null;
            var me = Make(Team.Player, 10f);
            var rival = Make(Team.Rival, 11f);
            me.SetClassBalance(ClassId.Wellkeeper, 1);
            me.ReceiveDamage(new DamageResult(5000, false), null);
            me.AddShield(400f, 30f);
            Assert.AreEqual(1000, me.Heal(1000f, me), "full outside PvP");
            Assert.AreEqual(400f, me.ShieldAmount, 1e-3f);

            CombatService.Hit(me, rival, 0.01f);
            Assert.IsTrue(me.InPvp);
            Assert.IsTrue(rival.InPvp);
            Assert.AreEqual(100f, me.ShieldAmount, 1e-3f, "보호막 raised before the fight");
            Assert.AreEqual(250, me.Heal(1000f, me));
            Assert.AreEqual(1000, me.Heal(1000f, me, potion: true));
            Assert.AreEqual(50f, me.AddShield(200f, 30f), 1e-3f);
            float before = me.Health;
            me.Regenerate(200f);
            Assert.AreEqual(before + 50f, me.Health, 1e-2f, "흡혈 · 재생");

            me.SetClassBalance(ClassId.Bulwark, 1);
            Assert.AreEqual(500, me.Heal(1000f, me), "방벽수 ×0.5");
            me.SetClassBalance(ClassId.Tracker, 1);
            Assert.AreEqual(500, me.Heal(500f, me), "other classes");
        }
    }
}
