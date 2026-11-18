using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace ProjectJ.UI
{
    /// <summary>
    /// Phase 1 mobile HUD built from code: virtual joystick (left), basic-attack button + 3 skill buttons with
    /// cooldown sweep (right), auto-combat toggle, combo pips, player HP bar. Placeholder visuals; replaced by designed UI later.
    /// </summary>
    public sealed class PrototypeHud : MonoBehaviour
    {
        private static readonly Vector2 ReferenceResolution = new Vector2(1920f, 1080f);

        private sealed class SkillButtonView
        {
            public Image Cooldown;
            public Text Timer;
            public Image Flash;
            public float FlashUntil;
        }

        private Font _font;
        private RectTransform _canvas;
        private SkillButtonView[] _buttons = new SkillButtonView[0];
        private Image _hpFill;
        private Text _hpText, _comboText, _autoText;
        private Image _autoBg, _attackBg;
        private PlayerController _controller;
        private SkillCaster _caster;
        private Combatant _player;

        private void Awake()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            EnsureEventSystem();
            BuildCanvas();
            BuildJoystick();
            BuildPlayerHealth();
            BuildAutoCombatToggle();
            BuildAttackButton();
        }

        private void OnEnable()
        {
            PrototypeBootstrap.PlayerSpawned += Bind;
            GameSettings.AutoCombatChanged += RefreshAutoCombatToggle;
            RefreshAutoCombatToggle(GameSettings.AutoCombat);
        }

        private void OnDisable()
        {
            PrototypeBootstrap.PlayerSpawned -= Bind;
            GameSettings.AutoCombatChanged -= RefreshAutoCombatToggle;
        }

        private void RefreshAutoCombatToggle(bool on)
        {
            if (_autoBg == null) return;
            _autoBg.color = on ? new Color(0.25f, 0.62f, 0.95f, 0.85f) : new Color(0.15f, 0.15f, 0.18f, 0.7f);
            _autoText.text = on ? "자동 ON" : "자동 OFF";
            _autoText.color = on ? Color.white : new Color(1f, 1f, 1f, 0.55f);
        }

        private void Start()
        {
            if (PrototypeBootstrap.Player != null) Bind(PrototypeBootstrap.Player);
        }

        private void Bind(PlayerController player)
        {
            if (_caster != null) return;
            _controller = player;
            _player = player.Self;
            _caster = player.GetComponent<SkillCaster>();
            BuildSkillButtons();
            _caster.CastAttempted += OnCastAttempted;
        }

        private void OnDestroy()
        {
            if (_caster != null) _caster.CastAttempted -= OnCastAttempted;
        }

        private void OnCastAttempted(int slot, CastResult result)
        {
            if (slot < 0 || slot >= _buttons.Length) return;
            if (result == CastResult.NoTarget || result == CastResult.OnCooldown) _buttons[slot].FlashUntil = Time.time + 0.2f;
        }

        private void Update()
        {
            if (_player == null) return;

            _attackBg.color = _controller.IsAttackHeld ? AttackPressedColor : AttackIdleColor;

            float hp = _player.HealthFraction;
            _hpFill.fillAmount = hp;
            _hpText.text = _player.IsDead ? "쓰러짐 — 곧 부활" : $"{Mathf.CeilToInt(_player.Health)} / {Mathf.CeilToInt(_player.Stats.MaxHealth)}";

            for (int i = 0; i < _buttons.Length; i++)
            {
                var b = _buttons[i];
                float frac = _caster.CooldownFraction(i);
                b.Cooldown.fillAmount = frac;
                float remaining = _caster.CooldownRemaining(i);
                b.Timer.text = remaining > 0.05f ? remaining.ToString(remaining < 1f ? "0.0" : "0") : "";
                b.Flash.enabled = Time.time < b.FlashUntil;
            }

            int stage = _caster.ComboStage;
            int max = _caster.Combo.MaxStage;
            var sb = new System.Text.StringBuilder("콤보 ");
            for (int i = 0; i < max; i++) sb.Append(i < stage ? '●' : '○');
            _comboText.text = sb.ToString();
            _comboText.color = stage >= max ? new Color(1f, 0.55f, 0.7f) : Color.white;
        }

        // ---------- construction ----------

        // Right-bottom cluster layout (anchor = bottom-right corner, reference 1920x1080):
        // basic attack in the corner, skills arced around it, toggle + combo label above.
        private static readonly Vector2 AttackPos = new Vector2(-170f, 170f);
        private const float AttackSize = 220f;
        private static readonly Vector2[] SkillPositions = { new Vector2(-430f, 130f), new Vector2(-400f, 330f), new Vector2(-200f, 400f) };
        private static readonly float[] SkillSizes = { 160f, 160f, 180f };
        private static readonly Vector2 AutoTogglePos = new Vector2(-200f, 550f);
        private static readonly Vector2 ComboPos = new Vector2(-440f, 450f);
        private static readonly Color AttackIdleColor = new Color(0.55f, 0.45f, 0.38f, 0.85f);
        private static readonly Color AttackPressedColor = new Color(0.95f, 0.75f, 0.45f, 0.95f);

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

        private void BuildPlayerHealth()
        {
            var frame = NewRect("PlayerHP", _canvas);
            Anchor(frame, new Vector2(0f, 1f), new Vector2(40f + 260f, -60f), new Vector2(520f, 44f));
            var bg = frame.gameObject.AddComponent<Image>();
            bg.sprite = PlaceholderSprites.White;
            bg.color = new Color(0f, 0f, 0f, 0.6f);

            var fill = NewRect("Fill", frame);
            Stretch(fill, 4f);
            _hpFill = fill.gameObject.AddComponent<Image>();
            _hpFill.sprite = PlaceholderSprites.White;
            _hpFill.type = Image.Type.Filled;
            _hpFill.fillMethod = Image.FillMethod.Horizontal;
            _hpFill.color = new Color(0.35f, 0.85f, 0.4f);

            _hpText = NewText("Text", frame, 26, TextAnchor.MiddleCenter);
            Stretch(_hpText.rectTransform);

            var name = NewText("Name", frame, 26, TextAnchor.LowerLeft);
            name.rectTransform.anchorMin = new Vector2(0f, 1f);
            name.rectTransform.anchorMax = new Vector2(1f, 1f);
            name.rectTransform.pivot = new Vector2(0f, 0f);
            name.rectTransform.anchoredPosition = new Vector2(4f, 4f);
            name.rectTransform.sizeDelta = new Vector2(0f, 36f);
            name.text = "Lv.1 칼날무희";
        }

        private void BuildAutoCombatToggle()
        {
            // Above the skill cluster (see layout constants).
            var rt = NewRect("AutoCombatToggle", _canvas);
            Anchor(rt, new Vector2(1f, 0f), AutoTogglePos, new Vector2(170f, 64f));
            _autoBg = rt.gameObject.AddComponent<Image>();
            _autoBg.sprite = PlaceholderSprites.White;
            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = _autoBg;
            button.onClick.AddListener(() => GameSettings.AutoCombat = !GameSettings.AutoCombat);

            _autoText = NewText("Label", rt, 30, TextAnchor.MiddleCenter);
            Stretch(_autoText.rectTransform);
            AddOutline(_autoText);
            RefreshAutoCombatToggle(GameSettings.AutoCombat);
        }

        private void BuildSkillButtons()
        {
            var skills = _caster.Skills;
            _buttons = new SkillButtonView[skills.Count];
            for (int i = 0; i < skills.Count; i++)
            {
                int slot = i;
                var skill = skills[i];
                var rt = NewRect($"Skill{i + 1}", _canvas);
                Vector2 pos = i < SkillPositions.Length ? SkillPositions[i] : new Vector2(-200f - 180f * i, 150f);
                float size = i < SkillSizes.Length ? SkillSizes[i] : 160f;
                Anchor(rt, new Vector2(1f, 0f), pos, new Vector2(size, size));

                var bg = rt.gameObject.AddComponent<Image>();
                bg.sprite = PlaceholderSprites.SoftCircle;
                bg.color = Color.Lerp(skill.EffectColor, Color.black, 0.35f);
                var button = rt.gameObject.AddComponent<Button>();
                button.targetGraphic = bg;
                button.onClick.AddListener(() => _caster.TryCast(slot));

                var label = NewText("Label", rt, size > 170f ? 32 : 28, TextAnchor.MiddleCenter);
                Stretch(label.rectTransform);
                label.text = skill.DisplayName;
                AddOutline(label);

                var cd = NewRect("Cooldown", rt);
                Stretch(cd);
                var cdImg = cd.gameObject.AddComponent<Image>();
                cdImg.sprite = PlaceholderSprites.SoftCircle;
                cdImg.color = new Color(0f, 0f, 0f, 0.65f);
                cdImg.type = Image.Type.Filled;
                cdImg.fillMethod = Image.FillMethod.Radial360;
                cdImg.fillOrigin = (int)Image.Origin360.Top;
                cdImg.fillClockwise = false;
                cdImg.raycastTarget = false;

                var timer = NewText("Timer", rt, 44, TextAnchor.MiddleCenter);
                Stretch(timer.rectTransform);
                AddOutline(timer);

                var flash = NewRect("Flash", rt);
                Stretch(flash);
                var flashImg = flash.gameObject.AddComponent<Image>();
                flashImg.sprite = PlaceholderSprites.SoftCircle;
                flashImg.color = new Color(1f, 0.2f, 0.2f, 0.35f);
                flashImg.raycastTarget = false;
                flashImg.enabled = false;

                var key = NewText("Key", rt, 22, TextAnchor.LowerCenter);
                Stretch(key.rectTransform);
                key.rectTransform.anchoredPosition = new Vector2(0f, -30f);
                key.text = (i + 1).ToString();
                key.color = new Color(1f, 1f, 1f, 0.6f);

                _buttons[i] = new SkillButtonView { Cooldown = cdImg, Timer = timer, Flash = flashImg };
            }

            _comboText = NewText("Combo", _canvas, 40, TextAnchor.MiddleCenter);
            Anchor(_comboText.rectTransform, new Vector2(1f, 0f), ComboPos, new Vector2(280f, 60f));
            AddOutline(_comboText);
        }

        // ---------- helpers ----------

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        private static void Anchor(RectTransform rt, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
        }

        private static void Stretch(RectTransform rt, float inset = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
        }

        private Text NewText(string name, Transform parent, int size, TextAnchor align)
        {
            var rt = NewRect(name, parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = _font;
            t.fontSize = size;
            t.alignment = align;
            t.color = Color.white;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        private static void AddOutline(Text t)
        {
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.8f);
            o.effectDistance = new Vector2(2f, -2f);
        }
    }
}
