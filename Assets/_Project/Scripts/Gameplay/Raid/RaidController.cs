using System;
using System.Collections.Generic;
using ProjectJ.Core.AI;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Growth;
using ProjectJ.Core.Items;
using ProjectJ.Core.Raid;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    public enum RaidState
    {
        Idle,
        Countdown,
        Fighting,
        Victory,
        Defeat,
    }

    /// <summary>What a cleared raid paid out (empty when the weekly reward limit was already reached).</summary>
    public sealed class RaidRewards
    {
        public bool Rewarded;
        public int Gold, Shards, Cores, Exp;
        public ItemInstance Item;
        /// <summary>Grade 2/1 buff potions (raid-only grades).</summary>
        public List<ConsumableStack> Potions = new List<ConsumableStack>();
    }

    /// <summary>Weekly lockout persisted in PlayerPrefs until the Phase 6 save file exists.</summary>
    public sealed class PlayerPrefsLockoutStore : ILockoutStore
    {
        public string WeekKey
        {
            get => PlayerPrefs.GetString("raid.weekKey", "");
            set
            {
                PlayerPrefs.SetString("raid.weekKey", value);
                PlayerPrefs.Save();
            }
        }

        public int Clears
        {
            get => PlayerPrefs.GetInt("raid.clears", 0);
            set
            {
                PlayerPrefs.SetInt("raid.clears", value);
                PlayerPrefs.Save();
            }
        }
    }

    /// <summary>
    /// GDD §9 raid run: builds the arena away from the field, brings the player plus 4 AI companions (the other
    /// classes, same level), spawns 모르겐, then resolves victory (rewards within the weekly limit) or defeat
    /// (party wiped / time limit) and returns everyone to the field.
    /// </summary>
    public sealed class RaidController : MonoBehaviour
    {
        public CharacterData BossData;
        public CharacterData AddData;
        public ItemData[] SetItems;
        public Material ArenaMaterial;
        public Vector3 ArenaCenter = new Vector3(0f, 0f, 300f);
        public float ArenaRadius = 16f;
        public float CountdownSeconds = 3f;
        public float TimeLimit = 300f;
        [Tooltip("입장 최소 레벨 (첫 레이드는 Lv.30부터). 세트 장비 아이템 레벨의 최솟값으로도 쓴다.")]
        [Min(1)] public int RequiredLevel = 30;
        public int RecommendedLevel => RequiredLevel;

        [Header("Rewards (per rewarded clear)")]
        public int RewardGold = 1500;
        public int RewardShards = 25;
        public int RewardCores = 3;
        public int RewardExp = 3000;
        [Tooltip("Set item grade weights: 노말, 매직, 고급, 영웅, 전설, 신화")]
        public float[] SetGradeWeights = { 0f, 0f, 55f, 30f, 13f, 2f };
        [Tooltip("Chance a set drop is from the player's class set (else the common set 균열의 눈).")]
        [Range(0f, 1f)] public float ClassSetChance = 0.7f;
        [Tooltip("2등급 버프 물약 개수 (힘·명중·회피·방어 중 무작위). 2·1등급은 레이드에서만 얻는다.")]
        [Min(0)] public int RewardGrade2Potions = 2;
        [Tooltip("1등급 버프 물약 1개가 추가로 나올 확률")]
        [Range(0f, 1f)] public float RewardGrade1Chance = 0.3f;

        public event Action<RaidState> StateChanged;
        public event Action<string, Color> Announce;

        private readonly List<Combatant> _companions = new List<Combatant>();
        private PrototypeBootstrap _boot;
        private GameObject _arena;
        private float _stateSince, _playerChaseRangeBefore;

        public RaidState State { get; private set; } = RaidState.Idle;
        public bool IsActive => State != RaidState.Idle;
        public Combatant Boss { get; private set; }
        public RaidBossController BossAI { get; private set; }
        public IReadOnlyList<Combatant> Companions => _companions;
        public float Elapsed => State == RaidState.Fighting ? Time.time - _stateSince : 0f;
        public float CountdownLeft => State == RaidState.Countdown ? Mathf.Max(0f, CountdownSeconds - (Time.time - _stateSince)) : 0f;
        public RaidRewards LastRewards { get; private set; }
        public WeeklyLockout Lockout { get; private set; }
        public IRandomSource Random { get; set; } = new SystemRandomSource();

        public void Setup(PrototypeBootstrap boot, ILockoutStore store = null, Func<DateTime> clock = null)
        {
            _boot = boot;
            Lockout = new WeeklyLockout(store ?? new PlayerPrefsLockoutStore(), clock ?? (() => DateTime.Now));
        }

        private static int PlayerLevel
        {
            get
            {
                var p = PrototypeBootstrap.Player != null ? PrototypeBootstrap.Player.GetComponent<PlayerProgression>() : null;
                return p != null ? p.Level : 1;
            }
        }

        public bool CanStart(out string reason)
        {
            reason = null;
            if (IsActive) reason = "이미 레이드 중입니다";
            else if (_boot == null || PrototypeBootstrap.Player == null || BossData == null) reason = "레이드를 준비할 수 없습니다";
            else if (PlayerLevel < RequiredLevel) reason = $"Lv.{RequiredLevel}부터 입장할 수 있습니다";
            else if (Lockout.Remaining <= 0) reason = "이번 주 보상 횟수를 모두 사용했습니다";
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
            BuildArena();
            player.RespawnEnabled = false;
            _playerChaseRangeBefore = player.AutoChaseRange;
            player.AutoChaseRange = ArenaRadius * 2f; // auto-combat engages the boss anywhere in the arena
            player.ReviveNow();
            player.Teleport(ArenaCenter + new Vector3(0f, 0f, -8f));
            SnapCamera(player.transform);

            SpawnCompanions(player);

            Boss = CharacterFactory.Create(BossData, Team.Monster, ArenaCenter + new Vector3(0f, 0f, 4f), BossData.DisplayName);
            Boss.GetComponent<WorldHealthBar>().AlwaysVisible = true;
            Boss.IsBoss = true;
            Boss.Facing = Vector3.back;
            BossAI = Boss.gameObject.AddComponent<RaidBossController>();
            BossAI.AddData = AddData;
            BossAI.ArenaCenter = ArenaCenter;
            BossAI.ArenaRadius = ArenaRadius;
            BossAI.Announce += Relay;
            foreach (var c in _companions)
                if (c.GetComponent<CompanionController>().Role == CompanionRole.Tank) BossAI.SeedThreat(c, 500f); // tank opens

            SetActors(false);
            LastRewards = null;
            SetState(RaidState.Countdown);
            Announce?.Invoke($"{BossData.DisplayName} 토벌 시작!", new Color(1f, 0.85f, 0.4f));
            return true;
        }

        /// <summary>Gives up: counts as a defeat (no lockout used).</summary>
        public void Abandon()
        {
            if (State == RaidState.Countdown || State == RaidState.Fighting) SetState(RaidState.Defeat);
        }

        /// <summary>Clears the arena and returns the player to the field.</summary>
        public void Leave()
        {
            if (!IsActive) return;
            if (Boss != null) Destroy(Boss.gameObject);
            foreach (var c in _companions) if (c != null) Destroy(c.gameObject);
            _companions.Clear();
            foreach (var h in new List<RaidHazard>(RaidHazard.Active)) if (h != null) Destroy(h.gameObject);
            if (_arena != null) Destroy(_arena);
            Boss = null;
            BossAI = null;

            var player = PrototypeBootstrap.Player;
            if (player != null)
            {
                player.RespawnEnabled = true;
                if (_playerChaseRangeBefore > 0f) player.AutoChaseRange = _playerChaseRangeBefore;
                player.ReviveNow();
                player.Teleport(_boot != null ? _boot.PlayerSpawn : Vector3.zero);
                SnapCamera(player.transform);
            }
            SetState(RaidState.Idle);
        }

        private void Update()
        {
            if (State != RaidState.Idle) RescueFallen();
            switch (State)
            {
                case RaidState.Countdown:
                    if (Time.time - _stateSince >= CountdownSeconds)
                    {
                        SetActors(true);
                        SetState(RaidState.Fighting);
                    }
                    break;
                case RaidState.Fighting:
                    if (Boss == null || Boss.IsDead) Win();
                    else if (PartyWiped()) Lose("파티가 전멸했습니다");
                    else if (Elapsed >= TimeLimit) Lose("제한 시간이 지났습니다");
                    break;
            }
        }

        /// <summary>Safety net: anything that slipped out of the arena is put back in the middle.</summary>
        private void RescueFallen()
        {
            Rescue(PrototypeBootstrap.Player != null ? PrototypeBootstrap.Player.Self : null);
            Rescue(Boss);
            foreach (var c in _companions) Rescue(c);
            if (BossAI != null) foreach (var a in BossAI.Adds) Rescue(a);
        }

        private void Rescue(Combatant c)
        {
            if (c == null) return;
            var p = c.transform.position;
            bool outside = p.y < -3f || CombatantRegistry.FlatDistance(p, ArenaCenter) > ArenaRadius + 4f;
            if (!outside) return;
            var body = c.GetComponent<CharacterController>();
            if (body != null) body.enabled = false;
            c.transform.position = ArenaCenter + Vector3.up * 0.1f;
            if (body != null) body.enabled = !c.IsDead || c.Team == Team.Player;
        }

        private bool PartyWiped()
        {
            var player = PrototypeBootstrap.Player;
            if (player != null && !player.Self.IsDead) return false;
            foreach (var c in _companions) if (c != null && !c.IsDead) return false;
            return true;
        }

        private void Win()
        {
            SetActors(false);
            var rewards = new RaidRewards();
            if (Lockout.TryConsume() && _boot != null)
            {
                rewards.Rewarded = true;
                rewards.Gold = RewardGold;
                rewards.Shards = RewardShards;
                rewards.Cores = RewardCores;
                rewards.Exp = RewardExp;
                _boot.Bag.AddCurrency(RewardGold, RewardShards, RewardCores);
                rewards.Item = RollSetItem();
                if (rewards.Item != null)
                {
                    _boot.Bag.Items.Add(rewards.Item); // raid rewards may exceed bag capacity rather than vanish
                    _boot.Bag.NotifyChanged();
                }
                rewards.Potions = ConsumableCatalog.RollRaidPotions(Random, RewardGrade2Potions, RewardGrade1Chance);
                foreach (var p in rewards.Potions) _boot.Bag.AddConsumable(p.Id, p.Count);
                var progression = PrototypeBootstrap.Player != null ? PrototypeBootstrap.Player.GetComponent<PlayerProgression>() : null;
                if (progression != null) progression.GainExp(RewardExp);
            }
            LastRewards = rewards;
            SetState(RaidState.Victory);
        }

        private void Lose(string why)
        {
            Announce?.Invoke(why, new Color(1f, 0.5f, 0.4f));
            SetState(RaidState.Defeat);
        }

        /// <summary>
        /// One set piece: ClassSetChance for the player's class set, otherwise the common set. Legacy sets never
        /// drop. Falls back to any droppable piece if a pool is empty.
        /// </summary>
        private ItemInstance RollSetItem()
        {
            if (SetItems == null || SetItems.Length == 0) return null;
            var progression = PrototypeBootstrap.Player.GetComponent<PlayerProgression>();
            int classId = progression != null && progression.Class != null ? (int)progression.Class.Id : -1;
            string classSet = classId >= 0 && classId < ItemSets.ClassSets.Length ? ItemSets.ClassSets[classId] : null;
            bool wantClass = Random.NextFloat() < ClassSetChance;

            var pool = new List<ItemData>();
            foreach (var d in SetItems)
                if (d != null && d.SetId == (wantClass ? classSet : ItemSets.RiftEye)) pool.Add(d);
            if (pool.Count == 0)
                foreach (var d in SetItems)
                    if (d != null && !string.IsNullOrEmpty(d.SetId) && d.SetId != ItemSets.RiftLord) pool.Add(d);
            if (pool.Count == 0) return null;

            var pick = pool[Mathf.Min(pool.Count - 1, (int)(Random.NextFloat() * pool.Count))];
            var template = ItemCatalog.FindTemplate(pick.Id) ?? pick.ToTemplate();
            int level = Mathf.Max(RecommendedLevel, progression != null ? progression.Level : 1);
            return ItemGenerator.Generate(template, LootRoller.PickGrade(SetGradeWeights, Random), level, Random);
        }

        private void SetState(RaidState state)
        {
            State = state;
            _stateSince = Time.time;
            if (state == RaidState.Defeat) SetActors(false);
            StateChanged?.Invoke(state);
        }

        /// <summary>Freezes / releases the boss and companions (countdown and result screens).</summary>
        private void SetActors(bool active)
        {
            if (BossAI != null) BossAI.enabled = active;
            foreach (var c in _companions)
                if (c != null) c.GetComponent<CompanionController>().enabled = active;
        }

        private void Relay(string message, Color color) => Announce?.Invoke(message, color);

        private void SpawnCompanions(PlayerController player)
        {
            _companions.Clear();
            var current = player.GetComponent<PlayerProgression>();
            int level = current != null ? current.Level : 1;
            int index = 0;
            foreach (var data in _boot.Classes)
            {
                if (data == null || (current != null && data == current.Class)) continue;
                float x = (index - 1.5f) * 2.2f;
                index++;
                var body = data.Body != null ? data.Body : DefaultContent.CreateClass(data.Id).Body;
                var member = CharacterFactory.Create(body, Team.Player, ArenaCenter + new Vector3(x, 0f, -6.5f), $"{data.DisplayName} (동료)");
                member.GetComponent<WorldHealthBar>().AlwaysVisible = true;

                var progression = member.gameObject.AddComponent<PlayerProgression>();
                progression.EarnsExp = false;
                progression.Setup(data, new CharacterProgress { Level = level }, new EquipmentSet());

                var ai = member.gameObject.AddComponent<CompanionController>();
                ai.Role = CompanionController.RoleFor(data.Id);
                ai.RangedBasicAttack = data.RangedBasicAttack;
                ai.TracerColor = Color.Lerp(data.Color, Color.white, 0.4f);
                ai.PrimaryTarget = () => Boss;

                var caster = member.gameObject.AddComponent<SkillCaster>();
                caster.ReadKeyboard = false;
                caster.Mechanic = data.Mechanic;
                caster.SetSkills(data.Skills);
                _companions.Add(member);
            }
        }

        private void BuildArena()
        {
            if (_arena != null) Destroy(_arena);
            _arena = new GameObject("Raid Arena");
            _arena.transform.position = ArenaCenter;

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Arena Ground";
            ground.transform.SetParent(_arena.transform, false);
            float size = (ArenaRadius + 12f) * 2f / 10f;
            ground.transform.localScale = new Vector3(size, 1f, size);
            if (ArenaMaterial != null) ground.GetComponent<MeshRenderer>().sharedMaterial = ArenaMaterial;

            GroundDecal.Disc(_arena.transform, ArenaCenter, ArenaRadius * 2f, new Color(0.6f, 0.3f, 0.9f, 0.25f), PlaceholderSprites.Ring);

            // Invisible wall: overlapping boxes around the edge so nobody can walk (or be pushed) out.
            const int wallSegments = 40;
            float wallRadius = ArenaRadius + 1f;
            float segment = 2f * Mathf.PI * wallRadius / wallSegments * 1.3f;
            for (int i = 0; i < wallSegments; i++)
            {
                float a = i / (float)wallSegments * Mathf.PI * 2f;
                var wall = new GameObject("Arena Wall");
                wall.transform.SetParent(_arena.transform, false);
                wall.transform.localPosition = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * wallRadius + Vector3.up * 1.5f;
                wall.transform.localRotation = Quaternion.Euler(0f, 90f - a * Mathf.Rad2Deg, 0f);
                wall.AddComponent<BoxCollider>().size = new Vector3(segment, 3f, 0.6f);
            }

            // A ring of pillars marks the edge.
            for (int i = 0; i < 16; i++)
            {
                float a = i / 16f * Mathf.PI * 2f;
                var pillar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pillar.name = "Arena Pillar";
                pillar.transform.SetParent(_arena.transform, false);
                pillar.transform.localPosition = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (ArenaRadius + 2f) + Vector3.up * 1.2f;
                pillar.transform.localScale = new Vector3(1.2f, 2.4f, 1.2f);
                pillar.transform.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f);
                if (ArenaMaterial != null) pillar.GetComponent<MeshRenderer>().sharedMaterial = ArenaMaterial;
            }
        }

        private static void SnapCamera(Transform target)
        {
            var cam = Camera.main != null ? Camera.main.GetComponent<QuarterViewCamera>() : null;
            if (cam == null) return;
            cam.Target = target;
            cam.SnapToTarget();
        }
    }
}
