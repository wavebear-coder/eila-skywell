using System.IO;
using NUnit.Framework;
using ProjectJ.Gameplay;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace ProjectJ.Tests.EditMode
{
    /// <summary>게임 이름 변경: 표시 이름 · 번들 ID와 옛 저장 폴더 이전.</summary>
    public class LegacyDataMigrationTests
    {
        private string _root, _from, _to;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "eila-migration-" + System.Guid.NewGuid().ToString("N"));
            _from = Path.Combine(_root, LegacyDataMigration.LegacyProductName);
            _to = Path.Combine(_root, "new");
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
        }

        private static void Put(string dir, string relative, string text)
        {
            string path = Path.Combine(dir, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, text);
        }

        private string Get(string relative) => File.ReadAllText(Path.Combine(_to, relative));

        [Test]
        public void CopiesSaveAndAccounts_KeepingTheOldFolder()
        {
            Put(_from, "save.json", "single");
            Put(_from, "servers/s1/account.json", "account");

            Assert.IsTrue(LegacyDataMigration.Migrate(_from, _to));
            Assert.AreEqual("single", Get("save.json"));
            Assert.AreEqual("account", Get("servers/s1/account.json"));
            Assert.IsTrue(File.Exists(Path.Combine(_from, "servers/s1/account.json")));
        }

        [Test]
        public void NeverOverwritesNewData()
        {
            Put(_from, "save.json", "old");
            Put(_from, "servers/s1/account.json", "old");
            Put(_to, "servers/s1/account.json", "new");

            Assert.IsFalse(LegacyDataMigration.Migrate(_from, _to));
            Assert.AreEqual("new", Get("servers/s1/account.json"));
            Assert.IsFalse(File.Exists(Path.Combine(_to, "save.json")));
        }

        [Test]
        public void RetriesAfterAHalfCopy()
        {
            Put(_from, "servers/s1/account.json", "account");
            Put(_to, "servers.migrating/s1/account.json", "half");

            Assert.IsTrue(LegacyDataMigration.Migrate(_from, _to));
            Assert.AreEqual("account", Get("servers/s1/account.json"));
        }

        [Test]
        public void NoOldFolder_DoesNothing()
        {
            Assert.IsFalse(LegacyDataMigration.Migrate(_from, _to));
            Assert.IsFalse(Directory.Exists(_to));
        }

        [Test]
        public void ProductNameIsTheGameName_BundleIdIsWavebear()
        {
            Assert.AreEqual("에일라: 하늘샘 순례", PlayerSettings.productName);
            Assert.AreEqual("com.wavebear.eilaskywell", PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android));
            Assert.AreEqual("com.wavebear.eilaskywell", PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.iOS));
        }
    }
}
