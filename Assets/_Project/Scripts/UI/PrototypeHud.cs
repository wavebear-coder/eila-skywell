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
        private static readonly Vector2[] SkillPositions = { new Vector2(-430f, 130f), new Vector2(-400f, 330f), new Vector2(-200f, 400f) };
        private static readonly float[] SkillSizes = { 160f, 160f, 180f };
        private static readonly Vector2 AutoTogglePos = new Vector2(-200f, 550f);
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
        }

        private RectTransform _canvas, _skillRoot;
        private SkillButtonView[] _buttons = new SkillButtonView[0];
        private Image _hpFill, _shieldFill, _expFill, _autoBg, _attackBg;
        private Text _nameText, _hpText, _expText, _mechanicText, _autoText, _statButtonText;
        private StatPanel _statPanel;
        private ClassPanel _classPanel;
        private InventoryPanel _inventoryPanel;
        private EnhancePanel _enhancePanel;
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
            BuildAutoCombatToggle();
            BuildAttackButton();
            _mechanicText = NewText("Mechanic", _canvas, 36, TextAnchor.MiddleCenter);
            Anchor(_mechanicText.rectTransform, new Vector2(1f, 0f), MechanicPos, new Vector2(320f, 60f));
            AddOutline(_mechanicText);
            _mechanicText.supportRichText = true;
            BuildToasts();
            _raidOverlay = new RaidOverlay(_canvas); // below the modal panels
            _statPanel = new StatPanel(_canvas);
            _classPanel = new ClassPanel(_canvas);
            _inventoryPanel = new InventoryPanel(_canvas);
            _inventoryPanel.Message += Toast;
            _raidPanel = new RaidEntryPanel(_canvas);
            _settingsPanel = new SettingsPanel(_canvas);
            _enhancePanel = new EnhancePanel(_canvas);
            _enhancePanel.Message += Toast;
            _enhancePanel.Changed += () => _inventoryPanel.Refresh();
            _inventoryPanel.EnhanceRequested += (item, wearer) =>
            {
                var boot = PrototypeBootstrap.Instance;
                if (boot != null) _enhancePanel.Open(item, boot.Bag, wearer);
            };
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

        private void OnEnable()
        {
            PrototypeBootstrap.PlayerSpawned += Bind;
            LootPickup.Collected += Toast;
            GameSettings.AutoCombatChanged += RefreshAutoCombatToggle;
            RefreshAutoCombatToggle(GameSettings.AutoCombat);
        }

        private void OnDisable()
        {
            PrototypeBootstrap.PlayerSpawned -= Bind;
            LootPickup.Collected -= Toast;
            GameSettings.AutoCombatChanged -= RefreshAutoCombatToggle;
        }

        private void Start()
        {
            if (PrototypeBootstrap.Player != null && _controller != PrototypeBootstrap.Player) Bind(PrototypeBootstrap.Player);
        }

        private void OnDestroy()
        {
            Unbind();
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
        }

        private void Bind(PlayerController player)
        {
            Unbind();
            _controller = player;
            _player = player.Self;
            _caster = player.GetComponent<SkillCaster>();
            _progression = player.GetComponent<PlayerProgression>();
            _caster.CastAttempted += OnCastAttempted;
            if (_enhancePanel.IsOpen) _enhancePanel.SetOpen(false); // item belonged to the previous character
            _statPanel.Bind(_progression);
            _statPanel.Refresh();
            if (_classPanel.IsOpen) _classPanel.SetOpen(true); // rebuild cards for the new current class
            var boot = PrototypeBootstrap.Instance;
            _inventoryPanel.Bind(boot != null ? boot.Bag : null, _progression);
            if (_progression != null) _progression.Changed += _inventoryPanel.Refresh;
            if (_progression != null) _progression.Changed += _statPanel.Refresh;
            BuildSkillButtons();
        }

        private void Unbind()
        {
            if (_caster != null) _caster.CastAttempted -= OnCastAttempted;
            if (_progression != null)
            {
                _progression.Changed -= _statPanel.Refresh;
                _progression.Changed -= _inventoryPanel.Refresh;
            }
            _caster = null;
            _progression = null;
            _player = null;
            _controller = null;
        }

        private void OnCastAttempted(int slot, CastResult result)
        {
            if (slot < 0 || slot >= _buttons.Length) return;
            if (result == CastResult.NoTarget || result == CastResult.OnCooldown || result == CastResult.Locked)
                _buttons[slot].FlashUntil = Time.time + 0.2f;
        }

        private void RefreshAutoCombatToggle(bool on)
        {
            if (_autoBg == null) return;
            _autoBg.color = on ? new Color(0.25f, 0.62f, 0.95f, 0.85f) : new Color(0.15f, 0.15f, 0.18f, 0.7f);
            _autoText.text = on ? "자동 ON" : "자동 OFF";
            _autoText.color = on ? Color.white : new Color(1f, 1f, 1f, 0.55f);
        }

        private void Update()
        {
            UpdateToasts();
            _enhancePanel.Tick();
            BindRaid();
            _raidOverlay.Tick();
            if (_player == null) return;

            _attackBg.color = _controller.IsAttackHeld ? AttackPressedColor : AttackIdleColor;

            float max = Mathf.Max(1f, _player.Stats.MaxHealth);
            _hpFill.fillAmount = _player.HealthFraction;
            _shieldFill.fillAmount = Mathf.Clamp01(_player.ShieldAmount / max);
            int shield = Mathf.RoundToInt(_player.ShieldAmount);
            _hpText.text = _player.IsDead
                ? "쓰러짐 — 곧 부활"
                : $"{Mathf.CeilToInt(_player.Health)} / {Mathf.CeilToInt(max)}{(shield > 0 ? $"  (+{shield})" : "")}";

            if (_progression != null)
            {
                var progress = _progression.Progress;
                _nameText.text = $"Lv.{progress.Level} {_progression.Class.DisplayName}";
                _expFill.fillAmount = progress.ExpFraction;
                _expText.text = progress.IsMaxLevel ? "MAX" : $"EXP {progress.ExpFraction * 100f:0.0}%";
                _statButtonText.text = progress.FreePoints > 0 ? $"스탯 <color=#FFD25A>+{progress.FreePoints}</color>" : "스탯";
            }

            for (int i = 0; i < _buttons.Length; i++)
            {
                var b = _buttons[i];
                bool unlocked = _caster.IsUnlocked(i);
                b.Lock.enabled = b.LockText.enabled = !unlocked;
                b.Label.enabled = unlocked; // locked: show only the unlock level
                float remaining = unlocked ? _caster.CooldownRemaining(i) : 0f;
                b.Cooldown.fillAmount = unlocked ? _caster.CooldownFraction(i) : 0f;
                b.Timer.text = remaining > 0.05f ? remaining.ToString(remaining < 1f ? "0.0" : "0") : "";
                b.Flash.enabled = Time.time < b.FlashUntil;
            }

            _mechanicText.text = MechanicReadout();
        }

        private string MechanicReadout()
        {
            switch (_caster.Mechanic)
            {
                case ClassMechanic.Combo:
                {
                    int stage = _caster.ComboStage, max = _caster.Combo.MaxStage;
                    var sb = new StringBuilder(stage >= max ? "<color=#FF8CB4>콤보 " : "콤보 ");
                    for (int i = 0; i < max; i++) sb.Append(i < stage ? '●' : '○');
                    if (stage >= max) sb.Append("</color>");
                    return sb.ToString();
                }
                case ClassMechanic.Guard:
                {
                    float v = _caster.Guard.Value;
                    int filled = Mathf.FloorToInt(v * 5f + 1e-4f);
                    string bar = new string('■', filled) + new string('□', 5 - filled);
                    return _caster.Guard.IsFull ? $"<color=#FFD25A>수호 {bar}</color>" : $"수호 {bar}";
                }
                case ClassMechanic.Stars:
                {
                    int n = _caster.Stars.Count;
                    return $"별 {new string('★', n)}{new string('☆', StarField.MaxStars - n)}";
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
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceResolution;
            scaler.matchWidthOrHeight = 1f; // landscape: scale by height
            go.AddComponent<GraphicRaycaster>();
            _canvas = (RectTransform)go.transform;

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
            // HP bar (with shield overlay)
            var frame = NewRect("PlayerHP", _canvas);
            Anchor(frame, new Vector2(0f, 1f), new Vector2(40f + 260f, -60f), new Vector2(520f, 44f));
            var bg = frame.gameObject.AddComponent<Image>();
            bg.sprite = PlaceholderSprites.White;
            bg.color = new Color(0f, 0f, 0f, 0.6f);

            _hpFill = FillBar("Fill", frame, new Color(0.35f, 0.85f, 0.4f), 4f);
            _shieldFill = FillBar("Shield", frame, new Color(0.55f, 0.8f, 1f, 0.55f), 4f);

            _hpText = NewText("Text", frame, 26, TextAnchor.MiddleCenter);
            Stretch(_hpText.rectTransform);

            _nameText = NewText("Name", frame, 26, TextAnchor.LowerLeft);
            _nameText.rectTransform.anchorMin = new Vector2(0f, 1f);
            _nameText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _nameText.rectTransform.pivot = new Vector2(0f, 0f);
            _nameText.rectTransform.anchoredPosition = new Vector2(4f, 4f);
            _nameText.rectTransform.sizeDelta = new Vector2(0f, 36f);

            // EXP bar
            var exp = NewRect("PlayerEXP", _canvas);
            Anchor(exp, new Vector2(0f, 1f), new Vector2(40f + 260f, -96f), new Vector2(520f, 18f));
            var expBg = exp.gameObject.AddComponent<Image>();
            expBg.sprite = PlaceholderSprites.White;
            expBg.color = new Color(0f, 0f, 0f, 0.6f);
            _expFill = FillBar("Fill", exp, new Color(0.95f, 0.8f, 0.3f), 2f);
            _expText = NewText("Text", exp, 16, TextAnchor.MiddleCenter);
            Stretch(_expText.rectTransform);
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

        private void BuildMenuButtons()
        {
            var stat = NewButton(_canvas, "StatButton", "스탯", 28, new Color(0.15f, 0.17f, 0.22f, 0.85f),
                () => _statPanel.SetOpen(!_statPanel.IsOpen));
            Anchor(stat.background.rectTransform, new Vector2(0f, 1f), new Vector2(40f + 75f, -150f), new Vector2(150f, 58f));
            stat.label.supportRichText = true;
            _statButtonText = stat.label;

            var cls = NewButton(_canvas, "ClassButton", "직업", 28, new Color(0.15f, 0.17f, 0.22f, 0.85f),
                () => _classPanel.SetOpen(!_classPanel.IsOpen));
            Anchor(cls.background.rectTransform, new Vector2(0f, 1f), new Vector2(40f + 75f + 165f, -150f), new Vector2(150f, 58f));

            var raid = NewButton(_canvas, "RaidButton", "레이드", 28, new Color(0.32f, 0.18f, 0.42f, 0.9f),
                () => _raidPanel.SetOpen(!_raidPanel.IsOpen));
            Anchor(raid.background.rectTransform, new Vector2(0f, 1f), new Vector2(40f + 75f + 495f, -150f), new Vector2(150f, 58f));

            var settings = NewButton(_canvas, "SettingsButton", "설정", 28, new Color(0.15f, 0.17f, 0.22f, 0.85f),
                () => _settingsPanel.SetOpen(!_settingsPanel.IsOpen));
            Anchor(settings.background.rectTransform, new Vector2(0f, 1f), new Vector2(40f + 75f + 660f, -150f), new Vector2(150f, 58f));

            var bag = NewButton(_canvas, "BagButton", "가방", 28, new Color(0.15f, 0.17f, 0.22f, 0.85f),
                () => _inventoryPanel.SetOpen(!_inventoryPanel.IsOpen));
            Anchor(bag.background.rectTransform, new Vector2(0f, 1f), new Vector2(40f + 75f + 330f, -150f), new Vector2(150f, 58f));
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
            var b = NewButton(_canvas, "AutoCombatToggle", "", 30, Color.white, () => GameSettings.AutoCombat = !GameSettings.AutoCombat);
            Anchor(b.background.rectTransform, new Vector2(1f, 0f), AutoTogglePos, new Vector2(170f, 64f));
            _autoBg = b.background;
            _autoText = b.label;
            RefreshAutoCombatToggle(GameSettings.AutoCombat);
        }

        private void BuildSkillButtons()
        {
            for (int i = _skillRoot.childCount - 1; i >= 0; i--) Destroy(_skillRoot.GetChild(i).gameObject);

            var skills = _caster.Skills;
            _buttons = new SkillButtonView[skills.Count];
            for (int i = 0; i < skills.Count; i++)
            {
                int slot = i;
                var skill = skills[i];
                var rt = NewRect($"Skill{i + 1}", _skillRoot);
                Vector2 pos = i < SkillPositions.Length ? SkillPositions[i] : new Vector2(-200f - 180f * i, 150f);
                float size = i < SkillSizes.Length ? SkillSizes[i] : 160f;
                Anchor(rt, new Vector2(1f, 0f), pos, new Vector2(size, size));

                var bg = rt.gameObject.AddComponent<Image>();
                bg.sprite = PlaceholderSprites.SoftCircle;
                bg.color = Color.Lerp(skill.EffectColor, Color.black, 0.35f);
                var button = rt.gameObject.AddComponent<Button>();
                button.targetGraphic = bg;
                button.onClick.AddListener(() => _caster.TryCast(slot));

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
                key.text = (i + 1).ToString();
                key.color = new Color(1f, 1f, 1f, 0.6f);

                _buttons[i] = new SkillButtonView
                {
                    Cooldown = cdImg, Timer = timer, Flash = flashImg, Lock = lockImg, LockText = lockText, Label = label,
                };
            }
        }
    }
}
