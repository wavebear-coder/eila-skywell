using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Items;
using ProjectJ.Core.Tutorial;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ProjectJ.Tests.PlayMode
{
    /// <summary>튜토리얼 at runtime: doing the thing moves on, 건너뛰기, resume after a restart, existing characters.</summary>
    public class TutorialFlowTests
    {
        private HashSet<GameObject> _preexisting;
        private string _path;
        private AutoCombatMode _autoBefore;
        private int _scaleBefore;

        private static PrototypeBootstrap Boot0 => PrototypeBootstrap.Instance;
        private static PlayerController Player => PrototypeBootstrap.Player;
        private static TutorialState State => Boot0.Tutorial;

        [SetUp]
        public void SetUp()
        {
            _preexisting = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            _path = Path.Combine(Application.temporaryCachePath, $"tutorial-test-{System.Guid.NewGuid():N}.json");
            _autoBefore = GameSettings.AutoCombatMode;
            _scaleBefore = GameSettings.UiScaleLevel;
            GameSettings.AutoCombatMode = AutoCombatMode.Off;
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = new Vector3(5f, 1f, 5f);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!_preexisting.Contains(go)) Object.Destroy(go);
            GameSettings.AutoCombatMode = _autoBefore;
            GameSettings.UiScaleLevel = _scaleBefore;
            foreach (var f in Directory.GetFiles(Path.GetDirectoryName(_path), Path.GetFileName(_path) + "*")) File.Delete(f);
        }

        private IEnumerator Boot(bool world = false)
        {
            var boot = new GameObject("Boot").AddComponent<PrototypeBootstrap>();
            boot.MonsterCount = 0;
            boot.StartingClass = ClassId.BladeDancer;
            boot.UseSaveFile = !world;
            boot.SavePathOverride = _path;
            if (world)
            {
                boot.UseWorldTowns = true;
                var start = HuntingGrounds.Towns[0].Position;
                boot.PlayerSpawn = start + HuntingGrounds.GateDirection(start) * 4f;
            }
            yield return null;
            new GameObject("HUD").AddComponent<ProjectJ.UI.PrototypeHud>();
            yield return Settle();
        }

        private static IEnumerator Settle()
        {
            yield return new WaitForSecondsRealtime(0.3f);
        }

        private static Button ButtonNamed(string name) =>
            System.Array.Find(Resources.FindObjectsOfTypeAll<Button>(), b => b.name == name && b.gameObject.scene.IsValid());

        private static RectTransform Rect(string name) =>
            System.Array.Find(Resources.FindObjectsOfTypeAll<RectTransform>(), t => t.name == name && t.gameObject.scene.IsValid());

        private static bool BannerShows => Rect("TutorialBanner").gameObject.activeInHierarchy;

        private static IEnumerator Press(string name)
        {
            var button = ButtonNamed(name);
            Assert.IsTrue(button.gameObject.activeInHierarchy, name);
            button.onClick.Invoke();
            yield return Settle();
        }

        [UnityTest]
        public IEnumerator NewCharacter_MovesOnByDoing_ThenStops()
        {
            yield return Boot();
            Assert.AreEqual(TutorialStep.Move, State.Current);
            Assert.IsTrue(BannerShows);
            Assert.IsTrue(Rect("TutorialHighlight").gameObject.activeSelf);
            Assert.IsFalse(Rect("TutorialBanner").GetComponent<Image>().raycastTarget, "never blocks the controls");

            Player.InputOverride = Vector2.up;
            yield return new WaitForSeconds(1f);
            Player.InputOverride = Vector2.zero;
            Assert.AreEqual(TutorialStep.Hunt, State.Current);

            var monster = DefaultContent.CreateMossBlob();
            var body = CharacterFactory.Create(monster, Team.Monster, Player.transform.position + Vector3.forward * 30f, "Prey");
            body.ReceiveDamage(new ProjectJ.Core.Combat.DamageResult(1000000, false), Player.Self);
            Assert.AreEqual(TutorialStep.AutoCombat, State.Current);

            GameSettings.AutoCombatMode = AutoCombatMode.BasicOnly;
            GameSettings.AutoCombatMode = AutoCombatMode.Off;
            Assert.AreEqual(TutorialStep.Skill, State.Current);

            // The guide hears the player's casts only; casting itself is covered by the skill tests.
            var caster = Player.GetComponent<SkillCaster>();
            for (int i = 0; i < caster.Skills.Count && State.Current == TutorialStep.Skill; i++)
            {
                var enemy = CharacterFactory.Create(monster, Team.Monster, Player.transform.position + Player.transform.forward * 2f, "Target");
                yield return null;
                caster.TryCastByPlayer(i);
                yield return new WaitForSeconds(1f);
                Object.Destroy(enemy.gameObject);
            }
            Assert.AreEqual(TutorialStep.Potion, State.Current);

            yield return Settle();
            yield return Press("TutorialNext");
            Assert.AreEqual(TutorialStep.Equip, State.Current);

            var weapon = ItemGenerator.Generate(ItemCatalog.FindTemplate("wpn_shard_blade"), ItemGrade.Heroic, 3, new SystemRandomSource(1));
            Boot0.Bag.TryAdd(weapon);
            yield return Settle();
            Assert.IsFalse(ButtonNamed("TutorialNext").gameObject.activeInHierarchy, "something to equip: do it");
            var progression = Player.GetComponent<PlayerProgression>();
            Assert.AreEqual(EquipResult.Success, progression.Equipment.Equip(Boot0.Bag, weapon.Uid, progression.Level));
            Assert.AreEqual(TutorialStep.Quest, State.Current);

            Boot0.Quests.MainIndex = Boot0.QuestBook.Main.Count; // nowhere left to walk
            yield return Settle();
            yield return Press("TutorialNext");
            Assert.AreEqual(TutorialStep.Wrap, State.Current);
            yield return Press("TutorialNext");
            Assert.IsFalse(State.Active);
        }

        [UnityTest]
        public IEnumerator EquipStep_WithNothingBetter_CanBePassed_QuestStep_FinishesByAutoMove()
        {
            yield return Boot();
            for (var step = TutorialStep.Move; step < TutorialStep.Equip; step++) State.Complete(step);
            yield return Settle();
            yield return Press("TutorialNext"); // empty bag: explanation only
            Assert.AreEqual(TutorialStep.Quest, State.Current);

            Assert.IsFalse(Boot0.TravelToQuest(out _), "no towns were built here");
            Assert.AreEqual(TutorialStep.Quest, State.Current, "a failed move does not count");

            // With the world's towns, walking to the next 마을 finishes the step.
            yield return Destroy();
            var world = HuntingGrounds.WorldRect;
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = new Vector3(world.width / 10f, 1f, world.height / 10f);
            ground.transform.position = new Vector3(world.center.x, 0f, world.center.y);
            yield return Boot(true);
            for (var step = TutorialStep.Move; step < TutorialStep.Quest; step++) State.Complete(step);
            var progression = Player.GetComponent<PlayerProgression>();
            for (int lv = progression.Level; lv < 10; lv++) progression.GainExp(Core.Growth.LevelCurve.ExpToNext(lv));
            Boot0.Quests.MainIndex = Boot0.QuestBook.Main.FindIndex(q => q.Id == "main_r1_town");
            Assert.IsTrue(Boot0.TravelToQuest(out var message), message);
            Assert.AreEqual(TutorialStep.Wrap, State.Current);
        }

        [UnityTest]
        public IEnumerator EquipStep_TakingOffDoesNotCount_AndAReturningHudListensAgain()
        {
            yield return Boot();
            var progression = Player.GetComponent<PlayerProgression>();
            var weapon = ItemGenerator.Generate(ItemCatalog.FindTemplate("wpn_shard_blade"), ItemGrade.Heroic, 3, new SystemRandomSource(1));
            Boot0.Bag.TryAdd(weapon);
            Assert.AreEqual(EquipResult.Success, progression.Equipment.Equip(Boot0.Bag, weapon.Uid, progression.Level));
            for (var step = TutorialStep.Move; step < TutorialStep.Equip; step++) State.Complete(step);
            yield return Settle();
            Assert.AreEqual(EquipResult.Success, progression.Equipment.Unequip(Boot0.Bag, EquipSlot.Weapon));
            Assert.AreEqual(TutorialStep.Equip, State.Current, "taking off is not equipping");
            Assert.AreEqual(EquipResult.Success, progression.Equipment.Equip(Boot0.Bag, weapon.Uid, progression.Level));
            Assert.AreEqual(TutorialStep.Quest, State.Current);

            var hud = Object.FindAnyObjectByType<ProjectJ.UI.PrototypeHud>();
            hud.enabled = false;
            hud.enabled = true;
            State.Replay();
            State.Complete(TutorialStep.Move);
            State.Complete(TutorialStep.Hunt);
            yield return Settle();
            GameSettings.AutoCombatMode = AutoCombatMode.BasicOnly;
            Assert.AreEqual(TutorialStep.Skill, State.Current);
        }

        [UnityTest]
        public IEnumerator Progress_SurvivesRestart_SkipStays_ReplayStartsOver()
        {
            yield return Boot();
            State.Complete(TutorialStep.Move);
            Assert.IsTrue(Boot0.SaveNow());

            yield return Restart();
            Assert.AreEqual(TutorialStep.Hunt, State.Current);
            Assert.IsTrue(BannerShows);
            yield return Press("TutorialSkip");
            Assert.IsFalse(State.Active);
            Assert.IsTrue(Boot0.SaveNow());

            yield return Restart();
            Assert.IsFalse(State.Active, "skipped for good");

            ButtonNamed("SettingsButton").onClick.Invoke();
            var replay = System.Array.Find(Resources.FindObjectsOfTypeAll<Text>(), t => t.text == "안내 다시 보기" && t.gameObject.scene.IsValid());
            replay.GetComponentInParent<Button>().onClick.Invoke();
            yield return Settle();
            Assert.AreEqual(TutorialStep.Move, State.Current);
            Assert.IsTrue(BannerShows);
        }

        [UnityTest]
        public IEnumerator ExistingCharacter_SeesNoGuide()
        {
            File.WriteAllText(_path, "{\"Version\":5,\"Quests\":{\"Started\":true}}");
            yield return Boot();
            Assert.IsFalse(State.Active);
            Assert.IsFalse(BannerShows);
        }

        [UnityTest]
        public IEnumerator Banner_ClearsTheControls_AtEveryUiScale_AndHidesWhileDead()
        {
            yield return Boot();
            var corners = new Vector3[4];
            Rect Area(RectTransform t)
            {
                t.GetWorldCorners(corners);
                return UnityEngine.Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
            }
            for (int level = 0; level < GameSettings.UiScales.Length; level++)
            {
                GameSettings.UiScaleLevel = level;
                yield return Settle();
                var banner = Area(Rect("TutorialBanner"));
                foreach (var name in new[] { "Joystick", "AttackButton", "AutoCombatToggle", "HpPotion", "MenuButton", "BagButton", "RecallButton" })
                    Assert.IsFalse(banner.Overlaps(Area(Rect(name))), $"{name} at UI 크기 {level}");
            }

            Player.Self.ReceiveDamage(new ProjectJ.Core.Combat.DamageResult(1000000, false), null);
            yield return Settle();
            Assert.IsFalse(BannerShows);
        }

        [UnityTest]
        public IEnumerator SkillStep_AutoCastDoesNotCount_NorACastMadeBeforeIt()
        {
            yield return Boot();
            var caster = Player.GetComponent<SkillCaster>();
            var monster = DefaultContent.CreateMossBlob();
            IEnumerator Cast(System.Func<int, CastResult> cast)
            {
                var enemy = CharacterFactory.Create(monster, Team.Monster, Player.transform.position + Player.transform.forward * 2f, "Target");
                yield return null;
                var result = CastResult.Unavailable;
                float until = Time.time + 20f;
                while (result != CastResult.Success && Time.time < until)
                {
                    for (int i = 0; i < caster.Skills.Count && result != CastResult.Success; i++) result = cast(i);
                    yield return null;
                }
                Assert.AreEqual(CastResult.Success, result); // waited out the cooldown
                yield return new WaitForSeconds(1f);
                Object.Destroy(enemy.gameObject);
            }

            State.Complete(TutorialStep.Move);
            State.Complete(TutorialStep.Hunt);
            yield return Cast(caster.TryCastByPlayer);
            State.Complete(TutorialStep.AutoCombat);
            Assert.AreEqual(TutorialStep.Skill, State.Current, "used before the step");

            yield return Cast(caster.TryCast); // the path 자동 사용 takes
            Assert.AreEqual(TutorialStep.Skill, State.Current);

            yield return Cast(caster.TryCastByPlayer);
            Assert.AreEqual(TutorialStep.Potion, State.Current);
        }

        [UnityTest]
        public IEnumerator OpenWindow_HidesTheGuide_ClosingBringsItBack()
        {
            yield return Boot();
            for (var step = TutorialStep.Move; step < TutorialStep.Equip; step++) State.Complete(step);
            var weapon = ItemGenerator.Generate(ItemCatalog.FindTemplate("wpn_shard_blade"), ItemGrade.Heroic, 3, new SystemRandomSource(1));
            Boot0.Bag.TryAdd(weapon);
            yield return Settle();
            Assert.IsTrue(BannerShows);

            yield return Press("BagButton");
            Assert.IsFalse(BannerShows);
            Assert.IsFalse(Rect("TutorialHighlight").gameObject.activeSelf);
            yield return Press("BagButton");
            Assert.IsTrue(BannerShows);

            yield return Press("BagButton");
            var progression = Player.GetComponent<PlayerProgression>();
            Assert.AreEqual(EquipResult.Success, progression.Equipment.Equip(Boot0.Bag, weapon.Uid, progression.Level));
            Assert.AreEqual(TutorialStep.Quest, State.Current, "equipping in the open bag still counts");
            yield return Press("BagButton");
            Assert.IsTrue(BannerShows);

            yield return Press("MenuButton");
            Assert.IsFalse(BannerShows);
        }

        [UnityTest]
        public IEnumerator Keys_EnterConfirms_BackspaceSkips_NotWhileHidden()
        {
            var settings = InputSystem.settings;
            var background = settings.backgroundBehavior;
            var editor = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                IEnumerator Tap(Key key)
                {
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
                    yield return null;
                    yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    yield return Settle();
                }

                yield return Boot();
                yield return Tap(Key.Enter);
                Assert.AreEqual(TutorialStep.Move, State.Current, "no 확인 on this step");

                for (var step = TutorialStep.Move; step < TutorialStep.Potion; step++) State.Complete(step);
                yield return Settle();
                yield return Press("BagButton");
                yield return Tap(Key.Enter);
                yield return Tap(Key.Backspace);
                Assert.AreEqual(TutorialStep.Potion, State.Current, "hidden behind the bag");
                yield return Press("BagButton");

                yield return Press("PowerSaveButton");
                Assert.IsFalse(BannerShows, "the power-save screen covers the guide");
                yield return Tap(Key.Enter);
                yield return Tap(Key.Backspace);
                Assert.IsTrue(State.Active);
                Assert.AreEqual(TutorialStep.Potion, State.Current, "hidden behind power save");
                yield return Press("PowerSaveExit");
                Assert.IsTrue(BannerShows);

                yield return Tap(Key.Enter);
                Assert.AreEqual(TutorialStep.Equip, State.Current);
                yield return Tap(Key.Backspace);
                Assert.IsFalse(State.Active);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                settings.backgroundBehavior = background;
                settings.editorInputBehaviorInPlayMode = editor;
            }
        }

        [UnityTest]
        public IEnumerator Guide_HidesInARaid()
        {
            yield return Boot();
            var progression = Player.GetComponent<PlayerProgression>();
            while (progression.Level < Boot0.Raid.RequiredLevel) progression.GainExp(Core.Growth.LevelCurve.ExpToNext(progression.Level));
            var week = Core.Raid.WeeklyLockout.WeekKeyFor(System.DateTime.Now);
            Boot0.Raid.Setup(Boot0, new Core.Raid.MemoryLockoutStore { WeekKey = week }, () => System.DateTime.Now);
            yield return Settle();
            Assert.IsTrue(BannerShows);
            Assert.IsTrue(Boot0.Raid.Begin());
            yield return Settle();
            Assert.IsFalse(BannerShows);
        }

        [UnityTest]
        public IEnumerator Guide_HidesInThePetDungeon()
        {
            yield return Boot();
            var progression = Player.GetComponent<PlayerProgression>();
            while (progression.Level < 15) progression.GainExp(Core.Growth.LevelCurve.ExpToNext(progression.Level));
            yield return Settle();
            Assert.IsTrue(BannerShows);
            Assert.IsTrue(Boot0.PetDungeon.Begin());
            yield return Settle();
            Assert.IsFalse(BannerShows);
        }

        [UnityTest]
        public IEnumerator Guide_HidesDuringAnInvasionWarning_AndReturns()
        {
            var boot = new GameObject("Boot").AddComponent<PrototypeBootstrap>();
            boot.MonsterCount = 0;
            boot.FieldSpecies = DefaultContent.CreateFieldSpecies();
            boot.MonstersPerSpot = 1;
            boot.TownRadius = 6f;
            boot.PlayerSpawn = boot.TownCenter;
            boot.SpawnFieldPlayers = true;
            yield return null;
            boot.FieldPlayers.InvadeDelay = 0f;
            var spot = HuntingGrounds.PositionOf(32);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.position = spot;
            ground.transform.localScale = new Vector3(6f, 1f, 6f);
            Player.Teleport(spot);
            new GameObject("HUD").AddComponent<ProjectJ.UI.PrototypeHud>();
            yield return Settle();
            State.Replay(); // start the guide whatever this boot decided
            yield return Settle();
            Assert.IsTrue(BannerShows);

            boot.FieldPlayers.Tick(); // spawn
            foreach (var ai in Object.FindObjectsByType<CompanionController>()) ai.enabled = false;
            boot.FieldPlayers.Tick(); // 침입
            Assert.IsNotNull(boot.FieldPlayers.Invader);
            yield return Settle();
            Assert.IsTrue(Rect("InvasionAlert").gameObject.activeInHierarchy);
            Assert.IsFalse(BannerShows);

            yield return Press("InvasionIgnore");
            Assert.IsTrue(BannerShows);
        }

        private static IEnumerator Destroy()
        {
            Object.Destroy(Object.FindAnyObjectByType<ProjectJ.UI.PrototypeHud>().gameObject);
            Object.Destroy(Boot0.gameObject);
            Object.Destroy(Player.gameObject);
            yield return null;
        }

        private IEnumerator Restart()
        {
            yield return Destroy();
            yield return Boot();
        }
    }
}
