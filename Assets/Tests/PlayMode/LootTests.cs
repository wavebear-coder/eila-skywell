using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectJ.Core.Items;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ProjectJ.Tests.PlayMode
{
    public class LootTests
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

        /// <summary>Boots with a monster whose loot always contains one item, gold and shards.</summary>
        private IEnumerator Boot(ClassId cls = ClassId.BladeDancer)
        {
            var items = DefaultContent.CreateItems();
            var monster = DefaultContent.CreateMossBlob(items);
            monster.LootTable.ItemChance = 1f;
            monster.LootTable.ShardChance = 1f;
            _boot = new GameObject("Boot").AddComponent<PrototypeBootstrap>();
            _boot.Items = items;
            _boot.MonsterData = monster;
            _boot.MonsterCount = 0;
            _boot.StartingClass = cls;
            yield return null;
        }

        private static PlayerController Player => PrototypeBootstrap.Player;
        private static PlayerProgression Progression => Player.GetComponent<PlayerProgression>();

        private ItemInstance AddToBag(string templateId, ItemGrade grade = ItemGrade.Normal, int level = 1)
        {
            var item = ItemGenerator.Generate(ItemCatalog.FindTemplate(templateId), grade, level, new Core.Combat.SystemRandomSource(1));
            Assert.IsTrue(_boot.Bag.TryAdd(item));
            return item;
        }

        [UnityTest]
        public IEnumerator KillingMonster_SpawnsLoot_ThatIsPickedUpNearby()
        {
            yield return Boot();
            var monster = _boot.Spawner.SpawnAt(Player.transform.position + new Vector3(1f, 0f, 0f));
            monster.GetComponent<MonsterController>().enabled = false;
            var messages = new List<string>();
            LootPickup.Collected += (text, _) => messages.Add(text);

            CombatService.Hit(Player.Self, monster, 1000f);
            Assert.Greater(Object.FindObjectsByType<LootPickup>().Length, 0, "loot spawned");

            yield return new WaitForSeconds(2f);
            Assert.AreEqual(1, _boot.Bag.Items.Count);
            Assert.Greater(_boot.Bag.Gold, 0);
            Assert.Greater(_boot.Bag.Shards, 0);
            Assert.AreEqual(0, Object.FindObjectsByType<LootPickup>().Length);
            Assert.IsTrue(messages.Exists(m => m.StartsWith("획득")));
        }

        [UnityTest]
        public IEnumerator LootFarAway_IsNotCollected()
        {
            yield return Boot();
            var monster = _boot.Spawner.SpawnAt(Player.transform.position + new Vector3(10f, 0f, 0f));
            monster.GetComponent<MonsterController>().enabled = false;
            CombatService.Hit(Player.Self, monster, 1000f);
            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(0, _boot.Bag.Items.Count);
            Assert.Greater(Object.FindObjectsByType<LootPickup>().Length, 0);
        }

        [UnityTest]
        public IEnumerator FullBag_LeavesItemOnGround()
        {
            yield return Boot();
            _boot.Bag.Capacity = 0;
            var monster = _boot.Spawner.SpawnAt(Player.transform.position + new Vector3(1f, 0f, 0f));
            monster.GetComponent<MonsterController>().enabled = false;
            CombatService.Hit(Player.Self, monster, 1000f);
            yield return new WaitForSeconds(2f);
            Assert.AreEqual(0, _boot.Bag.Items.Count);
            Assert.Greater(_boot.Bag.Gold, 0, "currency is still collected");
            Assert.AreEqual(1, Object.FindObjectsByType<LootPickup>().Length, "item waits on the ground");
        }

        [UnityTest]
        public IEnumerator EquippingWeapon_RaisesAttack_UnequipRestores()
        {
            yield return Boot();
            float attack = Player.Self.Stats.Attack;
            var weapon = AddToBag("wpn_shard_blade");
            weapon.Options.Clear(); // 노말 now rolls one option line; isolate the main stat

            Assert.AreEqual(EquipResult.Success, Progression.Equipment.Equip(_boot.Bag, weapon.Uid, Progression.Level));
            Assert.AreEqual(attack + weapon.MainValue, Player.Self.Stats.Attack, 1e-3);

            Assert.AreEqual(EquipResult.Success, Progression.Equipment.Unequip(_boot.Bag, EquipSlot.Weapon));
            Assert.AreEqual(attack, Player.Self.Stats.Attack, 1e-3);
        }

        [UnityTest]
        public IEnumerator AnyTierItem_CanBeEquippedAtLevelOne_NoLevelLimit()
        {
            yield return Boot();
            var armor = AddToBag("arm_t9", level: 1); // 균열의 심연 갑옷, dropped "at" Lv.1
            Assert.AreEqual(EquipResult.Success, Progression.Equipment.Equip(_boot.Bag, armor.Uid, Progression.Level));
            Assert.AreEqual(81, armor.ItemLevel, "fixed item level of its tier");
        }

        [UnityTest]
        public IEnumerator Bag_IsShared_EquipmentIsPerClass()
        {
            yield return Boot(ClassId.BladeDancer);
            var helmet = AddToBag("hlm_moss_hood");
            var spare = AddToBag("bts_trail_boots");
            Progression.Equipment.Equip(_boot.Bag, helmet.Uid, 1);
            float bdHealth = Player.Self.Stats.MaxHealth;

            _boot.SwitchClass(ClassId.Tracker);
            yield return null;
            Assert.IsNull(Progression.Equipment[EquipSlot.Helmet], "tracker has its own empty equipment");
            Assert.AreSame(spare, _boot.Bag.Find(spare.Uid), "bag shared");

            _boot.SwitchClass(ClassId.BladeDancer);
            yield return null;
            Assert.AreSame(helmet, Progression.Equipment[EquipSlot.Helmet]);
            Assert.AreEqual(bdHealth, Player.Self.Stats.MaxHealth, 1e-3, "equipment bonus re-applied");
        }
    }
}
