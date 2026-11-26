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
        public IEnumerator SpotFromLevelTen_HasHostileAndFriendly_DetectedAndTargetable()
        {
            yield return Boot();
            Assert.IsNotNull(_boot.FieldPlayers);
            var spot = HuntingGrounds.PositionOf(12);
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
            StringAssert.Contains("Lv.12", NearbyDetector.NameOf(hostile));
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
            var spot = HuntingGrounds.PositionOf(12);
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
            var spot = HuntingGrounds.PositionOf(12);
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
            var spot = HuntingGrounds.PositionOf(12);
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
            var spot = HuntingGrounds.PositionOf(12);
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
            var spot = HuntingGrounds.PositionOf(12);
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
            player.Self.ReceiveDamage(new ProjectJ.Core.Combat.DamageResult(1_000_000, false), hostile);
            yield return null;
            Assert.IsTrue(player.Self.IsDead);
            Assert.IsTrue(player.LastDeathWasPvp);
            Assert.AreEqual("rival:12", player.LastPvpKillerId);
            Assert.AreEqual(exp, prog.Progress.Exp);
            Assert.AreEqual(level, prog.Progress.Level);

            Assert.IsTrue(player.RespawnInTown());
            player.Teleport(spot);
            player.Self.ReceiveDamage(new ProjectJ.Core.Combat.DamageResult(1_000_000, false), null);
            Assert.IsTrue(player.Self.IsDead);
            Assert.IsFalse(player.LastDeathWasPvp, "PvE 사망");
            Assert.IsNull(player.LastPvpKillerId);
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
