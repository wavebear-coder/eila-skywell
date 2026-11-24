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
    public class EnhanceTests
    {
        private sealed class FixedRandom : IRandomSource
        {
            private readonly float _value;
            public FixedRandom(float value) => _value = value;
            public float NextFloat() => _value;
        }

        private HashSet<GameObject> _preexisting;
        private PrototypeBootstrap _boot;
        private IRandomSource _randomBefore;

        [SetUp]
        public void SetUp()
        {
            _preexisting = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            _randomBefore = EnhanceService.Random;
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = new Vector3(5f, 1f, 5f);
        }

        [TearDown]
        public void TearDown()
        {
            EnhanceService.Random = _randomBefore;
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!_preexisting.Contains(go)) Object.Destroy(go);
        }

        private IEnumerator Boot()
        {
            _boot = new GameObject("Boot").AddComponent<PrototypeBootstrap>();
            _boot.MonsterCount = 0;
            yield return null;
        }

        private static PlayerProgression Progression => PrototypeBootstrap.Player.GetComponent<PlayerProgression>();
        private static Combatant Self => PrototypeBootstrap.Player.Self;

        [UnityTest]
        public IEnumerator EnhancingEquippedWeapon_RaisesAttackImmediately()
        {
            yield return Boot();
            _boot.Bag.AddCurrency(10_000_000, 1_000);
            _boot.Bag.AddScrolls(EnhanceScroll.Weapon, 100);
            var weapon = ItemGenerator.Generate(ItemCatalog.FindTemplate("wpn_shard_blade"), ItemGrade.Normal, 1, new SystemRandomSource(1));
            _boot.Bag.TryAdd(weapon);
            Progression.Equipment.Equip(_boot.Bag, weapon.Uid, 1);
            float attack = Self.Stats.Attack;

            EnhanceService.Random = new FixedRandom(0f); // always succeed
            for (int i = 0; i < 5; i++)
                Assert.AreEqual(EnhanceOutcome.Success, EnhanceService.Attempt(weapon, _boot.Bag, Progression.Equipment));

            Assert.AreEqual(5, weapon.Enhance);
            Assert.AreEqual(attack - weapon.MainValue + weapon.EffectiveMainValue, Self.Stats.Attack, 1e-3);
            Assert.Greater(Self.Stats.Attack, attack);
        }

        [UnityTest]
        public IEnumerator FailedAttempt_KeepsStats_AndItem()
        {
            yield return Boot();
            _boot.Bag.AddCurrency(10_000_000, 1_000);
            _boot.Bag.AddScrolls(EnhanceScroll.Armor, 100);
            var helmet = ItemGenerator.Generate(ItemCatalog.FindTemplate("hlm_moss_hood"), ItemGrade.Normal, 1, new SystemRandomSource(1));
            helmet.Enhance = 9;
            _boot.Bag.TryAdd(helmet);
            Progression.Equipment.Equip(_boot.Bag, helmet.Uid, 1);
            float hp = Self.Stats.MaxHealth;

            EnhanceService.Random = new FixedRandom(0.99f); // +10 is 30%: fail
            Assert.AreEqual(EnhanceOutcome.Failed, EnhanceService.Attempt(helmet, _boot.Bag, Progression.Equipment));
            Assert.AreEqual(9, helmet.Enhance);
            Assert.AreSame(helmet, Progression.Equipment[EquipSlot.Helmet]);
            Assert.AreEqual(hp, Self.Stats.MaxHealth, 1e-3);
        }
    }
}
