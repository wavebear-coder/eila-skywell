using System.Collections.Generic;
using System.Text;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using static ProjectJ.UI.HudKit;

namespace ProjectJ.UI
{
    /// <summary>
    /// Prototype mobile HUD built from code: virtual joystick (left), basic-attack button + 3 skill buttons with
    /// cooldown sweep and level locks (right), auto-combat toggle, class mechanic readout, HP/shield/EXP bars,
    /// stat and class panels. Rebinds when the player changes class. Placeholder visuals.
    /// </summary>
    public sealed class PrototypeHud : MonoBehaviour
    {
        private static readonly Vector2 ReferenceResolution = new Vector2(1920f, 1080f);

        // Right-bottom cluster layout (anchor = bottom-right corner, reference 1920x1080):
        // basic attack in the corner, skills arced around it, toggle + mechanic label above.
        private static readonly Vector2 AttackPos = new Vector2(-170f, 170f);
        private const float AttackSize = 220f;
        private static readonly Vector2[] SkillPositions =
        {
            new Vector2(-430f, 130f), new Vector2(-400f, 330f), new Vector2(-200f, 400f), new Vector2(-610f, 150f), new Vector2(-600f, 330f),
        };
        private static readonly float[] SkillSizes = { 160f, 160f, 180f, 145f, 145f };

        /// <summary>Bottom-left shortcut column (절전 · 귀환 · 사냥터 복귀), left of the joystick.</summary>
        private static readonly Vector2 LeftSize = new Vector2(104f, 100f);
        private static Vector2 LeftPos(int index) => new Vector2(80f, 200f + 112f * index);
        private static readonly Vector2 AutoTogglePos = new Vector2(-200f, 530f);
        private static readonly Vector2 MechanicPos = new Vector2(-440f, 450f);
        private static readonly Color AttackIdleColor = new Color(0.55f, 0.45f, 0.38f, 0.85f);
        private static readonly Color AttackPressedColor = new Color(0.95f, 0.75f, 0.45f, 0.95f);

        private sealed class SkillButtonView
        {
            public Image Cooldown;
            public Text Timer;
            public Image Flash;
            public Image Lock;
            public Text LockText;
            public Text Label;
            public float FlashUntil;
            /// <summary>Class skill index shown on this HUD slot (−1 = empty slot).</summary>
            public int SkillIndex = -1;
            public int TimerKey = int.MinValue, LockState = -1;
        }

        private RectTransform _canvas, _skillRoot;
        private SkillButtonView[] _buttons = new SkillButtonView[0];
        private Image _hpFill, _shieldFill, _expFill, _autoBg, _attackBg;
        private Text _nameText, _hpText, _expText, _mechanicText, _autoText;
        private Text _locationText, _bannerText, _recallText, _unsavedText;
        private HonorPanel _honorPanel;
        private bool? _wasInPvp;
        private const float PvpToastCooldown = 15f;
        private float _nextPvpToast;
        /// <summary>Opponent name of a protection that just started (null = nothing to announce).</summary>
        private string _protectionToast;
        private PrototypeBootstrap _protectionSource;
        private Image _hurtVignette, _recallFill, _recallBg;
        private float _hurtAt = -10f, _bannerAt = -10f;
        private GameObject _recallBar;
        private CanvasGroup _bannerGroup;
        private MiniMap _miniMap;
        private DetectionPanel _detection;
        private MissionTracker _missionTracker;
        private readonly Image[] _sideTabBgs = new Image[2];
        private ShopPanel _shopPanel;
        private SkillBookPanel _bookPanel;
        private StoragePanel _storagePanel;
        private TeleportPanel _teleportPanel;
        private PotionPanel _potionPanel;
        private UpgradePrompt _upgradePrompt;
        private LevelUpPrompt _levelUpPrompt;
        private DeathScreen _deathScreen;
        private PowerSaveOverlay _powerSave;
        private GachaShopPanel _gachaPanel;
        private CollectionPanel _collectionPanel;
        private CostumePreviewPanel _previewPanel;
        private GameObject _mountButton;
        private Image _mountBg;
        private Text _mountText;
        private int _shownMount = -1;
        private GameObject _returnButton;
        private Image _bagDot, _menuDot;
        private MainMenuOverlay _mainMenu;
        private Image _menuBagDot, _menuMissionDot;
        private Text _levelText, _gemText, _goldText, _powerText;
        private int _shownPower = -1;
        private CanvasScaler _scaler;
        private Text _travelText;
        private bool _bagDirty = true;
        private string _shownTravel;
        private Image _mpFill;
        private Text _mpText, _buffText, _hpPotionText, _talkText;
        private GameObject _talkButton;
        private TownNpc _talkNpc;
        private float _nextSlowTick, _nextLocationTick, _lastWarnAt = -10f;
        // Last values written to texts: strings are only rebuilt when these change (GC + canvas rebuild cost).
        private int _shownHp = int.MinValue, _shownMax, _shownShield, _shownMp = int.MinValue, _shownMaxMp, _shownMpRegen = int.MinValue;
        private int _shownLevel = -1, _shownMechanic = int.MinValue;
        private long _shownExp = -1;
        private string _shownClass;
        private bool? _wasSafe;
        private StatPanel _statPanel;
        private SkillPanel _skillPanel;
        private ClassPanel _classPanel;
        private InventoryPanel _inventoryPanel;
        private EnhancePanel _enhancePanel;
        private PetDungeonPanel _petDungeonPanel;
        private AwakeningPanel _awakeningPanel;
        private MissionPanel _missionPanel;
        private QuestPanel _questPanel;
        private InvasionAlert _invasion;
        private TutorialGuide _tutorial;
        private Image _missionDot;
        private RaidEntryPanel _raidPanel;
        private SettingsPanel _settingsPanel;
        private RaidOverlay _raidOverlay;
        private RaidController _raid;

        private const int ToastLines = 5;
        private const float ToastLife = 3.5f;
        private readonly List<(string text, Color color, float born)> _toasts = new List<(string, Color, float)>();
        private Text[] _toastTexts;

        private PlayerController _controller;
        private SkillCaster _caster;
        private Combatant _player;
        private PlayerProgression _progression;

        private void Awake()
        {
            EnsureEventSystem();
            BuildCanvas();
            BuildJoystick();
            BuildPlayerFrame();
            BuildMenuButtons();
            _skillRoot = NewRect("Skills", _canvas);
            Stretch(_skillRoot);
            Isolate(_skillRoot.gameObject, true); // cooldown sweeps redraw every frame
            BuildAutoCombatToggle();
            // Same row as the 자동 전투 switch: [장착 제안] [탑승] [자동] — 탑승 stays clear of the minimap at any UI 크기.
            _upgradePrompt = new UpgradePrompt(_canvas, AutoTogglePos + new Vector2(-85f - 10f - 120f - 12f - 215f, 0f)); // left of 탑승
            _upgradePrompt.Message += Toast;
            _levelUpPrompt = new LevelUpPrompt(_canvas);
            _levelUpPrompt.Message += Toast;
            BuildAttackButton();
            _mechanicText = NewText("Mechanic", _canvas, 36, TextAnchor.MiddleCenter);
            Anchor(_mechanicText.rectTransform, new Vector2(1f, 0f), MechanicPos, new Vector2(320f, 60f));
            AddOutline(_mechanicText);
            _mechanicText.supportRichText = true;
            BuildToasts();
            BuildLocation();
            BuildRecall();
            _miniMap = new MiniMap(_canvas, Toast);
            _detection = new DetectionPanel(_canvas, Toast);
            _missionTracker = new MissionTracker(_canvas, () => _missionPanel.SetOpen(true), OnQuestTrackerPressed);
            BuildSideTabs();
            _invasion = new InvasionAlert(_canvas, Toast, () =>
            {
                if (_controller == null) return false;
                if (!_controller.IsRecalling) OnRecallPressed(); // 침입 경고의 귀환
                return _controller.IsRecalling;
            });
            BuildPotionButtons();
            BuildTalkButton();
            _tutorial = new TutorialGuide(_canvas, () => _invasion.IsShowing); // below the modal panels
            _raidOverlay = new RaidOverlay(_canvas); // below the modal panels
            _statPanel = new StatPanel(_canvas);
            _skillPanel = new SkillPanel(_canvas);
            _classPanel = new ClassPanel(_canvas);
            _inventoryPanel = new InventoryPanel(_canvas);
            _inventoryPanel.Message += Toast;
            _raidPanel = new RaidEntryPanel(_canvas);
            _settingsPanel = new SettingsPanel(_canvas);
            _petDungeonPanel = new PetDungeonPanel(_canvas);
            _petDungeonPanel.Message += Toast;
            _awakeningPanel = new AwakeningPanel(_canvas);
            _awakeningPanel.Message += Toast;
            _missionPanel = new MissionPanel(_canvas);
            _missionPanel.Message += Toast;
            _questPanel = new QuestPanel(_canvas);
            _questPanel.Message += Toast;
            _honorPanel = new HonorPanel(_canvas);
            _honorPanel.Message += Toast;
            _enhancePanel = new EnhancePanel(_canvas);
            _enhancePanel.Message += Toast;
            _enhancePanel.Changed += () => _inventoryPanel.Refresh();
            _shopPanel = new ShopPanel(_canvas);
            _bookPanel = new SkillBookPanel(_canvas);
            _storagePanel = new StoragePanel(_canvas);
            _teleportPanel = new TeleportPanel(_canvas);
            _potionPanel = new PotionPanel(_canvas);
            foreach (var w in new TownWindow[] { _shopPanel, _bookPanel, _storagePanel, _teleportPanel, _potionPanel }) w.Message += Toast;
            // 물약 window opens from the bag (no separate top-left button).
            _inventoryPanel.PotionsRequested += () =>
            {
                _inventoryPanel.SetOpen(false);
                _potionPanel.SetOpen(true);
            };
            _inventoryPanel.EnhanceRequested += (item, wearer) =>
            {
                var boot = PrototypeBootstrap.Instance;
                if (boot != null) _enhancePanel.Open(item, boot.Bag, wearer);
            };
            _deathScreen = new DeathScreen(_canvas);
            _deathScreen.Message += Toast;
            _gachaPanel = new GachaShopPanel(_canvas);
            _gachaPanel.Message += Toast;
            _collectionPanel = new CollectionPanel(_canvas);
            _collectionPanel.Message += Toast;
            _previewPanel = new CostumePreviewPanel(_canvas);
            _gachaPanel.PreviewRequested += () => _previewPanel.SetOpen(true);
            _collectionPanel.PreviewRequested += () => _previewPanel.SetOpen(true);
            _powerSave = new PowerSaveOverlay(_canvas); // topmost
        }

