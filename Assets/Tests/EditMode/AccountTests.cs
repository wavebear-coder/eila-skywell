using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using ProjectJ.Core.Account;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Cosmetics;
using ProjectJ.Core.Items;
using ProjectJ.Core.Save;
using ProjectJ.Gameplay;

namespace ProjectJ.Tests.EditMode
{
    public class AccountTests
    {
        private static readonly DateTime Now = new DateTime(2026, 11, 24, 12, 0, 0, DateTimeKind.Utc);

        private static CharacterEntry Make(ServerAccount a, string name, int cls = 1)
        {
            Assert.AreEqual(CreateResult.Ok, CharacterRules.Create(a, name, cls, CharacterAppearance.Default(0), Now, null, out var e), name);
            return e;
        }

        [TestCase("", NameCheck.Empty)]
        [TestCase("   ", NameCheck.Empty)]
        [TestCase("별", NameCheck.TooShort)]
        [TestCase("별빛", NameCheck.Ok)]
        [TestCase("Rift77", NameCheck.Ok)]
        [TestCase("열글자이름입니다아", NameCheck.Ok)]
        [TestCase("열한글자이름입니다아요", NameCheck.TooLong)]
        [TestCase("별 빛", NameCheck.InvalidCharacters)]
        [TestCase("별빛!", NameCheck.InvalidCharacters)]
        [TestCase("ㅂㅂ", NameCheck.InvalidCharacters)]
        public void Name_Rules(string name, NameCheck expected)
        {
            Assert.AreEqual(expected, CharacterRules.CheckName(name, new ServerAccount()));
        }

        [Test]
        public void Name_UniquePerServer_CaseInsensitive()
        {
            var a = new ServerAccount();
            Make(a, "Rift");
            Assert.AreEqual(NameCheck.Taken, CharacterRules.CheckName("rift", a));
            Assert.AreEqual(NameCheck.Ok, CharacterRules.CheckName("rift", new ServerAccount()), "another server is a different list");
        }

        [Test]
        public void Create_ThreeSlotsPerServer_ThenFull()
        {
            Assert.AreEqual(2, GameServers.All.Length);
            Assert.AreEqual(3, GameServers.SlotsPerServer);
            var a = new ServerAccount();
            var first = Make(a, "하나");
            Make(a, "둘둘");
            var third = Make(a, "셋셋", 4);
            Assert.IsTrue(a.IsFull);
            Assert.AreEqual(CreateResult.SlotsFull, CharacterRules.Create(a, "넷넷", 0, null, Now, null, out _));
            Assert.AreEqual(third.Id, a.LastCharacterId, "the new character is selected");
            Assert.AreEqual(4, third.ClassId);
            Assert.AreNotEqual(first.Id, third.Id);
        }

        [Test]
        public void Create_RejectsBadNameAndClass()
        {
            var a = new ServerAccount();
            Assert.AreEqual(CreateResult.InvalidName, CharacterRules.Create(a, "x", 0, null, Now, null, out _));
            Assert.AreEqual(CreateResult.InvalidClass, CharacterRules.Create(a, "별빛", 9, null, Now, id => id >= 0 && id < 5, out _));
            Assert.AreEqual(0, a.Characters.Count);
            Assert.AreEqual(CreateResult.Ok, CharacterRules.Create(a, "  별빛  ", 0, null, Now, null, out var e));
            Assert.AreEqual("별빛", e.Name, "trimmed");
        }

        [Test]
        public void Delete_FreesTheSlot_AndMovesSelection()
        {
            var a = new ServerAccount();
            var one = Make(a, "하나");
            Make(a, "둘둘");
            var three = Make(a, "셋셋");
            Assert.AreEqual(DeleteResult.Deleted, CharacterRules.RequestDelete(a, three.Id, Now), "Lv.1: deleted at once");
            Assert.AreEqual(DeleteResult.NotFound, CharacterRules.RequestDelete(a, three.Id, Now));
            Assert.IsFalse(CharacterRules.Delete(a, three.Id));
            Assert.AreEqual(2, a.Characters.Count);
            Assert.AreEqual(one.Id, a.LastCharacterId);
            Assert.IsFalse(a.IsFull);
            Make(a, "셋셋"); // the name is free again
        }

