using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectJ.Core.AI;
using ProjectJ.Core.Combat;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ProjectJ.Tests.PlayMode
{
    /// <summary>Town safe zone (no combat, regen, recall, respawn point) and hit feedback (shake, hit-stop).</summary>
    public class TownAndFeelTests
    {
        private HashSet<GameObject> _preexisting;
        private PrototypeBootstrap _boot;
        private bool _autoBefore, _shakeBefore;

        [SetUp]
        public void SetUp()
        {
            _preexisting = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            _autoBefore = GameSettings.AutoCombat;
            _shakeBefore = GameSettings.ScreenShake;
            GameSettings.AutoCombat = true;
            GameSettings.ScreenShake = true;
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = new Vector3(6f, 1f, 6f);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            GameSettings.AutoCombat = _autoBefore;
            GameSettings.ScreenShake = _shakeBefore;
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!_preexisting.Contains(go)) Object.Destroy(go);
        }

        /// <summary>Town of radius 4 at the origin; the player starts inside it.</summary>
        private IEnumerator Boot(bool feel = false)
        {
            _boot = new GameObject("Boot").AddComponent<PrototypeBootstrap>();
            _boot.MonsterCount = 0;
            _boot.TownRadius = 4f;
            _boot.TownCenter = Vector3.zero;
            _boot.PlayerSpawn = Vector3.zero;
            _boot.RecallTime = 0.4f;
            _boot.HitFeedbackEnabled = feel;
            yield return null;
        }

        private static PlayerController Player => PrototypeBootstrap.Player;

        private Combatant SpawnMonster(Vector3 at) => _boot.Spawner.SpawnAt(at);

        private static void Hurt(Combatant c, int amount) => c.ReceiveDamage(new DamageResult(amount, false, 0), null);

        [UnityTest]
        public IEnumerator InsideTown_NobodyCanBeHurt()
        {
            yield return Boot();
            Assert.IsNotNull(_boot.Town);
            Assert.IsTrue(SafeZone.IsSafe(Player.Self));

            var monster = SpawnMonster(new Vector3(1.5f, 0f, 0f)); // inside the town too
            float monsterHp = monster.Health;
            yield return new WaitForSeconds(1.5f);

            Assert.AreEqual(Player.Self.Stats.MaxHealth, Player.Self.Health, 1e-3, "monster can't attack into town");
            CombatService.Hit(Player.Self, monster, 5f);
            Assert.AreEqual(monsterHp, monster.Health, 1e-3, "player can't attack from town");
            Assert.IsNull(Player.CurrentTarget, "auto-combat doesn't pick targets in town");
        }

        [UnityTest]
        public IEnumerator FieldMonsters_ArePassive_OnlyFightBack()
        {
            yield return Boot();
            Player.Teleport(new Vector3(7f, 0f, 0f));
            var monster = SpawnMonster(new Vector3(8.5f, 0f, 0f)); // right next to the player
            var ai = monster.GetComponent<MonsterController>();
            Assert.IsTrue(ai.Passive, "필드 몬스터 = 비선공");
            GameSettings.AutoCombat = false;
            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(Player.Self.Stats.MaxHealth, Player.Self.Health, 1e-3, "먼저 공격하지 않음");
            Assert.AreEqual(MonsterState.Idle, ai.State);

            monster.ReceiveDamage(new ProjectJ.Core.Combat.DamageResult(1, false), Player.Self);
            yield return new WaitForSeconds(0.3f);
            Assert.That(ai.State == MonsterState.Attack || ai.State == MonsterState.Chase, "맞으면 반격");
            yield return new WaitForSeconds(2.5f);
            Assert.Less(Player.Self.Health, Player.Self.Stats.MaxHealth, "반격으로 피해");
        }

        [UnityTest]
        public IEnumerator MonsterChasing_GivesUpWhenPlayerReachesTown()
        {
            yield return Boot();
            Player.Teleport(new Vector3(7f, 0f, 0f));
            var monster = SpawnMonster(new Vector3(9f, 0f, 0f));
            var ai = monster.GetComponent<MonsterController>();
            GameSettings.AutoCombat = false; // the player just stands there and gets hit
            monster.ReceiveDamage(new ProjectJ.Core.Combat.DamageResult(1, false), Player.Self); // 비선공: provoke it first
            yield return new WaitForSeconds(1.5f);
            Assert.Less(Player.Self.Health, Player.Self.Stats.MaxHealth, "outside town the provoked monster attacks");

            Player.Teleport(Vector3.zero);
            yield return new WaitForSeconds(0.3f);
            Assert.AreNotEqual(MonsterState.Attack, ai.State);
            Assert.AreNotEqual(MonsterState.Chase, ai.State);
            float hp = Player.Self.Health;
            yield return new WaitForSeconds(1f);
            Assert.GreaterOrEqual(Player.Self.Health, hp, "no more damage once in town");
        }

        [UnityTest]
        public IEnumerator Town_RegeneratesPlayerHealth()
        {
            yield return Boot();
            Player.Teleport(new Vector3(10f, 0f, 0f));
            Hurt(Player.Self, Mathf.RoundToInt(Player.Self.Stats.MaxHealth * 0.6f));
            float hurt = Player.Self.Health;
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(hurt, Player.Self.Health, 1e-3, "no regen outside");

            Player.Teleport(Vector3.zero);
            yield return new WaitForSeconds(1f);
            Assert.Greater(Player.Self.Health, hurt + Player.Self.Stats.MaxHealth * 0.04f);
        }

        [UnityTest]
        public IEnumerator Recall_TeleportsHome_AndDamageCancelsIt()
        {
            yield return Boot();
            var field = new Vector3(15f, 0f, 0f);
            Player.Teleport(field);
            yield return null;

            Assert.IsTrue(_boot.BeginRecall());
            Assert.IsTrue(Player.IsRecalling);
            yield return null;
            Hurt(Player.Self, 5);
            Assert.IsFalse(Player.IsRecalling, "hit interrupts the channel");
            yield return new WaitForSeconds(0.6f);
            Assert.Greater(CombatantRegistry.FlatDistance(Player.transform.position, Vector3.zero), 10f);

            bool? ended = null;
            Player.RecallEnded += ok => ended = ok;
            Assert.IsTrue(_boot.BeginRecall());
            yield return new WaitForSeconds(0.7f);
            Assert.AreEqual(true, ended);
            Assert.IsTrue(SafeZone.IsSafe(Player.Self), "arrived in town");
            Assert.IsFalse(_boot.BeginRecall(), "already in town");
        }

        [UnityTest]
        public IEnumerator Respawn_IsInTown_EvenAfterSwitchingClassInTheField()
        {
            yield return Boot();
            Player.Teleport(new Vector3(15f, 0f, 0f));
            _boot.SwitchClass(ClassId.Bulwark);
            yield return null;
            Assert.AreEqual(Vector3.zero, Player.SpawnPoint);
            Assert.IsFalse(SafeZone.IsSafe(Player.Self));

            Player.RespawnDelay = 0.1f;
            Hurt(Player.Self, 99999);
            Assert.IsTrue(Player.Self.IsDead);
            yield return new WaitForSeconds(0.3f);
            Assert.IsFalse(Player.Self.IsDead);
            Assert.IsTrue(SafeZone.IsSafe(Player.Self));
        }

        [UnityTest]
        public IEnumerator MapAreas_ListTownFirst_AndHudMapRuns()
        {
            yield return Boot();
            var areas = _boot.MapAreas();
            Assert.GreaterOrEqual(areas.Count, 1);
            Assert.IsTrue(areas[0].Safe);
            Assert.AreEqual(_boot.TownName, areas[0].Name);
            Assert.AreEqual(4f, areas[0].Radius);

            // The HUD (with minimap) builds and ticks without errors, including after a class switch.
            new GameObject("HUD").AddComponent<ProjectJ.UI.PrototypeHud>();
            SpawnMonster(new Vector3(8f, 0f, 0f));
            yield return null;
            yield return null;
            Assert.IsNotNull(GameObject.Find("MiniMapFrame"));
            _boot.SwitchClass(ClassId.Tracker);
            yield return null;
            yield return null;
            Assert.IsTrue(GameObject.Find("MiniMapFrame").activeInHierarchy);
        }

        [UnityTest]
        public IEnumerator SpawnerGap_KeepsTheRoadClear()
        {
            var spawner = new GameObject("GapSpawner").AddComponent<MonsterSpawner>();
            spawner.transform.position = new Vector3(0f, 0f, 0f);
            spawner.Monster = DefaultContent.CreateMossBlob();
            spawner.Count = 12;
            spawner.MinRadius = 6f;
            spawner.MaxRadius = 10f;
            spawner.GapDirectionDeg = 90f;
            spawner.GapWidthDeg = 60f;
            spawner.SpawnAll();
            yield return null;
            foreach (var (unit, _) in spawner.Units)
            {
                var p = unit.GetComponent<MonsterController>().Home;
                float deg = Mathf.Atan2(p.z, p.x) * Mathf.Rad2Deg;
                Assert.GreaterOrEqual(Mathf.Abs(Mathf.DeltaAngle(deg, 90f)), 30f - 1e-3f, $"{unit.name} at {deg:0}°");
            }
        }

        [UnityTest]
        public IEnumerator PlayerHit_ShakesCamera_AndHitStopRestoresTime()
        {
            yield return Boot(feel: true);
            Player.Teleport(new Vector3(10f, 0f, 0f));
            var monster = SpawnMonster(new Vector3(20f, 0f, 0f));
            yield return null;
            var cam = Camera.main.GetComponent<QuarterViewCamera>();
            var feel = Object.FindAnyObjectByType<HitFeedback>();
            Assert.IsNotNull(feel);

            CombatService.Hit(Player.Self, monster, 1f);
            Assert.Greater(cam.Trauma, 0f, "hit adds shake");
            Assert.IsTrue(feel.IsHitStopped);
            Assert.Less(Time.timeScale, 1f);

            yield return new WaitForSecondsRealtime(0.25f);
            Assert.IsFalse(feel.IsHitStopped);
            Assert.AreEqual(1f, Time.timeScale, 1e-4);

            GameSettings.ScreenShake = false;
            yield return new WaitForSecondsRealtime(0.6f); // let the old trauma decay
            CombatService.Hit(Player.Self, monster, 1f);
            Assert.AreEqual(0f, cam.Trauma, 1e-4, "shake can be turned off");
        }
    }
}