        /// <summary>Short message in the left-side feed (loot, failed actions).</summary>
        public void Toast(string text, Color color)
        {
            _toasts.Add((text, color, Time.time));
            if (_toasts.Count > ToastLines) _toasts.RemoveAt(0);
        }

        private void BuildToasts()
        {
            _toastTexts = new Text[ToastLines];
            for (int i = 0; i < ToastLines; i++)
            {
                var t = NewText($"Toast{i}", _canvas, 26, TextAnchor.MiddleLeft);
                Anchor(t.rectTransform, new Vector2(0f, 1f), new Vector2(40f + 300f, -260f - i * 36f), new Vector2(600f, 34f));
                AddOutline(t);
                _toastTexts[i] = t;
            }
        }

        private void UpdateToasts()
        {
            _toasts.RemoveAll(t => Time.time - t.born > ToastLife);
            for (int i = 0; i < ToastLines; i++)
            {
                var label = _toastTexts[i];
                if (i >= _toasts.Count)
                {
                    label.text = "";
                    continue;
                }
                var (text, color, born) = _toasts[i];
                float age = Time.time - born;
                color.a = age < ToastLife - 0.8f ? 1f : Mathf.Clamp01((ToastLife - age) / 0.8f);
                label.text = text;
                label.color = color;
            }
        }

        /// <summary>A window that would cover the 첫 접속 안내.</summary>
        private bool AnyWindowOpen() =>
            _statPanel.IsOpen || _skillPanel.IsOpen || _classPanel.IsOpen || _inventoryPanel.IsOpen || _raidPanel.IsOpen ||
            _settingsPanel.IsOpen || _petDungeonPanel.IsOpen || _awakeningPanel.IsOpen || _missionPanel.IsOpen || _questPanel.IsOpen || _honorPanel.IsOpen ||
            _enhancePanel.IsOpen || _shopPanel.IsOpen || _bookPanel.IsOpen || _storagePanel.IsOpen || _teleportPanel.IsOpen ||
            _potionPanel.IsOpen || _gachaPanel.IsOpen || _collectionPanel.IsOpen || _previewPanel.IsOpen || _mainMenu.IsOpen ||
            _miniMap.IsWorldMapOpen || _characterConfirm.activeSelf || _powerSave.IsOn;

        private void OnEnable()
        {
            _tutorial?.Enable();
            PrototypeBootstrap.PlayerSpawned += Bind;
            LootPickup.Collected += Toast;
            LootPickup.ItemCollected += OnItemCollected;
            GameSettings.AutoCombatModeChanged += RefreshAutoCombatToggle;
            GameSettings.UiScaleChanged += ApplyUiScale;
            RefreshAutoCombatToggle(GameSettings.AutoCombatMode);
            Combatant.AnyDamaged += OnAnyDamaged;
        }

        /// <summary>Picked-up equipment that beats what the current class wears → 5-second 장착 prompt.</summary>
        private void OnItemCollected(Core.Items.ItemInstance item)
        {
            if (_upgradePrompt != null && _progression != null) _upgradePrompt.Offer(_progression, item);
        }

        private void OnAnyDamaged(Combatant target, Core.Combat.DamageResult result, Combatant source)
        {
            if (target != null && target == _player && result.Amount > 0) _hurtAt = Time.unscaledTime;
        }

        private void OnProtectionStarted(string opponentName) => _protectionToast = opponentName;

        private void OnHonorGained(int honor, string opponentName) =>
            Toast($"명예 +{honor}  ({opponentName} 처치)", new Color(1f, 0.85f, 0.4f));

        private void OnDisable()
        {
            _invasion?.Dispose();
            _tutorial?.Dispose();
            if (_protectionSource != null)
            {
                _protectionSource.PvpProtectionStarted -= OnProtectionStarted;
                _protectionSource.HonorGained -= OnHonorGained;
            }
            _protectionSource = null;
            PrototypeBootstrap.PlayerSpawned -= Bind;
            LootPickup.Collected -= Toast;
            LootPickup.ItemCollected -= OnItemCollected;
            GameSettings.AutoCombatModeChanged -= RefreshAutoCombatToggle;
            GameSettings.UiScaleChanged -= ApplyUiScale;
            Combatant.AnyDamaged -= OnAnyDamaged;
        }

        /// <summary>설정 ▸ UI 크기: a smaller reference resolution makes every HUD element bigger.</summary>
        private void ApplyUiScale()
        {
            if (_scaler != null) _scaler.referenceResolution = ReferenceResolution / GameSettings.UiScale;
        }

        private void Start()
        {
            if (PrototypeBootstrap.Player != null && _controller != PrototypeBootstrap.Player) Bind(PrototypeBootstrap.Player);
        }

        private void OnDestroy()
        {
            Unbind();
            var boot = PrototypeBootstrap.Instance;
            if (boot != null)
            {
                boot.Bag.Changed -= MarkBagDirty;
                boot.Notice -= Toast;
                if (boot.AwakeningTrial != null) boot.AwakeningTrial.Announce -= Toast;
            }
            if (_powerSave != null) _powerSave.SetOn(false);
            if (_raid != null) _raid.Announce -= Toast;
        }

        /// <summary>The raid controller is created by the bootstrap's Start; hook its announcements once it exists.</summary>
        private void BindRaid()
        {
            if (_raid != null) return;
            var boot = PrototypeBootstrap.Instance;
            if (boot == null || boot.Raid == null) return;
            _raid = boot.Raid;
            _raid.Announce += Toast;
            if (boot.AwakeningTrial != null) boot.AwakeningTrial.Announce += Toast;
        }

        private void Bind(PlayerController player)
        {
            Unbind();
            _controller = player;
            _player = player.Self;
            _caster = player.GetComponent<SkillCaster>();
            _progression = player.GetComponent<PlayerProgression>();
            _caster.CastAttempted += OnCastAttempted;
            _controller.RecallEnded += OnRecallEnded;
            _controller.TravelEnded += OnTravelEnded;
            if (_enhancePanel.IsOpen) _enhancePanel.SetOpen(false); // item belonged to the previous character
            _statPanel.Bind(_progression);
            _statPanel.Refresh();
            if (_classPanel.IsOpen) _classPanel.SetOpen(true); // rebuild cards for the new current class
            var boot = PrototypeBootstrap.Instance;
            _inventoryPanel.Bind(boot != null ? boot.Bag : null, _progression);
            if (_progression != null) _progression.Changed += _inventoryPanel.Refresh;
            if (_progression != null) _progression.Changed += _statPanel.Refresh;
            if (_progression != null) _progression.Changed += MarkBagDirty;
            if (_progression != null) _progression.LevelUp += OnLevelUp;
            if (_progression != null) _progression.SkillLayoutChanged += BuildSkillButtons;
            if (_progression != null) _progression.PetLevelUp += OnPetLevelUp;
            _skillPanel.Bind(_progression);
            if (boot != null)
            {
                boot.Bag.Changed -= MarkBagDirty;
                boot.Bag.Changed += MarkBagDirty;
                boot.Notice -= Toast;
                boot.Notice += Toast;
            }
            _bagDirty = true;
            BuildSkillButtons();
        }

        private void MarkBagDirty() => _bagDirty = true;

        private void OnLevelUp(int level)
        {
            if (_levelUpPrompt != null && _progression != null) _levelUpPrompt.Offer(_progression, level);
        }

        private void Unbind()
        {
            if (_caster != null) _caster.CastAttempted -= OnCastAttempted;
            if (_controller != null) _controller.RecallEnded -= OnRecallEnded;
            if (_controller != null) _controller.TravelEnded -= OnTravelEnded;
            if (_progression != null)
            {
                _progression.Changed -= _statPanel.Refresh;
                _progression.Changed -= _inventoryPanel.Refresh;
                _progression.Changed -= MarkBagDirty;
                _progression.LevelUp -= OnLevelUp;
                _progression.SkillLayoutChanged -= BuildSkillButtons;
                _progression.PetLevelUp -= OnPetLevelUp;
            }
            _caster = null;
            _progression = null;
            _player = null;
            _controller = null;
        }