        [Test]
        public void Delete_Level30Plus_Waits24Hours_ThenPurged_DeveloperCanRestore()
        {
            var a = new ServerAccount();
            var low = Make(a, "낮은");
            var high = Make(a, "높은");
            low.Level = 29;
            high.Level = 30;
            a.LastCharacterId = high.Id;

            Assert.AreEqual(DeleteResult.Scheduled, CharacterRules.RequestDelete(a, high.Id, Now));
            Assert.IsTrue(high.PendingDelete);
            Assert.AreEqual(Now.AddHours(24), high.DeleteAt);
            Assert.AreEqual(DeleteResult.AlreadyPending, CharacterRules.RequestDelete(a, high.Id, Now));
            Assert.AreEqual(2, a.Characters.Count, "the slot stays taken while waiting");
            Assert.AreEqual(NameCheck.Taken, CharacterRules.CheckName("높은", a), "so does the name");
            Assert.AreEqual(low.Id, a.LastCharacterId, "selection moves to a playable character");

            Assert.IsEmpty(CharacterRules.PurgeExpired(a, Now.AddHours(23.9)));
            Assert.IsTrue(CharacterRules.Restore(a, high.Id), "developer restore");
            Assert.IsFalse(high.PendingDelete);
            Assert.IsFalse(CharacterRules.Restore(a, high.Id));

            CharacterRules.RequestDelete(a, high.Id, Now);
            CollectionAssert.AreEqual(new[] { high.Id }, CharacterRules.PurgeExpired(a, Now.AddHours(24)));
            Assert.IsNull(a.Find(high.Id));
            Assert.AreEqual(DeleteResult.Deleted, CharacterRules.RequestDelete(a, low.Id, Now), "Lv.29: at once");
            Assert.AreEqual(0, a.Characters.Count);
        }

