using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Items;
using ProjectJ.Core.Raid;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace ProjectJ.Tests.PlayMode
{
    public class RaidFlowTests
    {
        private HashSet<GameObject> _preexisting;
        private PrototypeBootstrap _boot;
        private MemoryLockoutStore _store;
        private bool _autoCombatBefore;

        [SetUp]
        public void SetUp()
        {
            _preexisting = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            _autoCombatBefore = GameSettings.AutoCombat;
            GameSettings.AutoCombat = false;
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

        private RaidController Raid => _boot.Raid;
        private static PlayerController Player => PrototypeBootstrap.Player;

        /// <summary>Boots at Lv.30 (the raid's entry level) with an in-memory lockout and a short countdown.</summary>
        private IEnumerator Boot(ClassId cls = ClassId.BladeDancer, int clearsUsed = 0)
        {
            _boot = new GameObject("Boot").AddComponent<PrototypeBootstrap>();
            _boot.MonsterCount = 0;
            _boot.StartingClass = cls;
            yield return null;
            _store = new MemoryLockoutStore { WeekKey = WeeklyLockout.WeekKeyFor(DateTime.Now), Clears = clearsUsed };
            Raid.Setup(_boot, _store, () => DateTime.Now);
            Raid.CountdownSeconds = 0.1f;
            ReachLevel(Raid.RequiredLevel);
        }

        private static void ReachLevel(int level)
        {
            var p = Player.GetComponent<PlayerProgression>();
            while (p.Level < level) p.GainExp(ProjectJ.Core.Growth.LevelCurve.ExpToNext(p.Level));
        }

        private IEnumerator BeginFight()
        {
            Assert.IsTrue(Raid.Begin());
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(RaidState.Fighting, Raid.State);
        }

        private Combatant CompanionOf(ClassId id)
        {
            foreach (var c in Raid.Companions)
                if (c.GetComponent<PlayerProgression>().Class.Id == id) return c;
            return null;
        }

        [UnityTest]
        public IEnumerator Begin_BuildsPartyOfOtherClasses_AndTeleportsPlayer()
        {
            yield return Boot(ClassId.Tracker);
            Assert.IsTrue(Raid.Begin());
            Assert.AreEqual(RaidState.Countdown, Raid.State);
            Assert.AreEqual(4, Raid.Companions.Count);
            var classes = new HashSet<ClassId>();
            foreach (var c in Raid.Companions)
            {
                var p = c.GetComponent<PlayerProgression>();
                Assert.AreEqual(30, p.Level, "companions match the player's level");
                Assert.IsTrue(classes.Add(p.Class.Id));
            }
            Assert.IsFalse(classes.Contains(ClassId.Tracker));
            Assert.IsNotNull(Raid.Boss);
            Assert.Less(CombatantRegistry.FlatDistance(Player.transform.position, Raid.ArenaCenter), Raid.ArenaRadius);
            Assert.IsFalse(Player.RespawnEnabled);

            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(RaidState.Fighting, Raid.State);
        }

        [UnityTest]
        public IEnumerator Companions_DamageBoss_AndTankHoldsThreat()
        {
            yield return Boot();
            yield return BeginFight();
            yield return new WaitForSeconds(5f);
            Assert.Less(Raid.Boss.Health, Raid.Boss.Stats.MaxHealth);
            Assert.AreSame(CompanionOf(ClassId.Bulwark), Raid.BossAI.Target, "방벽수 holds the boss");
        }

        [UnityTest]
        public IEnumerator Healer_HealsHurtAlly()
        {
            yield return Boot();
            yield return BeginFight();
            var patient = CompanionOf(ClassId.Astromancer);
            patient.ReceiveDamage(new DamageResult(Mathf.RoundToInt(patient.Stats.MaxHealth * 0.6f), false), null);
            float hp = patient.Health;
            yield return new WaitForSeconds(4f);
            Assert.Greater(patient.Health, hp);
        }

        [UnityTest]
        public IEnumerator PhaseTwo_SpawnsAdds()
        {
            yield return Boot();
            yield return BeginFight();
            var boss = Raid.Boss;
            boss.ReceiveDamage(new DamageResult(Mathf.RoundToInt(boss.Stats.MaxHealth * 0.32f), false), null);
            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(BossPhase.Two, Raid.BossAI.Phase);
            Assert.Greater(Raid.BossAI.Adds.Count, 0);
        }

        [UnityTest]
        public IEnumerator Victory_GrantsRewards_UsesLockout_AndLeaveReturnsToField()
        {
            yield return Boot();
            yield return BeginFight();
            var bag = _boot.Bag;
            int cores = bag.RiftCores;
            Raid.Boss.ReceiveDamage(new DamageResult(1_000_000, false), Player.Self);
            yield return new WaitForSeconds(0.1f);

            Assert.AreEqual(RaidState.Victory, Raid.State);
            Assert.IsTrue(Raid.LastRewards.Rewarded);
            Assert.AreEqual(cores + Raid.RewardCores, bag.RiftCores);
            Assert.AreEqual(WeeklyLockout.DefaultClearsPerWeek - 1, Raid.Lockout.Remaining);
            var item = Raid.LastRewards.Item;
            Assert.IsNotNull(item);
            Assert.IsTrue(item.SetId == ItemSets.RiftEye || System.Array.IndexOf(ItemSets.ClassSets, item.SetId) >= 0, item.SetId);
            Assert.AreNotEqual(ItemSets.RiftLord, item.SetId, "legacy set no longer drops");
            if (item.SetId != ItemSets.RiftEye)
                Assert.AreEqual(ItemSets.ClassSets[(int)Player.GetComponent<PlayerProgression>().Class.Id], item.SetId, "own class set");
            Assert.GreaterOrEqual((int)item.Grade, (int)ItemGrade.Rare);
            Assert.AreSame(item, bag.Find(item.Uid));

            // Raid-only potions: grade 2 ×RewardGrade2Potions (+ maybe one grade 1), all in the bag.
            int grade2 = 0;
            foreach (var p in Raid.LastRewards.Potions)
            {
                var def = ConsumableCatalog.Find(p.Id);
                Assert.IsTrue(def.IsBuff && def.Grade <= 2, p.Id);
                if (def.Grade == 2) grade2 += p.Count;
                Assert.AreEqual(p.Count, bag.CountOf(p.Id));
            }
            Assert.AreEqual(Raid.RewardGrade2Potions, grade2);

            Raid.Leave();
            yield return null;
            Assert.AreEqual(RaidState.Idle, Raid.State);
            Assert.Less(CombatantRegistry.FlatDistance(Player.transform.position, _boot.PlayerSpawn), 1f);
            Assert.IsTrue(Player.RespawnEnabled);
            Assert.AreEqual(0, Raid.Companions.Count);
            int players = 0;
            foreach (var c in CombatantRegistry.Combatants) if (c.Team == Team.Player) players++;
            Assert.AreEqual(1, players);
        }

        [UnityTest]
        public IEnumerator PartyWipe_IsDefeat_WithoutUsingLockout()
        {
            yield return Boot();
            yield return BeginFight();
            Player.Self.ReceiveDamage(new DamageResult(1_000_000, false), null);
            foreach (var c in Raid.Companions) c.ReceiveDamage(new DamageResult(1_000_000, false), null);
            yield return new WaitForSeconds(0.1f);
            Assert.AreEqual(RaidState.Defeat, Raid.State);
            Assert.AreEqual(WeeklyLockout.DefaultClearsPerWeek, Raid.Lockout.Remaining);

            Raid.Leave();
            yield return null;
            Assert.IsFalse(Player.Self.IsDead, "revived on leaving");
        }

        [UnityTest]
        public IEnumerator BelowLv30_CannotStart()
        {
            _boot = new GameObject("Boot").AddComponent<PrototypeBootstrap>();
            _boot.MonsterCount = 0;
            yield return null;
            _store = new MemoryLockoutStore { WeekKey = WeeklyLockout.WeekKeyFor(DateTime.Now), Clears = 0 };
            Raid.Setup(_boot, _store, () => DateTime.Now);
            Assert.AreEqual(30, Raid.RequiredLevel);
            ReachLevel(29);
            Assert.IsFalse(Raid.CanStart(out var reason));
            StringAssert.Contains("Lv.30", reason);
            Assert.IsFalse(Raid.Begin());
            Assert.AreEqual(RaidState.Idle, Raid.State);
            ReachLevel(30);
            Assert.IsTrue(Raid.CanStart(out _));
        }

        [UnityTest]
        public IEnumerator WeeklyLimitReached_CannotStart()
        {
            yield return Boot(clearsUsed: WeeklyLockout.DefaultClearsPerWeek);
            Assert.IsFalse(Raid.CanStart(out var reason));
            Assert.IsNotNull(reason);
            Assert.IsFalse(Raid.Begin());
            Assert.AreEqual(RaidState.Idle, Raid.State);
        }

        [UnityTest]
        public IEnumerator ClassSwitch_IsBlockedDuringRaid()
        {
            yield return Boot();
            yield return BeginFight();
            var before = Player;
            _boot.SwitchClass(ClassId.Bulwark);
            yield return null;
            Assert.AreSame(before, Player);
        }

        [UnityTest]
        public IEnumerator Hazard_HitsPlayerInside_AndCompanionsStepOut()
        {
            yield return Boot();
            yield return BeginFight();
            var archer = CompanionOf(ClassId.Tracker);
            RaidHazard.Linger(Raid.Boss, archer.transform.position, 2f, 0.6f, 5f, 0.5f, 0.1f);

            float hp = Player.Self.Health;
            RaidHazard.Burst(Raid.Boss, Player.transform.position, 2f, 0.2f, 1f);
            yield return new WaitForSeconds(1.2f);
            Assert.Less(Player.Self.Health, hp, "player stood still in the burst");
            Assert.IsFalse(RaidHazard.IsDangerous(archer.transform.position, out _), "companion left the zone");
        }
    }
}
