using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Items;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ProjectJ.Tests.PlayMode
{
    public class SaveFlowTests
    {
        private HashSet<GameObject> _preexisting;
        private string _path;

        [SetUp]
        public void SetUp()
        {
            _preexisting = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            _path = Path.Combine(Application.temporaryCachePath, $"save-test-{System.Guid.NewGuid():N}.json");
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = new Vector3(5f, 1f, 5f);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!_preexisting.Contains(go)) Object.Destroy(go);
            foreach (var f in Directory.GetFiles(Path.GetDirectoryName(_path), Path.GetFileName(_path) + "*")) File.Delete(f);
        }

        private IEnumerator Boot(ClassId cls = ClassId.BladeDancer)
        {
            var boot = new GameObject("Boot").AddComponent<PrototypeBootstrap>();
            boot.MonsterCount = 0;
            boot.StartingClass = cls;
            boot.UseSaveFile = true;
            boot.SavePathOverride = _path;
            yield return null;
        }

        private static PrototypeBootstrap Boot0 => PrototypeBootstrap.Instance;
        private static PlayerProgression Progression => PrototypeBootstrap.Player.GetComponent<PlayerProgression>();

        private IEnumerator Restart()
        {
            Object.Destroy(Boot0.gameObject);
            Object.Destroy(PrototypeBootstrap.Player.gameObject);
            yield return null;
            yield return Boot();
        }

        [UnityTest]
        public IEnumerator SaveThenLoad_RestoresAccount()
        {
            yield return Boot();
            Assert.AreEqual(SaveLoadStatus.New, Boot0.LoadStatus);

            // Blade Dancer: level 5, an enhanced weapon worn, currencies, a spare item.
            Progression.GainExp(ProjectJ.Core.Growth.LevelCurve.ExpToNext(1) + ProjectJ.Core.Growth.LevelCurve.ExpToNext(2) + ProjectJ.Core.Growth.LevelCurve.ExpToNext(3) + ProjectJ.Core.Growth.LevelCurve.ExpToNext(4));
            var weapon = ItemGenerator.Generate(ItemCatalog.FindTemplate("wpn_shard_blade"), ItemGrade.Heroic, 3, new SystemRandomSource(1));
            weapon.Enhance = 4;
            Boot0.Bag.TryAdd(weapon);
            Progression.Equipment.Equip(Boot0.Bag, weapon.Uid, Progression.Level);
            var spare = ItemGenerator.Generate(ItemCatalog.FindTemplate("rng_ember_ring"), ItemGrade.Rare, 2, new SystemRandomSource(2));
            Boot0.Bag.TryAdd(spare);
            Boot0.Bag.AddCurrency(777, 33, 4);
            float attack = PrototypeBootstrap.Player.Self.Stats.Attack;

            // Tracker gets one level, and is the last class played.
            Boot0.SwitchClass(ClassId.Tracker);
            yield return null;
            Progression.GainExp(ProjectJ.Core.Growth.LevelCurve.ExpToNext(1));
            Boot0.Raid.Lockout.TryConsume();
            Assert.IsTrue(Boot0.SaveNow());
            Assert.IsTrue(File.Exists(_path));

            yield return Restart();

            Assert.AreEqual(SaveLoadStatus.Loaded, Boot0.LoadStatus);
            Assert.AreEqual(ClassId.Tracker, Progression.Class.Id, "last class restored");
            Assert.AreEqual(2, Progression.Level);
            Assert.AreEqual(777, Boot0.Bag.Gold);
            Assert.AreEqual(33, Boot0.Bag.Shards);
            Assert.AreEqual(4, Boot0.Bag.RiftCores);
            Assert.IsNotNull(Boot0.Bag.Find(spare.Uid));
            Assert.AreEqual(2, Boot0.Raid.Lockout.Remaining);

            Boot0.SwitchClass(ClassId.BladeDancer);
            yield return null;
            Assert.AreEqual(5, Progression.Level);
            var worn = Progression.Equipment[EquipSlot.Weapon];
            Assert.AreEqual(weapon.Uid, worn.Uid);
            Assert.AreEqual(4, worn.Enhance);
            Assert.AreEqual(attack, PrototypeBootstrap.Player.Self.Stats.Attack, 1e-3, "stats rebuilt from saved gear");

            var fresh = ItemGenerator.Generate(ItemCatalog.FindTemplate("hlm_moss_hood"), ItemGrade.Normal, 1, new SystemRandomSource(3));
            Assert.Greater(fresh.Uid, spare.Uid, "item ids keep increasing after load");
        }

        [UnityTest]
        public IEnumerator Autosave_WritesAfterDelay()
        {
            yield return Boot();
            Boot0.AutosaveDelay = 0.2f;
            Boot0.Bag.AddCurrency(5, 0);
            Assert.IsFalse(File.Exists(_path));
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.IsTrue(File.Exists(_path));
            StringAssert.Contains("\"Gold\":5", File.ReadAllText(_path));
        }

        [UnityTest]
        public IEnumerator NewerVersionFile_IsNeverOverwritten_AndKeptAsCopy()
        {
            const string newer = "{\"Version\":99,\"Bag\":{\"Gold\":123}}";
            File.WriteAllText(_path, newer);
            yield return Boot();
            Assert.AreEqual(SaveLoadStatus.NewerVersion, Boot0.LoadStatus);
            new GameObject("HUD").AddComponent<ProjectJ.UI.PrototypeHud>();
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.IsTrue(System.Array.Exists(Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsSortMode.None),
                x => x.isActiveAndEnabled && x.text.StartsWith("저장되지 않습니다")), "저장 안 됨 안내");
            // Both hang from the top centre: the 침입 경고 bar must start below the warning.
            var warning = System.Array.Find(Resources.FindObjectsOfTypeAll<UnityEngine.UI.Text>(), x => x.name == "UnsavedWarning").rectTransform;
            var bar = System.Array.Find(Resources.FindObjectsOfTypeAll<UnityEngine.UI.Image>(), x => x.name == "InvasionAlert").rectTransform;
            Assert.LessOrEqual(bar.anchoredPosition.y + bar.sizeDelta.y / 2f, warning.anchoredPosition.y - warning.sizeDelta.y / 2f, "겹침 없음");

            Boot0.AutosaveDelay = 0.2f;
            Boot0.Bag.AddCurrency(5, 0);
            yield return new WaitForSecondsRealtime(0.5f); // autosave
            Assert.IsFalse(Boot0.SaveNow(), "지금 저장");
            Object.Destroy(Boot0.gameObject); // leaving the scene saves too
            yield return null;

            Assert.AreEqual(newer, File.ReadAllText(_path), "원본 그대로");
            Assert.AreEqual(newer, File.ReadAllText(_path + ".newer.bak"), "사본 보관");
        }

        [UnityTest]
        public IEnumerator CorruptFile_StartsFresh_AndKeepsBackup()
        {
            File.WriteAllText(_path, "{ this is not json");
            yield return Boot();
            Assert.AreEqual(SaveLoadStatus.RecoveredFromCorrupt, Boot0.LoadStatus);
            Assert.AreEqual(1, Progression.Level);
            Assert.IsFalse(File.Exists(_path));
            Assert.AreEqual(1, Directory.GetFiles(Path.GetDirectoryName(_path), Path.GetFileName(_path) + ".corrupt-*").Length);
        }
    }
}