        private void OnPetLevelUp(string pet, int level) =>
            Toast($"펫 {pet} Lv.{level}!", new Color(1f, 0.85f, 0.4f));

        /// <summary>탑승 / 하차 button: shown only while a mount is worn.</summary>
        private void UpdateMountButton()
        {
            if (_mountButton == null) return;
            int state = _controller == null || !_controller.CanMount && !_controller.IsMounted ? 0 : _controller.IsMounted ? 2 : 1;
            if (state == _shownMount) return;
            _shownMount = state;
            _mountButton.SetActive(state != 0);
            _mountText.text = state == 2 ? "하차" : "탑승";
            _mountBg.color = state == 2 ? new Color(0.85f, 0.6f, 0.2f, 0.9f) : new Color(0.15f, 0.17f, 0.22f, 0.85f);
        }

        private void OnMountPressed()
        {
            if (_controller == null) return;
            if (!_controller.IsMounted && !_controller.CanMount)
            {
                Toast("착용한 탈것이 없습니다 (외형 창)", new Color(1f, 0.6f, 0.5f));
                return;
            }
            _controller.ToggleMount();
        }

        private void OnTravelEnded(bool arrived)
        {
            if (arrived) Toast("도착했습니다", new Color(0.6f, 0.9f, 1f));
            else if (_player != null && !_player.IsDead) Toast("이동을 멈췄습니다", new Color(1f, 0.75f, 0.5f));
        }

        private void OnRecallEnded(bool completed)
        {
            if (!completed) Toast("귀환이 취소되었습니다", new Color(1f, 0.75f, 0.5f));
        }

        private void OnRecallPressed()
        {
            var boot = PrototypeBootstrap.Instance;
            if (boot == null || _controller == null) return;
            if (_controller.IsRecalling)
            {
                _controller.CancelRecall();
                return;
            }
            if (!boot.HasTown) return;
            if (boot.InInstance) Toast("레이드 · 던전 중에는 귀환할 수 없습니다", new Color(1f, 0.6f, 0.5f));
            else if (boot.TownAt(_controller.transform.position) != null) Toast("이미 마을 안입니다", new Color(0.8f, 0.9f, 1f));
            else if (!boot.BeginRecall()) Toast("지금은 귀환할 수 없습니다", new Color(1f, 0.6f, 0.5f));
        }

        private void UpdateLocation()
        {
            var boot = PrototypeBootstrap.Instance;
            if (boot == null || _controller == null) return;
            if (_protectionSource != boot)
            {
                _protectionSource = boot;
                boot.PvpProtectionStarted += OnProtectionStarted;
                boot.HonorGained += OnHonorGained;
            }
            UpdateBannerFade();
            UpdateRecall(boot);
            if (Time.unscaledTime < _nextLocationTick) return;
            _nextLocationTick = Time.unscaledTime + 0.2f;
            string area = boot.DescribeLocation(_controller.transform.position, out bool safe);

            bool changedSafety = _wasSafe.HasValue && _wasSafe.Value != safe;
            if (_wasSafe == null || changedSafety)
            {
                if (boot.HasTown)
                {
                    _bannerText.text = safe
                        ? $"{area}\n<size=27><color=#8CFFA0>안전 지대 — 전투가 불가능하고 체력이 빠르게 회복됩니다</color></size>"
                        : $"{area}\n<size=27><color=#FF7A68>위험 지대 — 몬스터가 공격해 옵니다</color></size>";
                    _bannerAt = Time.unscaledTime;
                }
                if (changedSafety) Toast(safe ? "안전 지대에 들어왔습니다" : "위험 지대에 들어섰습니다",
                    safe ? new Color(0.55f, 1f, 0.65f) : new Color(1f, 0.55f, 0.45f));
            }
            _wasSafe = safe;
            _unsavedText.enabled = boot.LoadStatus == SaveLoadStatus.NewerVersion;
            _invasion.LowerBy(_unsavedText.enabled ? _unsavedText.rectTransform.sizeDelta.y : 0f);
            string label = safe ? $"<color=#8CFFA0>안전 지대</color>  ·  {area}" : $"<color=#FF7A68>위험 지대</color>  ·  {area}";
            bool? pvp = boot.PvpStateAt(_controller.transform.position);
            if (pvp.HasValue) label += pvp.Value ? "  ·  <color=#FFB35A>PvP 가능</color>" : "  ·  <color=#8CD8FF>PvP 불가</color>";
            // 연속 사망 보호: time left against that opponent, wherever the player is.
            int guard = Mathf.CeilToInt(boot.PvpProtectionLeft(out string guardedFrom));
            if (guard > 0) label += $"  ·  <color=#8CFFA0>{guardedFrom} 보호 {guard / 60}:{guard % 60:00}</color>";
            if (_protectionToast != null)
            {
                Toast($"연속 처치 보호: {_protectionToast}와(과) {Mathf.RoundToInt(ProjectJ.Core.Combat.PvpRules.ProtectionSeconds / 60f)}분 동안 서로 공격할 수 없습니다",
                    new Color(0.55f, 1f, 0.65f));
                _protectionToast = null;
            }
            bool inPvp = pvp == true;
            // Walking along the border must not repeat the notice.
            if (_wasInPvp == false && inPvp && Time.time >= _nextPvpToast)
            {
                Toast("PvP 가능 지역에 들어섰습니다", new Color(1f, 0.7f, 0.35f));
                _nextPvpToast = Time.time + PvpToastCooldown;
            }
            _wasInPvp = inPvp;
            if (_locationText.text != label) _locationText.text = label;
        }

        private void UpdateBannerFade()
        {
            float age = Time.unscaledTime - _bannerAt;
            // CanvasGroup alpha also fades the <color> tagged second line (a tag overrides the Text colour).
            float a = age < 0.25f ? age / 0.25f : age < 2.2f ? 1f : Mathf.Clamp01(1f - (age - 2.2f) / 0.6f);
            if (!Mathf.Approximately(_bannerGroup.alpha, a)) _bannerGroup.alpha = a;
        }

        private void UpdateRecall(PrototypeBootstrap boot)
        {
            bool safe = _wasSafe ?? false;
            bool canRecall = boot.HasTown && !boot.InInstance;
            _recallBg.gameObject.SetActive(boot.HasTown);
            _recallBg.color = _controller.IsRecalling ? new Color(0.85f, 0.65f, 0.25f, 0.95f)
                : canRecall && !safe ? new Color(0.22f, 0.42f, 0.32f, 0.9f) : new Color(0.15f, 0.17f, 0.22f, 0.6f);

            bool recalling = _controller.IsRecalling;
            _recallBar.SetActive(recalling);
            if (recalling)
            {
                float remaining = (1f - _controller.RecallProgress) * boot.RecallTime;
                _recallText.text = $"마을로 귀환 중…  {remaining:0.0}초";
                _recallFill.fillAmount = _controller.RecallProgress;
            }
        }

        private void UpdateHurtVignette()
        {
            float t = (Time.unscaledTime - _hurtAt) / 0.35f;
            float flash = t < 1f ? 0.5f * (1f - t) : 0f;
            float low = 0f;
            if (_player != null && !_player.IsDead && _player.HealthFraction < 0.3f)
                low = (0.18f + 0.12f * Mathf.Sin(Time.unscaledTime * 5f)) * (1f - _player.HealthFraction / 0.3f);
            var c = _hurtVignette.color;
            c.a = Mathf.Max(flash, low);
            _hurtVignette.color = c;
            _hurtVignette.enabled = c.a > 0.01f;
        }

        private void OnCastAttempted(int slot, CastResult result)
        {
            if (slot < 0 || slot >= _caster.Skills.Count) return;
            bool failed = result == CastResult.NoTarget || result == CastResult.OnCooldown || result == CastResult.Locked || result == CastResult.NoMana;
            if (failed)
                foreach (var b in _buttons)
                    if (b.SkillIndex == slot) b.FlashUntil = Time.time + 0.2f;
            if (Time.unscaledTime - _lastWarnAt < 1f) return;
            if (result == CastResult.NoMana)
            {
                _lastWarnAt = Time.unscaledTime;
                Toast("MP가 부족합니다", new Color(0.5f, 0.7f, 1f));
            }
            else if (result == CastResult.Locked && _progression != null && slot < _caster.Skills.Count &&
                     _progression.Level >= _caster.Skills[slot].UnlockLevel)
            {
                _lastWarnAt = Time.unscaledTime;
                if (_caster.Skills[slot].IsAwakening) Toast($"{_caster.Skills[slot].AwakeningStage}차 각성이 필요합니다", new Color(1f, 0.8f, 0.5f));
                else Toast("스킬서가 필요합니다 — 마을의 스킬서 상인 에델", new Color(1f, 0.8f, 0.5f));
            }
        }

