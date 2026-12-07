using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Quests;
using ProjectJ.Core.Raid;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ProjectJ.Tests.PlayMode
{
    /// <summary>각성 · 스킬 확장 ④: quests → awakening, 각성의 시험, passives in the live game.</summary>
    public class AwakeningSystemFlowTests
    {
        private sealed class Fixed : IRandomSource
        {
            private readonly float _value;
            public Fixed(float value) { _value = value; }
            public float NextFloat() => _value;
        }

        private PrototypeBootstrap _boot;
        private IRandomSource _randomBefore;

        private HashSet<GameObject> _preexisting;
        private AutoCombatMode _modeBefore;

        [SetUp]
        public void SetUp()
        {
            _preexisting = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            _modeBefore = GameSettings.AutoCombatMode;
            _randomBefore = CombatService.Random;
            GameSettings.AutoCombatMode = AutoCombatMode.Off;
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

        private static PlayerProgression Me => PrototypeBootstrap.Player.GetComponent<PlayerProgression>();
        private static Combatant Self => PrototypeBootstrap.Player.Self;

        private IEnumerator Boot(ClassId cls, int level, int awakening = 0)
        {
            _boot = new GameObject("Boot").AddComponent<PrototypeBootstrap>();
            _boot.MonsterCount = 0;
            _boot.StartingClass = cls;
            yield return null;
            Me.Progress.Level = level;
            Me.Progress.Awakening = awakening;
            Me.Setup(Me.Class, Me.Progress, Me.Equipment);
        }

        [UnityTest]
        public IEnumerator RaidClear_AwakensOnlyFromLevel30()
        {
            yield return Boot(ClassId.Bulwark, 29);
            _boot.RecordQuest(QuestGoal.ClearRaid, 30);
            Assert.AreEqual(0, Me.Progress.Awakening, "퀘스트 미개방");

            Me.Progress.Level = 30;
            Me.Setup(Me.Class, Me.Progress, Me.Equipment);
            Assert.AreEqual(0, Me.Progress.Awakening, "이전 클리어는 인정 안 함");
            float attack = Self.Stats.Attack;
            int power = GearBalance.PowerScore(Me);
            _boot.RecordQuest(QuestGoal.ClearRaid, 30);
            Assert.AreEqual(1, Me.Progress.Awakening);
            Assert.AreEqual(attack * 1.05f, Self.Stats.Attack, 0.01f);
            Assert.Greater(GearBalance.PowerScore(Me), power);
            Assert.AreEqual("성채의 수호자", Self.Awakening.Title);
            Assert.IsNotNull(Self.transform.Find("Awakening"), "칭호 · 오라");
            _boot.RecordQuest(QuestGoal.ClearRaid, 90);
            Assert.AreEqual(1, Me.Progress.Awakening, "2차는 레이드로 안 됨");
        }

        [UnityTest]
        public IEnumerator Trial_NeedsFirstAwakening_FailRetry_ThenAwakens()
        {
            yield return Boot(ClassId.Tracker, 50);
            var trial = _boot.AwakeningTrial;
            Assert.IsFalse(trial.CanStart(out _), "1차 먼저");
            Assert.IsTrue(Me.Awaken(1));
            Assert.IsTrue(trial.Begin());
            Assert.IsTrue(_boot.InInstance);
            Assert.AreEqual(AwakeningTrialController.BossName, trial.Boss.Data.DisplayName);
            Assert.AreEqual(0, trial.Boss.Data.ExpReward);

            trial.Abandon();
            Assert.AreEqual(TrialState.Failed, trial.State);
            Assert.IsTrue(trial.Retry(), "즉시 재도전");
            Assert.AreEqual(TrialState.Running, trial.State);
            yield return null;

            trial.Boss.Execute(Self);
            yield return null;
            Assert.AreEqual(TrialState.Cleared, trial.State);
            Assert.AreEqual(2, Me.Progress.Awakening);
            trial.Leave();
            Assert.IsFalse(_boot.InInstance);
            Assert.IsFalse(trial.CanStart(out _));
        }

        [UnityTest]
        public IEnumerator ExhaustedWeek_Lv30RaidStaysOpen_OnlyForTheFirstAwakening()
        {
            yield return Boot(ClassId.Bulwark, 30);
            _boot.Raid.Setup(_boot, new MemoryLockoutStore
            {
                WeekKey = WeeklyLockout.WeekKeyFor(System.DateTime.Now), Clears = WeeklyLockout.DefaultClearsPerWeek,
            });
            Assert.IsTrue(_boot.Raid.CanStart(out var why), why);
            Me.Awaken(1);
            Assert.IsFalse(_boot.Raid.CanStart(out _));
        }

        [UnityTest]
        public IEnumerator BulwarkPassives_ShieldGuard_AndCounter()
        {
            yield return Boot(ClassId.Bulwark, 50, 2);
            CombatService.Random = new Fixed(0f);
            var monster = _boot.Spawner.SpawnAt(Self.transform.position + new Vector3(0f, 0f, 1.5f));
            monster.GetComponent<MonsterController>().enabled = false;
            var stats = monster.Stats;
            stats.MaxHealth = 1000000f;
            stats.Evasion = 0f;
            monster.SetStats(stats);

            float before = monster.Health;
            float hp = Self.Health;
            Self.ReceiveDamage(new DamageResult(100, false), monster);
            Assert.AreEqual(hp - 100f, Self.Health, 0.5f, "no shield: full damage");
            Assert.Less(monster.Health, before, "반격 (roll 0 < 15%)");

            Self.Shield.Add(10f, Time.time, 5f);
            hp = Self.Health;
            Self.ReceiveDamage(new DamageResult(100, false), monster);
            Assert.AreEqual(hp - 80f, Self.Health, 0.5f, "90 after 10%, 10 absorbed");
        }

        [UnityTest]
        public IEnumerator DancerPassives_Haste_AndEveryFourthSkillStronger()
        {
            yield return Boot(ClassId.BladeDancer, 50, 2);
            var skill = Me.Class.Skills[1];
            var passive = Self.Awakening;
            float interval = CombatService.AttackInterval(Self);
            for (int i = 0; i < 3; i++)
            {
                Assert.AreSame(skill, passive.Empower(skill), $"cast {i + 1}");
                passive.OnSkillCast();
            }
            Assert.Less(CombatService.AttackInterval(Self), interval, "2초 공속");
            Assert.AreEqual(skill.DamageMultiplier * 1.3f, passive.Empower(skill).DamageMultiplier, 1e-4f);
            passive.OnSkillCast();
            Assert.AreSame(skill, passive.Empower(skill), "다시 셈");
        }

        [UnityTest]
        public IEnumerator AstroAndTracker_StatAndMarkPassives()
        {
            yield return Boot(ClassId.Astromancer, 50);
            var caster = PrototypeBootstrap.Player.GetComponent<SkillCaster>();
            caster.UsesMana = true;
            int cost = caster.ManaCost(1);
            float crit = Self.Stats.SkillCritChance;
            Me.Awaken(1);
            Assert.Less(caster.ManaCost(1), cost);
            Me.Awaken(2);
            Assert.AreEqual(crit + 0.1f, Self.Stats.SkillCritChance, 1e-4f);
        }

        [UnityTest]
        public IEnumerator Tracker_MarkLasts4sLonger_AndCritDamage()
        {
            yield return Boot(ClassId.Tracker, 50);
            float critDamage = Self.Stats.CritMultiplier;
            var mark = System.Array.Find(Me.Class.Skills, s => s.Status == StatusKind.Mark);
            var monster = _boot.Spawner.SpawnAt(Self.transform.position + new Vector3(0f, 0f, 3f));
            monster.GetComponent<MonsterController>().enabled = false;
            Me.Awaken(1);
            CombatService.ApplyStatus(mark, monster, Self);
            Assert.AreEqual(mark.StatusDuration + 4f, monster.Status.Remaining(StatusKind.Mark, Time.time), 0.05f);
            Me.Awaken(2);
            Assert.AreEqual(critDamage + 0.15f, Self.Stats.CritMultiplier, 1e-4f);
        }

        [UnityTest]
        public IEnumerator Keeper_HealsFifteenPercentMore_AndWellSkillsHitHarder()
        {
            yield return Boot(ClassId.Wellkeeper, 50);
            Self.ReceiveDamage(new DamageResult(Mathf.RoundToInt(Self.Health * 0.8f), false), null);
            int plain = CombatService.Heal(Self, Self, 0.25f);
            Me.Awaken(1);
            Self.ReceiveDamage(new DamageResult(Mathf.RoundToInt(Self.Health * 0.8f), false), null);
            int boosted = CombatService.Heal(Self, Self, 0.25f);
            Assert.AreEqual(plain * 1.15f * 1.05f, boosted, 2f, "회복량 +15% · 공격력 +5%");
            Me.Awaken(2);
            var spear = System.Array.Find(Me.Class.Skills, s => s.Id == "wk_tide_spear");
            Assert.AreEqual(spear.DamageMultiplier * 1.2f, Self.Awakening.Empower(spear).DamageMultiplier, 1e-4f);
        }
    }
}
