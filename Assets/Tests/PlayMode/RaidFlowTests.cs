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
            _boot.QuestsEnabled = false; // 레이드 토벌 서브 퀘스트 would add its own 뽑기권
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
            // Sample the boss target for 5 s: the 방벽수 must hold it the whole time (no opening on a DPS, no ping-pong).
            var tank = CompanionOf(ClassId.Bulwark);
            int samples = 0, onTank = 0;
            var off = new System.Text.StringBuilder();
            for (float t = 0f; t < 5f; t += 0.1f)
            {
                yield return new WaitForSeconds(0.1f);
                samples++;
                var target = Raid.BossAI.Target;
                if (ReferenceEquals(target, tank)) onTank++;
                else off.Append($" [{t:0.0}s {(target != null ? target.name : "null")}]");
            }
            Assert.Less(Raid.Boss.Health, Raid.Boss.Stats.MaxHealth);
            Assert.GreaterOrEqual(onTank, samples - 1, $"방벽수 holds the boss ({onTank}/{samples}){off}");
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
            Assert.AreEqual(RaidController.SetItemsPerClear, Raid.LastRewards.Items.Count, "3 set pieces per clear");
            foreach (var piece in Raid.LastRewards.Items) Assert.AreSame(piece, bag.Find(piece.Uid));
            var item = Raid.LastRewards.Item;
            Assert.IsNotNull(item);
            Assert.IsTrue(item.SetId == ItemSets.RiftEye || System.Array.IndexOf(ItemSets.ClassSets, item.SetId) >= 0, item.SetId);
            Assert.AreNotEqual(ItemSets.RiftLord, item.SetId, "legacy set no longer drops");
            if (item.SetId != ItemSets.RiftEye)
                Assert.AreEqual(ItemSets.ClassSets[(int)Player.GetComponent<PlayerProgression>().Class.Id], item.SetId, "own class set");
            Assert.GreaterOrEqual((int)item.Grade, (int)ItemGrade.Legendary, "raids drop 전설+ only");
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

            // 뽑기권: one of each kind per rewarded clear.
            Assert.AreEqual(Core.Cosmetics.CosmeticRules.RaidTicketReward, Raid.LastRewards.Tickets);
            foreach (Core.Cosmetics.GachaBanner b in System.Enum.GetValues(typeof(Core.Cosmetics.GachaBanner)))
                Assert.AreEqual(Core.Cosmetics.CosmeticRules.RaidTicketReward, _boot.Cosmetics.Tickets(b), b.ToString());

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

        /// <summary>The player falling fails the raid even with the companions standing (자동 전투 that eats patterns can't clear).</summary>
        [UnityTest]
        public IEnumerator PlayerDown_IsDefeat_EvenWithCompanionsAlive()
        {
            yield return Boot();
            yield return BeginFight();
            Player.Self.ReceiveDamage(new DamageResult(1_000_000, false), null);
            yield return new WaitForSeconds(0.1f);
            Assert.AreEqual(RaidState.Defeat, Raid.State);
            foreach (var c in Raid.Companions) Assert.IsFalse(c.IsDead);
            Assert.AreEqual(WeeklyLockout.DefaultClearsPerWeek, Raid.Lockout.Remaining, "a failure keeps the weekly entry");
            Raid.Leave();
            yield return null;
        }

        /// <summary>회피 패턴 deal a share of 최대 HP (gear can't tank them); 자동 전투 never walks into a telegraph.</summary>
        [UnityTest]
        public IEnumerator DodgePatterns_HitByMaxHealth_AndAutoCombatDoesNotWalkIn()
        {
            yield return Boot();
            yield return BeginFight();
            var randomBefore = CombatService.Random;
            CombatService.Random = new NeverMiss();
            try
            {
                float max = Player.Self.Stats.MaxHealth;
                Player.Self.HealToFull();
                int got = -1;
                System.Action<Combatant, int, string> onHit = (victim, amount, _) => { if (victim == Player.Self) got = amount; };
                RaidHazard.Hit += onHit;
                RaidHazard.Burst(Raid.Boss, Player.transform.position, 2f, 0.1f, 0.4f).DealsMaxHealth();
                yield return new WaitForSeconds(0.4f);
                RaidHazard.Hit -= onHit;
                float reduction = Mathf.Min(ItemStats.MaxDamageReduction, Player.Self.Stats.DamageReduction);
                Assert.AreEqual(max * 0.4f * (1f - reduction), got, max * 0.01f, "40% of 최대 HP regardless of 방어력");
            }
            finally
            {
                CombatService.Random = randomBefore;
            }

            var from = Player.transform.position;
            var dir = CombatService.FlatDirection(from, Raid.Boss.transform.position);
            RaidHazard.Linger(Raid.Boss, from + dir * 1.8f, 1f, 0.1f, 5f, 0.5f, 0.01f);
            Assert.IsTrue(RaidHazard.WouldEnter(from, dir, 1.5f), "the pool lies on the way to the boss");
            Assert.IsTrue(RaidHazard.FindEscape(from + dir * 1.8f, out var escape));
            Assert.IsFalse(RaidHazard.IsDangerous(from + dir * 1.8f + escape * 2.5f), "the escape leads out");
        }

        private sealed class CountingRandom : IRandomSource
        {
            public float Value;
            public int Calls;
            public float NextFloat() { Calls++; return Value; }
        }

        /// <summary>76~95% 전투력 (+5): one 70% judgement per fight, kept for every later pulse and gear swap.</summary>
        [UnityTest]
        public IEnumerator DoomPulse_BandIsJudgedOncePerFight()
        {
            yield return Boot();
            Wear(Raid.RequiredLevel, 5);
            var roll = new CountingRandom { Value = 0.9f }; // ≥ 0.7: survives
            Raid.Random = roll;
            yield return BeginFight();
            for (int i = 0; i < 3; i++) Assert.IsFalse(Raid.BossAI.PulseExecutes(Player.Self));
            roll.Value = 0f;
            Wear(Raid.RequiredLevel, 0);
            Assert.IsTrue(Raid.BossAI.PulseExecutes(Player.Self), "below the kill line: no luck involved");
            Wear(Raid.RequiredLevel, 5);
            Assert.IsFalse(Raid.BossAI.PulseExecutes(Player.Self), "swapping gear does not roll again");
            Assert.AreEqual(1, roll.Calls);

            Raid.Abandon();
            Raid.Leave();
            yield return null;
            roll.Value = 0.5f; // < 0.7: dies
            roll.Calls = 0;
            yield return BeginFight();
            Assert.IsTrue(Raid.BossAI.PulseExecutes(Player.Self), "a new fight is judged anew");
            Assert.IsTrue(Raid.BossAI.PulseExecutes(Player.Self));
            Assert.AreEqual(1, roll.Calls);
            Raid.Abandon();
            Raid.Leave();
            yield return null;
        }

        /// <summary>The judgement uses the level the fight started at: levelling up mid-fight helps only the next fight.</summary>
        [UnityTest]
        public IEnumerator DoomPulse_LevelUpMidFight_IsIgnoredUntilNextFight()
        {
            yield return Boot();
            int level = Raid.RequiredLevel;
            Wear(level, 5);
            Raid.Random = new CountingRandom { Value = 0f }; // the band roll kills
            yield return BeginFight();
            ReachLevel(level + 15);
            var progression = Player.GetComponent<PlayerProgression>();
            Assert.AreEqual(0f, GearBalance.RaidPulseDeathChance(progression, level), "at the new level the same gear is safe");
            Assert.IsTrue(Raid.BossAI.PulseExecutes(Player.Self), "judged at the starting level");

            Raid.Abandon();
            Raid.Leave();
            yield return null;
            Player.Self.HealToFull();
            yield return BeginFight();
            Assert.IsFalse(Raid.BossAI.PulseExecutes(Player.Self), "the next fight starts at the new level");
            Raid.Abandon();
            Raid.Leave();
            yield return null;
        }

        /// <summary>작업장 방지: 파멸 파동 kills the player below 76% of the +8 recommended 전투력, through 보호막; companions are exempt.</summary>
        [UnityTest]
        public IEnumerator DoomPulse_KillsUnderPoweredPlayer_ThroughShield()
        {
            yield return Boot();
            Wear(Raid.RequiredLevel, 0);
            yield return BeginFight();
            Assert.IsTrue(Raid.BossAI.PulseExecutes(Player.Self), "+0 is below the kill line");
            Assert.IsFalse(Raid.BossAI.PulseExecutes(Raid.Companions[0]), "companions are exempt");

            Wear(Raid.RequiredLevel, 8);
            Assert.IsFalse(Raid.BossAI.PulseExecutes(Player.Self), "+8 passes; checked against the gear worn now");

            Wear(Raid.RequiredLevel, 0);
            Player.Self.HealToFull();
            Player.Self.Shield.Add(1_000_000, Time.time, 10f);
            RaidHazard.Burst(Raid.Boss, Player.transform.position, 2f, 0.1f, 0.45f).MarkUnavoidable().Executes(Raid.BossAI.PulseExecutes);
            yield return new WaitForSeconds(0.4f);
            Assert.IsTrue(Player.Self.IsDead);
            Assert.AreEqual(RaidState.Defeat, Raid.State);
            Raid.Leave();
            yield return null;
        }

        private void Wear(int level, int enhance)
        {
            var progression = Player.GetComponent<PlayerProgression>();
            var loadout = GearBalance.RaidEntryLoadout(progression.Class.Id, level, enhance);
            _boot.Bag.Items.Clear();
            for (int s = 0; s < loadout.Slots.Length; s++)
            {
                var item = loadout.Slots[s];
                if (item == null) continue;
                _boot.Bag.TryAdd(item);
                progression.Equipment.Equip(_boot.Bag, item.Uid, level, (EquipSlot)s);
            }
            _boot.Bag.Items.Clear();
        }

        [UnityTest]
        public IEnumerator BelowLv30_CannotStart()
        {
            _boot = new GameObject("Boot").AddComponent<PrototypeBootstrap>();
            _boot.QuestsEnabled = false; // 레이드 토벌 서브 퀘스트 would add its own 뽑기권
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

        /// <summary>입장 조건은 레벨만: 강화 0 장비로도 각 레이드의 입장 레벨에서 5개 모두 들어갈 수 있다.</summary>
        [UnityTest]
        public IEnumerator EveryRaid_AtEntryLevel_WithUnenhancedGear_CanStart()
        {
            yield return Boot();
            var progression = Player.GetComponent<PlayerProgression>();
            for (int i = 0; i < RaidCatalog.Count; i++)
            {
                int level = RaidCatalog.All[i].Level;
                ReachLevel(level);
                var loadout = GearBalance.RaidEntryLoadout(ClassId.BladeDancer, level, 0);
                _boot.Bag.Items.Clear();
                for (int s = 0; s < loadout.Slots.Length; s++)
                {
                    var item = loadout.Slots[s];
                    if (item == null) continue;
                    _boot.Bag.TryAdd(item);
                    progression.Equipment.Equip(_boot.Bag, item.Uid, level, (EquipSlot)s);
                    Assert.AreSame(item, progression.Equipment.Slots[s], $"Lv.{level} wears slot {(EquipSlot)s}");
                    Assert.AreEqual(0, item.Enhance);
                }
                _boot.Bag.Items.Clear();

                Raid.Select(i);
                Assert.AreEqual(level, progression.Level);
                Assert.IsTrue(Raid.CanStart(out var reason), $"Lv.{level} raid with +0 gear: {reason}");
            }
        }

        [UnityTest]
        public IEnumerator WeeklyLimitReached_CannotStart()
        {
            yield return Boot(clearsUsed: WeeklyLockout.DefaultClearsPerWeek);
            Player.GetComponent<PlayerProgression>().Progress.Awakening = 1; // no open 1차 각성 quest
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

        private sealed class NeverMiss : IRandomSource
        {
            public float NextFloat() => 0.99f;
        }

        [UnityTest]
        public IEnumerator Hazard_HitsPlayerInside_AndCompanionsStepOut()
        {
            yield return Boot();
            yield return BeginFight();
            var archer = CompanionOf(ClassId.Tracker);
            RaidHazard.Linger(Raid.Boss, archer.transform.position, 2f, 0.6f, 5f, 0.5f, 0.1f);

            float hp = Player.Self.Health;
            var randomBefore = CombatService.Random;
            CombatService.Random = new NeverMiss(); // the 칼날무희's evasion could otherwise dodge the burst at random
            try
            {
                RaidHazard.Burst(Raid.Boss, Player.transform.position, 2f, 0.2f, 1f);
                yield return new WaitForSeconds(1.2f);
            }
            finally
            {
                CombatService.Random = randomBefore;
            }
            Assert.Less(Player.Self.Health, hp, "player stood still in the burst");
            // The archer may be mid-cast (locked) when the zone appears: it steps out as soon as it can move, well
            // before the 5 s zone ends.
            var ai = archer.GetComponent<CompanionController>();
            float until = Time.time + 2f;
            while (Time.time < until && RaidHazard.IsDangerous(archer.transform.position, out _)) yield return null;
            Assert.IsFalse(RaidHazard.IsDangerous(archer.transform.position, out _),
                $"companion left the zone (locked {ai.IsLocked}, can move {archer.CanMove}, can act {archer.CanAct}, dead {archer.IsDead})");
        }

        [UnityTest]
        public IEnumerator Taunt_ForcesTheBossOntoTheTaunter_AndItStays()
        {
            yield return Boot();
            yield return BeginFight();
            var dancer = CompanionOf(ClassId.Astromancer); // a damage dealer, not the tank
            var taunt = System.Array.Find(DefaultContent.CreateClass(ClassId.Bulwark).Skills, s => s.Id == "bw_taunt");
            Assert.AreEqual(StatusKind.Taunt, taunt.Status);
            CombatService.ApplyStatus(taunt, Raid.Boss, dancer); // anyone can be the taunter for this check
            yield return null;
            Assert.AreSame(dancer, Raid.BossAI.Target, "taunted: attacks the taunter");
            Assert.GreaterOrEqual(Raid.BossAI.ThreatOf(dancer), Raid.BossAI.ThreatOf(CompanionOf(ClassId.Bulwark)) * 1.29f,
                "lifted to 1.3× the top threat");
        }
    
        /// <summary>Higher raids: Lv.45 마녀 needs Lv.45, uses its own pattern, drops its own sets and shares the weekly limit.</summary>
        [UnityTest]
        public IEnumerator Lv45Raid_OwnBossPatternAndSets_SharedWeeklyLimit()
        {
            yield return Boot(clearsUsed: 2);
            Raid.Select(1);
            Assert.AreEqual(45, Raid.RequiredLevel);
            Assert.IsFalse(Raid.CanStart(out var reason), "still Lv.30");
            StringAssert.Contains("Lv.45", reason);
            ReachLevel(45);
            yield return BeginFight();
            Assert.AreEqual("늪안개 마녀 이셀다", Raid.Boss.Data.DisplayName);
            Assert.AreEqual(45, Raid.Boss.Data.Level);
            Assert.AreEqual(RaidSpecial.PoisonMist, Raid.BossAI.Special);
            yield return new WaitForSeconds(8f);
            Assert.GreaterOrEqual(Raid.BossAI.SpecialsUsed, 1, "독안개 확산 used");

            Raid.Boss.ReceiveDamage(new DamageResult(100_000_000, false), Player.Self);
            yield return new WaitForSeconds(0.1f);
            Assert.AreEqual(RaidState.Victory, Raid.State);
            Assert.AreEqual(RaidCatalog.All[1].Gold, Raid.RewardGold);
            var item = Raid.LastRewards.Item;
            Assert.IsNotNull(item);
            Assert.IsTrue(item.SetId == ItemSets.AccessorySetOf(1) || System.Array.IndexOf(ItemSets.ClassSetsOf(1), item.SetId) >= 0,
                $"a 마녀 set piece, got {item.SetId}");
            Assert.GreaterOrEqual(item.ItemLevel, 45);
            Raid.Leave();
            yield return null;

            Assert.AreEqual(0, Raid.Lockout.Remaining, "the third clear of the week, whatever the raid");
            Raid.Select(0);
            Player.GetComponent<PlayerProgression>().Progress.Awakening = 1; // no open 1차 각성 quest
            Assert.IsFalse(Raid.CanStart(out _), "the Lv.30 raid shares the limit");
        }

        /// <summary>빙염 낙하 · 수호자의 돌진 · 심연 붕괴 (from phase 2) all fire and put hazards in the arena.</summary>
        [UnityTest]
        public IEnumerator Lv60To90Bosses_UseTheirSpecialPatterns()
        {
            yield return Boot();
            ReachLevel(90);
            for (int raid = 2; raid <= 4; raid++)
            {
                Raid.Select(raid);
                yield return BeginFight();
                Assert.AreEqual(RaidCatalog.All[raid].Special, Raid.BossAI.Special);
                if (Raid.BossAI.Special == RaidSpecial.VoidCollapse)
                    Raid.Boss.ReceiveDamage(new DamageResult(Mathf.CeilToInt(Raid.Boss.Stats.MaxHealth * 0.4f), false), Player.Self); // → phase 2
                float until = Time.time + 12f;
                while (Raid.BossAI.SpecialsUsed == 0 && Time.time < until) yield return null;
                Assert.GreaterOrEqual(Raid.BossAI.SpecialsUsed, 1, $"{Raid.Boss.Data.DisplayName}: {RaidCatalog.All[raid].SpecialName}");
                Assert.Greater(RaidHazard.Active.Count, 0, "the pattern left hazards");
                Raid.Abandon();
                Raid.Leave();
                yield return null;
            }
        }
}
}