        /// <summary>자동 AUTO (blue, skills too) · 자동 평타 (green, basic attacks only) · 자동 OFF (grey).</summary>
        private void RefreshAutoCombatToggle(AutoCombatMode mode)
        {
            if (_autoBg == null) return;
            switch (mode)
            {
                case AutoCombatMode.Full:
                    _autoBg.color = new Color(0.25f, 0.62f, 0.95f, 0.85f);
                    _autoText.text = "자동 AUTO";
                    _autoText.color = Color.white;
                    break;
                case AutoCombatMode.BasicOnly:
                    _autoBg.color = new Color(0.25f, 0.65f, 0.4f, 0.85f);
                    _autoText.text = "자동 평타";
                    _autoText.color = Color.white;
                    break;
                default:
                    _autoBg.color = new Color(0.15f, 0.15f, 0.18f, 0.7f);
                    _autoText.text = "자동 OFF";
                    _autoText.color = new Color(1f, 1f, 1f, 0.55f);
                    break;
            }
        }

        private void Update()
        {
            UpdateToasts();
            _enhancePanel.Tick();
            _petDungeonPanel.Tick();
            _awakeningPanel.Tick();
            _missionPanel.Tick();
            _questPanel.Tick();
            UpdateMissionDot();
            _upgradePrompt.Tick();
            _levelUpPrompt.Tick();
            _gachaPanel.Tick();
            _collectionPanel.Tick();
            UpdateMountButton();
            _powerSave.Tick();
            _deathScreen.Tick(_controller);
            BindRaid();
            _raidOverlay.Tick();
            UpdateHurtVignette();
            _miniMap.Tick(_controller);
            var detectBoot = PrototypeBootstrap.Instance;
            bool sidePanels = detectBoot != null && !detectBoot.InInstance && !_miniMap.IsWorldMapOpen; // the world map covers them
            int sideTab = GameSettings.HudSideTab;
            _detection.Tick(_controller, sidePanels && sideTab == 2);
            _missionTracker.Tick(sidePanels && sideTab == 1);
            _invasion.Tick(_controller, detectBoot != null && detectBoot.FieldPlayers != null ? detectBoot.FieldPlayers.Invader : null);
            if (_player == null) return;
            UpdateLocation();
            _tutorial.Tick(_controller, AnyWindowOpen());

            _attackBg.color = _controller.IsAttackHeld ? AttackPressedColor : AttackIdleColor;

            float max = Mathf.Max(1f, _player.Stats.MaxHealth);
            _hpFill.fillAmount = _player.HealthFraction;
            _shieldFill.fillAmount = Mathf.Clamp01(_player.ShieldAmount / max);
            int shield = Mathf.RoundToInt(_player.ShieldAmount);
            int hp = _player.IsDead ? -1 : Mathf.CeilToInt(_player.Health), maxI = Mathf.CeilToInt(max);
            if (hp != _shownHp || maxI != _shownMax || shield != _shownShield)
            {
                _shownHp = hp;
                _shownMax = maxI;
                _shownShield = shield;
                _hpText.text = hp < 0 ? "쓰러짐" : $"{hp} / {maxI}{(shield > 0 ? $"  (+{shield})" : "")}";
            }

            if (_caster.UsesMana)
            {
                float maxMp = Mathf.Max(1f, _caster.MaxMana);
                _mpFill.fillAmount = _caster.Mana / maxMp;
                int mp = Mathf.FloorToInt(_caster.Mana), maxMpI = Mathf.RoundToInt(maxMp);
                // 자연 재생 timer: "+75 (12초)" — only while MP isn't full.
                int regenIn = mp >= maxMpI ? -1 : Mathf.CeilToInt(_caster.NaturalRegenRemaining);
                if (mp != _shownMp || maxMpI != _shownMaxMp || regenIn != _shownMpRegen)
                {
                    _shownMp = mp;
                    _shownMaxMp = maxMpI;
                    _shownMpRegen = regenIn;
                    _mpText.text = regenIn < 0 ? $"MP {mp} / {maxMpI}"
                        : $"MP {mp} / {maxMpI}   <color=#BFD4FF>+{(_progression != null ? _progression.ManaRegen : 0f):0} ({regenIn}초)</color>";
                }
            }
            else if (_shownMp != -2)
            {
                _shownMp = -2;
                _mpFill.fillAmount = 1f;
                _mpText.text = "";
            }

            if (_progression != null)
            {
                var progress = _progression.Progress;
                if (progress.Level != _shownLevel || _progression.Class.DisplayName != _shownClass)
                {
                    _shownLevel = progress.Level;
                    _shownClass = _progression.Class.DisplayName;
                    var entry = GameSession.Entry;
                    _nameText.text = entry != null && entry.Name != _shownClass ? $"{entry.Name}  <size=20><color=#BBBBBB>{_shownClass}</color></size>" : _shownClass;
                    _levelText.text = progress.Level.ToString();
                }
                _expFill.fillAmount = progress.ExpFraction;
                // Fixed 3 decimals (55.412%): floor so the bar never shows 100.000% before the level-up.
                int exp = progress.IsMaxLevel ? -1 : Mathf.FloorToInt(progress.ExpFraction * 100000f);
                long expKey = progress.Level * 1000000L + exp;
                if (expKey != _shownExp)
                {
                    _shownExp = expKey;
                    _expText.text = exp < 0
                        ? "EXP <color=#FFD25A>MAX</color>"
                        : $"EXP <color=#FFD25A>{exp / 1000.0:0.000}%</color>"; // the level is on the badge (top-left)
                }
            }

            for (int h = 0; h < _buttons.Length; h++)
            {
                var b = _buttons[h];
                int i = b.SkillIndex;
                if (i < 0 || i >= _caster.Skills.Count) continue; // empty HUD slot
                bool unlocked = _caster.IsUnlocked(i);
                // 0 = usable, 1 = level too low, 2 = level ok but the skill book is missing
                int lockState = unlocked ? 0 : _progression != null && _progression.Level >= _caster.Skills[i].UnlockLevel ? 2 : 1;
                if (lockState != b.LockState)
                {
                    b.LockState = lockState;
                    b.Lock.enabled = b.LockText.enabled = lockState != 0;
                    b.Label.enabled = lockState == 0; // locked: show only why
                    if (lockState == 1) b.LockText.text = $"Lv.{_caster.Skills[i].UnlockLevel}";
                    else if (lockState == 2) b.LockText.text = _caster.Skills[i].IsAwakening ? "각성\n필요" : "스킬서\n필요";
                }
                float remaining = unlocked ? _caster.CooldownRemaining(i) : 0f;
                b.Cooldown.fillAmount = unlocked ? _caster.CooldownFraction(i) : 0f;
                int key = remaining <= 0.05f ? -1 : remaining < 1f ? 10000 + Mathf.RoundToInt(remaining * 10f) : Mathf.RoundToInt(remaining);
                if (key != b.TimerKey)
                {
                    b.TimerKey = key;
                    b.Timer.text = key < 0 ? "" : remaining.ToString(remaining < 1f ? "0.0" : "0");
                }
                bool flash = Time.time < b.FlashUntil;
                if (b.Flash.enabled != flash) b.Flash.enabled = flash;
            }

            int mech = MechanicKey();
            if (mech != _shownMechanic)
            {
                _shownMechanic = mech;
                _mechanicText.text = MechanicReadout();
            }

            if (Time.unscaledTime >= _nextSlowTick)
            {
                _nextSlowTick = Time.unscaledTime + 0.25f;
                UpdateBuffs();
                UpdatePotionCounts();
                UpdateTalk();
                UpdateBagDot();
                UpdateReturnButton();
                UpdateCurrency();
                UpdatePower();
            }
            UpdateTravelText();
        }

        /// <summary>Red dot on 가방 while the bag holds an item stronger than what the current character wears.</summary>
        private void UpdateBagDot()
        {
            if (!_bagDirty || _bagDot == null) return;
            _bagDirty = false;
            var boot = PrototypeBootstrap.Instance;
            bool any = false;
            if (boot != null && _progression != null)
                foreach (var item in boot.Bag.Items)
                    if (InventoryPanel.IsUpgrade(item, _progression))
                    {
                        any = true;
                        break;
                    }
            _bagDot.enabled = any;
            RefreshMenuDot();
        }

        /// <summary>사냥터 복귀: shown in town once a hunting spot is remembered.</summary>
        private void UpdateReturnButton()
        {
            var boot = PrototypeBootstrap.Instance;
            bool show = boot != null && boot.HasHuntingGrounds && boot.LastHuntingSpot > 0 && boot.HasTown &&
                        boot.TownAt(_controller.transform.position) != null && !_player.IsDead && !_controller.IsTraveling &&
                        !boot.InInstance;
            if (_returnButton.activeSelf != show) _returnButton.SetActive(show);
        }

        private void OnReturnPressed()
        {
            var boot = PrototypeBootstrap.Instance;
            if (boot == null) return;
            bool ok = boot.TravelToLastSpot(out string message);
            if (!string.IsNullOrEmpty(message)) Toast(message, ok ? new Color(0.6f, 0.9f, 1f) : new Color(1f, 0.6f, 0.5f));
        }

