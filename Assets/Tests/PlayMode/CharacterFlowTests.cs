using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using ProjectJ.Core.Account;
using ProjectJ.Core.Items;
using ProjectJ.Gameplay;
using ProjectJ.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ProjectJ.Tests.PlayMode
{
    /// <summary>Title → 서버 → 캐릭터 생성 (직업 · 외형 · 이름) / 삭제 → 게임 시작, and the game in character mode.</summary>
    public class CharacterFlowTests
    {
        private HashSet<GameObject> _preexisting;
        private string _root;

        [SetUp]
        public void SetUp()
        {
            _preexisting = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            _root = Path.Combine(Application.temporaryCachePath, $"accounts-{System.Guid.NewGuid():N}");
            GameSession.End();
            GameSession.ReturnToSelect = false;
        }

        [TearDown]
        public void TearDown()
        {
            GameSession.End();
            GameSession.ReturnToSelect = false;
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!_preexisting.Contains(go)) Object.Destroy(go);
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
        }

        private IEnumerator Title()
        {
            var go = new GameObject("TitleTest");
            go.SetActive(false);
            var title = go.AddComponent<TitleScreen>();
            title.AccountRoot = Path.Combine(_root, "servers");
            title.LegacySavePath = Path.Combine(_root, "no-legacy.json");
            title.GameSceneName = ""; // stay in the test scene
            go.SetActive(true);
            yield return null;
        }

        private static TitleScreen Screen => Object.FindAnyObjectByType<TitleScreen>();

        private static CreateResult CreateCharacter(int classIndex, string name)
        {
            var t = Screen;
            t.BeginCreate();
            Assert.AreEqual(TitleScreen.Step.CreateClass, t.Current);
            t.PickClass(classIndex);
            t.ToLook();
            Assert.AreEqual(TitleScreen.Step.CreateLook, t.Current);
            t.SetName(name);
            return t.Create();
        }

        [UnityTest]
        public IEnumerator Title_LoginServerCreateCustomizeDeleteStart()
        {
            yield return Title();
            var t = Screen;
            Assert.AreEqual(TitleScreen.Step.Login, t.Current);
            t.Login();
            Assert.AreEqual(TitleScreen.Step.Servers, t.Current);
            t.OpenServer("s1");
            Assert.AreEqual(TitleScreen.Step.Select, t.Current);
            Assert.AreEqual(0, t.Account.Characters.Count);

            // 직업 → 외형 → 이름
            t.BeginCreate();
            t.PickClass(2);
            Assert.AreEqual(ClassId.Astromancer, t.PickedClass);
            t.ToLook();
            t.StepPart(AppearancePart.Body, 1);
            Assert.AreEqual(1, t.Look.Body);
            Assert.AreEqual(2, t.Look.HairStyle, "여 starts with 긴 머리");
            t.StepPart(AppearancePart.HairColor, 2);
            t.StepPart(AppearancePart.EyeColor, 2);
            t.StepPart(AppearancePart.SkinTone, -1);
            t.StepHeight(3);
            Assert.AreEqual(1.06f, t.Look.Height, 1e-4f);
            t.SetName("별");
            Assert.IsFalse(t.CanCreate, t.NameMessage);
            t.SetName("별빛");
            Assert.IsTrue(t.CanCreate, t.NameMessage);
            Assert.AreEqual(CreateResult.Ok, t.Create());
            Assert.AreEqual(TitleScreen.Step.Select, t.Current);
            var star = t.Account.Find(t.SelectedId);
            Assert.AreEqual("별빛", star.Name);
            Assert.AreEqual((int)ClassId.Astromancer, star.ClassId);
            Assert.AreEqual(1, star.Appearance.Body);
            Assert.AreEqual(3, star.Appearance.HairColor, "default 갈색 (1) + 2");
            Assert.AreEqual(2, star.Appearance.EyeColor);
            Assert.AreEqual(0, star.Appearance.SkinTone, "default 하얀 피부 (1) stepped back once");
            Assert.AreEqual(1.06f, star.Appearance.Height, 1e-4f);

            // Same name on this server is refused; three slots, then full.
            t.BeginCreate();
            t.ToLook();
            t.SetName("별빛");
            Assert.IsFalse(t.CanCreate);
            Assert.AreEqual(CreateResult.Ok, CreateCharacter(0, "방패"));
            Assert.AreEqual(CreateResult.Ok, CreateCharacter(4, "샘물"));
            Assert.IsTrue(t.Account.IsFull);
            t.BeginCreate();
            Assert.AreEqual(TitleScreen.Step.Select, t.Current, "no slot left");

            // Delete needs the exact name typed.
            t.Select(star.Id);
            t.OpenDeletePopup();
            Assert.IsTrue(t.DeletePopupOpen);
            t.TypeDeleteName("별");
            Assert.IsFalse(t.ConfirmDelete());
            t.TypeDeleteName("별빛");
            Assert.IsTrue(t.ConfirmDelete());
            Assert.AreEqual(2, t.Account.Characters.Count, "Lv.1: deleted at once");
            Assert.IsNull(t.Account.Find(star.Id));
            Assert.AreEqual(2, t.Service.LoadAccount("s1").Characters.Count, "written to disk");

            // The other server is empty; 게임 시작 hands the character over.
            t.OpenServer("s2");
            Assert.AreEqual(0, t.Account.Characters.Count);
            t.OpenServer("s1");
            CharacterEntry started = null;
            t.Started += e => started = e;
            Assert.IsTrue(t.StartGame());
            Assert.IsNotNull(started);
            Assert.IsTrue(GameSession.Active);
            Assert.AreEqual("s1", GameSession.ServerId);
            Assert.AreEqual(started.Id, GameSession.Entry.Id);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Title_BackButton_ExitPopupAndScreens()
        {
            yield return Title();
            var t = Screen;
            int quits = 0;
            t.QuitOverride = () => quits++;
            Assert.AreEqual(TitleScreen.Step.Login, t.Current);
            t.Back();
            Assert.IsTrue(t.ExitPopupOpen, "타이틀: 게임 종료 확인");
            t.ConfirmQuit();
            Assert.AreEqual(1, quits);
            Assert.IsFalse(t.ExitPopupOpen);

            t.Login();
            t.Back();
            Assert.AreEqual(TitleScreen.Step.Login, t.Current, "서버 선택 → 타이틀");
            Assert.IsFalse(t.ExitPopupOpen);
            t.Login();
            t.OpenServer("s1");
            t.Back();
            Assert.AreEqual(TitleScreen.Step.Servers, t.Current, "캐릭터 선택 → 서버 선택");
            t.OpenServer("s1");
            t.BeginCreate();
            t.Back();
            Assert.AreEqual(TitleScreen.Step.CreateClass, t.Current, "elsewhere: nothing");
            t.ToLook();
            t.Back();
            Assert.AreEqual(TitleScreen.Step.CreateLook, t.Current);
            Assert.AreEqual(1, quits, "back elsewhere never quits");
        }

        [UnityTest]
        public IEnumerator Title_Level30Delete_WaitsAndCannotStart()
        {
            var service = new AccountService(Path.Combine(_root, "servers"));
            var account = service.LoadAccount("s1");
            Assert.AreEqual(CreateResult.Ok, service.CreateCharacter("s1", account, "베테랑", 1, null, null, out var vet));
            vet.Level = 30;
            service.WriteAccount("s1", account);

            yield return Title();
            var t = Screen;
            t.Login();
            t.OpenServer("s1");
            t.Select(vet.Id);
            t.OpenDeletePopup();
            t.TypeDeleteName("베테랑");
            Assert.IsTrue(t.ConfirmDelete());
            var entry = t.Account.Find(vet.Id);
            Assert.IsNotNull(entry, "still listed (삭제 대기)");
            Assert.IsTrue(entry.PendingDelete);
            t.Select(vet.Id);
            Assert.IsFalse(t.StartGame(), "a character waiting for deletion cannot play");
            t.OpenDeletePopup();
            Assert.IsFalse(t.DeletePopupOpen);
            Assert.IsTrue(service.LoadAccount("s1").Find(vet.Id).PendingDelete, "written to disk");
        }

        [UnityTest]
        public IEnumerator Game_NewerVersionSave_CharacterSelectConfirm_SaysNotSaved()
        {
            var service = new AccountService(Path.Combine(_root, "servers"));
            var account = service.LoadAccount("s1");
            Assert.AreEqual(CreateResult.Ok, service.CreateCharacter("s1", account, "추적", (int)ClassId.Tracker, null, null, out var tracker));
            File.WriteAllText(service.CharacterPath("s1", tracker.Id), "{\"Version\":99}");

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = new Vector3(5f, 1f, 5f);
            GameSession.Begin(service, "s1", service.LoadAccount("s1"), tracker.Id);
            var boot = new GameObject("Boot").AddComponent<PrototypeBootstrap>();
            boot.MonsterCount = 0;
            boot.UseSaveFile = true;
            // Same order as the scene: the HUD wakes before the bootstrap's Start has read the save.
            new GameObject("HUD").AddComponent<PrototypeHud>();
            yield return null;
            Assert.AreEqual(SaveLoadStatus.NewerVersion, boot.LoadStatus);

            foreach (var b in Resources.FindObjectsOfTypeAll<UnityEngine.UI.Button>())
                if (b.name == "ClassButton") b.onClick.Invoke();
            yield return null;
            Assert.IsTrue(System.Array.Exists(Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsSortMode.None),
                x => x.isActiveAndEnabled && x.text.Contains("캐릭터 선택 화면으로") && x.text.Contains("저장되지 않습니다")), "확인 창 문구");
        }

        [UnityTest]
        public IEnumerator Game_InCharacterMode_FixedClass_OwnStorage_AccountDaily_LookApplied()
        {
            var service = new AccountService(Path.Combine(_root, "servers"));
            var account = service.LoadAccount("s1");
            var look = new CharacterAppearance { Body = 1, HairStyle = 4, HairColor = 6, Face = 3, EyeColor = 2, SkinTone = 2, Height = 1.1f };
            Assert.AreEqual(CreateResult.Ok, service.CreateCharacter("s1", account, "추적", (int)ClassId.Tracker, look, null, out var tracker));
            Assert.AreEqual(CreateResult.Ok, service.CreateCharacter("s1", account, "칼춤", (int)ClassId.BladeDancer, null, null, out var dancer));
            account.LastItemUid = 9000;
            service.WriteAccount("s1", account);
            // 오늘의 제작: 3 of 5 already used today by another character of the account.
            service.WriteDaily(new AccountDaily { ScrollDayKey = EnhanceScrolls.DayKey(System.DateTime.Now), ScrollCrafted = 3 });

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = new Vector3(5f, 1f, 5f);
            GameSession.Begin(service, "s1", service.LoadAccount("s1"), tracker.Id);
            var boot = new GameObject("Boot").AddComponent<PrototypeBootstrap>();
            boot.MonsterCount = 0;
            boot.StartingClass = ClassId.Bulwark; // ignored: the character decides
            boot.UseSaveFile = true;
            yield return null;

            Assert.AreEqual(ClassId.Tracker, boot.CurrentClass.Id);
            Assert.AreSame(GameSession.Account.Cosmetics, boot.Cosmetics, "외형 보관함 is the server's");
            Assert.AreEqual(0, boot.Storage.Items.Count, "창고 is the character's own");
            Assert.GreaterOrEqual(ItemUid.Last, 9000L, "new uids continue above the server's counter");
            Assert.AreEqual(2, EnhanceScrolls.DailyRemaining(boot.Bag, System.DateTime.Now), "the daily limit is the account's");
            Assert.IsTrue(EnhanceScrolls.CraftDaily(boot.Bag, EnhanceScroll.Weapon, 1, System.DateTime.Now));

            boot.SwitchClass(ClassId.Astromancer);
            yield return null;
            Assert.AreEqual(ClassId.Tracker, boot.CurrentClass.Id, "a character keeps its class");

            var view = PrototypeBootstrap.Player.GetComponent<DirectionalSpriteView>();
            var rows = CharacterLook.Rows(look, boot.CurrentClass.Id, boot.CurrentClass.Color);
            CollectionAssert.Contains(rows, view.Renderer.sprite, "the player wears the created look");
            float baseScale = boot.CurrentClass.Body != null ? boot.CurrentClass.Body.Scale : 1f;
            Assert.AreEqual(baseScale * 1.1f, view.Renderer.transform.localScale.z, 0.01f, "height scales the sprite");

            // Level and storage changes reach the files.
            var progression = PrototypeBootstrap.Player.GetComponent<PlayerProgression>();
            progression.GainExp(ProjectJ.Core.Growth.LevelCurve.ExpToNext(1));
            boot.Storage.Items.Add(new ItemInstance { Uid = ItemUid.Next(), TemplateId = "wpn_shard_blade", ItemLevel = 1 });
            Assert.IsTrue(boot.SaveNow());
            var onDisk = service.LoadAccount("s1");
            Assert.AreEqual(2, onDisk.Find(tracker.Id).Level);
            Assert.AreEqual(4, service.LoadDaily().ScrollCrafted, "daily use written back to the account");
            var trackerSave = new SaveService(service.CharacterPath("s1", tracker.Id)).Load(out _);
            Assert.AreEqual(1, trackerSave.Storage.Items.Count, "창고 saved with the character");
            var dancerSave = new SaveService(service.CharacterPath("s1", dancer.Id)).Load(out _);
            Assert.AreEqual(0, dancerSave.Storage.Items.Count);
            Assert.AreEqual(tracker.Id, onDisk.LastCharacterId);
            Assert.IsNotEmpty(onDisk.Find(tracker.Id).LastPlayedUtc);
            Assert.AreEqual(1, onDisk.Find(dancer.Id).Level, "other characters untouched");
            Assert.IsTrue(File.Exists(service.CharacterPath("s1", tracker.Id)));
        }
    }
}
