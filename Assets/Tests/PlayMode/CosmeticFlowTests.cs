using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Cosmetics;
using ProjectJ.Core.Items;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ProjectJ.Tests.PlayMode
{
    /// <summary>외형 in play: worn stats on the player, the pet follower, 탑승 / 하차 rules, pet EXP from kills.</summary>
    public class CosmeticFlowTests
    {
        private HashSet<GameObject> _preexisting;
        private PrototypeBootstrap _boot;
        private bool _autoBefore, _potionBefore;

        private static PlayerController Player => PrototypeBootstrap.Player;
        private CosmeticCollection Looks => _boot.Cosmetics;

        [SetUp]
        public void SetUp()
        {
            _preexisting = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            _autoBefore = GameSettings.AutoCombat;
            _potionBefore = GameSettings.AutoPotion;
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
            GameSettings.AutoCombat = _autoBefore;
            GameSettings.AutoPotion = _potionBefore;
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
            yield return null;
            foreach (var s in _boot.SpotSpawners) s.EnsureSpawned(); // the tests reach for far spots' monsters
        }

        private CosmeticInstance Wear(string defId)
        {
            var inst = Looks.Add(defId);
            Looks.Equip(inst.Uid);
            return inst;
        }

        [UnityTest]
        public IEnumerator WornCostumesAndPet_ChangeThePlayersStats_AndThePetFollows()
        {
            yield return Boot();
            var before = Player.Self.Stats;
            Wear("cw_3_a");
            Wear("cb_3_a");
            Wear(CosmeticCatalog.PetOf(PetSpecies.ShardFox, ItemGrade.Rare).Id);
            yield return null;

            var after = Player.Self.Stats;
            Assert.AreEqual(before.Attack + 190f, after.Attack, 0.01f, "영웅 무기 코스튬 공격력 190");
            Assert.Less(after.AttackInterval, before.AttackInterval, "공격 속도");
            Assert.AreEqual(before.Defense + 190f, after.Defense, 0.01f, "영웅 전신 코스튬 방어력 190");
            Assert.AreEqual(before.ExpGain + 0.375f, after.ExpGain, 1e-4f);
            Assert.Greater(after.Penetration, before.Penetration, "파편여우: 관통");
            Assert.Greater(after.Evasion, before.Evasion, "전신 회피");

            var presenter = Player.GetComponent<CosmeticPresenter>();
            Assert.IsNotNull(presenter.Pet);
            Player.Teleport(Player.transform.position + new Vector3(5f, 0f, 0f));
            yield return new WaitForSeconds(1.5f);
            Assert.Less(Vector3.Distance(presenter.Pet.transform.position, Player.transform.position), 2.5f, "the pet catches up");

            Looks.Unequip(CosmeticKind.Pet);
            Looks.Unequip(CosmeticKind.WeaponCostume);
            Looks.Unequip(CosmeticKind.BodyCostume);
            yield return null;
            Assert.IsNull(presenter.Pet);
            Assert.AreEqual(before.Attack, Player.Self.Stats.Attack, 0.01f);
        }

        [UnityTest]
        public IEnumerator Mount_OnlyWithAWornMount_SpeedOnlyWhileRiding_EvasionAlways()
        {
            yield return Boot();
            Assert.IsFalse(Player.Mount(), "nothing to ride");
            float evasion = Player.Self.Stats.Evasion;
            Wear("mt_2_a");
            yield return null;
            Assert.Greater(Player.Self.Stats.Evasion, evasion, "회피 applies just by wearing it");
            Assert.IsFalse(Player.IsMounted);
            Assert.AreEqual(0f, Player.MountSpeedAdd);

            // Walk 0.6 s on foot, then 0.6 s riding.
            Player.InputOverride = new Vector2(1f, 0f);
            Vector3 a = Player.transform.position;
            yield return new WaitForSeconds(0.6f);
            float onFoot = Vector3.Distance(a, Player.transform.position);
            Assert.IsTrue(Player.Mount());
            Assert.AreEqual(CosmeticCatalog.MountSpeedByGrade[2], Player.MountSpeedAdd, 1e-4f);
            Vector3 b = Player.transform.position;
            yield return new WaitForSeconds(0.6f);
            float riding = Vector3.Distance(b, Player.transform.position);
            Player.InputOverride = null;
            Assert.Greater(riding, onFoot * 1.25f, $"riding {riding:0.00} m vs on foot {onFoot:0.00} m");
            Assert.IsTrue(Player.IsMounted, "manual movement does not dismount");
            Assert.IsTrue(Player.GetComponent<CosmeticPresenter>().MountVisible);

            Looks.Unequip(CosmeticKind.Mount);
            yield return null;
            Assert.IsFalse(Player.IsMounted, "removing the mount dismounts");
        }

        [UnityTest]
        public IEnumerator AutoMove_RidesByItself_AndAttackingOrGettingHitDismounts()
        {
            yield return Boot();
            Wear("mt_0_b");
            yield return null;

            Assert.IsTrue(_boot.BeginTravel(HuntingGrounds.PositionOf(3), "Lv.3", out _), "map travel");
            Assert.IsTrue(Player.IsMounted, "자동 이동 = 자동 탑승");
            Player.CancelTravel();

            Player.Self.NotifyAttacked(); // basic attack or skill
            Assert.IsFalse(Player.IsMounted, "attacking dismounts");

            Player.Teleport(HuntingGrounds.PositionOf(2)); // the town blocks all damage
            Assert.IsTrue(Player.ToggleMount(), "탑승 button");
            Assert.IsTrue(Player.IsMounted);
            Player.Self.ReceiveDamage(new DamageResult(5, false), null);
            Assert.IsFalse(Player.IsMounted, "taking damage dismounts");

            Assert.IsTrue(Player.ToggleMount());
            Assert.IsTrue(Player.ToggleMount(), "하차 button");
            Assert.IsFalse(Player.IsMounted);
        }

        /// <summary>
        /// 펫 경험치 던전 end to end: Lv.15 gate, a corridor with 14 monsters + a boss, no travel inside; dying fails without
        /// using the daily entry; the boss down pays the 단계's 펫 경험치 결정 once a day; leaving goes back to town.
        /// </summary>
        [UnityTest]
        public IEnumerator PetDungeon_FailKeepsTheEntry_ClearPaysCrystalsOnceADay()
        {
            yield return Boot();
            var dungeon = _boot.PetDungeon;
            var progression = Player.GetComponent<PlayerProgression>();
            dungeon.Select(0);
            Assert.IsFalse(dungeon.Begin(), "Lv.15 gate");
            while (progression.Level < 15) progression.GainExp(ProjectJ.Core.Growth.LevelCurve.ExpToNext(progression.Level));

            Assert.IsTrue(dungeon.Begin());
            yield return null;
            Assert.IsTrue(_boot.InInstance);
            Assert.AreEqual(PetDungeonRules.Monsters + 1, dungeon.Monsters.Count, "14 monsters + the boss");
            Assert.IsTrue(dungeon.Boss.IsBoss);
            Assert.Less(Vector3.Distance(Player.transform.position, dungeon.StartPoint), 2f, "starts at the corridor's start");
            foreach (var m in dungeon.Monsters)
                Assert.Greater(m.transform.position.z, dungeon.StartPoint.z, "everything lies ahead along the corridor");
            Assert.IsFalse(_boot.InstantTravel(_boot.Towns[0].Center, "마을", out _), "no travel inside");

            Player.Self.ReceiveDamage(new DamageResult(9_999_999, false), dungeon.Boss);
            yield return null;
            Assert.AreEqual(PetDungeonState.Failed, dungeon.State);
            Assert.AreEqual(1, dungeon.Lockout.Remaining, "a failure keeps today's entry");
            dungeon.Leave();
            yield return null;
            Assert.IsFalse(_boot.InInstance);
            Assert.IsFalse(Player.Self.IsDead);

            Assert.IsTrue(dungeon.Begin());
            yield return null;
            dungeon.Boss.ReceiveDamage(new DamageResult(99_999_999, false), Player.Self);
            yield return null;
            Assert.AreEqual(PetDungeonState.Cleared, dungeon.State);
            var got = dungeon.LastRewards;
            Assert.AreEqual(PetDungeonRules.Tiers[0].ItemCount, got[0] + got[1] + got[2]);
            for (int i = 0; i < 3; i++) Assert.AreEqual(got[i], Looks.PetExpItemCount((PetExpItem)i));
            Assert.AreEqual(0, dungeon.Lockout.Remaining);
            dungeon.Leave();
            yield return null;
            Assert.IsFalse(dungeon.Begin(), "once a day");

            var pet = Wear(CosmeticCatalog.PetOf(PetSpecies.ShardFox, ItemGrade.Normal).Id);
            int used = Looks.UsePetExpItems(PetExpItem.Small, 99, out _) + Looks.UsePetExpItems(PetExpItem.Medium, 99, out _) +
                       Looks.UsePetExpItems(PetExpItem.Large, 99, out _);
            Assert.AreEqual(PetDungeonRules.Tiers[0].ItemCount, used);
            Assert.Greater(pet.Level, 1, "the crystals raised the worn pet");
        }

        [UnityTest]
        public IEnumerator Kills_GiveThePetNothing_PetExpLevelsItUp()
        {
            yield return Boot();
            var pet = Wear(CosmeticCatalog.PetOf(PetSpecies.EmberLizard, ItemGrade.Normal).Id);
            float attack = Player.Self.Stats.BasicAttackPower;
            int levels = 0;
            var progression = Player.GetComponent<PlayerProgression>();
            progression.PetLevelUp += (_, __) => levels++;

            Player.Teleport(HuntingGrounds.PositionOf(1));
            var monster = _boot.SpotSpawners[0].Units[0].unit;
            monster.ReceiveDamage(new DamageResult(999999, false), Player.Self);
            yield return null;
            Assert.AreEqual(0, pet.Exp, "pets only follow: kills give them no EXP");
            Assert.AreEqual(1, pet.Level);

            progression.GivePetExp(CosmeticRules.PetExpToNext(pet.Level));
            Assert.GreaterOrEqual(pet.Level, 2);
            Assert.GreaterOrEqual(levels, 1);
            yield return null;
            Assert.Greater(Player.Self.Stats.BasicAttackPower, attack, "pet level raises its abilities");
        }
    }
}
