using System;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>
    /// Phase 1 entry point: spawns the player (Blade Dancer) and a monster field, wires the camera.
    /// Missing data references fall back to DefaultContent so the scene (and tests) always run.
    /// </summary>
    public sealed class PrototypeBootstrap : MonoBehaviour
    {
        public static event Action<PlayerController> PlayerSpawned;
        public static PlayerController Player { get; private set; }

        public CharacterData PlayerData;
        public SkillData[] PlayerSkills;
        public CharacterData MonsterData;
        [Min(0)] public int MonsterCount = 6;
        public Vector3 PlayerSpawn = Vector3.zero;

        public MonsterSpawner Spawner { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Player = null;
            PlayerSpawned = null;
        }

        private void Start()
        {
            if (PlayerData == null) PlayerData = DefaultContent.CreateBladeDancer();
            if (PlayerSkills == null || PlayerSkills.Length == 0) PlayerSkills = DefaultContent.CreateBladeDancerSkills();
            if (MonsterData == null) MonsterData = DefaultContent.CreateMossBlob();

            if (FindAnyObjectByType<DamageNumberSpawner>() == null)
                new GameObject("DamageNumbers").AddComponent<DamageNumberSpawner>();

            var player = CharacterFactory.Create(PlayerData, Team.Player, PlayerSpawn, "Player");
            var controller = player.gameObject.AddComponent<PlayerController>();
            player.gameObject.AddComponent<SkillCaster>().SetSkills(PlayerSkills);

            var cam = EnsureCamera();
            cam.Target = player.transform;
            cam.SnapToTarget();

            Spawner = new GameObject("Monsters").AddComponent<MonsterSpawner>();
            Spawner.transform.position = PlayerSpawn;
            Spawner.Monster = MonsterData;
            Spawner.Count = MonsterCount;
            Spawner.SpawnAll();

            Player = controller;
            PlayerSpawned?.Invoke(controller);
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