        /// <summary>Map / quest auto-move: "이끼 들판 Lv.5까지 123m" in the middle of the screen (1 unit = 1 m).</summary>
        private void UpdateTravelText()
        {
            string text = null;
            if (_controller != null && _controller.IsTraveling)
            {
                int metres = Mathf.CeilToInt(_controller.TravelRemainingDistance);
                string label = _controller.TravelLabel;
                text = string.IsNullOrEmpty(label) ? $"목적지까지 <color=#FFD25A>{metres}m</color>" : $"{label}까지 <color=#FFD25A>{metres}m</color>";
            }
            else if (_controller != null && _controller.IsResting)
                text = _controller.IsMovingToRest
                    ? "<color=#8CFFA0>HP 회복</color> — 몬스터가 없는 곳으로 이동 중"
                    : $"<color=#8CFFA0>HP 회복 중</color>  {_player.HealthFraction * 100f:0}% → {PlayerController.RestUntil * 100f:0}%";
            if (text == _shownTravel) return;
            _shownTravel = text;
            _travelText.text = text ?? "";
            _travelText.enabled = text != null;
        }

        /// <summary>Cheap fingerprint of the class mechanic state, so the readout string is only rebuilt on change.</summary>
        private int MechanicKey()
        {
            switch (_caster.Mechanic)
            {
                case ClassMechanic.Guard: return 200 + Mathf.FloorToInt(_caster.Guard.Value * 5f + 1e-4f) + (_caster.Guard.IsFull ? 10 : 0);
                case ClassMechanic.Traps: return 400 + _caster.ActiveTraps;
                case ClassMechanic.Wells: return 500 + (_caster.ActiveWells > 0 ? 1 : 0);
                default: return 0;
            }
        }

        private static readonly (Core.Combat.StatusKind kind, string name, string color)[] BuffLabels =
        {
            (Core.Combat.StatusKind.StrengthUp, "힘", "FF9C6B"),
            (Core.Combat.StatusKind.AccuracyUp, "명중", "8FD3FF"),
            (Core.Combat.StatusKind.EvasionUp, "회피", "9CFFB0"),
            (Core.Combat.StatusKind.DefenseUp, "방어", "E0C88F"),
            (Core.Combat.StatusKind.AttackUp, "축복", "FFE08A"),
            (Core.Combat.StatusKind.DamageDown, "피해 감소", "B8C8FF"),
            (Core.Combat.StatusKind.AttackSpeedUp, "공속", "FFB86B"),
            (Core.Combat.StatusKind.CooldownDown, "쿨타임", "8FE8FF"),
            (Core.Combat.StatusKind.CritUp, "치명", "FF8FA8"),
            (Core.Combat.StatusKind.Reflect, "반사", "D6A8FF"),
        };

        private readonly StringBuilder _buffSb = new StringBuilder();

        private void UpdateBuffs()
        {
            _buffSb.Clear();
            float now = Time.time;
            foreach (var (kind, name, color) in BuffLabels)
            {
                float left = _player.Status.Remaining(kind, now);
                if (left <= 0f) continue;
                int sec = Mathf.CeilToInt(left);
                _buffSb.Append($"<color=#{color}>{name} +{_player.Status.Magnitude(kind, now) * 100f:0}%</color> {sec / 60}:{sec % 60:00}   ");
            }
            string text = _buffSb.ToString();
            if (_buffText.text != text) _buffText.text = text;
        }

        private void UpdatePotionCounts()
        {
            var boot = PrototypeBootstrap.Instance;
            if (boot == null) return;
            string hp = boot.Bag.CountOf(Core.Items.ConsumableCatalog.HpPotion).ToString();
            if (_hpPotionText.text != hp) _hpPotionText.text = hp;
        }

        private void UpdateTalk()
        {
            bool panelOpen = _shopPanel.IsOpen || _bookPanel.IsOpen || _storagePanel.IsOpen || _teleportPanel.IsOpen;
            var npc = _player.IsDead || panelOpen ? null : TownNpc.NearestTo(_controller.transform.position);
            _talkNpc = npc;
            if (_talkButton.activeSelf != (npc != null)) _talkButton.SetActive(npc != null);
            if (npc != null)
            {
                string t = $"{npc.Title} {npc.DisplayName}  · 대화";
                if (_talkText.text != t) _talkText.text = t;
            }
        }

        private void OnTalkPressed()
        {
            if (_talkNpc == null) return;
            switch (_talkNpc.Role)
            {
                case NpcRole.Shop: _shopPanel.SetOpen(true); break;
                case NpcRole.SkillBooks: _bookPanel.SetOpen(true); break;
                case NpcRole.Storage: _storagePanel.SetOpen(true); break;
                case NpcRole.Teleporter: _teleportPanel.SetOpen(true); break;
            }
            _talkButton.SetActive(false);
        }

        private void UsePotion(string id)
        {
            var boot = PrototypeBootstrap.Instance;
            if (boot == null || _controller == null) return;
            var r = ConsumableService.Use(id, _controller, boot.Bag);
            if (r != UseResult.Used) Toast(ConsumableService.Message(r), new Color(1f, 0.7f, 0.5f));
            UpdatePotionCounts();
        }

        private void BuildPotionButtons()
        {
            (Text, Image) Make(string name, Vector2 pos, Color color, string id)
            {
                var b = NewButton(_canvas, name, "", 26, color, () => UsePotion(id));
                b.background.sprite = PlaceholderSprites.SoftCircle;
                Anchor(b.background.rectTransform, new Vector2(1f, 0f), pos, new Vector2(110f, 110f));
                // Potion icon behind the count; hold for the description (tap still drinks).
                var def = Core.Items.ConsumableCatalog.Find(id);
                var icon = NewImage("Icon", b.background.transform, Color.white, ItemIcons.Consumable(def));
                Stretch(icon.rectTransform, 20f);
                icon.raycastTarget = false;
                icon.preserveAspect = true;
                icon.transform.SetAsFirstSibling();
                b.label.alignment = TextAnchor.LowerRight;
                Stretch(b.label.rectTransform, 12f);
                LongPressTooltip.Attach(b.background.gameObject, () => ItemTooltips.Consumable(def));
                return (b.label, b.background);
            }
            (_hpPotionText, _) = Make("HpPotion", new Vector2(-790f, 95f), new Color(0.75f, 0.2f, 0.22f, 0.9f), Core.Items.ConsumableCatalog.HpPotion);

            _buffText = NewText("Buffs", _canvas, 24, TextAnchor.MiddleLeft);
            var rt = _buffText.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(160f, -122f); // under the HP/MP bars, right of the level badge
            rt.sizeDelta = new Vector2(900f, 30f);
            _buffText.supportRichText = true;
            AddOutline(_buffText);
        }

        private void BuildTalkButton()
        {
            var b = NewButton(_canvas, "TalkButton", "", 32, new Color(0.85f, 0.65f, 0.25f, 0.95f), OnTalkPressed);
            Anchor(b.background.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 210f), new Vector2(460f, 96f));
            _talkButton = b.background.gameObject;
            _talkText = b.label;
            _talkButton.SetActive(false);
        }

        /// <summary>
        /// Gives a frequently changing HUD group its own canvas: uGUI then rebuilds only that group's mesh
        /// when one of its graphics changes, instead of the whole HUD.
        /// </summary>
        private static void Isolate(GameObject go, bool interactive)
        {
            if (go.GetComponent<Canvas>() == null) go.AddComponent<Canvas>();
            if (interactive && go.GetComponent<GraphicRaycaster>() == null) go.AddComponent<GraphicRaycaster>();
        }

        private string MechanicReadout()
        {
            switch (_caster.Mechanic)
            {
                case ClassMechanic.Guard:
                {
                    float v = _caster.Guard.Value;
                    int filled = Mathf.FloorToInt(v * 5f + 1e-4f);
                    string bar = new string('■', filled) + new string('□', 5 - filled);
                    return _caster.Guard.IsFull ? $"<color=#FFD25A>수호 {bar}</color>" : $"수호 {bar}";
                }
                case ClassMechanic.Traps:
                    return $"덫 {_caster.ActiveTraps}/{SkillCaster.MaxTraps}";
                case ClassMechanic.Wells:
                    return _caster.ActiveWells > 0 ? "<color=#7CFFB2>샘 활성</color>" : "";
                default:
                    return "";
            }
        }

        // ---------- construction ----------

