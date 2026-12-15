using System;
using System.Collections.Generic;
using ProjectJ.Core.Growth;
using ProjectJ.Core.Items;
using ProjectJ.Core.Cosmetics;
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
    public sealed partial class PrototypeBootstrap : MonoBehaviour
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
        [Tooltip("Centre of the first two monster rings.")]
        public Vector3 FieldCenter = Vector3.zero;
        [Header("Hunting grounds (GDD §6: one spot per level)")]
        [Tooltip("9 species in level order (3 per region, HuntingGrounds.SpeciesIndex). Empty = no level spots (tests).")]
        public CharacterData[] FieldSpecies;
        [Min(0)] public int MonstersPerSpot = 4;
        [Tooltip("Spot monsters sleep while the player is farther than this (mobile cost). 0 = always awake.")]
        [Min(0f)] public float SpotActiveRange = 55f;

        [Tooltip("Player start / respawn / raid return point. Put it inside the town.")]
        public Vector3 PlayerSpawn = Vector3.zero;

        [Header("Town (safe zone)")]
        [Tooltip("0 = no town (tests). Inside: no combat, fast regen, respawn point.")]
        [Min(0f)] public float TownRadius;
        public Vector3 TownCenter = new Vector3(0f, 0f, 52f);
        public string TownName = "해오름 마을";
        [Tooltip("Build every town of the world layout (HuntingGrounds.Towns) instead of the single town above.")]
        public bool UseWorldTowns;
        [Tooltip("Monster-free wedge in the field rings facing the town (degrees, 0 = none).")]
        [Range(0f, 180f)] public float TownRoadWidthDeg;
        [Min(0f)] public float RecallTime = 3f;
        [Tooltip("Spawn the town NPCs (shop, skill books, storage, teleporter) when there is a town.")]
        public bool SpawnTownNpcs = true;

        [Header("Rules")]
        [Tooltip("Player skills cost MP. Off by default so tests keep free casting.")]
        public bool UseMana;
        [Tooltip("Skills above Lv.1 need their skill book from the town. Off by default for tests.")]
        public bool RequireSkillBooks;
        [Tooltip("Shared delay between skills (스킬 시전 속도 shortens it). 0 by default for tests.")]
        [Min(0f)] public float SkillGlobalCooldown;

        [Tooltip("Walkable ground on the XZ plane (x, z, width, depth). Drawn on the map.")]
        public Rect WorldRect = new Rect(-50f, -110f, 100f, 190f);

        [Header("Feel")]
        [Tooltip("Hit sparks, camera shake and hit-stop. Off by default so tests keep exact timing.")]
        public bool HitFeedbackEnabled;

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
        /// <summary>펫 경험치 던전 (daily, instance corridor).</summary>
        public PetDungeonController PetDungeon { get; private set; }
        /// <summary>펫 경험치 결정 골드 판매 daily limit (account-wide, 하루 5개).</summary>
        public DailyLockout PetSale { get; private set; }
        /// <summary>In a raid or the pet dungeon: no travel, recall, class switch or town services.</summary>
        public bool InInstance => (Raid != null && Raid.IsActive) || (PetDungeon != null && PetDungeon.IsActive) ||
                                  (AwakeningTrial != null && AwakeningTrial.IsActive);

        public MonsterSpawner Spawner { get; private set; }
        public MonsterSpawner OuterSpawner { get; private set; }
        public MonsterSpawner FarSpawner { get; private set; }
        /// <summary>Level spot spawners (index = level − 1); empty without <see cref="FieldSpecies"/>.</summary>
        public List<MonsterSpawner> SpotSpawners { get; } = new List<MonsterSpawner>();
        public bool HasHuntingGrounds => SpotSpawners.Count > 0;
        /// <summary>PvP 기초: AI 다른 플레이어 (적대 · 호의) at the hunting spot the player is in.</summary>
        public bool SpawnFieldPlayers;
        public FieldPlayerSpawner FieldPlayers { get; private set; }
        private readonly List<SafeZone> _towns = new List<SafeZone>();
        /// <summary>Every town (safe zone with NPCs). One with the single-town setup, twelve with the world layout.</summary>
        public IReadOnlyList<SafeZone> Towns => _towns;
        public bool HasTown => _towns.Count > 0;
        /// <summary>The town nearest to the player (귀환 target, 자동 보급 town); null without towns.</summary>
        public SafeZone Town => NearestTown(Player != null ? Player.transform.position : PlayerSpawn);
        /// <summary>창고 (account-wide, saved).</summary>
        public Storage Storage => SaveState.Storage ?? (SaveState.Storage = new Storage());
        /// <summary>외형 보관함: costumes, mounts, pets, 샘결정, 뽑기권 (account-wide, saved).</summary>
        public CosmeticCollection Cosmetics => SaveState.Cosmetics ?? (SaveState.Cosmetics = new CosmeticCollection());
        /// <summary>일일 · 주간 과제 (account-wide in character mode, saved).</summary>
        public Core.Missions.MissionBoard Missions => SaveState.Missions ?? (SaveState.Missions = new Core.Missions.MissionBoard());
        /// <summary>Clock for 과제 resets (tests may swap it).</summary>
        public Func<DateTime> MissionClock { get; set; } = () => DateTime.Now;
        /// <summary>Randomness for 뽑기 / 합성 (tests may swap it).</summary>
        public Core.Combat.IRandomSource CosmeticRandom { get; set; } = new Core.Combat.SystemRandomSource();
        private float _nextAutoPotion;
        public ClassData CurrentClass { get; private set; }

        /// <summary>HP 물약 warnings fire when the stack drops to one of these counts (0 = ran out).</summary>
        public static readonly int[] PotionWarnCounts = { 10, 5, 3, 1, 0 };
        /// <summary>Gameplay notices for the HUD toast (물약 부족, 자동 귀환 …).</summary>
        public event Action<string, Color> Notice;
        /// <summary>Level of the spot the player was last in (0 = none yet).</summary>
        public int LastHuntingSpot => SaveState.LastHuntingSpot;
        private float _nextSpotCheck, _nextAutoRecall, _nextBuffCheck;
        private int _lastPotionCount = -1;
        private bool _ranOutInField, _bagFullHandled;
        /// <summary>The current recall was started automatically (물약 소진 / 가방 가득) — 보급 후 복귀 applies.</summary>
        private bool _autoRecallPending;
        private enum SupplyStep { None, ToShop, ToStorage }
        private SupplyStep _supplyStep;
        private bool _supplyReturn;

        /// <summary>True while 자동 보급 is walking to the 잡화상 or the 창고지기.</summary>
        public bool IsSupplying => _supplyStep != SupplyStep.None;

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
            if (Debug.isDebugBuild) gameObject.AddComponent<PerfOverlay>(); // 개발 빌드 · 에디터 측정용
            if (Application.isMobilePlatform)
            {
                ApplyFrameRate(GameSettings.HighFrameRate);
                GameSettings.FrameRateChanged += ApplyFrameRate;
                Screen.sleepTimeout = SleepTimeout.NeverSleep;
            }
        }

        /// <summary>30 fps by default on phones (battery / heat); 60 when the player opts in.</summary>
        private static void ApplyFrameRate(bool high)
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = high ? 60 : 30;
        }

        private void OnMissionEvent(Core.Missions.MissionGoal goal, int amount)
        {
            Missions.Roll(MissionClock());
            Missions.Record(goal, amount);
            ForwardMissionToQuests(goal, amount);
        }

        /// <summary>과제: monsters the player kills.</summary>
        private void OnAnyDiedForMissions(Combatant victim, Combatant killer)
        {
            if (victim == null || killer == null || Player == null || killer != Player.Self || victim.Team != Team.Monster) return;
            OnMissionEvent(Core.Missions.MissionGoal.KillMonsters, 1);
            RecordQuest(Core.Quests.QuestGoal.KillMonsters, victim.Data != null ? victim.Data.Level : 1);
        }

        private void OnDestroy()
        {
            Core.Missions.MissionEvents.Reported -= OnMissionEvent;
            Combatant.AnyDied -= OnAnyDiedForMissions;
            Combatant.AnyDied -= OnAnyDiedForPvp;
            Core.Quests.QuestEvents.Reported -= OnQuestEvent;
            if (_dirty) SaveNow();
            GameSettings.FrameRateChanged -= ApplyFrameRate;
            if (Instance == this) Instance = null;
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) SaveNow();
        }

        private void OnApplicationQuit() => SaveNow();

        private float _perfSince, _perfFrames, _perfWorst;

        /// <summary>Development builds: logs average / worst frame time and live combatants every 5 s (logcat "[Perf]").</summary>
        private void LogPerf()
        {
            if (!Debug.isDebugBuild) return;
            float dt = Time.unscaledDeltaTime;
            _perfFrames++;
            if (dt > _perfWorst) _perfWorst = dt;
            float elapsed = Time.unscaledTime - _perfSince;
            if (elapsed < 5f) return;
            int awake = 0;
            foreach (var s in SpotSpawners) if (s != null && s.IsAwake) awake++;
            Debug.Log($"[Perf] avg {elapsed / _perfFrames * 1000f:0.0} ms ({_perfFrames / elapsed:0.0} fps) worst {_perfWorst * 1000f:0} ms · " +
                      $"combatants {CombatantRegistry.Combatants.Count} · awake spots {awake}/{SpotSpawners.Count}");
            _perfSince = Time.unscaledTime;
            _perfFrames = 0f;
            _perfWorst = 0f;
        }

        private void Update()
        {
            LogPerf();
            if (_dirty && UseSaveFile && Time.unscaledTime >= _dirtyAt + AutosaveDelay) SaveNow();
            if (GameSettings.AutoPotion && Player != null && Time.time >= _nextAutoPotion)
            {
                _nextAutoPotion = Time.time + 0.2f;
                ConsumableService.TickAuto(Player, Bag);
            }
            TickFieldHelpers();
        }

        /// <summary>Remembers the current hunting spot, warns as HP 물약 run low, and auto-recalls when they run out.</summary>
        private void TickFieldHelpers()
        {
            if (Player == null) return;
            Player.RestAwayFromSpots = HasHuntingGrounds;
            Vector3 pos = Player.transform.position;
            bool alive = !Player.Self.IsDead;
            if (HasHuntingGrounds && alive && Time.time >= _nextSpotCheck)
            {
                _nextSpotCheck = Time.time + 0.5f;
                if (HuntingGrounds.TryFindSpot(pos, out var spot) && spot.Level != SaveState.LastHuntingSpot)
                {
                    SaveState.LastHuntingSpot = spot.Level;
                    MarkDirty();
                }
            }

            int count = Bag.CountOf(ConsumableCatalog.HpPotion);
            var townHere = TownAt(pos);
            bool inTown = townHere != null;
            if (inTown && UseWorldTowns && alive)
            {
                int index = _towns.IndexOf(townHere);
                if (index != SaveState.LastTown)
                {
                    SaveState.LastTown = index; // 마지막 마을: next start and respawn point
                    MarkDirty();
                }
                Player.SpawnPoint = TownArrivalPoint(townHere);
            }
            if (inTown && alive && Time.time >= _nextQuestTownCheck)
            {
                _nextQuestTownCheck = Time.time + 0.5f;
                RecordQuest(Core.Quests.QuestGoal.VisitTown, _towns.IndexOf(townHere)); // 퀘스트: 마을 도착
            }
            if (_lastPotionCount >= 0 && count < _lastPotionCount && Array.IndexOf(PotionWarnCounts, count) >= 0)
            {
                if (count == 0)
                {
                    Notice?.Invoke("HP 물약이 모두 떨어졌습니다", new Color(1f, 0.45f, 0.4f));
                    if (!inTown) _ranOutInField = true;
                }
                else Notice?.Invoke($"HP 물약이 {count}개 남았습니다", new Color(1f, 0.7f, 0.45f));
            }
            if (count > 0 || inTown) _ranOutInField = false;
            _lastPotionCount = count;

            // 물약 소진 시 자동 귀환 (설정): keep trying while out of potions in the field (taking damage interrupts a recall).
            if (_ranOutInField && GameSettings.AutoRecallWhenOutOfPotions && alive && !Player.IsRecalling && !Player.IsTraveling &&
                Time.time >= _nextAutoRecall)
            {
                _nextAutoRecall = Time.time + 2f;
                if (BeginRecall(breaksOnDamage: false))
                {
                    _ranOutInField = false; // one automatic attempt; moving cancels it and leaves the player in charge
                    _autoRecallPending = true;
                    Notice?.Invoke("HP 물약이 없어 마을로 귀환합니다 (공격받아도 취소되지 않음)", new Color(0.6f, 0.9f, 0.7f));
                }
            }

            // 가방 가득 시 자동 귀환 (설정): once per fill.
            if (!Bag.IsFull) _bagFullHandled = false;
            else if (!_bagFullHandled && GameSettings.AutoRecallWhenBagFull && alive && !inTown && !Player.IsRecalling && !Player.IsTraveling)
            {
                _bagFullHandled = true;
                if (BeginRecall(breaksOnDamage: false))
                {
                    _autoRecallPending = true;
                    Notice?.Invoke("가방이 가득 차 마을로 귀환합니다", new Color(0.6f, 0.9f, 0.7f));
                }
            }

            TickBuffAutoKeep(alive, inTown);
        }

        private static readonly ConsumableKind[] BuffKinds =
            { ConsumableKind.Strength, ConsumableKind.Accuracy, ConsumableKind.Evasion, ConsumableKind.Defense };

        /// <summary>버프 자동 유지: in a fight outside town, re-drinks an expired buff family (best owned grade first).</summary>
        private void TickBuffAutoKeep(bool alive, bool inTown)
        {
            if (!alive || inTown || Time.time < _nextBuffCheck) return;
            _nextBuffCheck = Time.time + 0.5f;
            bool fighting = Player.CurrentTarget != null || !Player.IsOutOfCombat;
            if (!fighting) return;
            foreach (var kind in BuffKinds)
            {
                if (!GameSettings.BuffAutoKeep(kind)) continue;
                if (Player.Self.Status.Remaining(ConsumableService.StatusFor(kind), Time.time) > 0f) continue;
                for (int grade = 1; grade <= 5; grade++)
                {
                    string id = ConsumableCatalog.BuffId(kind, grade);
                    if (Bag.CountOf(id) <= 0) continue;
                    if (ConsumableService.Use(id, Player, Bag) == UseResult.Used)
                        Notice?.Invoke($"자동 유지: {ConsumableCatalog.Find(id).Name}", new Color(1f, 0.85f, 0.45f));
                    break;
                }
            }
        }

        // ---------- 자동 보급 루프 ----------

        private void OnPlayerRecallEnded(bool completed)
        {
            bool auto = _autoRecallPending;
            _autoRecallPending = false;
            if (!completed || !GameSettings.AutoSupply || !HasTown) return;
            StartSupply(auto && GameSettings.ReturnAfterSupply);
        }

        /// <summary>
        /// 자동 보급: walk to the 잡화상 (selling only happens there) → sell · buy → if the bag is still full and
        /// <see cref="GameSettings.AutoStore"/> is on, walk to the 창고지기 and store → back to the hunting spot.
        /// </summary>
        public void StartSupply(bool returnAfter)
        {
            _supplyReturn = returnAfter;
            if (WalkTo(NpcRole.Shop, SupplyStep.ToShop)) Notice?.Invoke("자동 보급: 잡화상 모라에게 갑니다", new Color(0.6f, 0.9f, 1f));
            else AtShop(); // no shopkeeper on this map: trade on the spot
        }

        private bool WalkTo(NpcRole role, SupplyStep step)
        {
            _supplyStep = TravelToNpc(role, out _) ? step : SupplyStep.None;
            return _supplyStep != SupplyStep.None;
        }

        private void OnPlayerTravelEnded(bool arrived)
        {
            var step = _supplyStep;
            if (step == SupplyStep.None) return;
            _supplyStep = SupplyStep.None;
            var want = step == SupplyStep.ToShop ? NpcRole.Shop : NpcRole.Storage;
            if (!arrived || !IsNear(want, 4f))
            {
                _supplyReturn = false;
                Notice?.Invoke("자동 보급을 멈췄습니다", new Color(1f, 0.75f, 0.5f));
                return;
            }
            if (step == SupplyStep.ToShop) AtShop();
            else AtStorage();
        }

        /// <summary>Is an NPC with <paramref name="role"/> within <paramref name="range"/> m of the player (others may stand closer)?</summary>
        private bool IsNear(NpcRole role, float range)
        {
            if (Player == null) return false;
            foreach (var npc in TownNpc.All)
                if (npc != null && npc.Role == role && CombatantRegistry.FlatDistance(Player.transform.position, npc.transform.position) <= range)
                    return true;
            return false;
        }

        private void AtShop()
        {
            var progression = Player != null ? Player.GetComponent<PlayerProgression>() : null;
            string report = TownServices.Supply(this, progression);
            if (!string.IsNullOrEmpty(report)) Notice?.Invoke(report, new Color(1f, 0.85f, 0.45f));
            if (Bag.IsFull && GameSettings.AutoStore && !Storage.IsFull)
            {
                if (WalkTo(NpcRole.Storage, SupplyStep.ToStorage))
                {
                    Notice?.Invoke("가방이 아직 가득 차 창고지기 구스타에게 갑니다", new Color(0.6f, 0.9f, 1f));
                    return;
                }
                AtStorage();
                return;
            }
            FinishSupply();
        }

        private void AtStorage()
        {
            var progression = Player != null ? Player.GetComponent<PlayerProgression>() : null;
            int stored = TownServices.StoreAll(this, progression);
            if (stored > 0) Notice?.Invoke($"창고에 {stored}개 보관 (창고 {Storage.Items.Count}/{Storage.Capacity})", new Color(1f, 0.85f, 0.45f));
            if (Storage.IsFull) Notice?.Invoke("창고가 가득 찼습니다", new Color(1f, 0.6f, 0.5f));
            FinishSupply();
        }

        /// <summary>Last step: back to the hunting spot when the run was automatic and there's room and potions.</summary>
        private void FinishSupply()
        {
            if (!_supplyReturn) return;
            _supplyReturn = false;
            if (Bag.IsFull) Notice?.Invoke("가방이 가득 차 사냥터로 돌아가지 않습니다 — 가방을 정리해 주세요", new Color(1f, 0.6f, 0.5f));
            else if (Bag.CountOf(ConsumableCatalog.HpPotion) <= 0)
                Notice?.Invoke("HP 물약이 없어 사냥터로 돌아가지 않습니다", new Color(1f, 0.6f, 0.5f));
            else if (TravelToLastSpot(out string message)) Notice?.Invoke($"보급 완료 — {message}", new Color(0.6f, 0.9f, 1f));
        }

        /// <summary>Walks to a town NPC (e.g. 스킬서 상인 after a skill unlock), stopping just in front of it.</summary>
        public bool TravelToNpc(NpcRole role, out string message)
        {
            TownNpc best = null;
            float bestSq = float.MaxValue;
            Vector3 from = Player != null ? Player.transform.position : PlayerSpawn;
            foreach (var npc in TownNpc.All)
            {
                if (npc == null || npc.Role != role) continue;
                float sq = CombatantRegistry.FlatSqrDistance(from, npc.transform.position);
                if (sq >= bestSq) continue;
                bestSq = sq;
                best = npc;
            }
            if (best != null) return BeginTravel(best.FrontPoint, $"{best.Title} {best.DisplayName}", out message);
            message = "마을에 해당 상인이 없습니다";
            return false;
        }

        /// <summary>
        /// 사냥터 복귀 / 마지막 사냥터로 이동: walks back to the spot the player was last in (just inside it, like map travel).
        /// </summary>
        public bool TravelToLastSpot(out string message)
        {
            int level = SaveState.LastHuntingSpot;
            if (!HasHuntingGrounds || level < HuntingGrounds.MinLevel || level > HuntingGrounds.MaxLevel)
            {
                message = "돌아갈 사냥터 기록이 없습니다";
                return false;
            }
            return BeginTravel(HuntingGrounds.ArrivalOf(level), HuntingGrounds.SpotName(level), out message);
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
                SaveSessionAccount();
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

        /// <summary>Character mode: the list entry (level, last played) and the shared 창고 · 외형 go to account.json.</summary>
        private void SaveSessionAccount()
        {
            if (!GameSession.Active) return;
            var entry = GameSession.Entry;
            if (CurrentClass != null) entry.Level = ProgressOf(CurrentClass.Id).Level;
            entry.LastPlayedUtc = DateTime.UtcNow.ToString("o");
            GameSession.Account.LastCharacterId = entry.Id;
            GameSession.Account.LastItemUid = Math.Max(GameSession.Account.LastItemUid, ItemUid.Last);
            if (GameSession.Daily == null) GameSession.Daily = GameSession.Service.LoadDaily();
            GameSession.Daily.ScrollDayKey = Bag.ScrollDailyKey;
            GameSession.Daily.ScrollCrafted = Bag.ScrollDailyCrafted;
            GameSession.Daily.PetDungeonDayKey = SaveState.PetDungeonDayKey;
            GameSession.Daily.PetDungeonClears = SaveState.PetDungeonClears;
            GameSession.Daily.PetSaleDayKey = SaveState.PetSaleDayKey;
            GameSession.Daily.PetSaleCount = SaveState.PetSaleCount;
            GameSession.SaveAccount();
        }

        /// <summary>
        /// 캐릭터 선택: saves, leaves any instance and loads the title scene on the character list of this server.
        /// False when not in character mode (no title scene to go back to).
        /// </summary>
        public bool ReturnToCharacterSelect()
        {
            if (!GameSession.Active) return false;
            if (Raid != null && Raid.IsActive) Raid.Leave();
            if (PetDungeon != null && PetDungeon.IsActive) PetDungeon.Leave();
            if (AwakeningTrial != null && AwakeningTrial.IsActive) AwakeningTrial.Leave();
            SaveNow();
            _suppressSave = true;
            GameSession.ReturnToSelect = true;
            SceneManager.LoadScene(GameSession.TitleScene);
            return true;
        }

        /// <summary>Moves the save file aside and restarts the scene as a brand-new account.</summary>
        public void ResetSave()
        {
            _suppressSave = true;
            Saves?.Reset();
            if (Raid != null && Raid.IsActive) Raid.Leave();
            if (PetDungeon != null && PetDungeon.IsActive) PetDungeon.Leave();
            if (AwakeningTrial != null && AwakeningTrial.IsActive) AwakeningTrial.Leave();
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private void LoadSave()
        {
            Saves = new SaveService(GameSession.Active ? GameSession.CharacterSavePath : SavePathOverride);
            SaveState = Saves.Load(out var status);
            LoadStatus = status;
            // A newer build's file: what we run on now is an empty stand-in and must never be written over it.
            if (status == SaveLoadStatus.NewerVersion) _suppressSave = true;
            if (GameSession.Active)
            {
                // One character = one class; 외형 보관함 is shared by the server's characters (account.json),
                // 오늘의 제작 · 펫 던전 daily limits by the whole account (daily.json). 창고 and the raid lockout are the character's.
                var account = GameSession.Account;
                SaveState.Cosmetics = account.Cosmetics;
                SaveState.Missions = account.Missions ?? (account.Missions = new Core.Missions.MissionBoard());
                GameSession.Daily = GameSession.Service.LoadDaily();
                SaveState.Bag.ScrollDailyKey = GameSession.Daily.ScrollDayKey ?? "";
                SaveState.Bag.ScrollDailyCrafted = GameSession.Daily.ScrollCrafted;
                SaveState.PetDungeonDayKey = GameSession.Daily.PetDungeonDayKey ?? "";
                SaveState.PetDungeonClears = GameSession.Daily.PetDungeonClears;
                SaveState.PetSaleDayKey = GameSession.Daily.PetSaleDayKey ?? "";
                SaveState.PetSaleCount = GameSession.Daily.PetSaleCount;
                SaveState.LastClass = GameSession.Entry.ClassId;
                SaveState.LastItemUid = Math.Max(SaveState.LastItemUid, account.LastItemUid);
                SaveState.Classes.RemoveAll(c => c.ClassId != GameSession.Entry.ClassId);
                SaveState.GetOrAddClass(GameSession.Entry.ClassId);
            }
            ApplySave(SaveState);
            if (status == SaveLoadStatus.New) ImportLegacyLockout(SaveState);
            GrandfatherSkills();
            KeepSkillsAcrossUnlockMove(); // after GrandfatherSkills: it needs the learned list
            RefreshItemsFromTemplates();
        }

        /// <summary>
        /// Re-derives template-owned values (name, both main stats, class restriction) for every stored item so
        /// retuned or newly split item data applies to old saves, then returns exclusive gear worn by the wrong
        /// class to the bag. Random options, grade, level and enhancement are untouched.
        /// </summary>
        private void RefreshItemsFromTemplates()
        {
            void Refresh(ItemInstance item)
            {
                var t = item != null ? ItemCatalog.FindTemplate(item.TemplateId) : null;
                if (t != null) ItemGenerator.ApplyTemplate(item, t);
            }
            foreach (var item in Bag.Items) Refresh(item);
            if (SaveState?.Storage != null) foreach (var item in SaveState.Storage.Items) Refresh(item);
            foreach (var pair in _equipment)
            {
                foreach (var item in pair.Value.Slots) Refresh(item);
                pair.Value.ReturnForeignItems(Bag, (int)pair.Key);
            }
            MarkDirty();
        }

        /// <summary>
        /// Save v2 introduced skill books: characters that had already reached a skill's level keep it.
        /// Runs once per save (flag stored), so new characters must buy their books.
        /// </summary>
        private void GrandfatherSkills()
        {
            if (SaveState.SkillsGrandfathered) return;
            SaveState.SkillsGrandfathered = true;
            foreach (var pair in _progress)
            {
                var cls = FindClass(pair.Key);
                if (cls == null || cls.Skills == null) continue;
                foreach (var skill in cls.Skills)
                {
                    // Pre-v2 saves unlocked by the levels of that time; skills added since are not granted.
                    int old = skill != null ? SkillUnlockMigration.OldUnlockLevel(skill.Id) : 0;
                    if (old > 0 && pair.Value.Level >= old) pair.Value.Learn(skill.Id);
                }
            }
            MarkDirty();
        }

        /// <summary>One-time: skills usable before the unlock levels moved stay usable (flag stored).</summary>
        private void KeepSkillsAcrossUnlockMove()
        {
            if (SaveState.SkillUnlocksMoved) return;
            SaveState.SkillUnlocksMoved = true;
            foreach (var pair in _progress)
                SkillUnlockMigration.KeepUsableSkills(pair.Value, FindClass(pair.Key)?.Skills);
            MarkDirty();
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
            Cosmetics.Sanitize();
            Cosmetics.Changed += MarkDirty;
            Missions.Roll(MissionClock());
            Missions.Changed += MarkDirty;
            Core.Missions.MissionEvents.Reported += OnMissionEvent;
            Combatant.AnyDied += OnAnyDiedForMissions;
            Combatant.AnyDied += OnAnyDiedForPvp;
            Quests.Sanitize(QuestBook);
            Quests.Changed += MarkDirty;
            Tutorial.Changed += MarkDirty;
            Core.Quests.QuestEvents.Reported += OnQuestEvent;
            Loot = gameObject.AddComponent<LootDropper>();
            Loot.Bag = Bag;

            Raid = gameObject.AddComponent<RaidController>();
            Raid.BossData = RaidBossData != null ? RaidBossData : DefaultContent.CreateMorgen();
            Raid.AddData = RaidAddData != null ? RaidAddData : DefaultContent.CreateRiftling();
            Raid.SetItems = RaidSetItems;
            Raid.ArenaMaterial = RaidArenaMaterial;
            Raid.Setup(this, new SaveLockoutStore(SaveState, MarkDirty));
            PetDungeon = gameObject.AddComponent<PetDungeonController>();
            PetDungeon.GroundMaterial = RaidArenaMaterial;
            PetDungeon.Setup(this, new SavePetDungeonStore(SaveState, MarkDirty));
            PetSale = new DailyLockout(new SavePetSaleStore(SaveState, MarkDirty), () => DateTime.Now, PetExpSaleRules.DailyLimit);
            AwakeningTrial = gameObject.AddComponent<AwakeningTrialController>();
            AwakeningTrial.GroundMaterial = RaidArenaMaterial;
            AwakeningTrial.Setup(this);

            if (UseWorldTowns)
                foreach (var site in HuntingGrounds.Towns) AddTown(site.Name, site.Position, HuntingGrounds.TownRadius);
            else if (TownRadius > 0f) AddTown(TownName, TownCenter, TownRadius);

            if (HitFeedbackEnabled && FindAnyObjectByType<HitFeedback>() == null)
                new GameObject("HitFeedback").AddComponent<HitFeedback>();

            if (FindAnyObjectByType<DamageNumberSpawner>() == null)
                new GameObject("DamageNumbers").AddComponent<DamageNumberSpawner>();

            var startId = StartingClass;
            if (GameSession.Active && Enum.IsDefined(typeof(ClassId), GameSession.Entry.ClassId)) startId = (ClassId)GameSession.Entry.ClassId;
            else if (UseSaveFile && Enum.IsDefined(typeof(ClassId), SaveState.LastClass)) startId = (ClassId)SaveState.LastClass;
            else if (RememberLastClass) startId = GameSettings.LastClass(StartingClass);
            SpawnPlayer(FindClass(startId) ?? Classes[0], RespawnPoint);

            Spawner = CreateSpawner("Monsters", MonsterData, MonsterCount, 6f, 14f, seed: 7, center: FieldCenter);
            if (OuterMonsterData != null && OuterMonsterCount > 0)
                OuterSpawner = CreateSpawner("Monsters (Outer)", OuterMonsterData, OuterMonsterCount, 18f, 30f, seed: 11,
                    center: FieldCenter, gapWidth: TownRoadWidthDeg);
            if (FarMonsterData != null && FarMonsterCount > 0)
                FarSpawner = CreateSpawner("Monsters (Far)", FarMonsterData, FarMonsterCount, 3f, 11f, seed: 13, center: FarZoneCenter);
            CreateHuntingGrounds();
        }

        /// <summary>One spawner per level spot, each with its region species scaled to the spot level.</summary>
        private void CreateHuntingGrounds()
        {
            if (FieldSpecies == null || FieldSpecies.Length < HuntingGrounds.SpeciesCount || MonstersPerSpot <= 0) return;
            foreach (var spot in HuntingGrounds.Spots)
            {
                var species = FieldSpecies[HuntingGrounds.SpeciesIndex(spot.Level)];
                if (species == null) continue;
                var data = HuntingGrounds.AtLevel(species, spot.Level);
                var packs = HuntingGrounds.PackOffsets(spot.Level);
                var spawner = new GameObject($"Spot Lv.{spot.Level} {species.DisplayName}").AddComponent<MonsterSpawner>();
                spawner.transform.position = spot.Position;
                spawner.Monster = data;
                spawner.Packs = packs;
                spawner.Shape = HuntingGrounds.ShapeOf(spot.Level);
                spawner.Count = MonstersPerSpot * packs.Length;
                spawner.MinRadius = 1.5f;
                spawner.MaxRadius = HuntingGrounds.PackRadius; // per pack, the same size in every spot
                spawner.Seed = 100 + spot.Level;
                // A wider spot wakes from farther, so the same stretch in front of its edge is alive.
                spawner.ActiveRange = SpotActiveRange > 0f
                    ? SpotActiveRange + HuntingGrounds.RadiusOf(spot.Level) - HuntingGrounds.SpotRadius
                    : 0f;
                if (spawner.ActiveRange > 0f) spawner.SpawnWhenAwake();
                else spawner.SpawnAll();
                SpotSpawners.Add(spawner);
            }
            if (SpawnFieldPlayers && SpotSpawners.Count > 0) FieldPlayers = gameObject.AddComponent<FieldPlayerSpawner>();
        }

        /// <summary>A town: safe zone plus (optionally) its four NPCs.</summary>
        private SafeZone AddTown(string name, Vector3 center, float radius)
        {
            var zone = SafeZone.Create(name, center, radius);
            _towns.Add(zone);
            if (SpawnTownNpcs) CreateTownNpcs(zone);
            return zone;
        }

        /// <summary>Gate side of a town: towards its zone lane in the world layout, south with the single test town.</summary>
        public Vector3 TownGateDirection(SafeZone town) =>
            UseWorldTowns && town != null ? HuntingGrounds.GateDirection(town.Center) : Vector3.back;

        /// <summary>
        /// Four NPCs around the well, in front of the houses (the half away from the gate). Laid out as if the gate were
        /// south, then turned to face the town's real gate.
        /// </summary>
        private void CreateTownNpcs(SafeZone town)
        {
            var root = town.transform;
            Vector3 c = town.Center;
            float r = Mathf.Min(5.2f, town.Radius * 0.45f);
            Vector3 gate = TownGateDirection(town);
            var turn = Quaternion.LookRotation(-gate); // local south (−z) → gate
            void Npc(NpcRole role, string npcName, string title, Vector3 offset, Color color) =>
                TownNpc.Spawn(role, npcName, title, c + turn * offset, color, root).FrontDirection = gate;
            Npc(NpcRole.Shop, NpcNameOf(town, NpcRole.Shop), "잡화상", new Vector3(-r, 0f, 0.5f), new Color(0.95f, 0.7f, 0.3f));
            Npc(NpcRole.SkillBooks, NpcNameOf(town, NpcRole.SkillBooks), "스킬서 상인", new Vector3(r, 0f, 0.5f), new Color(0.55f, 0.45f, 0.95f));
            Npc(NpcRole.Storage, NpcNameOf(town, NpcRole.Storage), "창고지기", new Vector3(-r * 0.6f, 0f, r * 0.85f), new Color(0.55f, 0.4f, 0.3f));
            Npc(NpcRole.Teleporter, NpcNameOf(town, NpcRole.Teleporter), "텔레포터", new Vector3(r * 0.6f, 0f, r * 0.85f), new Color(0.35f, 0.8f, 0.85f));
        }

        /// <summary>Each town's own NPCs (town order of <see cref="HuntingGrounds.Towns"/>): 잡화상, 스킬서 상인, 창고지기, 텔레포터.</summary>
        private static readonly string[][] TownNpcNames =
        {
            new[] { "모라", "에델", "구스타", "세린" },     // 해오름 마을
            new[] { "토비", "리안", "보름", "하늘" },       // 이끼골 마을
            new[] { "가람", "솔비", "덕배", "미르" },       // 가시울 마을
            new[] { "나래", "온유", "바우", "여울" },       // 물안개 나루
            new[] { "다솜", "청명", "무쇠", "이슬" },       // 늪지기 마을
            new[] { "잿빛", "한결", "돌쇠", "바람" },       // 잿바람 마을
            new[] { "서리", "윤슬", "곰돌", "새벽" },       // 서리꽃 마을
            new[] { "얼음", "도담", "산들", "별하" },       // 얼음샘 마을
            new[] { "불꽃", "아라", "철수", "노을" },       // 불씨 마을
            new[] { "옛솔", "누리", "단단", "가온" },       // 옛돌 마을
            new[] { "기록", "슬기", "든든", "한울" },       // 유적지기 마을
            new[] { "파수", "그림", "묵묵", "심연" },       // 심연 감시탑
        };

        /// <summary>The name of <paramref name="town"/>'s NPC in <paramref name="role"/> (the first town's set when unknown).</summary>
        public string NpcNameOf(SafeZone town, NpcRole role)
        {
            int i = town != null ? _towns.IndexOf(town) : 0;
            var names = TownNpcNames[i >= 0 && i < TownNpcNames.Length ? i : 0];
            return names[Mathf.Clamp((int)role, 0, names.Length - 1)];
        }

        /// <summary>The town containing <paramref name="p"/>, or null.</summary>
        public SafeZone TownAt(Vector3 p)
        {
            foreach (var t in _towns)
                if (t != null && t.Contains(p)) return t;
            return null;
        }

        public SafeZone NearestTown(Vector3 p)
        {
            SafeZone best = null;
            float bestSq = float.MaxValue;
            foreach (var t in _towns)
            {
                if (t == null) continue;
                float sq = CombatantRegistry.FlatSqrDistance(p, t.Center);
                if (sq >= bestSq) continue;
                bestSq = sq;
                best = t;
            }
            return best;
        }

        /// <summary>Where you appear in a town (recall, respawn, map travel): a third of the way from the well to the gate.</summary>
        public Vector3 TownArrivalPoint(SafeZone town)
        {
            if (town == null) return PlayerSpawn;
            if (!UseWorldTowns) return PlayerSpawn;
            return new Vector3(town.Center.x, PlayerSpawn.y, town.Center.z) + TownGateDirection(town) * (town.Radius * 0.33f);
        }

        /// <summary>Start / respawn point: the last town entered (world layout), else <see cref="PlayerSpawn"/>.</summary>
        public Vector3 RespawnPoint =>
            UseWorldTowns && SaveState.LastTown >= 0 && SaveState.LastTown < _towns.Count ? TownArrivalPoint(_towns[SaveState.LastTown]) : PlayerSpawn;

        /// <summary>즉시 이동 price from where the player stands to <paramref name="destination"/> (distance × gold).</summary>
        public int InstantTravelCost(Vector3 destination) =>
            TownServices.InstantTravelCost(Player != null ? CombatantRegistry.FlatDistance(Player.transform.position, destination) : 0f);

        /// <summary>
        /// 즉시 이동: pay <see cref="InstantTravelCost"/> gold and appear at <paramref name="destination"/> at once
        /// (cancels walking and 귀환). Not while dead or in a raid.
        /// </summary>
        public bool InstantTravel(Vector3 destination, string label, out string message)
        {
            message = null;
            if (Player == null || Player.Self.IsDead) message = "지금은 이동할 수 없습니다";
            else if (InInstance) message = "레이드 · 던전 중에는 이동할 수 없습니다";
            if (message != null) return false;
            int cost = InstantTravelCost(destination);
            if (!Bag.TrySpendGold(cost))
            {
                message = $"골드가 부족합니다 ({cost:N0} 필요)";
                return false;
            }
            Player.CancelTravel();
            Player.CancelRecall();
            Player.Teleport(new Vector3(destination.x, Player.transform.position.y, destination.z));
            var cam = Camera.main != null ? Camera.main.GetComponent<QuarterViewCamera>() : null;
            if (cam != null) cam.SnapToTarget();
            MarkDirty();
            message = $"{label}(으)로 즉시 이동했습니다 (−{cost:N0} 골드)";
            return true;
        }

        /// <summary>Where map travel / 즉시 이동 lands for a hunting spot: inside it, half-way from the centre to its north edge.</summary>
        public static Vector3 SpotArrivalPoint(int level) => HuntingGrounds.ArrivalOf(level);

        /// <summary>
        /// Teleporter targets: every other town and the entrance (lane beside the first spot) of each hunting region —
        /// priced like 즉시 이동 (distance × <see cref="TownServices.GoldPerMeter"/>).
        /// </summary>
        public List<TeleportDestination> TeleportDestinations()
        {
            var list = new List<TeleportDestination>();
            Vector3 here = Player != null ? Player.transform.position : PlayerSpawn;
            var current = TownAt(here);
            if (UseWorldTowns)
                for (int i = 0; i < _towns.Count && i < HuntingGrounds.Towns.Count; i++)
                {
                    var t = _towns[i];
                    if (t == current) continue;
                    int zone = HuntingGrounds.Towns[i].Zone;
                    Vector3 to = TownArrivalPoint(t);
                    list.Add(new TeleportDestination($"{t.DisplayName} <size=18><color=#AAAAAA>{zone + 1}구역</color></size>", to,
                        InstantTravelCost(to), HuntingGrounds.Zones[zone].MinLevel));
                }
            if (HasHuntingGrounds)
            {
                for (int r = 0; r < HuntingGrounds.Regions.Length; r++)
                {
                    var region = HuntingGrounds.Regions[r];
                    var to = HuntingGrounds.EntranceOf(region.MinLevel);
                    list.Add(new TeleportDestination(HuntingGrounds.RegionLabel(r), to, InstantTravelCost(to), region.MinLevel));
                }
            }
            if (Spawner != null && MonsterCount > 0)
                list.Add(new TeleportDestination(AreaName(MonsterData, "이끼 들판"), FieldCenter + new Vector3(0f, 0f, 2f), 20, MonsterData != null ? MonsterData.Level : 1));
            if (OuterSpawner != null)
                list.Add(new TeleportDestination(AreaName(OuterMonsterData, "가시 덤불"), FieldCenter + new Vector3(0f, 0f, 24f), 60, OuterMonsterData.Level));
            if (FarSpawner != null)
                list.Add(new TeleportDestination(AreaName(FarMonsterData, "수정 협곡"), FarZoneCenter + new Vector3(0f, 0f, 19f), 150, FarMonsterData.Level));
            return list;
        }

        /// <summary>
        /// Map travel: the player walks to <paramref name="destination"/> along the lanes between spots
        /// (<see cref="HuntingGrounds.Route"/>), leaving / entering towns by their gate.
        /// </summary>
        public bool BeginTravel(Vector3 destination, string label, out string message)
        {
            message = null;
            if (Player == null || Player.Self.IsDead) message = "지금은 이동할 수 없습니다";
            else if (InInstance) message = "레이드 · 던전 중에는 이동할 수 없습니다";
            if (message != null) return false;

            Vector3 from = Player.transform.position;
            var towns = new List<HuntingGrounds.RouteTown>(_towns.Count);
            foreach (var t in _towns) towns.Add(new HuntingGrounds.RouteTown(t.Center, t.Radius));
            var route = HuntingGrounds.Route(from, destination, towns);
            for (int i = 0; i < route.Count; i++) route[i] = new Vector3(route[i].x, from.y, route[i].z);
            if (!Player.BeginTravel(route, label))
            {
                message = "지금은 이동할 수 없습니다";
                return false;
            }
            message = $"{label}(으)로 이동합니다";
            return true;
        }

        /// <summary>
        /// Starts the channelled return to town. False if there is no town, in a raid, or already there.
        /// <paramref name="breaksOnDamage"/> false = 자동 귀환 (only moving cancels it).
        /// </summary>
        public bool BeginRecall(bool breaksOnDamage = true)
        {
            if (Player == null || !HasTown || InInstance) return false;
            if (TownAt(Player.transform.position) != null) return false;
            return Player.BeginRecall(TownArrivalPoint(Town), RecallTime, breaksOnDamage); // the nearest town
        }

        /// <summary>
        /// Where the map writes a zone's name: along its top edge, slid sideways to the first spot clear of every town name
        /// (a town name outranks it and would hide it, as the 2구역 name was hidden by its town).
        /// </summary>
        private Vector3 ZoneNamePoint(int zone)
        {
            float z = HuntingGrounds.ZoneBounds(zone).yMax - 30f, x0 = HuntingGrounds.Zones[zone].X;
            foreach (float dx in new[] { 0f, -300f, 300f, -550f, 550f, -700f, 700f })
            {
                bool clear = true;
                foreach (var t in _towns)
                    if (Mathf.Abs(t.Center.x - (x0 + dx)) < ZoneNameClearX && Mathf.Abs(t.Center.z - z) < 80f) { clear = false; break; }
                if (clear) return new Vector3(x0 + dx, 0f, z);
            }
            Debug.LogWarning($"[Map] zone {zone} name label has no town-free position; falling back to the zone centre");
            return new Vector3(x0, 0f, z);
        }

        // Zone-name half width (~250 m) + town-name half width (~155 m) at the minimum map zoom, plus margin.
        public const float ZoneNameClearX = 450f;

        /// <summary>Named circles for the map: the town plus each active hunting ground (ring = inner radius > 0).</summary>
        public List<MapArea> MapAreas()
        {
            var list = new List<MapArea>();
            foreach (var t in _towns)
                list.Add(new MapArea(t.DisplayName, t.Center, t.Radius, 0f, new Color(1f, 0.82f, 0.4f), true,
                    $"{t.DisplayName} — 안전 지대"));
            if (HasHuntingGrounds)
            {
                foreach (var spot in HuntingGrounds.Spots)
                    list.Add(new MapArea($"Lv.{spot.Level}", spot.Position, HuntingGrounds.RadiusOf(spot.Level), 0f,
                        HuntingGrounds.Regions[spot.Region].Color, false, SpotDetail(spot.Level), false, HuntingGrounds.OutlineOf(spot.Level)));
                // Region names (label only): zone 1 above the region's first spot, the others above their first row.
                for (int r = 0; r < HuntingGrounds.Regions.Length; r++)
                {
                    var region = HuntingGrounds.Regions[r];
                    list.Add(new MapArea(HuntingGrounds.RegionLabel(r), HuntingGrounds.RegionLabelPoint(r), 0f, 0f, region.Color, false));
                }
                if (UseWorldTowns)
                    for (int z = 0; z < HuntingGrounds.Zones.Length; z++)
                        list.Add(new MapArea($"{z + 1}구역 {HuntingGrounds.Zones[z].Name}",
                            ZoneNamePoint(z), 0f, 0f, new Color(1f, 0.95f, 0.8f), false, null, true));
            }
            if (Spawner != null && MonsterCount > 0)
                list.Add(new MapArea(AreaName(MonsterData, "이끼 들판"), FieldCenter, 15f, 0f, new Color(0.45f, 0.85f, 0.4f), false));
            if (OuterSpawner != null)
                list.Add(new MapArea(AreaName(OuterMonsterData, "가시 덤불"), FieldCenter, 32f, 17f, new Color(0.95f, 0.6f, 0.3f), false));
            if (FarSpawner != null)
                list.Add(new MapArea(AreaName(FarMonsterData, "수정 협곡"), FarZoneCenter, 17f, 0f, new Color(0.6f, 0.55f, 1f), false));
            return list;
        }

        /// <summary>"가시 덤불 Lv.14 — 덤불 늑대 Lv.14 ×4" for the map.</summary>
        public string SpotDetail(int level)
        {
            int index = HuntingGrounds.SpeciesIndex(level);
            var species = FieldSpecies != null && index < FieldSpecies.Length ? FieldSpecies[index] : null;
            int count = MonstersPerSpot * HuntingGrounds.PackOffsets(level).Length;
            string monster = species != null ? $"{species.DisplayName} Lv.{level} ×{count}" : $"몬스터 Lv.{level}";
            return $"{HuntingGrounds.SpotName(level)} — {monster}";
        }

        /// <summary>HUD 구역 등급 out in the hunting grounds (true = PvP 가능, false = PvP 불가); null in towns and instances.</summary>
        public bool? PvpStateAt(Vector3 p)
        {
            if (!HasHuntingGrounds || InInstance || SafeZone.At(p) != null) return null;
            return HuntingGrounds.InPvpArea(p);
        }

        /// <summary>Region label for the HUD: town name, or the hunting ground the position is in.</summary>
        public string DescribeLocation(Vector3 p, out bool safe)
        {
            var zone = SafeZone.At(p);
            safe = zone != null;
            if (safe) return zone.DisplayName;
            if (Raid != null && Raid.IsActive) return "균열의 제단";
            if (PetDungeon != null && PetDungeon.IsActive) return $"펫 경험치 던전 {PetDungeon.Selected + 1}단계";
            if (AwakeningTrial != null && AwakeningTrial.IsActive) return "각성의 시험";
            if (HasHuntingGrounds)
            {
                if (HuntingGrounds.TryFindSpot(p, out var spot)) return HuntingGrounds.SpotName(spot.Level);
                int region = HuntingGrounds.RegionAt(p);
                if (region >= 0) return HuntingGrounds.RegionLabel(region);
                return UseWorldTowns ? $"{HuntingGrounds.Zones[HuntingGrounds.ZoneAt(p)].Name} 들길" : "거친 들판";
            }
            if (FarSpawner != null && CombatantRegistry.FlatDistance(p, FarZoneCenter) <= 20f) return AreaName(FarMonsterData, "수정 협곡");
            float d = CombatantRegistry.FlatDistance(p, FieldCenter);
            if (d <= 16f) return AreaName(MonsterData, "이끼 들판");
            if (OuterSpawner != null && d <= 33f) return AreaName(OuterMonsterData, "가시 덤불");
            return "거친 들판";
        }

        private static string AreaName(CharacterData monster, string area) =>
            monster != null ? $"{area} (Lv.{monster.Level})" : area;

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
            if (InInstance) return; // the party / dungeon run is built around the current class
            if (GameSession.Active && Player != null) return; // a character keeps the class it was created with
            Vector3 position = Player != null ? Player.transform.position : RespawnPoint;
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
            if (GameSession.Active) CharacterLook.Apply(player, GameSession.Entry.Appearance, data.Id, data.Color, body.Scale);
            var progression = player.gameObject.AddComponent<PlayerProgression>();
            progression.SetCosmetics(Cosmetics);
            progression.Setup(data, ProgressOf(data.Id), EquipmentOf(data.Id));
            progression.Changed += MarkDirty;
            progression.LevelUp += OnAwakeningLevelUp;
            var controller = player.gameObject.AddComponent<PlayerController>();
            player.gameObject.AddComponent<CosmeticPresenter>();
            controller.Configure(data);
            controller.SpawnPoint = RespawnPoint; // class switch in the field still respawns in town
            progression.RequireSkillBooks = RequireSkillBooks;
            var caster = player.gameObject.AddComponent<SkillCaster>();
            caster.Mechanic = data.Mechanic;
            caster.SetSkills(data.Skills);
            caster.UsesMana = UseMana;
            caster.GlobalCooldown = SkillGlobalCooldown;

            var cam = EnsureCamera();
            cam.Target = player.transform;
            cam.SnapToTarget();

            Player = controller;
            controller.RecallEnded += OnPlayerRecallEnded;
            controller.TravelEnded += OnPlayerTravelEnded;
            bool firstQuests = Quests.Begin(QuestBook, progression.Level);
            if (firstQuests) MarkDirty();
            Tutorial.Begin(firstQuests && progression.Level <= 1);
            PlayerSpawned?.Invoke(controller);
            AnnounceAwakeningQuest(); // already high enough (e.g. a character from before this update)
        }

        private MonsterSpawner CreateSpawner(string label, CharacterData data, int count, float minRadius, float maxRadius, int seed,
            Vector3? center = null, float gapWidth = 0f)
        {
            var spawner = new GameObject(label).AddComponent<MonsterSpawner>();
            spawner.transform.position = center ?? PlayerSpawn;
            if (gapWidth > 0f)
            {
                Vector3 toTown = TownCenter - spawner.transform.position;
                spawner.GapDirectionDeg = Mathf.Atan2(toTown.z, toTown.x) * Mathf.Rad2Deg;
                spawner.GapWidthDeg = gapWidth;
            }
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
