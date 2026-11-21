using System.Collections;
using NUnit.Framework;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Items;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProjectJ.Tests.PlayMode
{
    /// <summary>Special options in real hits: 일반 공격/스킬 피해 bonuses, 받는 피해 감소 and 흡혈 (basic attacks only).</summary>
    public class ItemOptionCombatTests
    {
        private sealed class FixedRandom : IRandomSource
        {
            private readonly float _v;
            public FixedRandom(float v) => _v = v;
            public float NextFloat() => _v;
        }

        private IRandomSource _before;
        private readonly System.Collections.Generic.List<GameObject> _spawned = new System.Collections.Generic.List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            _before = CombatService.Random;
            CombatService.Random = new FixedRandom(0.99f); // no crit, no miss, fixed variance
        }

        [TearDown]
        public void TearDown()
        {
            CombatService.Random = _before;
            foreach (var go in _spawned) if (go != null) Object.Destroy(go);
            _spawned.Clear();
        }

        private Combatant Make(string name, Team team, Vector3 at, CombatStats stats)
        {
            var go = new GameObject(name);
            _spawned.Add(go);
            go.transform.position = at;
            var c = go.AddComponent<Combatant>();
            c.Initialize(null, team);
            c.SetStats(stats);
            return c;
        }

        private static CombatStats Base => new CombatStats
        {
            MaxHealth = 100000f, Attack = 100f, Defense = 0f, CritChance = 0f, CritMultiplier = 1.5f,
            MoveSpeed = 4f, AttackRange = 2f, AttackInterval = 1f,
        };

        [UnityTest]
        public IEnumerator BasicAndSkillBonuses_DamageReduction_AndLifestealOnBasicOnly()
        {
            yield return null;
            var bonusStats = Base;
            bonusStats.BasicAttackDamage = 0.5f;
            bonusStats.SkillDamage = 0.2f;
            bonusStats.Lifesteal = 0.1f;
            var plainAttacker = Make("Plain", Team.Player, new Vector3(40f, 0f, 38f), Base);
            var attacker = Make("Geared", Team.Player, new Vector3(40f, 0f, 40f), bonusStats);
            var defender = Make("Target", Team.Monster, new Vector3(41f, 0f, 40f), Base);

            float hp = defender.Health;
            int plain = CombatService.Hit(plainAttacker, defender, 1f, HitKind.Basic).Amount;
            int basic = CombatService.Hit(attacker, defender, 1f, HitKind.Basic).Amount;
            int skill = CombatService.Hit(attacker, defender, 1f).Amount;
            Assert.Greater(plain, 0);
            Assert.AreEqual(plain * 1.5f, basic, plain * 0.05f, "일반 공격 피해 +50%");
            Assert.AreEqual(plain * 1.2f, skill, plain * 0.05f, "스킬 피해 +20%");
            Assert.Less(defender.Health, hp);

            // 흡혈: only basic attacks heal.
            attacker.ReceiveDamage(new DamageResult(5000, false), null);
            float hurt = attacker.Health;
            CombatService.Hit(attacker, defender, 1f);
            Assert.AreEqual(hurt, attacker.Health, 1e-3, "skills don't lifesteal");
            int dealt = CombatService.Hit(attacker, defender, 1f, HitKind.Basic).Amount;
            Assert.AreEqual(hurt + dealt * 0.1f, attacker.Health, 1f);

            // 받는 피해 감소 30% on the defender.
            var tanky = Base;
            tanky.DamageReduction = 0.3f;
            defender.SetStats(tanky);
            int reduced = CombatService.Hit(plainAttacker, defender, 1f, HitKind.Basic).Amount;
            Assert.AreEqual(plain * 0.7f, reduced, plain * 0.05f);
        }

        /// <summary>GDD §5.2 세부 능력치 in real hits (fixed random 0.99: no crit, no miss, variance max).</summary>
        [UnityTest]
        public IEnumerator DetailStats_PowerIgnorePenetrationBossStatusAndHealing()
        {
            yield return null;
            var armored = Base;
            armored.Defense = 100f;
            var plain = Make("Plain", Team.Player, new Vector3(90f, 0f, 90f), Base);
            var target = Make("Target", Team.Monster, new Vector3(91f, 0f, 90f), armored);
            int reference = CombatService.Hit(plain, target, 1f).Amount; // 100 × 100/200 = 50 (×1.05)

            // 스킬공격력 adds only to skills; 일반공격력 only to basic attacks.
            var power = Base;
            power.SkillAttackPower = 100f;
            var caster = Make("Caster", Team.Player, new Vector3(90f, 0f, 92f), power);
            Assert.AreEqual(reference * 2f, CombatService.Hit(caster, target, 1f).Amount, reference * 0.03f);
            Assert.AreEqual(reference, CombatService.Hit(caster, target, 1f, HitKind.Basic).Amount, 1f);

            // 스킬 방어력 무시 50% + 관통 25: defense 100 → 50 → 25.
            var ignore = Base;
            ignore.SkillArmorIgnore = 0.5f;
            ignore.Penetration = 25f;
            var piercer = Make("Piercer", Team.Player, new Vector3(90f, 0f, 94f), ignore);
            float expected = 100f * (100f / 125f) * 1.05f;
            Assert.AreEqual(expected, CombatService.Hit(piercer, target, 1f).Amount, 1.5f);

            // 보스 피해 only on bosses; 상태이상 대상 피해 only on stunned / rooted / slowed targets.
            var hunter = Base;
            hunter.BossDamage = 0.5f;
            hunter.StatusTargetDamage = 0.2f;
            var h = Make("Hunter", Team.Player, new Vector3(92f, 0f, 90f), hunter);
            Assert.AreEqual(reference, CombatService.Hit(h, target, 1f).Amount, 1f);
            target.IsBoss = true;
            Assert.AreEqual(reference * 1.5f, CombatService.Hit(h, target, 1f).Amount, reference * 0.03f);
            target.Status.Apply(StatusKind.Slow, Time.time, 5f, 0.3f);
            Assert.AreEqual(reference * 1.7f, CombatService.Hit(h, target, 1f).Amount, reference * 0.03f);

            // 치명타 저항 cancels crit chance (random 0.5 would crit at 60%).
            CombatService.Random = new FixedRandom(0.5f);
            var critter = Base;
            critter.CritChance = 0.6f;
            var c = Make("Critter", Team.Player, new Vector3(94f, 0f, 90f), critter);
            var victim = Make("Victim", Team.Monster, new Vector3(95f, 0f, 90f), Base);
            Assert.IsTrue(CombatService.Hit(c, victim, 1f).IsCritical);
            var resistant = Base;
            resistant.CritResist = 0.2f;
            resistant.SkillCritResist = 0.1f;
            victim.SetStats(resistant);
            Assert.IsFalse(CombatService.Hit(c, victim, 1f).IsCritical, "60% − 30% resist < roll 0.5");

            // 상태이상 저항 resists 기절 (roll 0.5 < 80% resist − 20% 적중); 상태이상 적중률 offsets it.
            var stun = ScriptableObject.CreateInstance<SkillData>();
            stun.Status = StatusKind.Stun;
            stun.StatusDuration = 2f;
            var tough = Base;
            tough.StatusResist = 0.8f;
            victim.SetStats(tough);
            var stunner = Base;
            stunner.StatusHit = 0.2f;
            c.SetStats(stunner);
            CombatService.ApplyStatus(stun, victim, c);
            Assert.IsFalse(victim.Status.Has(StatusKind.Stun, Time.time), "resisted");
            stunner.StatusHit = 0.8f;
            c.SetStats(stunner);
            CombatService.ApplyStatus(stun, victim, c);
            Assert.IsTrue(victim.Status.Has(StatusKind.Stun, Time.time), "적중률 cancels 저항");
            Object.DestroyImmediate(stun);

            // 받는 회복량 +50%.
            var healed = Base;
            healed.HealingReceived = 0.5f;
            var patient = Make("Patient", Team.Player, new Vector3(96f, 0f, 90f), healed);
            patient.ReceiveDamage(new DamageResult(10000, false), null);
            Assert.AreEqual(150, patient.Heal(100f, null));
        }

        [UnityTest]
        public IEnumerator Maximize_ForcesTheTopRoll_PlusTwentyPercent()
        {
            yield return null;
            CombatService.Random = new FixedRandom(0.0f); // would roll minimum variance; never misses
            var a = Make("A", Team.Player, new Vector3(100f, 0f, 100f), Base);
            var max = Base;
            max.Maximize = 1f;
            var b = Make("B", Team.Player, new Vector3(100f, 0f, 102f), max);
            var t = Make("T", Team.Monster, new Vector3(101f, 0f, 100f), Base);
            int low = CombatService.Hit(a, t, 1f).Amount;
            int top = CombatService.Hit(b, t, 1f).Amount;
            Assert.AreEqual(100f * DamageCalculator.VarianceMin, low, 1f);
            Assert.AreEqual(100f * DamageCalculator.VarianceMax * DamageCalculator.MaximizeBonus, top, 1f);
        }

        [UnityTest]
        public IEnumerator SixPieceEffects_LowHealthGuard_MarkHunter_AndJudgementBurst()
        {
            yield return null;
            var plain = Make("Plain", Team.Monster, new Vector3(60f, 0f, 60f), Base);
            var tank = Make("Tank", Team.Player, new Vector3(61f, 0f, 60f), Base);
            var guard = tank.gameObject.AddComponent<SetEffectController>();
            guard.Apply(new System.Collections.Generic.List<(SetEffect, float)> { (SetEffect.LowHealthGuard, 1f) });
            yield return null;

            int full = CombatService.Hit(plain, tank, 1f, HitKind.Basic).Amount;
            tank.ReceiveDamage(new DamageResult(Mathf.RoundToInt(tank.Stats.MaxHealth * 0.6f), false), null);
            int low = CombatService.Hit(plain, tank, 1f, HitKind.Basic).Amount;
            Assert.AreEqual(full * (1f - SetEffectController.LowHealthGuard), low, full * 0.03f, "방벽수 6세트: HP ≤ 50% → 받는 피해 -8%");

            // 추적자: targets carrying the hunter's own 약점 표식 take +12% (scaled ×1.5 at 신화).
            var hunter = Make("Hunter", Team.Player, new Vector3(70f, 0f, 70f), Base);
            var prey = Make("Prey", Team.Monster, new Vector3(71f, 0f, 70f), Base);
            var trap = hunter.gameObject.AddComponent<SetEffectController>();
            yield return null;
            int normal = CombatService.Hit(hunter, prey, 1f).Amount;
            trap.Apply(new System.Collections.Generic.List<(SetEffect, float)> { (SetEffect.TrapHunter, 1.5f) });
            Assert.AreEqual(normal, CombatService.Hit(hunter, prey, 1f).Amount, "no bonus without a mark");
            prey.Status.Apply(StatusKind.Root, Time.time, 5f, 1f);
            Assert.AreEqual(normal, CombatService.Hit(hunter, prey, 1f).Amount, "속박 alone no longer counts");
            prey.Status.Apply(StatusKind.Mark, Time.time, 5f, 0f, plain);
            Assert.AreEqual(normal, CombatService.Hit(hunter, prey, 1f).Amount, "someone else's mark doesn't count");
            prey.Status.Apply(StatusKind.Mark, Time.time, 5f, 0f, hunter);
            int marked = CombatService.Hit(hunter, prey, 1f).Amount;
            Assert.AreEqual(normal * (1f + 0.12f * 1.5f), marked, normal * 0.03f);

            // 샘지기: healing an ally hits the 2 nearest enemies for 60% of the heal.
            var healer = Make("Healer", Team.Player, new Vector3(80f, 0f, 80f), Base);
            var ally = Make("Ally", Team.Player, new Vector3(80f, 0f, 81f), Base);
            var e1 = Make("E1", Team.Monster, new Vector3(81f, 0f, 80f), Base);
            var e2 = Make("E2", Team.Monster, new Vector3(82f, 0f, 80f), Base);
            var e3 = Make("E3", Team.Monster, new Vector3(85f, 0f, 80f), Base);
            var judge = healer.gameObject.AddComponent<SetEffectController>();
            judge.Apply(new System.Collections.Generic.List<(SetEffect, float)> { (SetEffect.Judgement, 1f) });
            yield return null;
            ally.ReceiveDamage(new DamageResult(10000, false), null);
            float h1 = e1.Health, h2 = e2.Health, h3 = e3.Health;
            int healed = Mathf.RoundToInt(ally.Heal(5000f, healer));
            Assert.Greater(healed, 0);
            Assert.AreEqual(h1 - healed * 0.6f, e1.Health, 2f);
            Assert.AreEqual(h2 - healed * 0.6f, e2.Health, 2f);
            Assert.AreEqual(h3, e3.Health, 1e-3, "only the 2 nearest");
            Assert.IsTrue(judge.JudgementActive, "healing also starts the 4s skill-damage buff");
        }
    }
}