        private static void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }

        private void BuildCanvas()
        {
            var go = new GameObject("HUD Canvas", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = go.AddComponent<CanvasScaler>();
            _scaler = scaler;
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceResolution / GameSettings.UiScale; // 설정 ▸ UI 크기
            scaler.matchWidthOrHeight = 1f; // landscape: scale by height
            go.AddComponent<GraphicRaycaster>();
            _canvas = (RectTransform)go.transform;

            // Full-screen red edge flash when the player is hit (drawn under every control).
            _hurtVignette = NewImage("HurtVignette", _canvas, new Color(0.85f, 0.05f, 0.05f, 0f), PlaceholderSprites.Vignette);
            _hurtVignette.raycastTarget = false;
            Stretch(_hurtVignette.rectTransform);
            _hurtVignette.enabled = false;
            Isolate(_hurtVignette.gameObject, false); // pulses every frame at low HP

            // Keep controls out of notches / rounded corners.
            var safe = NewRect("SafeArea", _canvas);
            Stretch(safe);
            safe.gameObject.AddComponent<SafeAreaFitter>();
            _canvas = safe;
        }

        private void BuildJoystick()
        {
            var area = NewRect("Joystick", _canvas);
            Anchor(area, new Vector2(0f, 0f), new Vector2(300f, 280f), new Vector2(300f, 300f));
            var bg = area.gameObject.AddComponent<Image>();
            bg.sprite = PlaceholderSprites.SoftCircle;
            bg.color = new Color(1f, 1f, 1f, 0.18f);

            // OnScreenStick must have its control path before OnEnable, so build it inactive.
            var handleGo = new GameObject("Handle", typeof(RectTransform));
            handleGo.SetActive(false);
            var handle = (RectTransform)handleGo.transform;
            handle.SetParent(area, false);
            handle.sizeDelta = new Vector2(130f, 130f);
            var img = handleGo.AddComponent<Image>();
            img.sprite = PlaceholderSprites.SoftCircle;
            img.color = new Color(1f, 1f, 1f, 0.65f);
            var stick = handleGo.AddComponent<OnScreenStick>();
            stick.controlPath = "<Gamepad>/leftStick";
            stick.movementRange = 95f;
            handleGo.SetActive(true);
        }

        private void BuildPlayerFrame()
        {
            // Own canvas: HP/MP/EXP change constantly; don't rebuild the rest of the HUD with them.
            var group = NewRect("PlayerFrame", _canvas);
            Stretch(group);
            Isolate(group.gameObject, false);

            // HP bar (with shield overlay)
            // Level badge (left of the bars).
            var badge = NewImage("LevelBadge", group, new Color(0.08f, 0.1f, 0.15f, 0.9f), PlaceholderSprites.Disc);
            Anchor(badge.rectTransform, new Vector2(0f, 1f), new Vector2(40f + 52f, -74f), new Vector2(104f, 104f));
            badge.raycastTarget = false;
            var ring = NewImage("Ring", badge.transform, new Color(1f, 0.82f, 0.45f, 0.95f), PlaceholderSprites.Ring);
            Stretch(ring.rectTransform);
            ring.raycastTarget = false;
            _levelText = NewText("Level", badge.transform, 40, TextAnchor.MiddleCenter);
            Stretch(_levelText.rectTransform);
            AddOutline(_levelText);

            var frame = NewRect("PlayerHP", group);
            Anchor(frame, new Vector2(0f, 1f), new Vector2(160f + 220f, -60f), new Vector2(440f, 36f));
            var bg = frame.gameObject.AddComponent<Image>();
            bg.sprite = PlaceholderSprites.White;
            bg.color = new Color(0f, 0f, 0f, 0.6f);

            _hpFill = FillBar("Fill", frame, new Color(0.35f, 0.85f, 0.4f), 4f);
            _shieldFill = FillBar("Shield", frame, new Color(0.55f, 0.8f, 1f, 0.55f), 4f);

            _hpText = NewText("Text", frame, 26, TextAnchor.MiddleCenter);
            Stretch(_hpText.rectTransform);

            _nameText = NewText("Name", frame, 26, TextAnchor.LowerLeft);
            _nameText.supportRichText = true;
            _nameText.rectTransform.anchorMin = new Vector2(0f, 1f);
            _nameText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _nameText.rectTransform.pivot = new Vector2(0f, 0f);
            _nameText.rectTransform.anchoredPosition = new Vector2(4f, 4f);
            _nameText.rectTransform.sizeDelta = new Vector2(0f, 36f);

            // MP bar
            var mp = NewRect("PlayerMP", group);
            Anchor(mp, new Vector2(0f, 1f), new Vector2(160f + 220f, -90f), new Vector2(440f, 20f));
            var mpBg = mp.gameObject.AddComponent<Image>();
            mpBg.sprite = PlaceholderSprites.White;
            mpBg.color = new Color(0f, 0f, 0f, 0.6f);
            _mpFill = FillBar("Fill", mp, new Color(0.3f, 0.5f, 1f), 2f);
            _mpText = NewText("Text", mp, 16, TextAnchor.MiddleCenter);
            Stretch(_mpText.rectTransform);

            // EXP bar: the whole width along the bottom edge; "EXP 55.412%" just above its left end, 전투력 above that.
            var exp = NewRect("PlayerEXP", group);
            exp.anchorMin = new Vector2(0f, 0f);
            exp.anchorMax = new Vector2(1f, 0f);
            exp.pivot = new Vector2(0.5f, 0f);
            exp.anchoredPosition = Vector2.zero;
            exp.sizeDelta = new Vector2(0f, 12f);
            var expBg = exp.gameObject.AddComponent<Image>();
            expBg.sprite = PlaceholderSprites.White;
            expBg.color = new Color(0f, 0f, 0f, 0.6f);
            expBg.raycastTarget = false;
            _expFill = FillBar("Fill", exp, new Color(0.95f, 0.8f, 0.3f), 2f);
            _expText = NewText("ExpLabel", group, 24, TextAnchor.LowerLeft);
            var lrt = _expText.rectTransform;
            lrt.anchorMin = lrt.anchorMax = new Vector2(0f, 0f);
            lrt.pivot = new Vector2(0f, 0f);
            lrt.anchoredPosition = new Vector2(12f, 14f);
            lrt.sizeDelta = new Vector2(400f, 32f);
            _expText.supportRichText = true;
            AddOutline(_expText);

            // 전투력, just above the EXP label.
            _powerText = NewText("PowerLabel", group, 24, TextAnchor.LowerLeft);
            var prt = _powerText.rectTransform;
            prt.anchorMin = prt.anchorMax = new Vector2(0f, 0f);
            prt.pivot = new Vector2(0f, 0f);
            prt.anchoredPosition = new Vector2(12f, 46f);
            prt.sizeDelta = new Vector2(400f, 32f);
            _powerText.supportRichText = true;
            AddOutline(_powerText);
        }

        private static Image FillBar(string name, RectTransform parent, Color color, float inset)
        {
            var img = NewImage(name, parent, color);
            Stretch(img.rectTransform, inset);
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            img.raycastTarget = false;
            return img;
        }

        private GameObject _characterConfirm;
        private Text _characterConfirmText;

        /// <summary>캐릭터 선택으로: saves and goes back to the title scene's character list.</summary>
        private void BuildCharacterConfirm()
        {
            var dim = NewImage("CharacterConfirm", _canvas, new Color(0f, 0f, 0f, 0.55f));
            Stretch(dim.rectTransform);
            _characterConfirm = dim.gameObject;
            var frame = NewImage("Frame", dim.transform, new Color(0.08f, 0.09f, 0.12f, 0.97f)).rectTransform;
            Anchor(frame, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 380f));
            var text = _characterConfirmText = NewText("Text", frame, 32, TextAnchor.MiddleCenter);
            Anchor(text.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -120f), new Vector2(840f, 160f));
            text.supportRichText = true;
            var yes = NewButton(frame, "ToCharacterSelect", "캐릭터 선택", 30, new Color(0.25f, 0.55f, 0.95f), () =>
            {
                var boot = PrototypeBootstrap.Instance;
                if (boot != null) boot.ReturnToCharacterSelect();
            });
            Anchor(yes.background.rectTransform, new Vector2(0.5f, 0f), new Vector2(160f, 70f), new Vector2(280f, 80f));
            var no = NewButton(frame, "CancelCharacterSelect", "취소", 30, new Color(0.3f, 0.3f, 0.35f), () => _characterConfirm.SetActive(false));
            Anchor(no.background.rectTransform, new Vector2(0.5f, 0f), new Vector2(-160f, 70f), new Vector2(280f, 80f));
            _characterConfirm.SetActive(false);
        }

        private void OpenCharacterConfirm()
        {
            // Written on opening: at build time (Awake) the save hasn't been read yet.
            var boot = PrototypeBootstrap.Instance;
            bool unsaved = boot != null && boot.LoadStatus == SaveLoadStatus.NewerVersion;
            var entry = GameSession.Entry;
            _characterConfirmText.text = $"캐릭터 선택 화면으로 돌아갈까요?\n<size=22><color=#AAAAAA>{(entry != null ? $"{GameSession.ServerName} 서버 · {entry.Name}" : "")} · {(unsaved ? "저장되지 않습니다" : "지금 상태를 저장합니다")}</color></size>";
            _characterConfirm.transform.SetAsLastSibling(); // above every panel built later
            _characterConfirm.SetActive(true);
        }

        private void BuildMenuButtons()
        {
            // Top-right icon row (right to left, icons only): 메뉴 ≡ · 뽑기 · 가방. The minimap and the 과제 · 탐지 tabs sit under it.
            var iconSize = Vector2.one * HudTop.IconSize;
            Image TopIcon(int index, string name, string icon, string caption, System.Action act)
            {
                var b = IconButton(_canvas, name, ItemIcons.Menu(icon), null, iconSize, act);
                Anchor(b.background.rectTransform, new Vector2(1f, 1f), new Vector2(HudTop.IconX(index), HudTop.IconY), iconSize);
                return b.background;
            }
            _menuDot = Dot(TopIcon(0, "MenuButton", "menu", "메뉴", () => _mainMenu.SetOpen(!_mainMenu.IsOpen)).transform);
            TopIcon(1, "GachaButton", "gacha", "뽑기", () => _gachaPanel.SetOpen(!_gachaPanel.IsOpen));
            _bagDot = Dot(TopIcon(2, "BagButton", "bag", "가방", () => _inventoryPanel.SetOpen(!_inventoryPanel.IsOpen)).transform);

            // Bottom-left shortcuts: 절전 (0) · 귀환 (1, BuildRecall) · 사냥터 복귀 (2, town only).
            var save = IconButton(_canvas, "PowerSaveButton", ItemIcons.Menu("powersave"), "절전", LeftSize, () => _powerSave.SetOn(true), null, 20);
            Anchor(save.background.rectTransform, new Vector2(0f, 0f), LeftPos(0), LeftSize);
            var back = IconButton(_canvas, "ReturnToSpotButton", ItemIcons.Menu("hunt"), "사냥터", LeftSize, OnReturnPressed,
                new Color(0.2f, 0.4f, 0.72f, 0.88f), 20);
            Anchor(back.background.rectTransform, new Vector2(0f, 0f), LeftPos(2), LeftSize);
            _returnButton = back.background.gameObject;
            _returnButton.SetActive(false);

            BuildCharacterConfirm();
            BuildMainMenu();
            BuildCurrency();
        }

        /// <summary>전체 메뉴: every window by section; the bottom row holds 설정 · 절전 · 캐릭터(직업) 변경.</summary>
        private void BuildMainMenu()
        {
            var m = _mainMenu = new MainMenuOverlay(_canvas);
            m.OpenChanged += _ => RefreshMenuDot();
            m.Section("성장");
            m.Tile("StatButton", "stat", "능력치", () => _statPanel.SetOpen(!_statPanel.IsOpen));
            m.Tile("SkillButton", "skill", "스킬", () => _skillPanel.SetOpen(!_skillPanel.IsOpen));
            m.Tile("EnhanceButton", "enhance", "강화", ToggleEnhance);
            m.Tile("CollectionButton", "looks", "외형", () => _collectionPanel.SetOpen(!_collectionPanel.IsOpen));
            m.Tile("AwakeningButton", "skill", "각성", () => _awakeningPanel.SetOpen(!_awakeningPanel.IsOpen));
            m.Section("콘텐츠");
            m.Tile("QuestMenuButton", "quest", "퀘스트", () => _questPanel.SetOpen(true));
            m.Tile("RaidButton", "raid", "레이드", () => _raidPanel.SetOpen(!_raidPanel.IsOpen));
            m.Tile("PetDungeonButton", "pet", "펫 던전", () => _petDungeonPanel.SetOpen(!_petDungeonPanel.IsOpen));
            _menuMissionDot = m.Tile("MissionMenuButton", "mission", "과제", () => _missionPanel.SetOpen(true));
            m.Section("상점 · 보관");
            _menuBagDot = m.Tile("BagMenuButton", "bag", "가방", () => _inventoryPanel.SetOpen(true));
            m.Tile("GachaMenuButton", "gacha", "뽑기", () => _gachaPanel.SetOpen(true));
            m.Tile("PotionButton", "potion", "물약", () => _potionPanel.SetOpen(true));
            m.Tile("HonorMenuButton", "honor", "명예", () => _honorPanel.SetOpen(true));

            m.BottomTile("SettingsButton", "settings", "설정", () => _settingsPanel.SetOpen(true));
            m.BottomTile("PowerSaveMenuButton", "powersave", "절전", () => _powerSave.SetOn(true));
            // 캐릭터 모드 (title → character): one class per character, so this returns to 캐릭터 선택 instead.
            bool characterMode = GameSession.Active;
            m.BottomTile("ClassButton", "swap", characterMode ? "캐릭터 변경" : "직업 변경", () =>
            {
                if (GameSession.Active) OpenCharacterConfirm();
                else _classPanel.SetOpen(true);
            });
        }

        /// <summary>
        /// Top-right side tabs under the icon row (과제 · 탐지): the chosen tab's panel opens to their left;
        /// tapping the open tab again folds it away. The choice is remembered.
        /// </summary>
        private void BuildSideTabs()
        {
            var size = Vector2.one * HudTop.SideTabSize;
            (string icon, string caption)[] tabs = { ("mission", "과제"), ("detect", "탐지") };
            for (int i = 0; i < tabs.Length; i++)
            {
                int tab = i + 1;
                var b = IconButton(_canvas, $"SideTab{tab}", ItemIcons.Menu(tabs[i].icon), null, size, () =>
                {
                    GameSettings.HudSideTab = GameSettings.HudSideTab == tab ? 0 : tab;
                    RefreshSideTabs();
                });
                Anchor(b.background.rectTransform, new Vector2(1f, 1f), new Vector2(HudTop.SideTabX, HudTop.SideTabY(i)), size);
                _sideTabBgs[i] = b.background;
                if (tab == 1) _missionDot = Dot(b.background.transform); // 과제 reward waiting
            }
            RefreshSideTabs();
        }

        private void RefreshSideTabs()
        {
            int open = GameSettings.HudSideTab;
            for (int i = 0; i < _sideTabBgs.Length; i++)
                _sideTabBgs[i].color = open == i + 1 ? new Color(0.25f, 0.42f, 0.7f, 0.92f) : new Color(0.1f, 0.12f, 0.16f, 0.72f);
        }

        /// <summary>Top centre: 샘결정 · 골드 (the location line sits under it).</summary>
        private void BuildCurrency()
        {
            var group = NewRect("Currency", _canvas);
            Anchor(group, new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(520f, 44f));
            Text Pair(float x, string icon, Color color)
            {
                var img = NewImage("Icon", group, Color.white, ItemIcons.Menu(icon));
                img.preserveAspect = true;
                img.raycastTarget = false;
                Anchor(img.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(x, 0f), new Vector2(40f, 40f));
                var t = NewText("Amount", group, 30, TextAnchor.MiddleLeft);
                var rt = t.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0f, 0.5f);
                rt.anchoredPosition = new Vector2(x + 26f, 0f);
                rt.sizeDelta = new Vector2(220f, 44f);
                t.color = color;
                AddOutline(t);
                return t;
            }
            _gemText = Pair(-230f, "gacha", new Color(0.65f, 0.88f, 1f));
            _goldText = Pair(10f, "gold", new Color(1f, 0.85f, 0.4f));
        }

        /// <summary>전투력 above the EXP label (bottom-left).</summary>
        private void UpdatePower()
        {
            if (_powerText == null || _progression == null) return;
            int power = GearBalance.PowerScore(_progression);
            if (power == _shownPower) return;
            _shownPower = power;
            _powerText.text = $"전투력 <color=#FFD25A>{power:N0}</color>";
        }

        private int _shownGems = -1;
        private long _shownGold = -1;

        private void UpdateCurrency()
        {
            var boot = PrototypeBootstrap.Instance;
            if (boot == null || _gemText == null) return;
            int gems = boot.Cosmetics.Crystals;
            long gold = boot.Bag.Gold;
            if (gems != _shownGems)
            {
                _shownGems = gems;
                _gemText.text = gems.ToString("N0");
            }
            if (gold != _shownGold)
            {
                _shownGold = gold;
                _goldText.text = gold.ToString("N0");
            }
        }

        /// <summary>메뉴 red dot while closed: a bag upgrade or a 과제 reward waiting.</summary>
        private void RefreshMenuDot()
        {
            if (_menuDot == null || _mainMenu == null) return;
            bool bag = _bagDot != null && _bagDot.enabled, mission = _missionDot != null && _missionDot.enabled;
            _menuDot.enabled = (bag || mission) && !_mainMenu.IsOpen;
            if (_menuBagDot != null) _menuBagDot.enabled = bag;
            if (_menuMissionDot != null) _menuMissionDot.enabled = mission;
        }

        /// <summary>Tracker quest row: 자동 이동 to the current main step; the quest window when there is nothing to walk to.</summary>
        private void OnQuestTrackerPressed()
        {
            var boot = PrototypeBootstrap.Instance;
            if (boot == null) return;
            if (boot.TravelToQuest(out string message))
            {
                if (!string.IsNullOrEmpty(message)) Toast(message, new Color(0.6f, 0.9f, 1f));
                return;
            }
            _questPanel.SetOpen(true);
        }

        private float _nextMissionDot;

        private void UpdateMissionDot()
        {
            if (_missionDot == null || Time.unscaledTime < _nextMissionDot) return;
            _nextMissionDot = Time.unscaledTime + 0.5f;
            var boot = PrototypeBootstrap.Instance;
            bool any = false;
            if (boot != null)
            {
                boot.Missions.Roll(boot.MissionClock());
                any = boot.Missions.HasClaimable;
            }
            if (_missionDot.enabled == any) return;
            _missionDot.enabled = any;
            RefreshMenuDot();
        }

        /// <summary>강화 탭: enhance the current character's worn and bag equipment anywhere (no NPC).</summary>
        private void ToggleEnhance()
        {
            if (_enhancePanel.IsOpen)
            {
                _enhancePanel.SetOpen(false);
                return;
            }
            var boot = PrototypeBootstrap.Instance;
            var progression = PrototypeBootstrap.Player != null ? PrototypeBootstrap.Player.GetComponent<PlayerProgression>() : null;
            if (boot != null) _enhancePanel.OpenTab(boot.Bag, progression != null ? progression.Equipment : null);
        }

        private void BuildLocation()
        {
            _locationText = NewText("Location", _canvas, 26, TextAnchor.MiddleCenter);
            Anchor(_locationText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -86f), new Vector2(900f, 40f));
            _locationText.supportRichText = true;
            AddOutline(_locationText);

            // Stays up for the whole run: everything played on a stand-in account is lost.
            _unsavedText = NewText("UnsavedWarning", _canvas, 24, TextAnchor.MiddleCenter);
            Anchor(_unsavedText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -122f), new Vector2(900f, 32f));
            _unsavedText.color = new Color(1f, 0.55f, 0.47f);
            _unsavedText.text = "저장되지 않습니다 — 더 새로운 버전의 저장 파일입니다";
            AddOutline(_unsavedText);
            _unsavedText.enabled = false;

            _travelText = NewText("TravelDistance", _canvas, 32, TextAnchor.MiddleCenter);
            Anchor(_travelText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 150f), new Vector2(900f, 50f));
            _travelText.supportRichText = true;
            AddOutline(_travelText);
            _travelText.enabled = false;

            _bannerText = NewText("ZoneBanner", _canvas, 56, TextAnchor.MiddleCenter);
            Anchor(_bannerText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -230f), new Vector2(1400f, 160f));
            _bannerText.supportRichText = true;
            _bannerText.color = new Color(1f, 0.95f, 0.8f);
            AddOutline(_bannerText);
            _bannerGroup = _bannerText.gameObject.AddComponent<CanvasGroup>();
            _bannerGroup.alpha = 0f;
            _bannerGroup.blocksRaycasts = false;
            _bannerGroup.interactable = false;
        }

        private void BuildRecall()
        {
            var b = IconButton(_canvas, "RecallButton", ItemIcons.Menu("recall"), "귀환", LeftSize, OnRecallPressed,
                new Color(0.22f, 0.42f, 0.32f, 0.9f), 20);
            Anchor(b.background.rectTransform, new Vector2(0f, 0f), LeftPos(1), LeftSize);
            _recallBg = b.background;

            var bar = NewImage("RecallBar", _canvas, new Color(0f, 0f, 0f, 0.6f));
            Anchor(bar.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 330f), new Vector2(460f, 22f));
            _recallFill = NewImage("Fill", bar.transform, new Color(1f, 0.8f, 0.35f));
            Stretch(_recallFill.rectTransform, 3f);
            _recallFill.type = Image.Type.Filled;
            _recallFill.fillMethod = Image.FillMethod.Horizontal;
            _recallText = NewText("RecallText", bar.transform, 30, TextAnchor.MiddleCenter);
            Anchor(_recallText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 26f), new Vector2(600f, 40f));
            AddOutline(_recallText);
            _recallBar = bar.gameObject;
            _recallBar.SetActive(false);
        }

        private void BuildAttackButton()
        {
            // OnScreenButton presses <Gamepad>/buttonSouth, which PlayerController's Attack action reads.
            // Like the joystick, it needs its control path before OnEnable, so build it inactive.
            var go = new GameObject("AttackButton", typeof(RectTransform));
            go.SetActive(false);
            var rt = (RectTransform)go.transform;
            rt.SetParent(_canvas, false);
            Anchor(rt, new Vector2(1f, 0f), AttackPos, new Vector2(AttackSize, AttackSize));
            _attackBg = go.AddComponent<Image>();
            _attackBg.sprite = PlaceholderSprites.SoftCircle;
            _attackBg.color = AttackIdleColor;
            var button = go.AddComponent<OnScreenButton>();
            button.controlPath = "<Gamepad>/buttonSouth";

            var label = NewText("Label", rt, 40, TextAnchor.MiddleCenter);
            Stretch(label.rectTransform);
            label.text = "공격";
            AddOutline(label);

            var key = NewText("Key", rt, 22, TextAnchor.LowerCenter);
            Stretch(key.rectTransform);
            key.rectTransform.anchoredPosition = new Vector2(0f, -36f);
            key.text = "Space";
            key.color = new Color(1f, 1f, 1f, 0.6f);
            go.SetActive(true);
        }

        private void BuildAutoCombatToggle()
        {
            var b = NewButton(_canvas, "AutoCombatToggle", "", 30, Color.white,
                () => GameSettings.AutoCombatMode = GameSettings.NextAutoCombatMode(GameSettings.AutoCombatMode));
            Anchor(b.background.rectTransform, new Vector2(1f, 0f), AutoTogglePos, new Vector2(170f, 64f));
            _autoBg = b.background;
            _autoText = b.label;
            RefreshAutoCombatToggle(GameSettings.AutoCombatMode);

            // 탑승 / 하차 (above the 자동 전투 switch; hidden without a worn mount).
            var m = NewButton(_canvas, "MountButton", "탑승", 30, Color.white, OnMountPressed);
            Anchor(m.background.rectTransform, new Vector2(1f, 0f), AutoTogglePos + new Vector2(-85f - 10f - 60f, 0f), new Vector2(120f, 64f));
            _mountButton = m.background.gameObject;
            _mountBg = m.background;
            _mountText = m.label;
            _mountButton.SetActive(false);
        }

        /// <summary>The five HUD skill buttons, laid out by the 스킬 창 (<see cref="PlayerProgression.HotbarSkill"/>).</summary>
        private void BuildSkillButtons()
        {
            for (int i = _skillRoot.childCount - 1; i >= 0; i--) Destroy(_skillRoot.GetChild(i).gameObject);
            if (_caster == null) return;

            var skills = _caster.Skills;
            _buttons = new SkillButtonView[PlayerProgression.HotbarSize];
            for (int h = 0; h < _buttons.Length; h++)
            {
                int i = _progression != null ? _progression.HotbarSkill(h) : h;
                if (i >= skills.Count) i = -1;
                var rt = NewRect($"Skill{h + 1}", _skillRoot);
                Vector2 pos = SkillPositions[h];
                float size = SkillSizes[h];
                Anchor(rt, new Vector2(1f, 0f), pos, new Vector2(size, size));
                if (i < 0)
                {
                    // Empty slot: opens the 스킬 창 to put a skill here.
                    var empty = rt.gameObject.AddComponent<Image>();
                    empty.sprite = PlaceholderSprites.Ring;
                    empty.color = new Color(1f, 1f, 1f, 0.35f);
                    var open = rt.gameObject.AddComponent<Button>();
                    open.targetGraphic = empty;
                    open.onClick.AddListener(() => _skillPanel.SetOpen(true));
                    var plus = NewText("Empty", rt, 26, TextAnchor.MiddleCenter);
                    Stretch(plus.rectTransform);
                    plus.text = "+\n<size=16>스킬</size>";
                    plus.supportRichText = true;
                    plus.color = new Color(1f, 1f, 1f, 0.6f);
                    _buttons[h] = new SkillButtonView { SkillIndex = -1 };
                    continue;
                }
                int slot = i;
                var skill = skills[i];

                var bg = rt.gameObject.AddComponent<Image>();
                bg.sprite = PlaceholderSprites.SoftCircle;
                bg.color = Color.Lerp(skill.EffectColor, Color.black, 0.35f);
                var button = rt.gameObject.AddComponent<Button>();
                button.targetGraphic = bg;
                button.onClick.AddListener(() => _caster.TryCastByPlayer(slot));

                var label = NewText("Label", rt, size > 170f ? 30 : 26, TextAnchor.MiddleCenter);
                Stretch(label.rectTransform);
                label.text = skill.DisplayName;
                AddOutline(label);

                var cdImg = NewImage("Cooldown", rt, new Color(0f, 0f, 0f, 0.65f), PlaceholderSprites.SoftCircle);
                Stretch(cdImg.rectTransform);
                cdImg.type = Image.Type.Filled;
                cdImg.fillMethod = Image.FillMethod.Radial360;
                cdImg.fillOrigin = (int)Image.Origin360.Top;
                cdImg.fillClockwise = false;
                cdImg.raycastTarget = false;

                var timer = NewText("Timer", rt, 44, TextAnchor.MiddleCenter);
                Stretch(timer.rectTransform);
                AddOutline(timer);

                var lockImg = NewImage("Lock", rt, new Color(0f, 0f, 0f, 0.7f), PlaceholderSprites.SoftCircle);
                Stretch(lockImg.rectTransform);
                lockImg.raycastTarget = false;
                var lockText = NewText("LockText", rt, 30, TextAnchor.MiddleCenter);
                Stretch(lockText.rectTransform);
                lockText.text = $"Lv.{skill.UnlockLevel}";
                lockText.color = new Color(1f, 0.85f, 0.4f);
                AddOutline(lockText);

                var flashImg = NewImage("Flash", rt, new Color(1f, 0.2f, 0.2f, 0.35f), PlaceholderSprites.SoftCircle);
                Stretch(flashImg.rectTransform);
                flashImg.raycastTarget = false;
                flashImg.enabled = false;

                var key = NewText("Key", rt, 22, TextAnchor.LowerCenter);
                Stretch(key.rectTransform);
                key.rectTransform.anchoredPosition = new Vector2(0f, -30f);
                key.text = (h + 1).ToString();
                key.color = new Color(1f, 1f, 1f, 0.6f);

                _buttons[h] = new SkillButtonView
                {
                    Cooldown = cdImg, Timer = timer, Flash = flashImg, Lock = lockImg, LockText = lockText, Label = label, SkillIndex = i,
                };
            }
        }
    }
}
