using System;
using System.Collections.Generic;
using ProjectJ.Core.Growth;
using ProjectJ.Core.Items;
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
        public Vector3 PlayerSpawn = Vector3.zero;

        [Header("Raid")]
        public CharacterData RaidBossData;
        public CharacterData RaidAddData;
        public ItemData[] RaidSetItems;
        public Material RaidArenaMaterial;

        private readonly Dictionary<ClassId, CharacterProgress> _progress = new Dictionary<ClassId, CharacterProgress>();
        private readonly Dictionary<ClassId, EquipmentSet> _equipment = new Dictionary<ClassId, EquipmentSet>();

        /// <summary>Account-wide bag and currencies (shared by all classes).</summary>
        public Inventory Bag { get; } = new Inventory();
        public LootDropper Loot { get; private set; }
        public RaidController Raid { get; private set; }

        public MonsterSpawner Spawner { get; private set; }
        public MonsterSpawner OuterSpawner { get; private set; }
        public ClassData CurrentClass { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Player = null;
            Instance = null;
            PlayerSpawned = null;
        }

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            if (Classes == null || Classes.Length == 0) Classes = DefaultContent.CreateAllClasses();
            if (Items == null || Items.Length == 0) Items = DefaultContent.CreateItems();
            ItemCatalog.Register(Items);
            if (RaidSetItems == null || RaidSetItems.Length == 0) RaidSetItems = DefaultContent.CreateRaidSetItems();
            ItemCatalog.Register(RaidSetItems);
            if (MonsterData == null) MonsterData = DefaultContent.CreateMossBlob(Items);
            Loot = gameObject.AddComponent<LootDropper>();
            Loot.Bag = Bag;

            Raid = gameObject.AddComponent<RaidController>();
            Raid.BossData = RaidBossData != null ? RaidBossData : DefaultContent.CreateMorgen();
            Raid.AddData = RaidAddData != null ? RaidAddData : DefaultContent.CreateRiftling();
            Raid.SetItems = RaidSetItems;
            Raid.ArenaMaterial = RaidArenaMaterial;
            Raid.Setup(this);

            if (FindAnyObjectByType<DamageNumberSpawner>() == null)
                new GameObject("DamageNumbers").AddComponent<DamageNumberSpawner>();

            var startId = RememberLastClass ? GameSettings.LastClass(StartingClass) : StartingClass;
            SpawnPlayer(FindClass(startId) ?? Classes[0], PlayerSpawn);

            Spawner = CreateSpawner("Monsters", MonsterData, MonsterCount, 6f, 14f, seed: 7);
            if (OuterMonsterData != null && OuterMonsterCount > 0)
                OuterSpawner = CreateSpawner("Monsters (Outer)", OuterMonsterData, OuterMonsterCount, 18f, 30f, seed: 11);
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
        }

        private void SpawnPlayer(ClassData data, Vector3 position)
        {
            CurrentClass = data;
            var body = data.Body != null ? data.Body : DefaultContent.CreateClass(data.Id).Body;
            var player = CharacterFactory.Create(body, Team.Player, position, "Player");
            var progression = player.gameObject.AddComponent<PlayerProgression>();
            progression.Setup(data, ProgressOf(data.Id), EquipmentOf(data.Id));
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

        private MonsterSpawner CreateSpawner(string label, CharacterData data, int count, float minRadius, float maxRadius, int seed)
        {
            var spawner = new GameObject(label).AddComponent<MonsterSpawner>();
            spawner.transform.position = PlayerSpawn;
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
