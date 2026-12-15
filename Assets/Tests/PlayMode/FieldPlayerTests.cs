using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectJ.Core.Detection;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ProjectJ.Tests.PlayMode
{
    /// <summary>PvP 기초: AI 적대 · 호의 플레이어 at hunting spots, detection kinds and 지정 대상.</summary>
    public class FieldPlayerTests
    {
        private HashSet<GameObject> _preexisting;
        private PrototypeBootstrap _boot;
        private bool _autoCombatBefore;

        [SetUp]
        public void SetUp()
        {
            _preexisting = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            _autoCombatBefore = GameSettings.AutoCombat;
            GameSettings.AutoCombat = false;
        }

        [TearDown]
        public void TearDown()
        {
            GameSettings.AutoCombat = _autoCombatBefore;
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!_preexisting.Contains(go)) Object.Destroy(go);
        }

        private IEnumerator Boot()
        {
            _boot = new GameObject("Boot").AddComponent<PrototypeBootstrap>();
            _boot.MonsterCount = 0;
            _boot.FieldSpecies = DefaultContent.CreateFieldSpecies();
            _boot.MonstersPerSpot = 1;
            _boot.TownRadius = 6f;
            _boot.PlayerSpawn = _boot.TownCenter;
            _boot.SpawnFieldPlayers = true;
            yield return null;
        }

        private static void Ground(Vector3 at)
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.position = at;
            ground.transform.localScale = new Vector3(6f, 1f, 6f);
        }

        private static List<Combatant> FieldPlayersNear(Vector3 at)
        {
            var list = new List<Combatant>();
            foreach (var c in CombatantRegistry.Combatants)
                if (c != null && c.GetComponent<FieldPlayer>() != null && CombatantRegistry.FlatDistance(c.transform.position, at) < 20f)
                    list.Add(c);
            return list;
        }

        [UnityTest]
        public IEnumerator SpotFromLevelThirty_HasHostileAndFriendly_DetectedAndTargetable()
        {
            yield return Boot();
            Assert.IsNotNull(_boot.FieldPlayers);
            var spot = HuntingGrounds.PositionOf(32);
            Ground(spot);
            PrototypeBootstrap.Player.Teleport(spot);
            _boot.FieldPlayers.Tick();

            var near = FieldPlayersNear(spot);
            Assert.AreEqual(2, near.Count);
            Combatant hostile = null, friendly = null;
            foreach (var c in near)
                if (c.GetComponent<FieldPlayer>().Hostile) hostile = c;
                else friendly = c;
            Assert.IsNotNull(hostile);
            Assert.IsNotNull(friendly);
            Assert.AreEqual(Team.Rival, hostile.Team);
            Assert.AreEqual(Team.Player, friendly.Team);
            Assert.AreEqual(DetectKind.HostilePlayer, NearbyDetector.KindOf(hostile));
            Assert.AreEqual(DetectKind.FriendlyPlayer, NearbyDetector.KindOf(friendly));
            StringAssert.Contains("Lv.32", NearbyDetector.NameOf(hostile));
            Assert.IsTrue(hostile.IsEnemyOf(friendly), "호의 플레이어 fights 적대 플레이어");

            Assert.IsTrue(PrototypeBootstrap.Player.Engage(hostile), "적대 플레이어 can be targeted");
            Assert.IsFalse(PrototypeBootstrap.Player.Engage(friendly), "호의 플레이어 can't");

            var scan = NearbyDetector.Scan(PrototypeBootstrap.Player.Self);
            bool sawHostile = false;
            foreach (var e in scan) if (e.Kind == DetectKind.HostilePlayer) sawHostile = true;
            Assert.IsTrue(sawHostile, "근처 탐지 lists the 적대 플레이어");
        }

        [UnityTest]
        public IEnumerator KillingHostilePlayer_GivesNoExpOrLoot()
        {
            yield return Boot();
            var spot = HuntingGrounds.PositionOf(32);
            Ground(spot);
            var player = PrototypeBootstrap.Player;
            player.Teleport(spot);
            _boot.FieldPlayers.Tick();
            Combatant hostile = null;
            foreach (var c in FieldPlayersNear(spot)) if (c.GetComponent<FieldPlayer>().Hostile) hostile = c;
            Assert.IsNotNull(hostile);

            var prog = player.GetComponent<PlayerProgression>();
            long expBefore = prog.Progress.Exp;
            int levelBefore = prog.Progress.Level;
            int pickupsBefore = Object.FindObjectsByType<LootPickup>(FindObjectsSortMode.None).Length;
            hostile.ReceiveDamage(new ProjectJ.Core.Combat.DamageResult(1_000_000, false), player.Self);
            yield return null;
            Assert.IsTrue(hostile.IsDead);
            Assert.AreEqual(levelBefore, prog.Progress.Level);
            Assert.AreEqual(expBefore, prog.Progress.Exp, "적대 플레이어 처치: 경험치 없음");
            Assert.AreEqual(pickupsBefore, Object.FindObjectsByType<LootPickup>(FindObjectsSortMode.None).Length, "보상 없음");
        }

        [UnityTest]
        public IEnumerator Invasion_HostileHuntsThePlayer_AndAutoCombatLeavesItToThePlayer()
        {
            yield return Boot();
            _boot.FieldPlayers.InvadeDelay = 0f;
            var spot = HuntingGrounds.PositionOf(32);
            Ground(spot);
            var player = PrototypeBootstrap.Player;
            player.Teleport(spot);
            Combatant invader = null;
            _boot.FieldPlayers.InvasionStarted += c => invader = c;
            _boot.FieldPlayers.Tick(); // spawn
            _boot.FieldPlayers.Tick(); // 침입
            Assert.IsNotNull(_boot.FieldPlayers.Invader, "침입 시작");
            Assert.AreSame(_boot.FieldPlayers.Invader, invader);
            Assert.IsTrue(invader.GetComponent<FieldPlayer>().Hostile);
            Assert.AreSame(player.Self, invader.GetComponent<CompanionController>().HuntTarget(), "적대 플레이어가 플레이어를 노린다");

            // 자동 전투 never starts PvP: the invader standing next to us is left alone…
            foreach (var c in CombatantRegistry.Combatants)
                if (c != null && c.Team == Team.Monster) Object.Destroy(c.gameObject);
            invader.GetComponent<CompanionController>().enabled = false; // hold still: this part checks the player's targeting
            if (player.Self.IsDead) player.Self.Revive();
            player.Self.HealToFull();
            GameSettings.AutoCombat = true;
            invader.transform.position = spot + new Vector3(3f, 0f, 0f);
            for (int i = 0; i < 10; i++) yield return null;
            Assert.IsTrue(player.CurrentTarget == null || !player.CurrentTarget.IsCharacter, "자동으로 PvP를 시작하지 않음");
            Assert.IsFalse(player.MayAutoTarget(invader));

            // …until it attacks: then 자동 전투 fights back (반격), like a 선공 monster.
            player.Self.ReceiveDamage(new ProjectJ.Core.Combat.DamageResult(1, false), invader);
            for (int i = 0; i < 5; i++) yield return null;
            Assert.AreSame(invader, player.Aggressor);
            Assert.AreSame(invader, player.CurrentTarget, "공격받으면 반격");

            // 마을 안: no PvP at all, and the invader stops hunting at once.
            GameSettings.AutoCombat = false;
            player.Teleport(_boot.TownCenter);
            invader.transform.position = _boot.TownCenter + new Vector3(2f, 0f, 0f);
            float hp = player.Self.Health;
            ProjectJ.Gameplay.CombatService.Hit(invader, player.Self, 5f, HitKind.Basic);
            Assert.AreEqual(hp, player.Self.Health, "마을 안에서는 PvP 피해 없음");
            Assert.IsNull(invader.GetComponent<CompanionController>().HuntTarget(), "마을에 들어가면 침입자는 바로 멈춤");
            Assert.IsFalse(player.Engage(invader), "마을 안에서는 지정 공격도 불가");
            _boot.FieldPlayers.Tick();
            Assert.IsNull(_boot.FieldPlayers.Invader, "마을로 피하면 침입 종료");
        }

        [UnityTest]
        public IEnumerator PlayerKills_CountForMissions()
        {
            yield return Boot();
            var spot = HuntingGrounds.PositionOf(3);
            Ground(spot);
            var player = PrototypeBootstrap.Player;
            player.Teleport(spot);
            yield return null;
            var monster = _boot.Spawner.SpawnAt(spot + new Vector3(2f, 0f, 0f));
            monster.GetComponent<MonsterController>().enabled = false;
            int before = _boot.Missions.WeeklyProgress[0];
            Assert.IsNotNull(monster);
            monster.ReceiveDamage(new ProjectJ.Core.Combat.DamageResult(1_000_000, false), player.Self);
            yield return null;
            Assert.AreEqual(before + 1, _boot.Missions.WeeklyProgress[0], "몬스터 처치 → 주간 과제");
        }

        [UnityTest]
        public IEnumerator Respawn_KeepsTheSameIdentity()
        {
            yield return Boot();
            var spot = HuntingGrounds.PositionOf(32);
            Ground(spot);
            var player = PrototypeBootstrap.Player;
            player.Teleport(spot);
            _boot.FieldPlayers.Tick();
            var before = Identities(spot);
            Assert.AreEqual(2, before.Count);

            player.Teleport(_boot.TownCenter);
            _boot.FieldPlayers.Tick(); // far away: despawn
            yield return null;
            Assert.AreEqual(0, _boot.FieldPlayers.ActiveCount);

            player.Teleport(spot);
            _boot.FieldPlayers.Tick();
            CollectionAssert.AreEquivalent(before, Identities(spot));
        }

        private static List<string> Identities(Vector3 at)
        {
            var list = new List<string>();
            foreach (var c in FieldPlayersNear(at))
            {
                var tag = c.GetComponent<FieldPlayer>();
                list.Add($"{tag.Id}|{tag.Nickname}|{c.GetComponent<PlayerProgression>().Class.Id}");
            }
            return list;
        }

        [UnityTest]
        public IEnumerator SafeSpot_BlocksPvp_ButNotInPvpSpot()
        {
            yield return Boot();
            var spot = HuntingGrounds.PositionOf(32);
            Ground(spot);
            var player = PrototypeBootstrap.Player;
            player.Teleport(spot);
            _boot.FieldPlayers.Tick();
            Combatant hostile = null;
            foreach (var c in FieldPlayersNear(spot)) if (c.GetComponent<FieldPlayer>().Hostile) hostile = c;
            Assert.IsNotNull(hostile);
            hostile.GetComponent<CompanionController>().enabled = false;
            Assert.IsFalse(Combatant.PvpBlocked(player.Self, hostile));

            var safe = HuntingGrounds.PositionOf(3);
            Ground(safe);
            player.Teleport(safe);
            hostile.transform.position = safe + new Vector3(2f, 0f, 0f);
            player.Self.HealToFull();
            float hp = player.Self.Health, theirs = hostile.Health;
            player.Self.ReceiveDamage(new ProjectJ.Core.Combat.DamageResult(50, false), hostile);
            hostile.ReceiveDamage(new ProjectJ.Core.Combat.DamageResult(50, false), player.Self);
            Assert.AreEqual(hp, player.Self.Health, "안전 구역: 피격 없음");
            Assert.AreEqual(theirs, hostile.Health, "안전 구역: 공격 불가");
            Assert.IsFalse(player.Engage(hostile));
        }

        [UnityTest]
        public IEnumerator PvpDeath_IsMarked_WithoutPenalty()
        {
            yield return Boot();
            var spot = HuntingGrounds.PositionOf(32);
            Ground(spot);
            var player = PrototypeBootstrap.Player;
            player.Teleport(spot);
            _boot.FieldPlayers.Tick();
            Combatant hostile = null;
            foreach (var c in FieldPlayersNear(spot)) if (c.GetComponent<FieldPlayer>().Hostile) hostile = c;
            Assert.IsNotNull(hostile);

            var prog = player.GetComponent<PlayerProgression>();
            long exp = prog.Progress.Exp;
            int level = prog.Progress.Level;
            _boot.Bag.AddCurrency(500, 0);
            long gold = _boot.Bag.Gold;
            int items = _boot.Bag.Items.Count;
            player.Self.ReceiveDamage(new ProjectJ.Core.Combat.DamageResult(1_000_000, false), hostile);
            yield return null;
            Assert.AreEqual(gold, _boot.Bag.Gold, "골드 손실 없음");
            Assert.AreEqual(items, _boot.Bag.Items.Count, "인벤토리 손실 없음");
            Assert.IsTrue(player.Self.IsDead);
            Assert.IsTrue(player.LastDeathWasPvp);
            Assert.AreEqual("rival:32", player.LastPvpKillerId);
            Assert.AreEqual(exp, prog.Progress.Exp);
            Assert.AreEqual(level, prog.Progress.Level);

            Assert.IsTrue(player.RespawnInTown());
            player.Teleport(spot);
            player.Self.ReceiveDamage(new ProjectJ.Core.Combat.DamageResult(1_000_000, false), null);
            Assert.IsTrue(player.Self.IsDead);
            Assert.IsFalse(player.LastDeathWasPvp, "PvE 사망");
            Assert.IsNull(player.LastPvpKillerId);
        }

        /// <summary>Spawns the Lv.32 pair and returns the 적대 플레이어, standing still next to the player.</summary>
        private Combatant HostileAtPvpSpot(out Vector3 spot)
        {
            spot = HuntingGrounds.PositionOf(32);
            Ground(spot);
            PrototypeBootstrap.Player.Teleport(spot);
            _boot.FieldPlayers.Tick();
            Combatant hostile = null;
            foreach (var c in FieldPlayersNear(spot)) if (c.GetComponent<FieldPlayer>().Hostile) hostile = c;
            Assert.IsNotNull(hostile);
            hostile.GetComponent<CompanionController>().enabled = false;
            hostile.transform.position = spot + new Vector3(2f, 0f, 0f);
            _boot.FieldPlayers.enabled = false; // no despawn while the test moves the pair far from its spot
            return hostile;
        }

        [UnityTest]
        public IEnumerator SafeSpot_BlocksPvpStatus()
        {
            yield return Boot();
            var hostile = HostileAtPvpSpot(out _);
            var player = PrototypeBootstrap.Player;
            var mark = ScriptableObject.CreateInstance<SkillData>();
            mark.Status = ProjectJ.Core.Combat.StatusKind.Mark; // marks can't be resisted: no randomness
            mark.StatusDuration = 5f;

            var safe = HuntingGrounds.PositionOf(3);
            Ground(safe);
            player.Teleport(safe);
            hostile.transform.position = safe + new Vector3(2f, 0f, 0f);
            CombatService.ApplyStatus(mark, player.Self, hostile);
            Assert.IsFalse(player.Self.Status.Has(mark.Status, Time.time), "안전 구역: 상태이상 없음");

            var spot = HuntingGrounds.PositionOf(32);
            player.Teleport(spot);
            hostile.transform.position = spot + new Vector3(2f, 0f, 0f);
            CombatService.ApplyStatus(mark, player.Self, hostile);
            Assert.IsTrue(player.Self.Status.Has(mark.Status, Time.time), "PvP 구역: 적용");
            Object.Destroy(mark);
        }

        [UnityTest]
        public IEnumerator SafeSpot_ExcludesPlayersFromTargetSearch()
        {
            yield return Boot();
            var hostile = HostileAtPvpSpot(out var spot);
            var self = PrototypeBootstrap.Player.Self;
            System.Func<Combatant, bool> monsters = c => !c.IsCharacter;
            var hits = new List<Combatant>();
            Assert.AreSame(hostile, CombatantRegistry.FindNearestEnemy(self, 5f, monsters));
            CombatantRegistry.FindEnemiesInRadius(self, spot, 5f, hits);
            CollectionAssert.Contains(hits, hostile);

            var safe = HuntingGrounds.PositionOf(3);
            Ground(safe);
            PrototypeBootstrap.Player.Teleport(safe);
            hostile.transform.position = safe + new Vector3(2f, 0f, 0f);
            Assert.IsNull(CombatantRegistry.FindNearestEnemy(self, 5f, monsters));
            CombatantRegistry.FindEnemiesInRadius(self, safe, 5f, hits);
            CollectionAssert.DoesNotContain(hits, hostile);
        }

        [UnityTest]
        public IEnumerator SafeSpot_StopsInvasion()
        {
            yield return Boot();
            _boot.FieldPlayers.InvadeDelay = 0f;
            var low = HuntingGrounds.PositionOf(29);
            var high = HuntingGrounds.PositionOf(30);
            Ground(high);
            var player = PrototypeBootstrap.Player;
            player.Teleport(high);
            _boot.FieldPlayers.Tick(); // spawn
            _boot.FieldPlayers.Tick(); // 침입
            var invader = _boot.FieldPlayers.Invader;
            Assert.IsNotNull(invader);
            invader.GetComponent<CompanionController>().enabled = false;

            // Just across the border: out of town and still within reach, so only the 구역 등급 can end the 침입.
            var toLow = (low - high).normalized;
            var p = high + toLow * (HuntingGrounds.ShapeOf(30).RadiusToward(new Vector2(toLow.x, toLow.z)) + HuntingGrounds.PvpSpotMargin + 4f);
            Assert.IsNull(SafeZone.At(p));
            Assert.Less(CombatantRegistry.FlatDistance(p, high), FieldPlayerSpawner.InvadeRange);
            player.Teleport(p);
            invader.transform.position = p + new Vector3(2f, 0f, 0f);
            Assert.AreEqual(false, _boot.PvpStateAt(p));
            Assert.AreEqual(true, _boot.PvpStateAt(high));
            // Lv.29 and the lane between the two rows are safe; Lv.30 onwards allows PvP.
            Assert.IsFalse(HuntingGrounds.InPvpArea(low));
            Assert.IsFalse(HuntingGrounds.InPvpArea(Vector3.Lerp(low, high, 0.5f)), "경계 길");
            Assert.IsTrue(HuntingGrounds.InPvpArea(high + toLow * HuntingGrounds.ShapeOf(30).RadiusToward(new Vector2(toLow.x, toLow.z))));
            Assert.IsTrue(HuntingGrounds.InPvpArea(high));
            // The whole of 1구역 before that row is safe (수정 협곡 Lv.20 included), 2구역 onwards is not.
            foreach (int level in new[] { 1, 10, 20, 29 }) Assert.IsFalse(HuntingGrounds.InPvpArea(HuntingGrounds.PositionOf(level)), $"Lv.{level}");
            foreach (int level in new[] { 30, 31, 50, 51, 71, 90 }) Assert.IsTrue(HuntingGrounds.InPvpArea(HuntingGrounds.PositionOf(level)), $"Lv.{level}");
            Assert.IsNull(invader.GetComponent<CompanionController>().HuntTarget());
            _boot.FieldPlayers.Tick();
            Assert.IsFalse(invader.IsDead);
            Assert.IsNull(_boot.FieldPlayers.Invader, "안전 구역으로 피하면 침입 종료");
        }

        [UnityTest]
        public IEnumerator SafeSpot_BlockedHit_GivesNoLifesteal()
        {
            yield return Boot();
            var hostile = HostileAtPvpSpot(out _);
            var self = PrototypeBootstrap.Player.Self;
            var stats = self.Stats;
            stats.Lifesteal = 1f;
            self.SetStats(stats);
            self.ReceiveDamage(new ProjectJ.Core.Combat.DamageResult(Mathf.RoundToInt(self.Stats.MaxHealth * 0.5f), false), null);
            float hurt = self.Health;
            for (int i = 0; i < 30 && self.Health <= hurt; i++) CombatService.Hit(self, hostile, 0.1f, HitKind.Basic);
            Assert.Greater(self.Health, hurt, "PvP 구역: 흡혈");

            var safe = HuntingGrounds.PositionOf(3);
            Ground(safe);
            PrototypeBootstrap.Player.Teleport(safe);
            hostile.transform.position = safe + new Vector3(2f, 0f, 0f);
            self.ReceiveDamage(new ProjectJ.Core.Combat.DamageResult(10, false), null);
            hurt = self.Health;
            for (int i = 0; i < 30; i++) CombatService.Hit(self, hostile, 0.1f, HitKind.Basic);
            Assert.AreEqual(hurt, self.Health, "안전 구역: 흡혈 없음");
        }

        [UnityTest]
        public IEnumerator HeldTarget_IsDroppedInSafeArea()
        {
            yield return Boot();
            var hostile = HostileAtPvpSpot(out _);
            var player = PrototypeBootstrap.Player;
            Assert.IsTrue(player.Engage(hostile));

            var safe = HuntingGrounds.PositionOf(3);
            Ground(safe);
            player.Teleport(safe);
            hostile.transform.position = safe + new Vector3(2f, 0f, 0f);
            Assert.AreSame(hostile, player.EngageTarget, "still held until the next combat frame");
            for (int i = 0; i < 3; i++) yield return null;
            Assert.IsNull(player.EngageTarget);
            Assert.AreNotSame(hostile, player.CurrentTarget);
        }

        [UnityTest]
        public IEnumerator PvpDeath_IsKnownToEveryListener_AndGrudgeEndsOnRevive()
        {
            yield return Boot();
            var hostile = HostileAtPvpSpot(out _);
            var player = PrototypeBootstrap.Player;
            var self = player.Self;
            // Reads straight from the Died event, whatever order listeners subscribed in.
            bool seen = false;
            self.Died += () => seen = player.LastDeathWasPvp;
            self.ReceiveDamage(new ProjectJ.Core.Combat.DamageResult(1_000_000, false), hostile);
            Assert.IsTrue(seen);

            Assert.IsTrue(player.RespawnInTown());
            player.Teleport(hostile.transform.position);
            Assert.IsNull(player.Aggressor, "부활 후에는 반격 대상 없음");
        }

        /// <summary>HUD + 자동 사냥 on + a monster in reach, then a 침입 by a hostile that only hits when the test says so.</summary>
        private IEnumerator StartInvasion(System.Action<Combatant, Combatant> ready)
        {
            yield return Boot();
            _boot.FieldPlayers.InvadeDelay = 0f;
            var spot = HuntingGrounds.PositionOf(32);
            Ground(spot);
            var player = PrototypeBootstrap.Player;
            player.Teleport(spot);
            new GameObject("HUD").AddComponent<ProjectJ.UI.PrototypeHud>();
            yield return null;
            var monster = _boot.Spawner.SpawnAt(spot + new Vector3(2f, 0f, 0f));
            monster.GetComponent<MonsterController>().enabled = false;
            GameSettings.AutoCombat = true;
            _boot.FieldPlayers.Tick(); // spawn
            foreach (var c in FieldPlayersNear(spot)) c.GetComponent<CompanionController>().enabled = false;
            _boot.FieldPlayers.Tick(); // 침입
            var invader = _boot.FieldPlayers.Invader;
            Assert.IsNotNull(invader);
            yield return null;
            yield return null;
            ready(invader, monster);
        }

        private static void Press(string button)
        {
            var go = GameObject.Find(button);
            Assert.IsNotNull(go, button);
            go.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
        }

        private static void Swing(Combatant invader) =>
            PrototypeBootstrap.Player.Self.ReceiveDamage(new ProjectJ.Core.Combat.DamageResult(1, false), invader);

        [UnityTest]
        public IEnumerator InvasionWarning_HoldsAutoHunt_IgnoreResumes_HitAsksAgain()
        {
            Combatant invader = null, monster = null;
            yield return StartInvasion((i, m) => { invader = i; monster = m; });
            var player = PrototypeBootstrap.Player;
            Assert.IsNotNull(GameObject.Find("InvasionAlert"));
            Assert.IsTrue(player.AutoHuntPaused);
            Assert.IsNull(player.CurrentTarget, "선택 전까지 자동 사냥 일시정지");

            Press("InvasionIgnore");
            yield return null;
            yield return null;
            Assert.IsNull(GameObject.Find("InvasionAlert"));
            Assert.IsFalse(player.AutoHuntPaused);
            Assert.IsNotNull(player.CurrentTarget, "자동 사냥 재개");

            Swing(invader);
            yield return null;
            yield return null;
            Assert.IsNotNull(GameObject.Find("InvasionAlert"), "피격 시 다시 경고");
            Assert.IsFalse(player.AutoHuntPaused);
            Assert.AreSame(invader, player.CurrentTarget, "8초 자동 반격 유지");
        }

        [UnityTest]
        public IEnumerator InvasionWarning_NoAnswer_ResumesAfterTenSeconds()
        {
            yield return StartInvasion((i, m) => { });
            var player = PrototypeBootstrap.Player;
            Assert.IsTrue(player.AutoHuntPaused);
            yield return new WaitForSeconds(ProjectJ.Core.Combat.PvpRules.InvasionAnswerSeconds + 0.5f);
            Assert.IsNull(GameObject.Find("InvasionAlert"));
            Assert.IsFalse(player.AutoHuntPaused);
        }

        [UnityTest]
        public IEnumerator InvasionWarning_Fight_EngagesTheInvader()
        {
            Combatant invader = null;
            yield return StartInvasion((i, m) => invader = i);
            var player = PrototypeBootstrap.Player;
            Press("InvasionFight");
            yield return null;
            Assert.AreSame(invader, player.EngageTarget);
            Assert.IsFalse(player.AutoHuntPaused);
            Assert.IsNull(GameObject.Find("InvasionAlert"));
        }

        [UnityTest]
        public IEnumerator InvasionWarning_Flee_Recalls_AndAHitCancelsIt()
        {
            Combatant invader = null;
            yield return StartInvasion((i, m) => invader = i);
            var player = PrototypeBootstrap.Player;
            Press("InvasionFlee");
            Assert.IsTrue(player.IsRecalling, "귀환 시전");
            Assert.IsFalse(player.AutoHuntPaused);
            yield return null;

            Swing(invader);
            Assert.IsFalse(player.IsRecalling, "피격되면 취소");
            yield return null;
            Assert.IsNotNull(GameObject.Find("InvasionAlert"), "다시 경고");
        }

        [UnityTest]
        public IEnumerator EnteringTheLevelThirtySpot_ShowsThePvpToast()
        {
            yield return Boot();
            var low = HuntingGrounds.PositionOf(29);
            Ground(Vector3.Lerp(low, HuntingGrounds.PositionOf(30), 0.5f));
            var player = PrototypeBootstrap.Player;
            player.Teleport(low);
            new GameObject("HUD").AddComponent<ProjectJ.UI.PrototypeHud>();
            yield return new WaitForSeconds(0.6f);
            Assert.IsFalse(ShowsText("PvP 가능 지역에 들어섰습니다"));
            Assert.IsTrue(ShowsText("PvP 불가"));

            player.Teleport(HuntingGrounds.PositionOf(30));
            yield return new WaitForSeconds(0.6f);
            Assert.IsTrue(ShowsText("PvP 가능 지역에 들어섰습니다"), "진입 알림");
            Assert.IsTrue(ShowsText("PvP 가능</color>"));
        }

        private static bool ShowsText(string part)
        {
            foreach (var t in Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsSortMode.None))
                if (t.isActiveAndEnabled && t.text.Contains(part)) return true;
            return false;
        }

        [UnityTest]
        public IEnumerator SpotTwentyNine_OnlyFriendly_ThirtyHasHostile()
        {
            yield return Boot();
            foreach (var (level, hostiles) in new[] { (29, 0), (30, 1) })
            {
                var spot = HuntingGrounds.PositionOf(level);
                Ground(spot);
                PrototypeBootstrap.Player.Teleport(spot);
                _boot.FieldPlayers.Tick();
                int hostile = 0, friendly = 0;
                foreach (var c in CombatantRegistry.Combatants)
                {
                    var tag = c != null ? c.GetComponent<FieldPlayer>() : null;
                    if (tag == null || tag.Level != level) continue;
                    if (tag.Hostile) hostile++;
                    else friendly++;
                }
                Assert.AreEqual(hostiles, hostile, $"Lv.{level} 적대");
                Assert.AreEqual(1, friendly, $"Lv.{level} 호의");
            }
        }

        [UnityTest]
        public IEnumerator SecondDeathBySameOpponent_ProtectsBothWays_AgainstThatOpponentOnly()
        {
            yield return Boot();
            var hostile = HostileAtPvpSpot(out var spot);
            var player = PrototypeBootstrap.Player;
            new GameObject("HUD").AddComponent<ProjectJ.UI.PrototypeHud>();
            yield return null;

            for (int death = 1; death <= 2; death++)
            {
                player.Teleport(spot);
                player.Self.ReceiveDamage(new ProjectJ.Core.Combat.DamageResult(1_000_000, false), hostile);
                Assert.IsTrue(player.Self.IsDead, $"death {death}");
                Assert.IsTrue(player.RespawnInTown());
            }
            player.Teleport(spot);
            hostile.transform.position = spot + new Vector3(2f, 0f, 0f);
            Assert.Greater(_boot.PvpProtectionLeft(out string from), 299f - 5f);
            Assert.AreEqual(hostile.GetComponent<FieldPlayer>().DisplayName, from);

            float mine = player.Self.Health, theirs = hostile.Health;
            player.Self.ReceiveDamage(new ProjectJ.Core.Combat.DamageResult(50, false), hostile);
            hostile.ReceiveDamage(new ProjectJ.Core.Combat.DamageResult(50, false), player.Self);
            Assert.AreEqual(mine, player.Self.Health, "면역 중 피격 없음");
            Assert.AreEqual(theirs, hostile.Health, "공격도 불가");
            Assert.IsFalse(player.Engage(hostile));
            yield return new WaitForSeconds(0.6f);
            Assert.IsTrue(ShowsText($"{from} 보호 "), "남은 시간 HUD");

            var other = HuntingGrounds.PositionOf(40);
            Ground(other);
            player.Teleport(other);
            hostile.transform.position = other + new Vector3(2f, 0f, 0f);
            Assert.IsTrue(Combatant.PvpBlocked(player.Self, hostile), "그 상대는 어디서든 공격 불가");

            _boot.FieldPlayers.enabled = true;
            _boot.FieldPlayers.Tick(); // the Lv.40 pair
            Combatant another = null;
            foreach (var c in FieldPlayersNear(other))
            {
                var tag = c.GetComponent<FieldPlayer>();
                if (tag.Hostile && tag.Level == 40) another = c;
            }
            Assert.IsNotNull(another);
            another.transform.position = other + new Vector3(-2f, 0f, 0f);
            Assert.IsFalse(Combatant.PvpBlocked(player.Self, another), "다른 상대는 그대로");
        }

        [UnityTest]
        public IEnumerator InvasionWarning_StillFightsBackWhileUnanswered()
        {
            Combatant invader = null;
            yield return StartInvasion((i, m) => invader = i);
            var player = PrototypeBootstrap.Player;
            Swing(invader);
            yield return null;
            yield return null;
            Assert.IsTrue(player.AutoHuntPaused, "아직 선택 전");
            Assert.AreSame(invader, player.CurrentTarget, "반격은 유지");
        }

        [UnityTest]
        public IEnumerator InvasionWarning_HudGone_ReleasesAutoHunt()
        {
            yield return StartInvasion((i, m) => { });
            var player = PrototypeBootstrap.Player;
            Assert.IsTrue(player.AutoHuntPaused);
            Object.Destroy(Object.FindFirstObjectByType<ProjectJ.UI.PrototypeHud>().gameObject);
            yield return null;
            Assert.IsFalse(player.AutoHuntPaused);
            Swing(_boot.FieldPlayers.Invader); // the old alert must not be listening any more
            yield return null;
        }

        [UnityTest]
        public IEnumerator InvasionWarning_MissDoesNotAskAgain()
        {
            Combatant invader = null;
            yield return StartInvasion((i, m) => invader = i);
            Press("InvasionIgnore");
            PrototypeBootstrap.Player.Self.ReceiveDamage(ProjectJ.Core.Combat.DamageResult.Miss, invader);
            yield return null;
            Assert.IsNull(GameObject.Find("InvasionAlert"));
        }

        /// <summary>지시서 §0.2 edges at the places that were found to leak, and the layout premise behind them.</summary>
        [Test]
        public void PvpEdges_AreWhereDecided()
        {
            int first = ProjectJ.Core.Combat.PvpRules.MinHostileLevel;
            Assert.AreEqual(HuntingGrounds.Zones[0].MaxLevel, first, "the first PvP level must be the last spot of 1구역");
            var spot = HuntingGrounds.PositionOf(first);
            float bounding = HuntingGrounds.RadiusOf(first) + HuntingGrounds.PvpSpotMargin;
            foreach (var dir in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
            {
                float reach = HuntingGrounds.ShapeOf(first).RadiusToward(new Vector2(dir.x, dir.z)) + HuntingGrounds.PvpSpotMargin; // the outline, not a circle
                Assert.IsTrue(HuntingGrounds.InPvpArea(spot + dir * (reach - 0.1f)), $"{dir} 안쪽");
                Assert.IsFalse(HuntingGrounds.InPvpArea(spot + dir * (reach + 0.1f)), $"{dir} 바깥");
            }

            // Empty ground beside the Lv.30 spot.
            Assert.IsFalse(HuntingGrounds.InPvpArea(spot + new Vector3(0f, 0f, bounding + 60f)), "Lv.30 북쪽 빈 땅");
            Assert.IsFalse(HuntingGrounds.InPvpArea(spot + new Vector3(-bounding - 60f, 0f, 0f)), "Lv.30 서쪽 빈 땅");

            // The gap between 1구역 and 2구역: PvP starts at the middle of the gap's far side (the 2구역 square's west edge − half a gap).
            float z = HuntingGrounds.PositionOf(14).z;
            float from = HuntingGrounds.PvpZonesFromX;
            Assert.AreEqual(HuntingGrounds.Zone1East + HuntingGrounds.ZoneGap * 0.5f, from, 1e-3f);
            foreach (float x in new[] { HuntingGrounds.Zone1East - 20f, HuntingGrounds.Zone1East + 1f, from - 0.1f })
                Assert.IsFalse(HuntingGrounds.InPvpArea(new Vector3(x, 0f, z)), $"사이 빈 땅 x={x}");
            Assert.IsTrue(HuntingGrounds.InPvpArea(new Vector3(from + 0.1f, 0f, z)), "2구역");
        }

        [UnityTest]
        public IEnumerator FieldPkKill_PaysNoHonor_ContentEntryPointDoes()
        {
            yield return Boot();
            var hostile = HostileAtPvpSpot(out _);
            var self = PrototypeBootstrap.Player.Self;
            int level = self.GetComponent<PlayerProgression>().Level;
            _boot.Bag.HonorLog.Clear();
            int before = _boot.Bag.Honor, raised = 0;
            _boot.HonorGained += (amount, name) => raised++;

            hostile.ReceiveDamage(new ProjectJ.Core.Combat.DamageResult(1_000_000, false), self);
            yield return null;
            Assert.IsTrue(hostile.IsDead);
            Assert.AreEqual(before, _boot.Bag.Honor, "필드 PK: 명예 0");
            Assert.AreEqual(0, _boot.Bag.HonorLog.Count);
            Assert.AreEqual(0, raised);

            int paid = _boot.GrantHonor(ProjectJ.Core.Combat.HonorSource.Arena, "rival:32", 32, "상대");
            Assert.AreEqual(ProjectJ.Core.Combat.HonorRules.Reward(32, level), paid);
            Assert.AreEqual(before + paid, _boot.Bag.Honor);
            Assert.AreEqual(1, raised);
        }

        /// <summary>The leak places of 지시서 §0.2, checked on real hits and 침입 rather than on the area function alone.</summary>
        [UnityTest]
        public IEnumerator LeakPlaces_BlockHitsAndTargeting()
        {
            yield return Boot();
            var hostile = HostileAtPvpSpot(out _);
            var player = PrototypeBootstrap.Player;
            var gap = new Vector3(91f, 0f, HuntingGrounds.PositionOf(14).z);
            var emptyCell = new Vector3(60f, 0f, HuntingGrounds.PositionOf(30).z);
            var road = Vector3.Lerp(HuntingGrounds.PositionOf(29), HuntingGrounds.PositionOf(30), 0.5f);
            foreach (var p in new[] { gap, emptyCell, road })
            {
                Ground(p);
                player.Teleport(p);
                hostile.transform.position = p + new Vector3(2f, 0f, 0f);
                player.Self.HealToFull();
                float mine = player.Self.Health, theirs = hostile.Health;
                player.Self.ReceiveDamage(new ProjectJ.Core.Combat.DamageResult(5, false), hostile);
                hostile.ReceiveDamage(new ProjectJ.Core.Combat.DamageResult(5, false), player.Self);
                Assert.AreEqual(mine, player.Self.Health, $"{p} 피격 없음");
                Assert.AreEqual(theirs, hostile.Health, $"{p} 공격 불가");
                Assert.IsFalse(player.Engage(hostile), $"{p} 지정 불가");
            }
        }

        /// <summary>2구역 is open everywhere: roads and empty ground included.</summary>
        [Test]
        public void LaterZones_AllowPvpOnEmptyGroundAndRoads()
        {
            var c = HuntingGrounds.Zones[1].Center;
            foreach (var p in new[]
            {
                new Vector3(c.x, 0f, c.y),
                new Vector3(c.x + 700f, 0f, c.y + 650f),
                new Vector3(HuntingGrounds.PvpZonesFromX + 1f, 0f, c.y),
                new Vector3(HuntingGrounds.Zones[2].X, 0f, c.y),
            })
                Assert.IsTrue(HuntingGrounds.InPvpArea(p), p.ToString());
        }

        [UnityTest]
        public IEnumerator RepeatDeathProtection_NotAfterOne_StopsInvasion_LeavesCompanionsOut()
        {
            yield return Boot();
            _boot.FieldPlayers.InvadeDelay = 0f;
            var spot = HuntingGrounds.PositionOf(32);
            Ground(spot);
            var player = PrototypeBootstrap.Player;
            player.Teleport(spot);
            _boot.FieldPlayers.Tick(); // spawn
            Combatant hostile = null, friendly = null;
            foreach (var c in FieldPlayersNear(spot))
                if (c.GetComponent<FieldPlayer>().Hostile) hostile = c;
                else friendly = c;
            Assert.IsNotNull(hostile);
            Assert.IsNotNull(friendly);
            hostile.GetComponent<CompanionController>().enabled = false;
            friendly.GetComponent<CompanionController>().enabled = false;
            _boot.FieldPlayers.enabled = false;

            for (int death = 1; death <= 2; death++)
            {
                player.Teleport(spot);
                hostile.transform.position = spot + new Vector3(2f, 0f, 0f);
                player.Self.ReceiveDamage(new ProjectJ.Core.Combat.DamageResult(1_000_000, false), hostile);
                Assert.IsTrue(player.RespawnInTown());
                player.Teleport(spot);
                Assert.AreEqual(death == 2, Combatant.PvpBlocked(player.Self, hostile), $"after death {death}");
            }

            _boot.FieldPlayers.Tick();
            Assert.IsNull(_boot.FieldPlayers.Invader, "보호 중인 상대는 침입하지 않음");
            friendly.transform.position = spot + new Vector3(-2f, 0f, 0f);
            Assert.IsFalse(Combatant.PvpBlocked(friendly, hostile), "동료·호의 플레이어는 보호 대상 아님");
        }

        [UnityTest]
        public IEnumerator PvpDeath_GoesToRevengeList_ShownInHonorWindow_WhereYouCanBuy()
        {
            yield return Boot();
            var hostile = HostileAtPvpSpot(out _);
            var player = PrototypeBootstrap.Player;
            new GameObject("HUD").AddComponent<ProjectJ.UI.PrototypeHud>();
            yield return null;
            _boot.Revenge.Entries.Clear();
            player.Self.ReceiveDamage(new ProjectJ.Core.Combat.DamageResult(1_000_000, false), hostile);
            Assert.AreEqual(1, _boot.Revenge.Entries.Count);
            var entry = _boot.Revenge.Entries[0];
            Assert.AreEqual("rival:32", entry.OpponentId);
            Assert.IsNotEmpty(entry.ClassName);
            Assert.IsTrue(player.RespawnInTown());

            var offer = ProjectJ.Core.Items.HonorShop.Offers[0];
            _boot.Bag.Honor = offer.Price;
            int had = _boot.Bag.CountOf(offer.ConsumableId);
            foreach (var b in Resources.FindObjectsOfTypeAll<UnityEngine.UI.Button>())
                if (b.name == "HonorMenuButton") b.onClick.Invoke();
            yield return null;
            Assert.IsTrue(ShowsText($"{entry.Nickname} (Lv.32 사냥터)"), "복수 목록 표시");
            Assert.IsTrue(ShowsText("PvP 경기장·길드전에서 획득 (준비 중)"), "획득처 안내");
            Assert.IsNotNull(ProjectJ.Gameplay.ItemIcons.Menu("honor"), "명예 아이콘");
            Press("HonorBuy0");
            Assert.AreEqual(0, _boot.Bag.Honor);
            Assert.AreEqual(had + offer.Count, _boot.Bag.CountOf(offer.ConsumableId));
        }

        [UnityTest]
        public IEnumerator LowSpot_OnlyFriendly()
        {
            yield return Boot();
            var spot = HuntingGrounds.PositionOf(3);
            Ground(spot);
            PrototypeBootstrap.Player.Teleport(spot);
            _boot.FieldPlayers.Tick();
            var near = FieldPlayersNear(spot);
            Assert.AreEqual(1, near.Count);
            Assert.IsFalse(near[0].GetComponent<FieldPlayer>().Hostile, "초보 사냥터에는 적대 플레이어 없음");
        }
    }
}
