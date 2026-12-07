using System;
using System.Collections.Generic;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Cosmetics;
using ProjectJ.Core.Raid;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    public enum PetDungeonState
    {
        Idle,
        Running,
        Cleared,
        Failed,
    }

    /// <summary>
    /// 펫 경험치 던전 run (GDD §13): builds a straight corridor away from the field, puts the player at its start with
    /// <see cref="PetDungeonRules.Monsters"/> monsters along the way and a boss at the end (the 단계's level, field
    /// species), and resolves a clear (boss down → 펫 경험치 아이템, once a day) or a failure (death / time limit, no
    /// daily entry used). Leaving returns the player to the last town.
    /// </summary>
    public sealed class PetDungeonController : MonoBehaviour
    {
        public Vector3 Origin = new Vector3(-700f, 0f, 300f);
        public const float Length = 136f, HalfWidth = 7f;
        public float TimeLimit = 300f;
        public Material GroundMaterial;
        /// <summary>Boss = the 단계's field monster × these.</summary>
        public const float BossHealth = 12f, BossAttack = 1.8f;

        public event Action<PetDungeonState> StateChanged;
        public event Action<string, Color> Announce;

        private PrototypeBootstrap _boot;
        private GameObject _corridor;
        private readonly List<Combatant> _monsters = new List<Combatant>();
        private float _startedAt, _chaseBefore;

        public PetDungeonState State { get; private set; } = PetDungeonState.Idle;
        public bool IsActive => State != PetDungeonState.Idle;
        public int Selected { get; private set; }
        public PetDungeonTier Current => PetDungeonRules.Tiers[Selected];
        public Combatant Boss { get; private set; }
        public IReadOnlyList<Combatant> Monsters => _monsters;
        public DailyLockout Lockout { get; private set; }
        public IRandomSource Random { get; set; } = new SystemRandomSource();
        /// <summary>Items of the last clear: 소, 중, 대 (null before a clear).</summary>
        public int[] LastRewards { get; private set; }
        public float Elapsed => State == PetDungeonState.Running ? Time.time - _startedAt : 0f;
        public int MonstersLeft
        {
            get
            {
                int n = 0;
                foreach (var m in _monsters) if (m != null && !m.IsDead) n++;
                return n;
            }
        }

        public Vector3 StartPoint => Origin + new Vector3(0f, 0f, 4f);
        public Vector3 BossPoint => Origin + new Vector3(0f, 0f, Length - 12f);

        public void Setup(PrototypeBootstrap boot, ILockoutStore store = null, Func<DateTime> clock = null)
        {
            _boot = boot;
            Lockout = new DailyLockout(store ?? new MemoryLockoutStore(), clock ?? (() => DateTime.Now), PetDungeonRules.DailyEntries);
        }

        public void Select(int tier)
        {
            if (IsActive) return;
            Selected = Mathf.Clamp(tier, 0, PetDungeonRules.TierCount - 1);
        }

        private static PlayerProgression Progression =>
            PrototypeBootstrap.Player != null ? PrototypeBootstrap.Player.GetComponent<PlayerProgression>() : null;

        public bool CanStart(out string reason)
        {
            reason = null;
            var p = Progression;
            if (IsActive) reason = "이미 던전 안입니다";
            else if (_boot == null || p == null) reason = "던전을 준비할 수 없습니다";
            else if (_boot.Raid != null && _boot.Raid.IsActive) reason = "레이드 중에는 입장할 수 없습니다";
            else if (_boot.InInstance) reason = "인스턴스 안에서는 입장할 수 없습니다";
            else if (p.Level < Current.Level) reason = $"Lv.{Current.Level}부터 입장할 수 있습니다";
            else if (Lockout.Remaining <= 0) reason = "오늘 입장 횟수를 모두 사용했습니다";
            return reason == null;
        }

        public bool Begin()
        {
            if (!CanStart(out var reason))
            {
                Announce?.Invoke(reason, new Color(1f, 0.5f, 0.4f));
                return false;
            }
            var player = PrototypeBootstrap.Player;
            BuildCorridor();
            player.CancelRecall();
            player.RespawnEnabled = false;
            _chaseBefore = player.AutoChaseRange;
            player.AutoChaseRange = 18f; // auto-combat walks down the corridor monster by monster
            player.ReviveNow();
            player.Teleport(StartPoint);
            SnapCamera(player.transform);
            SpawnMonsters();
            LastRewards = null;
            _startedAt = Time.time;
            SetState(PetDungeonState.Running);
            Announce?.Invoke($"펫 경험치 던전 {Selected + 1}단계 — 끝에 있는 {Boss.Data.DisplayName}을(를) 쓰러뜨리세요", new Color(1f, 0.85f, 0.4f));
            return true;
        }

        private void SpawnMonsters()
        {
            _monsters.Clear();
            int level = Mathf.Min(Current.Level, HuntingGrounds.MaxLevel);
            for (int i = 0; i < PetDungeonRules.Monsters; i++)
            {
                var data = Strip(GearBalance.SpotMonster(level));
                var pos = Origin + new Vector3(i % 2 == 0 ? -2.2f : 2.2f, 0f, 16f + i * 7.5f);
                _monsters.Add(Spawn(data, pos, $"{data.DisplayName} {i + 1}"));
            }
            var boss = Strip(GearBalance.SpotMonster(level));
            boss.DisplayName = $"수호자 {boss.DisplayName}";
            boss.Stats.MaxHealth = Mathf.Round(boss.Stats.MaxHealth * BossHealth);
            boss.Stats.Attack = Mathf.Round(boss.Stats.Attack * BossAttack);
            boss.Scale *= 1.8f;
            Boss = Spawn(boss, BossPoint, boss.DisplayName);
            Boss.IsBoss = true;
            Boss.GetComponent<WorldHealthBar>().AlwaysVisible = true;
            _monsters.Add(Boss);
        }

        /// <summary>Dungeon monsters pay no EXP or loot: the reward is the clear.</summary>
        private static CharacterData Strip(CharacterData d)
        {
            var copy = Instantiate(d);
            copy.ExpReward = 0;
            copy.LootTable = null;
            copy.LeashRange = Mathf.Max(copy.LeashRange, 30f);
            return copy;
        }

        private static Combatant Spawn(CharacterData data, Vector3 pos, string name)
        {
            var unit = CharacterFactory.Create(data, Team.Monster, pos, name);
            unit.Facing = Vector3.back;
            unit.gameObject.AddComponent<MonsterController>().Home = pos;
            return unit;
        }

        private void Update()
        {
            if (State != PetDungeonState.Running) return;
            var player = PrototypeBootstrap.Player;
            if (Boss == null || Boss.IsDead) Win();
            else if (player == null || player.Self.IsDead) Lose("쓰러졌습니다 — 입장 횟수는 그대로입니다");
            else if (Elapsed >= TimeLimit) Lose("제한 시간이 지났습니다 — 입장 횟수는 그대로입니다");
        }

        private void Win()
        {
            if (Lockout.TryConsume() && _boot != null)
            {
                LastRewards = PetDungeonRules.RollRewards(Current, Random);
                for (int i = 0; i < 3; i++)
                    if (LastRewards[i] > 0) _boot.Cosmetics.AddPetExpItems((PetExpItem)i, LastRewards[i]);
            }
            else LastRewards = new int[3];
            Core.Missions.MissionEvents.Report(Core.Missions.MissionGoal.PetDungeon);
            SetState(PetDungeonState.Cleared);
        }

        private void Lose(string why)
        {
            Announce?.Invoke(why, new Color(1f, 0.5f, 0.4f));
            SetState(PetDungeonState.Failed);
        }

        /// <summary>Gives up (counts as a failure: the daily entry stays).</summary>
        public void Abandon()
        {
            if (State == PetDungeonState.Running) SetState(PetDungeonState.Failed);
        }

        /// <summary>Clears the corridor and returns the player to the last town.</summary>
        public void Leave()
        {
            if (!IsActive) return;
            foreach (var m in _monsters) if (m != null) Destroy(m.gameObject);
            _monsters.Clear();
            Boss = null;
            if (_corridor != null) Destroy(_corridor);
            var player = PrototypeBootstrap.Player;
            if (player != null)
            {
                player.RespawnEnabled = true;
                player.AutoChaseRange = _chaseBefore;
                player.ReviveNow();
                player.Teleport(_boot != null ? _boot.RespawnPoint : Vector3.zero);
                SnapCamera(player.transform);
            }
            SetState(PetDungeonState.Idle);
        }

        private void SetState(PetDungeonState state)
        {
            State = state;
            StateChanged?.Invoke(state);
        }

        private void BuildCorridor()
        {
            if (_corridor != null) Destroy(_corridor);
            _corridor = new GameObject("Pet Dungeon");
            _corridor.transform.position = Origin;
            var mid = Origin + new Vector3(0f, 0f, Length * 0.5f);

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Corridor Floor";
            ground.transform.SetParent(_corridor.transform, false);
            ground.transform.position = mid;
            ground.transform.localScale = new Vector3(HalfWidth * 2f / 10f + 0.4f, 1f, Length / 10f + 0.4f);
            if (GroundMaterial != null) ground.GetComponent<MeshRenderer>().sharedMaterial = GroundMaterial;

            void Wall(string n, Vector3 center, Vector3 size)
            {
                var w = GameObject.CreatePrimitive(PrimitiveType.Cube);
                w.name = n;
                w.transform.SetParent(_corridor.transform, false);
                w.transform.position = center;
                w.transform.localScale = size;
                if (GroundMaterial != null) w.GetComponent<MeshRenderer>().sharedMaterial = GroundMaterial;
            }
            Wall("Wall West", mid + new Vector3(-HalfWidth - 0.5f, 1.5f, 0f), new Vector3(1f, 3f, Length + 2f));
            Wall("Wall East", mid + new Vector3(HalfWidth + 0.5f, 1.5f, 0f), new Vector3(1f, 3f, Length + 2f));
            Wall("Wall South", Origin + new Vector3(0f, 1.5f, -0.5f), new Vector3(HalfWidth * 2f + 2f, 3f, 1f));
            Wall("Wall North", Origin + new Vector3(0f, 1.5f, Length + 0.5f), new Vector3(HalfWidth * 2f + 2f, 3f, 1f));
            GroundDecal.Disc(_corridor.transform, BossPoint, 9f, new Color(0.9f, 0.6f, 1f, 0.3f), PlaceholderSprites.Ring);
        }

        private static void SnapCamera(Transform target)
        {
            var cam = Camera.main != null ? Camera.main.GetComponent<QuarterViewCamera>() : null;
            if (cam != null) cam.SnapToTarget();
        }
    }
}
