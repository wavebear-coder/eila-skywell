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
        /// <summary>강화 주문서 this player got, by kind (index of <see cref="EnhanceScrolls.All"/>).</summary>
        public int[] Scrolls = new int[3];
        /// <summary>Set pieces this clear gave (<see cref="RaidController.SetItemsPerClear"/>; duplicates allowed).</summary>
        public List<ItemInstance> Items = new List<ItemInstance>();
        /// <summary>First set piece (null if none).</summary>
        public ItemInstance Item => Items.Count > 0 ? Items[0] : null;
        /// <summary>Grade 2/1 buff potions (raid-only grades).</summary>
        public List<ConsumableStack> Potions = new List<ConsumableStack>();
        /// <summary>뽑기권 of each kind (코스튬 · 탈것 · 펫).</summary>
        public int Tickets;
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
    /// classes, same level), spawns the selected raid's boss (<see cref="RaidCatalog"/>: 모르겐 Lv.30 … 벨자르 Lv.90),
    /// then resolves victory (rewards within the weekly limit shared by every raid) or defeat (party wiped / time
    /// limit) and returns everyone to the field.
    /// </summary>
    public sealed class RaidController : MonoBehaviour
    {
        [Tooltip("Lv.30 raid boss (모르겐) and add; later raids build theirs from DefaultContent.")]
        public CharacterData BossData;
        public CharacterData AddData;
        public ItemData[] SetItems;
        public Material ArenaMaterial;
        public Vector3 ArenaCenter = new Vector3(0f, 0f, 300f);
        public float ArenaRadius = 16f;
        public float CountdownSeconds = 3f;
        public float TimeLimit = 300f;
        /// <summary>Grade of the field gear the AI companions wear (region tier, item level = their level).</summary>
        public const ProjectJ.Core.Items.ItemGrade CompanionGearGrade = ProjectJ.Core.Items.ItemGrade.Heroic;
        public const int CompanionGearEnhance = 8;
        /// <summary>Pattern damage multiplier the player got this raid (레이드 압도, <see cref="GearBalance.RaidHazardScale(PlayerProgression,int)"/>).</summary>
        public float PlayerHazardScale { get; private set; } = 1f;
        /// <summary>Selected raid (index into <see cref="RaidCatalog.All"/>).</summary>
        public int Selected { get; private set; }
        public RaidDef Current => RaidCatalog.All[Selected];

        /// <summary>입장 최소 레벨 of the selected raid (30, 45, 60, 75, 90); also the set items' minimum item level.</summary>
        public int RequiredLevel => Current.Level;
        public int RecommendedLevel => RequiredLevel;

        // Rewards per rewarded clear of the selected raid.
        public int RewardGold => Current.Gold;
        public int RewardShards => Current.Shards;
        /// <summary>Players in the raid (AI companions don't count). Single-player for now.</summary>
        public int PlayerCount { get; set; } = 1;
        public int RewardScrolls => EnhanceScrolls.RaidScrollPool(PlayerCount);
        public int RewardCores => Current.Cores;
        public int RewardExp => Current.Exp;
        /// <summary>Set item grade weights: 노말, 매직, 고급, 영웅, 전설, 신화.</summary>
        public float[] SetGradeWeights => Current.SetGradeWeights;

        [Header("Rewards (per rewarded clear)")]
        [Tooltip("Chance a set drop is from the player's class set (else the common set 균열의 눈).")]
        [Range(0f, 1f)] public float ClassSetChance = 0.7f;

        /// <summary>Set pieces per rewarded clear, each rolled on its own (same piece / grade may repeat).</summary>
        public const int SetItemsPerClear = 3;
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

        /// <summary>Chooses which raid <see cref="Begin"/> enters. Ignored during a raid.</summary>
        public void Select(int index)
        {
            if (IsActive) return;
            Selected = Mathf.Clamp(index, 0, RaidCatalog.Count - 1);
        }

        private CharacterData[] _bosses, _adds;

        /// <summary>Boss of raid <paramref name="index"/> (raid 0 uses <see cref="BossData"/>).</summary>
        public CharacterData BossOf(int index)
        {
            if (index <= 0) return BossData;
            _bosses = _bosses ?? new CharacterData[RaidCatalog.Count];
            return _bosses[index] != null ? _bosses[index] : _bosses[index] = DefaultContent.CreateRaidBoss(index);
        }

        public CharacterData AddOf(int index)
        {
            if (index <= 0) return AddData;
            _adds = _adds ?? new CharacterData[RaidCatalog.Count];
            return _adds[index] != null ? _adds[index] : _adds[index] = DefaultContent.CreateRaidAdd(index);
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
            else if (_boot == null || PrototypeBootstrap.Player == null || BossOf(Selected) == null) reason = "레이드를 준비할 수 없습니다";
            else if (_boot.PetDungeon != null && _boot.PetDungeon.IsActive) reason = "던전 안에서는 입장할 수 없습니다";
            else if (_boot.InInstance) reason = "던전 안에서는 입장할 수 없습니다";
            else if (PlayerLevel < RequiredLevel) reason = $"Lv.{RequiredLevel}부터 입장할 수 있습니다";
            // 1차 각성 퀘스트: the Lv.30 raid stays open after the weekly rewards are used (no reward, the clear counts).
            else if (Lockout.Remaining <= 0 && !(Selected == 0 && _boot.PendingAwakening == 1)) reason = "이번 주 보상 횟수를 모두 사용했습니다";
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
            // 레이드 압도: the stronger than the raid-entry gear (up to 신화 2 + 전설 +8), the less patterns hurt.
            PlayerHazardScale = GearBalance.RaidHazardScale(player.GetComponent<PlayerProgression>(), RecommendedLevel);
            player.Self.HazardDamageScale = PlayerHazardScale;
            foreach (var c in _companions) c.HazardDamageScale = GearBalance.RaidHazardScale(c.GetComponent<PlayerProgression>(), RecommendedLevel);

            var bossData = BossOf(Selected);
            Boss = CharacterFactory.Create(bossData, Team.Monster, ArenaCenter + new Vector3(0f, 0f, 4f), bossData.DisplayName);
            Boss.GetComponent<WorldHealthBar>().AlwaysVisible = true;
            Boss.IsBoss = true;
            Boss.Facing = Vector3.back;
            BossAI = Boss.gameObject.AddComponent<RaidBossController>();
            BossAI.AddData = AddOf(Selected);
            BossAI.Special = Current.Special;
            BossAI.ArenaCenter = ArenaCenter;
            BossAI.ArenaRadius = ArenaRadius;
            // 파멸 파동: worn gear is checked at the moment of the hit, so swapping mid-fight counts; the character level is
            // the one the fight started at (level-ups from adds do not help). Companions are exempt.
            // The in-between band is judged once per fight: one roll, kept for every later pulse (no re-roll by swapping).
            int raidLevel = RecommendedLevel;
            var progression = player.GetComponent<PlayerProgression>();
            int startLevel = progression != null ? progression.Level : 0;
            bool? doomed = null;
            BossAI.PulseExecutes = victim =>
            {
                if (victim != player.Self) return false;
                float chance = GearBalance.RaidPulseDeathChance(progression, raidLevel, startLevel);
                if (chance <= 0f) return false;
                if (chance >= 1f) return true;
                if (doomed == null) doomed = Random.NextFloat() < chance;
                return doomed.Value;
            };
            RaidHazard.SetArena(ArenaCenter, ArenaRadius + 1f); // the wall stands at ArenaRadius + 1
            BossAI.Announce += Relay;
            foreach (var c in _companions)
                if (c.GetComponent<CompanionController>().Role == CompanionRole.Tank) BossAI.SeedThreat(c, RaidBossController.OpeningThreatFor(Boss)); // tank opens
            var playerTank = PrototypeBootstrap.Player;
            if (playerTank != null && _boot != null && _boot.CurrentClass != null && _boot.CurrentClass.Id == ClassId.Bulwark)
                BossAI.SeedThreat(playerTank.Self, RaidBossController.OpeningThreatFor(Boss)); // the player is the 방벽수

            SetActors(false);
            LastRewards = null;
            SetState(RaidState.Countdown);
            Announce?.Invoke(PlayerHazardScale < 0.999f
                    ? $"{bossData.DisplayName} 토벌 시작! (압도 — 패턴 피해 {Mathf.RoundToInt(PlayerHazardScale * 100f)}%)"
                    : $"{bossData.DisplayName} 토벌 시작!", new Color(1f, 0.85f, 0.4f));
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
                player.Self.HazardDamageScale = 1f;
                player.RespawnEnabled = true;
                player.AutoChaseRange = _playerChaseRangeBefore;
                player.ReviveNow();
                player.Teleport(_boot != null ? _boot.RespawnPoint : Vector3.zero); // the last town entered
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
                    else if (PlayerDown()) Lose("쓰러졌습니다 — 레이드 실패 (입장 횟수는 그대로)");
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

        /// <summary>
        /// The player falling ends the raid: the AI companions support, they can't finish the boss alone — so pure 자동 전투
        /// that stands in the patterns fails (GDD §9).
        /// </summary>
        private static bool PlayerDown()
        {
            var player = PrototypeBootstrap.Player;
            return player != null && player.Self.IsDead;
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
                // 강화 주문서: party-size pool, split at random; the AI companions are not players, so this is a 1인 레이드.
                rewards.Scrolls = EnhanceScrolls.DistributeRaidScrolls(PlayerCount, Random)[0];
                for (int k = 0; k < EnhanceScrolls.All.Length; k++) _boot.Bag.AddScrolls(EnhanceScrolls.All[k], rewards.Scrolls[k]);
                for (int n = 0; n < SetItemsPerClear; n++)
                {
                    var piece = RollSetItem();
                    if (piece == null) continue;
                    rewards.Items.Add(piece);
                    _boot.Bag.Items.Add(piece); // raid rewards may exceed bag capacity rather than vanish
                }
                if (rewards.Items.Count > 0) _boot.Bag.NotifyChanged();
                rewards.Potions = ConsumableCatalog.RollRaidPotions(Random, RewardGrade2Potions, RewardGrade1Chance);
                foreach (var p in rewards.Potions) _boot.Bag.AddConsumable(p.Id, p.Count);
                rewards.Tickets = Core.Cosmetics.CosmeticRules.RaidTicketReward;
                foreach (Core.Cosmetics.GachaBanner b in System.Enum.GetValues(typeof(Core.Cosmetics.GachaBanner)))
                    _boot.Cosmetics.AddTickets(b, rewards.Tickets);
                var progression = PrototypeBootstrap.Player != null ? PrototypeBootstrap.Player.GetComponent<PlayerProgression>() : null;
                if (progression != null) progression.GainExp(RewardExp);
            }
            LastRewards = rewards;
            Core.Missions.MissionEvents.Report(Core.Missions.MissionGoal.Raid);
            Core.Quests.QuestEvents.Report(Core.Quests.QuestGoal.ClearRaid, Current.Level);
            SetState(RaidState.Victory);
        }

        private void Lose(string why)
        {
            Announce?.Invoke(why, new Color(1f, 0.5f, 0.4f));
            SetState(RaidState.Defeat);
        }

        /// <summary>
        /// One set piece of the selected raid's sets: ClassSetChance for the player's class set, otherwise its accessory
        /// set. Legacy sets never drop. Falls back to any piece of this raid if a pool is empty.
        /// </summary>
        private ItemInstance RollSetItem()
        {
            if (SetItems == null || SetItems.Length == 0) return null;
            var progression = PrototypeBootstrap.Player.GetComponent<PlayerProgression>();
            int classId = progression != null && progression.Class != null ? (int)progression.Class.Id : -1;
            var classSets = ItemSets.ClassSetsOf(Selected);
            string accessorySet = ItemSets.AccessorySetOf(Selected);
            string classSet = classId >= 0 && classId < classSets.Length ? classSets[classId] : null;
            bool wantClass = Random.NextFloat() < ClassSetChance;

            var pool = new List<ItemData>();
            foreach (var d in SetItems)
                if (d != null && d.SetId == (wantClass ? classSet : accessorySet)) pool.Add(d);
            if (pool.Count == 0)
                foreach (var d in SetItems)
                    if (d != null && (d.SetId == accessorySet || System.Array.IndexOf(classSets, d.SetId) >= 0)) pool.Add(d);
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
                // 영웅 field gear of their level's region: the AI party keeps up with the curve at every raid level.
                progression.Setup(data, new CharacterProgress { Level = level, Awakening = CharacterProgress.AwakeningForLevel(level) }, GearBalance.FieldLoadout(data.Id, level, _ => CompanionGearGrade, level, CompanionGearEnhance));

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

            var tint = Current.Color;
            GroundDecal.Disc(_arena.transform, ArenaCenter, ArenaRadius * 2f, new Color(tint.r, tint.g, tint.b, 0.3f), PlaceholderSprites.Ring);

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
