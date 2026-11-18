using System;
using System.Collections.Generic;
using ProjectJ.Core.Growth;
using ProjectJ.Core.Items;
using ProjectJ.Core.Save;
using UnityEngine.SceneManagement;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>
    /// Prototype entry point: spawns the player as one of the 5 classes, two monster rings, and wires the camera.
    /// Keeps each class's growth in memory so switching classes and back keeps levels (saved to disk in Phase 6).
    /// Missing data references fall back to DefaultContent so the scene (and tests) always run.
    /// </summary>
    public sealed class PrototypeBootstrap : MonoBehaviour
    {
        public static event Action<PlayerController> PlayerSpawned;
        public static PlayerController Player { get; private set; }
        public static PrototypeBootstrap Instance { get; private set; }

        [Tooltip("Class roster in select-panel order. Empty = defaults.")]
        public ClassData[] Classes;
        public ClassId StartingClass = ClassId.BladeDancer;
        [Tooltip("Start as the class chosen last time (PlayerPrefs).")]
        public bool RememberLastClass;

        [Header("Items")]
        [Tooltip("Item definitions available to loot rules. Empty = defaults.")]
        public ItemData[] Items;

        [Header("Monsters")]
        public CharacterData MonsterData;
        [Min(0)] public int MonsterCount = 6;
        public CharacterData OuterMonsterData;
        [Min(0)] public int OuterMonsterCount;
        [Tooltip("Third hunting ground (separate area).")]
        public CharacterData FarMonsterData;
        [Min(0)] public int FarMonsterCount;
        public Vector3 FarZoneCenter = new Vector3(0f, 0f, -58f);
        public Vector3 PlayerSpawn = Vector3.zero;

        [Header("Raid")]
        public CharacterData RaidBossData;
        public CharacterData RaidAddData;
        public ItemData[] RaidSetItems;
        public Material RaidArenaMaterial;

        [Header("Save (GDD §10: local JSON)")]
        [Tooltip("Load on start and autosave. Off in tests unless a test opts in.")]
        public bool UseSaveFile;
        [Tooltip("Empty = persistentDataPath/save.json")]
        public string SavePathOverride;
        [Min(0f)] public float AutosaveDelay = 2f;

        private readonly Dictionary<ClassId, CharacterProgress> _progress = new Dictionary<ClassId, CharacterProgress>();
        private readonly Dictionary<ClassId, EquipmentSet> _equipment = new Dictionary<ClassId, EquipmentSet>();

        /// <summary>Account-wide bag and currencies (shared by all classes).</summary>
        public Inventory Bag { get; private set; } = new Inventory();

        public SaveService Saves { get; private set; }
        public SaveData SaveState { get; private set; } = new SaveData();
        public SaveLoadStatus LoadStatus { get; private set; } = SaveLoadStatus.New;
        public DateTime? LastSavedAt { get; private set; }
        /// <summary>Raised after every successful write.</summary>
        public event Action Saved;

        private bool _dirty, _suppressSave;
        private float _dirtyAt;
        public LootDropper Loot { get; private set; }
        public RaidController Raid { get; private set; }

        public MonsterSpawner Spawner { get; private set; }
        public MonsterSpawner OuterSpawner { get; private set; }
        public MonsterSpawner FarSpawner { get; private set; }
        public ClassData CurrentClass { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Player = null;
            Instance = null;
            PlayerSpawned = null;
        }

        private void Awake()
        {
            Instance = this;
            if (Application.isMobilePlatform)
            {
                Application.targetFrameRate = 60; // Android defaults to 30
                Screen.sleepTimeout = SleepTimeout.NeverSleep;
            }
        }

        private void OnDestroy()
        {
            if (_dirty) SaveNow();
            if (Instance == this) Instance = null;
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) SaveNow();
        }

        private void OnApplicationQuit() => SaveNow();

        private void Update()
        {
            if (_dirty && UseSaveFile && Time.unscaledTime >= _dirtyAt + AutosaveDelay) SaveNow();
        }

        /// <summary>Something worth saving changed; written after <see cref="AutosaveDelay"/> (batched).</summary>
        public void MarkDirty()
        {
            if (_dirty) return;
            _dirty = true;
            _dirtyAt = Time.unscaledTime;
        }

        public bool SaveNow()
        {
            _dirty = false;
            if (!UseSaveFile || Saves == null || _suppressSave) return false;
            try
            {
                Saves.Write(CaptureSave());
                LastSavedAt = DateTime.Now;
                Saved?.Invoke();
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[ProjectJ] Save failed: {e.Message}");
                return false;
            }
        }

        /// <summary>Writes the live state into <see cref="SaveState"/> (same object the raid lockout uses).</summary>
        public SaveData CaptureSave()
        {
            var data = SaveState;
            data.LastClass = CurrentClass != null ? (int)CurrentClass.Id : data.LastClass;
            data.LastItemUid = Math.Max(data.LastItemUid, ItemUid.Last);
            data.Bag = Bag;
            foreach (var pair in _progress) data.GetOrAddClass((int)pair.Key).Progress = pair.Value;
            foreach (var pair in _equipment) data.GetOrAddClass((int)pair.Key).Equipment = SaveRules.FromEquipment(pair.Value);
            return data;
        }

        /// <summary>Moves the save file aside and restarts the scene as a brand-new account.</summary>
        public void ResetSave()
        {
            _suppressSave = true;
            Saves?.Reset();
            if (Raid != null && Raid.IsActive) Raid.Leave();
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private void LoadSave()
        {
            Saves = new SaveService(SavePathOverride);
            SaveState = Saves.Load(out var status);
            LoadStatus = status;
            ApplySave(SaveState);
            if (status == SaveLoadStatus.New) ImportLegacyLockout(SaveState);
        }

        private void ApplySave(SaveData data)
        {
            Bag = data.Bag ?? new Inventory();
            data.Bag = Bag;
            ItemUid.EnsureAbove(data.LastItemUid);
            foreach (var c in data.Classes)
            {
                if (!Enum.IsDefined(typeof(ClassId), c.ClassId)) continue;
                var id = (ClassId)c.ClassId;
                _progress[id] = c.Progress;
                _equipment[id] = SaveRules.ToEquipment(c);
            }
        }

        /// <summary>Phase 5 kept the raid lockout in PlayerPrefs; carry it into the first save.</summary>
        private static void ImportLegacyLockout(SaveData data)
        {
            if (!PlayerPrefs.HasKey("raid.weekKey")) return;
            data.LockoutWeekKey = PlayerPrefs.GetString("raid.weekKey", "");
            data.LockoutClears = PlayerPrefs.GetInt("raid.clears", 0);
        }

        private void Start()
        {
            if (Classes == null || Classes.Length == 0) Classes = DefaultContent.CreateAllClasses();
            if (Items == null || Items.Length == 0) Items = DefaultContent.CreateItems();
            ItemCatalog.Register(Items);
            if (RaidSetItems == null || RaidSetItems.Length == 0) RaidSetItems = DefaultContent.CreateRaidSetItems();
            ItemCatalog.Register(RaidSetItems);
            if (MonsterData == null) MonsterData = DefaultContent.CreateMossBlob(Items);
            if (UseSaveFile) LoadSave();
            Bag.Changed += MarkDirty;
            Loot = gameObject.AddComponent<LootDropper>();
            Loot.Bag = Bag;

            Raid = gameObject.AddComponent<RaidController>();
            Raid.BossData = RaidBossData != null ? RaidBossData : DefaultContent.CreateMorgen();
            Raid.AddData = RaidAddData != null ? RaidAddData : DefaultContent.CreateRiftling();
            Raid.SetItems = RaidSetItems;
            Raid.ArenaMaterial = RaidArenaMaterial;
            Raid.Setup(this, new SaveLockoutStore(SaveState, MarkDirty));

            if (FindAnyObjectByType<DamageNumberSpawner>() == null)
                new GameObject("DamageNumbers").AddComponent<DamageNumberSpawner>();

            var startId = StartingClass;
            if (UseSaveFile && Enum.IsDefined(typeof(ClassId), SaveState.LastClass)) startId = (ClassId)SaveState.LastClass;
            else if (RememberLastClass) startId = GameSettings.LastClass(StartingClass);
            SpawnPlayer(FindClass(startId) ?? Classes[0], PlayerSpawn);

            Spawner = CreateSpawner("Monsters", MonsterData, MonsterCount, 6f, 14f, seed: 7);
            if (OuterMonsterData != null && OuterMonsterCount > 0)
                OuterSpawner = CreateSpawner("Monsters (Outer)", OuterMonsterData, OuterMonsterCount, 18f, 30f, seed: 11);
            if (FarMonsterData != null && FarMonsterCount > 0)
                FarSpawner = CreateSpawner("Monsters (Far)", FarMonsterData, FarMonsterCount, 3f, 11f, seed: 13, center: FarZoneCenter);
        }

        public ClassData FindClass(ClassId id)
        {
            if (Classes == null) return null;
            foreach (var c in Classes) if (c != null && c.Id == id) return c;
            return null;
        }

        public CharacterProgress ProgressOf(ClassId id)
        {
            if (!_progress.TryGetValue(id, out var p)) _progress[id] = p = new CharacterProgress();
            return p;
        }

        /// <summary>Each class wears its own equipment; the bag is shared.</summary>
        public EquipmentSet EquipmentOf(ClassId id)
        {
            if (!_equipment.TryGetValue(id, out var e)) _equipment[id] = e = new EquipmentSet();
            return e;
        }

        /// <summary>Replaces the player with another class at the same spot. No-op if already that class.</summary>
        public void SwitchClass(ClassId id)
        {
            var data = FindClass(id);
            if (data == null || (CurrentClass != null && CurrentClass.Id == id && Player != null)) return;
            if (Raid != null && Raid.IsActive) return; // the party is built around the current class
            Vector3 position = Player != null ? Player.transform.position : PlayerSpawn;
            if (Player != null)
            {
                // Deactivate first: Destroy is deferred, and the old body must leave the registry now.
                Player.gameObject.SetActive(false);
                Destroy(Player.gameObject);
            }
            SpawnPlayer(data, position);
            if (RememberLastClass) GameSettings.SetLastClass(id);
            MarkDirty();
        }

        private void SpawnPlayer(ClassData data, Vector3 position)
        {
            CurrentClass = data;
            var body = data.Body != null ? data.Body : DefaultContent.CreateClass(data.Id).Body;
            var player = CharacterFactory.Create(body, Team.Player, position, "Player");
            var progression = player.gameObject.AddComponent<PlayerProgression>();
            progression.Setup(data, ProgressOf(data.Id), EquipmentOf(data.Id));
            progression.Changed += MarkDirty;
            var controller = player.gameObject.AddComponent<PlayerController>();
            controller.Configure(data);
            var caster = player.gameObject.AddComponent<SkillCaster>();
            caster.Mechanic = data.Mechanic;
            caster.SetSkills(data.Skills);

            var cam = EnsureCamera();
            cam.Target = player.transform;
            cam.SnapToTarget();

            Player = controller;
            PlayerSpawned?.Invoke(controller);
        }

        private MonsterSpawner CreateSpawner(string label, CharacterData data, int count, float minRadius, float maxRadius, int seed,
            Vector3? center = null)
        {
            var spawner = new GameObject(label).AddComponent<MonsterSpawner>();
            spawner.transform.position = center ?? PlayerSpawn;
            spawner.Monster = data;
            spawner.Count = count;
            spawner.MinRadius = minRadius;
            spawner.MaxRadius = maxRadius;
            spawner.Seed = seed;
            spawner.SpawnAll();
            return spawner;
        }

        private static QuarterViewCamera EnsureCamera()
        {
            var main = Camera.main;
            if (main == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                main = go.AddComponent<Camera>();
            }
            var q = main.GetComponent<QuarterViewCamera>();
            return q != null ? q : main.gameObject.AddComponent<QuarterViewCamera>();
        }
    }
}