        [Test]
        public void AccountService_PendingDelete_RestoreAndPurgeOnLoad()
        {
            string root = Path.Combine(Path.GetTempPath(), $"pj-account-{Guid.NewGuid():N}");
            try
            {
                var service = new AccountService(root);
                var account = service.LoadAccount("s1");
                Assert.AreEqual(CreateResult.Ok, service.CreateCharacter("s1", account, "고렙", 0, null, null, out var vet));
                vet.Level = 45;
                Assert.AreEqual(DeleteResult.Scheduled, service.DeleteCharacter("s1", account, vet.Id));
                Assert.IsTrue(File.Exists(service.CharacterPath("s1", vet.Id)), "the save stays while waiting");
                Assert.IsTrue(service.LoadAccount("s1").Find(vet.Id).PendingDelete);
                Assert.IsTrue(service.RestoreCharacter("s1", vet.Id));
                Assert.IsFalse(service.LoadAccount("s1").Find(vet.Id).PendingDelete);

                // Time is up → the next load removes it and moves its save aside.
                account = service.LoadAccount("s1");
                account.Find(vet.Id).DeleteAtUtc = DateTime.UtcNow.AddMinutes(-1).ToString("o");
                service.WriteAccount("s1", account);
                Assert.IsNull(service.LoadAccount("s1").Find(vet.Id));
                Assert.IsFalse(File.Exists(service.CharacterPath("s1", vet.Id)));
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        [Test]
        public void Appearance_StepWraps_SanitizeClamps_RandomStaysInRange()
        {
            var look = CharacterAppearance.Default(1);
            Assert.AreEqual(1, look.Body);
            Assert.AreEqual("긴 머리", CharacterAppearance.HairStyleNames[look.HairStyle]);
            look.Step(AppearancePart.HairStyle, -look.HairStyle - 1);
            Assert.AreEqual(CharacterAppearance.Count(AppearancePart.HairStyle) - 1, look.HairStyle, "◀ from the first option wraps to the last");
            look.Step(AppearancePart.HairStyle, 1);
            Assert.AreEqual(0, look.HairStyle);

            var bad = new CharacterAppearance { Body = 7, HairColor = -3, EyeColor = 99, Height = 3f }.Sanitize();
            Assert.AreEqual(1, bad.Body);
            Assert.AreEqual(0, bad.HairColor);
            Assert.AreEqual(CharacterAppearance.EyeColors.Length - 1, bad.EyeColor);
            Assert.AreEqual(CharacterAppearance.MaxHeight, bad.Height, 1e-5f);

            var random = new SystemRandomSource(5);
            for (int i = 0; i < 200; i++)
            {
                var r = CharacterAppearance.Default(0);
                r.Randomize(random);
                Assert.AreEqual(0, r.Body, "random keeps the body type");
                foreach (AppearancePart part in Enum.GetValues(typeof(AppearancePart)))
                    Assert.That(r.Get(part), Is.InRange(0, CharacterAppearance.Count(part) - 1));
                Assert.That(r.Height, Is.InRange(CharacterAppearance.MinHeight, CharacterAppearance.MaxHeight));
            }
            Assert.AreEqual(175, CharacterAppearance.Default(0).HeightCm);
            Assert.AreEqual(165, CharacterAppearance.Default(1).HeightCm);
        }

        private static SaveData LegacyFiveClasses()
        {
            var legacy = new SaveData { LastClass = 3, LastItemUid = 500, LockoutClears = 2, LockoutWeekKey = "w" };
            legacy.Bag.AddCurrency(1234, 5, 0);
            legacy.Storage.Items.Add(new ItemInstance { Uid = 77, TemplateId = "x" });
            legacy.Cosmetics.AddTickets(GachaBanner.Pet, 3);
            int[] levels = { 12, 30, 1, 5, 1 }; // classes 2 and 4 never played
            for (int c = 0; c < 5; c++) legacy.GetOrAddClass(c).Progress.Level = levels[c];
            return legacy;
        }

        [Test]
        public void LegacySplit_EachPlayedClassBecomesACharacter()
        {
            var names = new[] { "방벽수", "칼날무희", "별자리술사", "추적자", "샘지기" };
            var split = LegacySplit.Split(LegacyFiveClasses(), id => names[id], Now);
            Assert.AreEqual(3, split.Characters.Count, "classes 0, 1, 3 were played");
            Assert.AreEqual(3, split.Characters[0].Entry.ClassId, "last played class first");
            Assert.AreEqual("추적자", split.Characters[0].Entry.Name);
            Assert.AreEqual(1, split.Characters[1].Entry.ClassId, "then by level (30)");
            Assert.AreEqual(0, split.Characters[2].Entry.ClassId);
            Assert.AreEqual(30, split.Characters[1].Entry.Level);
            foreach (var p in split.Characters)
            {
                Assert.AreEqual(0, p.Server);
                Assert.AreEqual(1, p.Save.Classes.Count, "one class per character");
                Assert.AreEqual(p.Entry.ClassId, p.Save.Classes[0].ClassId);
                Assert.AreEqual(p.Entry.ClassId, p.Save.LastClass);
                Assert.AreEqual(2, p.Save.LockoutClears);
            }
            Assert.AreEqual(1234, split.Characters[0].Save.Bag.Gold, "the shared bag goes to the last played character");
            Assert.AreEqual(0, split.Characters[1].Save.Bag.Gold);
            Assert.AreEqual(1, split.Characters[0].Save.Storage.Items.Count, "창고 goes with the bag (per character)");
            Assert.AreEqual(0, split.Characters[1].Save.Storage.Items.Count);
            Assert.AreEqual(3, split.Accounts[0].Cosmetics.Tickets(GachaBanner.Pet));
            Assert.AreEqual(500, split.Accounts[0].LastItemUid);
            Assert.AreEqual(split.Characters[0].Entry.Id, split.Accounts[0].LastCharacterId);
            Assert.AreEqual(0, split.Accounts[1].Characters.Count);
        }

        [Test]
        public void LegacySplit_OverflowGoesToTheSecondServer_NamesStayUnique()
        {
            var legacy = LegacyFiveClasses();
            foreach (var c in legacy.Classes) c.Progress.Level = Math.Max(2, c.Progress.Level);
            var split = LegacySplit.Split(legacy, id => "모험가", Now);
            Assert.AreEqual(5, split.Characters.Count);
            Assert.AreEqual(3, split.Accounts[0].Characters.Count);
            Assert.AreEqual(2, split.Accounts[1].Characters.Count);
            foreach (var a in split.Accounts)
            {
                var seen = new HashSet<string>();
                foreach (var e in a.Characters) Assert.IsTrue(seen.Add(e.Name), $"names unique on a server: {e.Name}");
            }
        }

        [Test]
        public void AccountService_CreateDeleteMigrate_OnDisk()
        {
            string root = Path.Combine(Path.GetTempPath(), $"pj-account-{Guid.NewGuid():N}");
            string legacyPath = Path.Combine(root, "save.json");
            try
            {
                var service = new AccountService(Path.Combine(root, "servers"));
                Directory.CreateDirectory(root);
                new SaveService(legacyPath).Write(LegacyFiveClasses());
                Assert.IsTrue(service.MigrateLegacy(legacyPath, id => "모험가"));
                Assert.IsFalse(File.Exists(legacyPath), "old save moved aside");
                Assert.IsFalse(service.MigrateLegacy(legacyPath, id => "모험가"), "runs once");

                var account = service.LoadAccount("s1");
                Assert.AreEqual(3, account.Characters.Count);
                foreach (var e in account.Characters) Assert.IsTrue(File.Exists(service.CharacterPath("s1", e.Id)));

                var victim = account.Characters[2];
                Assert.Less(victim.Level, CharacterRules.GraceLevel);
                Assert.AreEqual(DeleteResult.Deleted, service.DeleteCharacter("s1", account, victim.Id));
                Assert.IsFalse(File.Exists(service.CharacterPath("s1", victim.Id)));
                Assert.AreEqual(2, service.LoadAccount("s1").Characters.Count);

                var s2 = service.LoadAccount("s2");
                var look = new CharacterAppearance { Body = 1, HairStyle = 3, HairColor = 4, Face = 2, EyeColor = 1, SkinTone = 5, Height = 1.06f };
                Assert.AreEqual(CreateResult.Ok, service.CreateCharacter("s2", s2, "별빛", 2, look, null, out var made));
                var reloaded = service.LoadAccount("s2").Find(made.Id);
                Assert.AreEqual("별빛", reloaded.Name);
                Assert.AreEqual(3, reloaded.Appearance.HairStyle);
                Assert.AreEqual(1.06f, reloaded.Appearance.Height, 1e-4f);
                var save = new SaveService(service.CharacterPath("s2", made.Id)).Load(out var status);
                Assert.AreEqual(SaveLoadStatus.Loaded, status);
                Assert.AreEqual(2, save.LastClass);
                Assert.AreEqual(1, save.Classes.Count);
                Assert.AreEqual(1, save.FindClass(2).Progress.Level);
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }
    }
}
