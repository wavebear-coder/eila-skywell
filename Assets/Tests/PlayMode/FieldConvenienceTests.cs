using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Items;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ProjectJ.Tests.PlayMode
{
    /// <summary>
    /// 편의성: 사망 화면 (사망 원인, 30초 마을 부활), 사냥터 기억 · 복귀 with the distance readout, 물약 소진 자동 귀환,
    /// 자동 분해, numeric 전투력 comparison, 추적 범위 setting.
    /// </summary>
    public class FieldConvenienceTests
    {
        private HashSet<GameObject> _preexisting;
        private PrototypeBootstrap _boot;
        private bool _potionBefore, _recallBefore;
        private int _dismantleBefore, _chaseBefore;
        private AutoCombatMode _modeBefore;
        private bool _supplyBefore, _bagRecallBefore, _returnBefore, _strKeepBefore, _storeBefore;
        private int _supplyCountBefore, _sellBefore;

        private PlayerController Player => PrototypeBootstrap.Player;

        [SetUp]
        public void SetUp()
        {
            _preexisting = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            _potionBefore = GameSettings.AutoPotion;
            _recallBefore = GameSettings.AutoRecallWhenOutOfPotions;
            _dismantleBefore = GameSettings.AutoDismantleGrade;
            _chaseBefore = GameSettings.AutoChaseRange;
            _modeBefore = GameSettings.AutoCombatMode;
            _supplyBefore = GameSettings.AutoSupply;
            _storeBefore = GameSettings.AutoStore;
            _bagRecallBefore = GameSettings.AutoRecallWhenBagFull;
            _returnBefore = GameSettings.ReturnAfterSupply;
            _strKeepBefore = GameSettings.BuffAutoKeep(ConsumableKind.Strength);
            _supplyCountBefore = GameSettings.AutoSupplyPotions;
            _sellBefore = GameSettings.AutoSellGrade;
            GameSettings.AutoCombat = false;
            GameSettings.AutoPotion = false;
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            var world = HuntingGrounds.WorldRect;
            ground.transform.localScale = new Vector3(world.width / 10f, 1f, world.height / 10f);
            ground.transform.position = new Vector3(world.center.x, 0f, world.center.y);
        }

        [TearDown]
        public void TearDown()
        {
            GameSettings.AutoCombatMode = _modeBefore;
            GameSettings.AutoSupply = _supplyBefore;
            GameSettings.AutoStore = _storeBefore;
            GameSettings.AutoRecallWhenBagFull = _bagRecallBefore;
            GameSettings.ReturnAfterSupply = _returnBefore;
            GameSettings.SetBuffAutoKeep(ConsumableKind.Strength, _strKeepBefore);
            GameSettings.AutoSupplyPotions = _supplyCountBefore;
            GameSettings.AutoSellGrade = _sellBefore;
            GameSettings.AutoPotion = _potionBefore;
            GameSettings.AutoRecallWhenOutOfPotions = _recallBefore;
            GameSettings.AutoDismantleGrade = _dismantleBefore;
            GameSettings.AutoChaseRange = _chaseBefore;
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!_preexisting.Contains(go)) Object.Destroy(go);
        }

        /// <summary>Hunting grounds south of a town (r=6) at z=52; the player starts in town.</summary>
        private IEnumerator Boot()
        {
            _boot = new GameObject("Boot").AddComponent<PrototypeBootstrap>();
            _boot.MonsterCount = 0;
            _boot.FieldSpecies = DefaultContent.CreateFieldSpecies();
            _boot.MonstersPerSpot = 1;
            _boot.TownRadius = 6f;
            _boot.PlayerSpawn = _boot.TownCenter;
            yield return null;
            foreach (var s in _boot.SpotSpawners) s.EnsureSpawned(); // the tests reach for far spots' monsters
        }

        [UnityTest]
        public IEnumerator Death_ShowsWhoKilled_WaitsThirtySeconds_AndTownButtonRevivesNow()
        {
            yield return Boot();
            Player.Teleport(HuntingGrounds.PositionOf(5));
            var monster = _boot.SpotSpawners[4].Units[0].unit;
            Player.Self.ReceiveDamage(new DamageResult(30, false), monster);
            Player.Self.ReceiveDamage(new DamageResult(99999, true), monster);
            Assert.IsTrue(Player.Self.IsDead);

            var recap = Player.LastDeath;
            Assert.IsNotNull(recap);
            StringAssert.Contains(monster.Data.DisplayName, recap.Killer);
            Assert.AreEqual(1, recap.Sources.Count);
            Assert.AreEqual(2, recap.Sources[0].Hits);
            Assert.AreEqual(1, recap.Sources[0].Crits);
            Assert.AreEqual(recap.TotalDamage, recap.Sources[0].Damage);
            Assert.AreEqual(30f, Player.RespawnRemaining, 0.1f, "마을 부활 countdown starts at 30 s");

            yield return new WaitForSeconds(0.5f);
            Assert.IsTrue(Player.Self.IsDead, "no more 3-second auto revive");
            Assert.IsTrue(Player.RespawnInTown());
            Assert.IsFalse(Player.Self.IsDead);
            Assert.IsTrue(_boot.Town.Contains(Player.transform.position));
            Assert.AreEqual(0f, Player.RespawnRemaining);
        }

        [UnityTest]
        public IEnumerator Countdown_RevivesInTown_WhenItRunsOut()
        {
            yield return Boot();
            Player.Teleport(HuntingGrounds.PositionOf(3));
            Player.RespawnDelay = 0.3f;
            Player.Self.ReceiveDamage(new DamageResult(99999, false), null);
            Assert.IsTrue(Player.Self.IsDead);
            yield return new WaitForSeconds(0.5f);
            Assert.IsFalse(Player.Self.IsDead);
            Assert.IsTrue(_boot.Town.Contains(Player.transform.position));
        }

        [UnityTest]
        public IEnumerator LastSpot_IsRemembered_AndReturnWalksThere_WithMetresLeft()
        {
            yield return Boot();
            Player.Teleport(HuntingGrounds.PositionOf(5));
            yield return new WaitForSeconds(0.7f);
            Assert.AreEqual(5, _boot.LastHuntingSpot);

            Player.Teleport(_boot.TownCenter);
            Assert.IsTrue(_boot.TravelToLastSpot(out _));
            Assert.IsTrue(Player.IsTraveling);
            StringAssert.Contains("Lv.5", Player.TravelLabel);
            float start = Player.TravelRemainingDistance;
            float straight = Vector3.Distance(_boot.TownCenter, HuntingGrounds.PositionOf(5));
            Assert.Greater(start, straight * 0.8f, "route length in metres (1 unit = 1 m)");
            yield return new WaitForSeconds(1f);
            Assert.Less(Player.TravelRemainingDistance, start - 2f, "the readout counts down while walking");
        }

        [UnityTest]
        public IEnumerator RunningOutOfPotions_InTheField_StartsTheReturnToTown()
        {
            yield return Boot();
            GameSettings.AutoRecallWhenOutOfPotions = true;
            Player.Teleport(new Vector3(HuntingGrounds.LaneX, 0f, HuntingGrounds.LaneZNorthOf(1))); // field, between spots
            yield return null;
            _boot.Bag.AddConsumable(ConsumableCatalog.HpPotion, 1);
            Player.Self.ReceiveDamage(new DamageResult(Mathf.RoundToInt(Player.Self.Stats.MaxHealth * 0.5f), false), null);
            yield return null;
            Assert.AreEqual(UseResult.Used, ConsumableService.Use(ConsumableCatalog.HpPotion, Player, _boot.Bag));
            yield return new WaitForSeconds(0.3f);
            Assert.IsTrue(Player.IsRecalling, "out of HP 물약 → 자동 귀환");
            Player.Self.ReceiveDamage(new DamageResult(5, false), null);
            Assert.IsTrue(Player.IsRecalling, "자동 귀환 isn't interrupted by damage");

            Player.CancelRecall();
            GameSettings.AutoRecallWhenOutOfPotions = false;
            _boot.Bag.AddConsumable(ConsumableCatalog.HpPotion, 1);
            yield return new WaitForSeconds(1.1f); // potion cooldown
            ConsumableService.Use(ConsumableCatalog.HpPotion, Player, _boot.Bag);
            yield return new WaitForSeconds(2.5f);
            Assert.IsFalse(Player.IsRecalling, "setting off: stays");
        }

        [UnityTest]
        public IEnumerator AutoDismantle_OnlyLowGradeItemsThatAreNotUpgrades()
        {
            yield return Boot();
            var progression = Player.GetComponent<PlayerProgression>(); // 칼날무희
            var otherClassNormal = ItemGenerator.Generate(ItemCatalog.FindTemplate("wpn_star_rod"), ItemGrade.Normal, 1, new SystemRandomSource(1));
            var otherClassRare = ItemGenerator.Generate(ItemCatalog.FindTemplate("wpn_star_rod"), ItemGrade.Rare, 1, new SystemRandomSource(2));
            var upgrade = ItemGenerator.Generate(ItemCatalog.FindTemplate("rng_ember_ring"), ItemGrade.Normal, 1, new SystemRandomSource(3));

            GameSettings.AutoDismantleGrade = -1;
            Assert.IsFalse(LootPickup.ShouldAutoDismantle(otherClassNormal, progression), "off");
            GameSettings.AutoDismantleGrade = (int)ItemGrade.Normal;
            Assert.IsTrue(LootPickup.ShouldAutoDismantle(otherClassNormal, progression));
            Assert.IsFalse(LootPickup.ShouldAutoDismantle(otherClassRare, progression), "above the chosen grade");
            Assert.IsFalse(LootPickup.ShouldAutoDismantle(upgrade, progression), "an empty ring slot makes it an upgrade: keep it");
            GameSettings.AutoDismantleGrade = 99;
            Assert.AreEqual(GameSettings.AutoDismantleMaxGrade, GameSettings.AutoDismantleGrade, "capped at 고급 (Rare)");
        }

        [UnityTest]
        public IEnumerator Compare_GivesPowerAsNumbers()
        {
            yield return Boot();
            var progression = Player.GetComponent<PlayerProgression>();
            var ring = ItemGenerator.Generate(ItemCatalog.FindTemplate("rng_ember_ring"), ItemGrade.Mythic, 1, new SystemRandomSource(5));
            float gain = GearBalance.Compare(progression, ring, out _, out int before, out int after);
            Assert.AreEqual(GearBalance.PowerScore(progression), before);
            Assert.Greater(after, before);
            Assert.AreEqual(after / (float)before - 1f, gain, 0.01f);

            var otherClass = ItemGenerator.Generate(ItemCatalog.FindTemplate("wpn_star_rod"), ItemGrade.Mythic, 1, new SystemRandomSource(7));
            GearBalance.Compare(progression, otherClass, out _, out before, out after);
            Assert.AreEqual(before, after, "can't be worn: no change");
        }

        [UnityTest]
        public IEnumerator ChaseRange_ComesFromSettings_RaidOverrideWins()
        {
            yield return Boot();
            GameSettings.AutoChaseRange = 15;
            Assert.AreEqual(15f, Player.EffectiveChaseRange, 0.01f);
            GameSettings.AutoChaseRange = 5;
            Assert.AreEqual(Mathf.Max(5f, Player.Self.Stats.AttackRange + 3f), Player.EffectiveChaseRange, 0.01f);
            Player.AutoChaseRange = 40f; // raid arena
            Assert.AreEqual(40f, Player.EffectiveChaseRange, 0.01f);
            Player.AutoChaseRange = 0f;
        }

        /// <summary>Stands the player 9 m across the Lv.3 spot from its centre-pack monster, beyond 추적 범위; the other packs are put away.</summary>
        private Combatant StandAcrossTheSpot()
        {
            GameSettings.AutoCombatMode = AutoCombatMode.BasicOnly;
            GameSettings.AutoChaseRange = 5;
            var monster = _boot.SpotSpawners[2].Units[0].unit;
            _boot.SpotSpawners[2].SetAwake(true); // asleep until the spawner's next distance check
            for (int i = 1; i < _boot.SpotSpawners[2].Units.Count; i++) _boot.SpotSpawners[2].Units[i].unit.gameObject.SetActive(false);
            Vector3 centre = HuntingGrounds.PositionOf(3);
            Vector3 away = centre - monster.transform.position;
            away.y = 0f;
            Player.Teleport(centre + (away.sqrMagnitude > 0.01f ? away.normalized : Vector3.right) * 9f);
            Assert.Greater(CombatantRegistry.FlatDistance(Player.transform.position, monster.transform.position), Player.EffectiveChaseRange);
            return monster;
        }

        private static void Place(Combatant c, Vector3 at)
        {
            var body = c.GetComponent<CharacterController>();
            if (body != null) body.enabled = false;
            c.transform.position = at;
            if (body != null) body.enabled = true;
        }

        [UnityTest]
        public IEnumerator AutoCombat_TargetsOnlyMonstersNearTheAnchor()
        {
            yield return Boot();
            var monster = StandAcrossTheSpot();
            monster.GetComponent<MonsterController>().enabled = false; // it stays where we put it
            Vector3 start = Player.transform.position;
            yield return new WaitForSeconds(0.5f);
            Assert.IsNull(Player.CurrentTarget, "beyond 추적 범위 of the 기준점");
            Assert.Less(CombatantRegistry.FlatDistance(start, Player.transform.position), 0.5f);

            Vector3 anchor = Player.AutoAnchor.Value;
            Vector3 toward = CombatService.FlatDirection(anchor, monster.transform.position);
            float range = Player.EffectiveChaseRange;
            Place(monster, anchor + toward * (range - 0.5f));
            yield return new WaitForSeconds(0.3f);
            Assert.AreSame(monster, Player.CurrentTarget);

            Place(monster, anchor + toward * (range + 2f)); // still near the player, outside the anchor's range
            yield return null;
            yield return null;
            Assert.IsNull(Player.CurrentTarget);
        }

        [UnityTest]
        public IEnumerator AutoCombat_FightsBack_AtAnAttackerJustOutOfReach()
        {
            GameSettings.AutoRecallWhenOutOfPotions = false; // a hit with no potions would start 귀환
            yield return Boot();
            var monster = StandAcrossTheSpot();
            monster.GetComponent<MonsterController>().enabled = false;
            yield return null;
            yield return null;
            Vector3 anchor = Player.AutoAnchor.Value;
            Vector3 toward = CombatService.FlatDirection(anchor, monster.transform.position);
            float range = Player.EffectiveChaseRange;
            Place(Player.Self, anchor + toward * range);
            Place(monster, anchor + toward * (range + Player.Self.Stats.AttackRange + 0.3f));
            yield return null;
            yield return null;
            Assert.IsNull(Player.CurrentTarget, "outside the 기준점 range and not attacking");
            Player.Self.ReceiveDamage(new DamageResult(1, false), monster);
            yield return new WaitForSeconds(0.2f);
            Assert.AreSame(monster, Player.CurrentTarget);
        }

        [UnityTest]
        public IEnumerator AutoCombat_MovingByHand_SetsANewAnchor()
        {
            yield return Boot();
            StandAcrossTheSpot();
            yield return new WaitForSeconds(0.2f);
            Vector3 first = Player.AutoAnchor.Value;
            Player.InputOverride = Vector2.right;
            yield return new WaitForSeconds(0.5f);
            Assert.IsNull(Player.AutoAnchor, "steering");
            Player.InputOverride = Vector2.zero;
            yield return null;
            yield return null;
            Assert.Greater(CombatantRegistry.FlatDistance(first, Player.AutoAnchor.Value), 1f);
        }

        [UnityTest]
        public IEnumerator AutoCombat_ChaseOverride_UsesNoAnchor()
        {
            yield return Boot();
            Player.AutoChaseRange = 5f; // raid / dungeon set their own range
            StandAcrossTheSpot();
            yield return new WaitForSeconds(0.5f);
            Assert.IsNull(Player.AutoAnchor);
            Player.AutoChaseRange = 0f;
        }

        [UnityTest]
        public IEnumerator OutOfCombat_HpComesBack_AfterAFewSecondsWithoutHits()
        {
            yield return Boot();
            Player.Teleport(new Vector3(HuntingGrounds.LaneX, 0f, HuntingGrounds.LaneZNorthOf(1))); // field, no monsters near
            yield return null;
            Player.Self.ReceiveDamage(new DamageResult(Mathf.RoundToInt(Player.Self.Stats.MaxHealth * 0.5f), false), null);
            float hurt = Player.Self.Health;
            yield return new WaitForSeconds(PlayerController.OutOfCombatRegenDelay - 1f);
            Assert.AreEqual(hurt, Player.Self.Health, 1f, "still in combat");
            yield return new WaitForSeconds(2f);
            Assert.Greater(Player.Self.Health, hurt + Player.Self.Stats.MaxHealth * 0.02f, "전투 밖 회복");
        }

        [UnityTest]
        public IEnumerator Monster_HitFromOutsideItsAggroRange_FightsBack()
        {
            yield return Boot();
            var monster = _boot.SpotSpawners[2].Units[0].unit; // Lv.3
            var brain = monster.GetComponent<MonsterController>();
            Player.Teleport(monster.transform.position + new Vector3(monster.Data.AggroRange + 2f, 0f, 0f));
            yield return new WaitForSeconds(0.8f); // the spot wakes up once the player is near
            Assert.AreEqual(ProjectJ.Core.AI.MonsterState.Idle, brain.State, "outside aggro: ignores the player");
            CombatService.Hit(Player.Self, monster, 0.01f, HitKind.Basic);
            yield return new WaitForSeconds(0.2f);
            Assert.AreNotEqual(ProjectJ.Core.AI.MonsterState.Idle, brain.State, "hit → provoked → chases");
        }

        [UnityTest]
        public IEnumerator AutoCombat_RestsWhenLow_UntilHpIsBack()
        {
            yield return Boot();
            GameSettings.AutoCombatMode = AutoCombatMode.BasicOnly;
            var monster = _boot.SpotSpawners[2].Units[0].unit; // Lv.3, idle
            Player.Teleport(monster.transform.position + new Vector3(monster.Data.AggroRange + 1.5f, 0f, 0f)); // inside 추적 범위, outside its aggro
            Player.Self.ReceiveDamage(new DamageResult(Mathf.RoundToInt(Player.Self.Stats.MaxHealth * 0.7f), false), null);
            Vector3 rest = HuntingGrounds.RestPointNear(Player.transform.position);
            yield return new WaitForSeconds(9f); // out of the 30 m spot
            Assert.IsTrue(Player.IsResting, "below 40%: 휴식");
            Assert.Less(CombatantRegistry.FlatDistance(Player.transform.position, rest), 1f, "walked to the 휴식 자리 outside the spot");
            Assert.AreEqual(ProjectJ.Core.AI.MonsterState.Idle, monster.GetComponent<MonsterController>().State, "didn't pull the monster");
            Assert.IsFalse(Player.IsMovingToRest);

            Player.Self.HealToFull();
            yield return new WaitForSeconds(0.5f);
            Assert.IsFalse(Player.IsResting, "back to hunting");
            float away = CombatantRegistry.FlatDistance(Player.transform.position, HuntingGrounds.PositionOf(3));
            yield return new WaitForSeconds(2.5f);
            Assert.Less(CombatantRegistry.FlatDistance(Player.transform.position, HuntingGrounds.PositionOf(3)), away - 3f,
                "walks back to the spot it was hunting");
        }

        [UnityTest]
        public IEnumerator Taunt_MakesAFieldMonsterComeForTheTaunter()
        {
            yield return Boot();
            var monster = _boot.SpotSpawners[2].Units[0].unit;
            var brain = monster.GetComponent<MonsterController>();
            Player.Teleport(monster.transform.position + new Vector3(monster.Data.AggroRange + 2f, 0f, 0f));
            yield return new WaitForSeconds(0.8f); // the spot wakes up once the player is near
            Assert.AreEqual(ProjectJ.Core.AI.MonsterState.Idle, brain.State);
            var taunt = System.Array.Find(DefaultContent.CreateClass(ClassId.Bulwark).Skills, s => s.Id == "bw_taunt");
            CombatService.ApplyStatus(taunt, monster, Player.Self);
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(ProjectJ.Core.AI.MonsterState.Chase, brain.State, "도발: comes for the taunter");
        }

        /// <summary>자동 보급 루프: bag fills in the field → 자동 귀환 → walk to 모라 → sell 노말 · buy HP 물약 → back to the spot.</summary>
        [UnityTest]
        public IEnumerator BagFull_AutoReturn_SupplyAtTheShop_ThenBackToTheSpot()
        {
            yield return Boot();
            GameSettings.AutoSupply = true;
            GameSettings.AutoRecallWhenBagFull = true;
            GameSettings.ReturnAfterSupply = true;
            GameSettings.AutoSellGrade = (int)ItemGrade.Normal;
            GameSettings.AutoSupplyPotions = 30;
            _boot.RecallTime = 0.5f;
            Player.Teleport(HuntingGrounds.PositionOf(5));
            yield return new WaitForSeconds(0.7f);
            Assert.AreEqual(5, _boot.LastHuntingSpot);
            Player.Teleport(new Vector3(HuntingGrounds.LaneX, 0f, HuntingGrounds.LaneZNorthOf(5))); // field, no monsters
            _boot.Bag.AddCurrency(5000, 0);
            var keep = ItemGenerator.Generate(ItemCatalog.FindTemplate("rng_ember_ring"), ItemGrade.Normal, 1, new SystemRandomSource(9)); // ▲ for an empty ring slot
            _boot.Bag.TryAdd(keep);
            while (!_boot.Bag.IsFull)
                _boot.Bag.TryAdd(ItemGenerator.Generate(ItemCatalog.FindTemplate("wpn_star_rod"), ItemGrade.Normal, 1, new SystemRandomSource(_boot.Bag.Items.Count)));

            float until = Time.time + 25f;
            while (Time.time < until && !(Player.IsTraveling && Player.TravelLabel != null && Player.TravelLabel.Contains("Lv.5")))
                yield return null;
            Assert.IsTrue(Player.IsTraveling, "walking back to Lv.5 after 보급");
            CollectionAssert.AreEqual(new[] { keep }, _boot.Bag.Items, "노말 sold, the ▲ ring kept");
            Assert.AreEqual(30, _boot.Bag.CountOf(ConsumableCatalog.HpPotion), "HP 물약 bought up to 30");
        }

        [UnityTest]
        public IEnumerator EquipBest_WearsEveryUpgrade_BestFirst()
        {
            yield return Boot();
            var progression = Player.GetComponent<PlayerProgression>();
            var r1 = ItemGenerator.Generate(ItemCatalog.FindTemplate("rng_ember_ring"), ItemGrade.Mythic, 1, new SystemRandomSource(1));
            var r2 = ItemGenerator.Generate(ItemCatalog.FindTemplate("rng_ember_ring"), ItemGrade.Rare, 1, new SystemRandomSource(2));
            var other = ItemGenerator.Generate(ItemCatalog.FindTemplate("wpn_star_rod"), ItemGrade.Mythic, 1, new SystemRandomSource(3));
            foreach (var i in new[] { r1, r2, other }) _boot.Bag.TryAdd(i);
            int n = GearBalance.EquipBest(progression, _boot.Bag, out int before, out int after);
            Assert.AreEqual(2, n, "both rings (two ring slots)");
            Assert.Greater(after, before);
            CollectionAssert.AreEqual(new[] { other }, _boot.Bag.Items, "the other class's weapon stays");
            Assert.AreEqual(0, GearBalance.EquipBest(progression, _boot.Bag, out _, out _));
        }

        [UnityTest]
        public IEnumerator BuffAutoKeep_RedrinksInAFight()
        {
            yield return Boot();
            GameSettings.SetBuffAutoKeep(ConsumableKind.Strength, true);
            Player.Teleport(new Vector3(HuntingGrounds.LaneX, 0f, HuntingGrounds.LaneZNorthOf(1)));
            string id = ConsumableCatalog.BuffId(ConsumableKind.Strength, 5);
            _boot.Bag.AddConsumable(id, 1);
            yield return new WaitForSeconds(0.7f);
            Assert.AreEqual(1, _boot.Bag.CountOf(id), "not in a fight: keeps it");
            Player.Self.ReceiveDamage(new DamageResult(5, false), null);
            yield return new WaitForSeconds(0.7f);
            Assert.AreEqual(0, _boot.Bag.CountOf(id));
            Assert.Greater(Player.Self.Status.Remaining(StatusKind.StrengthUp, Time.time), 0f);
        }

        /// <summary>자동 판매 off (or not enough sold): still full after the 잡화상 → 창고지기 stores → back to the spot.</summary>
        [UnityTest]
        public IEnumerator StillFullAfterTheShop_StoresAtTheStorageKeeper_ThenReturns()
        {
            yield return Boot();
            GameSettings.AutoSupply = true;
            GameSettings.AutoStore = true;
            GameSettings.AutoRecallWhenBagFull = true;
            GameSettings.ReturnAfterSupply = true;
            GameSettings.AutoSellGrade = -1; // nothing sold
            GameSettings.AutoSupplyPotions = 10;
            _boot.RecallTime = 0.5f;
            Player.Teleport(HuntingGrounds.PositionOf(4));
            yield return new WaitForSeconds(0.7f);
            Player.Teleport(new Vector3(HuntingGrounds.LaneX, 0f, HuntingGrounds.LaneZNorthOf(4)));
            _boot.Bag.AddCurrency(5000, 0);
            var keep = ItemGenerator.Generate(ItemCatalog.FindTemplate("rng_ember_ring"), ItemGrade.Normal, 1, new SystemRandomSource(9)); // ▲
            var locked = ItemGenerator.Generate(ItemCatalog.FindTemplate("wpn_star_rod"), ItemGrade.Rare, 1, new SystemRandomSource(8));
            _boot.Bag.TryAdd(keep);
            _boot.Bag.TryAdd(locked);
            _boot.Bag.SetLocked(locked.Uid, true);
            _boot.Bag.Capacity = 40; // fits in the 창고 (60)
            while (!_boot.Bag.IsFull)
                _boot.Bag.TryAdd(ItemGenerator.Generate(ItemCatalog.FindTemplate("wpn_star_rod"), ItemGrade.Normal, 1, new SystemRandomSource(_boot.Bag.Items.Count)));
            int toStore = _boot.Bag.Items.Count - 2;

            float until = Time.time + 30f;
            while (Time.time < until && !(Player.IsTraveling && Player.TravelLabel != null && Player.TravelLabel.Contains("Lv.4")))
                yield return null;
            Assert.IsTrue(Player.IsTraveling, "back to Lv.4 after storing");
            CollectionAssert.AreEquivalent(new[] { keep, locked }, _boot.Bag.Items, "▲ and locked stay in the bag");
            Assert.AreEqual(toStore, _boot.Storage.Items.Count);
            Assert.AreEqual(10, _boot.Bag.CountOf(ConsumableCatalog.HpPotion));
        }
    }
}
