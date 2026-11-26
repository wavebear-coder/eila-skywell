using System;
using System.Collections.Generic;
using ProjectJ.Core.Detection;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static ProjectJ.UI.HudKit;

namespace ProjectJ.UI
{
    /// <summary>Tap / hold on one graphic: a short tap fires <see cref="Tapped"/>, holding <see cref="HoldSeconds"/> fires <see cref="Held"/> (and no tap).</summary>
    public sealed class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public const float HoldSeconds = 0.6f;
        public Action Tapped, Held;
        private bool _down, _fired;
        private float _downAt;

        public void OnPointerDown(PointerEventData e)
        {
            _down = true;
            _fired = false;
            _downAt = Time.unscaledTime;
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (_down && !_fired) Tapped?.Invoke();
            _down = false;
        }

        public void OnPointerExit(PointerEventData e) => _down = false;

        private void Update()
        {
            if (!_down || _fired || Time.unscaledTime - _downAt < HoldSeconds) return;
            _fired = true;
            Held?.Invoke();
        }
    }

    /// <summary>
    /// 근처 탐지: a 2 × 5 list of the nearest 10 things, docked left of the minimap. The 탐지 button: tap = 자동 ON/OFF
    /// (자동) or re-scan (수동); hold = choose 자동 / 수동. 자동 re-scans every 3 s. Kinds can be excluded in 설정 ▸ 탐지 항목.
    /// </summary>
    internal sealed class DetectionPanel
    {
        private const float Width = 420f, HeaderHeight = 52f, CellHeight = 48f, Gap = 4f;
        /// <summary>Right edge: right next to the minimap frame (306 wide, centred 180 from the screen edge → left edge at 333).</summary>
        private const float RightInset = 333f + 6f;
        /// <summary>Top edge: level with the minimap frame's top (27 from the screen top).</summary>
        private const float TopInset = 27f + HudTop.IconRowHeight; // under the top-right icon row

        private readonly GameObject _root, _modePopup;
        private readonly Image _buttonBg, _autoChoiceBg, _manualChoiceBg;
        private readonly Text _buttonLabel, _status;
        private readonly Image[] _cells = new Image[DetectRules.MaxEntries];
        private readonly Image[] _tags = new Image[DetectRules.MaxEntries];
        private readonly Text[] _names = new Text[DetectRules.MaxEntries];
        private readonly Text[] _dists = new Text[DetectRules.MaxEntries];
        private readonly DetectScanner _scanner;
        private readonly Action<string, Color> _toast;
        private List<DetectEntry> _entries = new List<DetectEntry>();
        private float _nextLabelRefresh;
        private PlayerController _player;
        private object _selected;

        public DetectionPanel(RectTransform canvas, Action<string, Color> toast = null)
        {
            _toast = toast;
            _scanner = new DetectScanner(GameSettings.DetectMode, GameSettings.DetectAutoOn);
            GameSettings.DetectFilterChanged += _scanner.ScanNow;

            float height = HeaderHeight + Gap + DetectRules.MaxEntries / 2 * (CellHeight + Gap);
            var bg = NewImage("Detection", canvas, new Color(0.05f, 0.07f, 0.09f, 0.6f));
            var rt = bg.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-RightInset, -TopInset);
            rt.sizeDelta = new Vector2(Width, height);
            bg.raycastTarget = false;
            _root = bg.gameObject;
            _root.AddComponent<Canvas>(); // labels change every few frames: rebuild only this panel
            _root.AddComponent<GraphicRaycaster>();

            // Header: [탐지 · 자동 ON] button + status.
            _buttonBg = NewImage("DetectButton", _root.transform, Color.white);
            var brt = _buttonBg.rectTransform;
            brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(0f, 1f);
            brt.anchoredPosition = new Vector2(0f, 0f);
            brt.sizeDelta = new Vector2(200f, HeaderHeight);
            _buttonLabel = NewText("Label", _buttonBg.transform, 22, TextAnchor.MiddleCenter);
            Stretch(_buttonLabel.rectTransform);
            _buttonLabel.supportRichText = true;
            AddOutline(_buttonLabel);
            var hold = _buttonBg.gameObject.AddComponent<HoldButton>();
            hold.Tapped = OnTap;
            hold.Held = () => SetModePopup(true);

            _status = NewText("Status", _root.transform, 18, TextAnchor.MiddleRight);
            var srt = _status.rectTransform;
            srt.anchorMin = srt.anchorMax = srt.pivot = new Vector2(1f, 1f);
            srt.anchoredPosition = new Vector2(-8f, 0f);
            srt.sizeDelta = new Vector2(Width - 215f, HeaderHeight);
            _status.color = new Color(1f, 1f, 1f, 0.75f);
            _status.supportRichText = true;
            AddOutline(_status);

            float cellW = (Width - Gap) / 2f;
            for (int i = 0; i < DetectRules.MaxEntries; i++)
            {
                int col = i % 2, row = i / 2;
                var cell = NewImage("Cell" + i, _root.transform, new Color(0.1f, 0.12f, 0.16f, 0.85f));
                var crt = cell.rectTransform;
                crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(0f, 1f);
                crt.anchoredPosition = new Vector2(col * (cellW + Gap), -(HeaderHeight + Gap + row * (CellHeight + Gap)));
                crt.sizeDelta = new Vector2(cellW, CellHeight);
                _cells[i] = cell;
                int index = i;
                var cellButton = cell.gameObject.AddComponent<Button>();
                cellButton.transition = Selectable.Transition.None;
                cellButton.onClick.AddListener(() => OnCellTapped(index));

                var tag = NewImage("Kind", cell.transform, Color.white);
                var trt = tag.rectTransform;
                trt.anchorMin = new Vector2(0f, 0f);
                trt.anchorMax = new Vector2(0f, 1f);
                trt.pivot = new Vector2(0f, 0.5f);
                trt.anchoredPosition = Vector2.zero;
                trt.sizeDelta = new Vector2(7f, 0f);
                tag.raycastTarget = false;
                _tags[i] = tag;

                var name = NewText("Name", cell.transform, 20, TextAnchor.MiddleLeft);
                var nrt = name.rectTransform;
                nrt.anchorMin = Vector2.zero;
                nrt.anchorMax = Vector2.one;
                nrt.offsetMin = new Vector2(14f, 0f);
                nrt.offsetMax = new Vector2(-58f, 0f);
                name.horizontalOverflow = HorizontalWrapMode.Wrap;
                name.verticalOverflow = VerticalWrapMode.Truncate;
                name.resizeTextForBestFit = true;
                name.resizeTextMinSize = 13;
                name.resizeTextMaxSize = 18;
                AddOutline(name);
                _names[i] = name;

                var dist = NewText("Dist", cell.transform, 18, TextAnchor.MiddleRight);
                var drt = dist.rectTransform;
                drt.anchorMin = new Vector2(1f, 0f);
                drt.anchorMax = new Vector2(1f, 1f);
                drt.pivot = new Vector2(1f, 0.5f);
                drt.anchoredPosition = new Vector2(-6f, 0f);
                drt.sizeDelta = new Vector2(56f, 0f);
                dist.color = new Color(1f, 1f, 1f, 0.75f);
                AddOutline(dist);
                _dists[i] = dist;
            }

            // Hold → 자동 / 수동 choice, just below the panel.
            var popup = NewImage("DetectMode", _root.transform, new Color(0.08f, 0.09f, 0.12f, 0.97f));
            var prt = popup.rectTransform;
            prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(0f, 1f);
            prt.anchoredPosition = new Vector2(0f, -HeaderHeight - 4f);
            prt.sizeDelta = new Vector2(Width, 190f);
            _modePopup = popup.gameObject;
            var caption = NewText("Caption", popup.transform, 22, TextAnchor.MiddleCenter);
            Anchor(caption.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(Width, 36f));
            caption.text = "탐지 방식";
            caption.color = new Color(1f, 0.92f, 0.65f);
            var auto = NewButton(popup.transform, "DetectAuto", "자동 탐지\n<size=15>3초마다 · 탭: ON/OFF</size>", 22, Color.white,
                () => ChooseMode(DetectMode.Auto));
            Anchor(auto.background.rectTransform, new Vector2(0.5f, 1f), new Vector2(-104f, -92f), new Vector2(196f, 80f));
            auto.label.supportRichText = true;
            _autoChoiceBg = auto.background;
            var manual = NewButton(popup.transform, "DetectManual", "수동 탐지\n<size=15>탭할 때마다 재탐지</size>", 22, Color.white,
                () => ChooseMode(DetectMode.Manual));
            Anchor(manual.background.rectTransform, new Vector2(0.5f, 1f), new Vector2(104f, -92f), new Vector2(196f, 80f));
            manual.label.supportRichText = true;
            _manualChoiceBg = manual.background;
            var close = NewButton(popup.transform, "DetectModeClose", "닫기", 20, new Color(0.3f, 0.3f, 0.35f), () => SetModePopup(false));
            Anchor(close.background.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(120f, 36f));
            _modePopup.SetActive(false);

            RefreshButton();
            Draw();
        }

        public bool IsModePopupOpen => _modePopup.activeSelf;
        public DetectMode Mode => _scanner.Mode;
        public bool AutoOn => _scanner.AutoOn;
        public IReadOnlyList<DetectEntry> Entries => _entries;

        private void OnTap()
        {
            if (IsModePopupOpen)
            {
                SetModePopup(false);
                return;
            }
            if (_scanner.Mode == DetectMode.Manual)
            {
                _scanner.ScanNow();
            }
            else
            {
                bool on = !_scanner.AutoOn;
                _scanner.SetAutoOn(on);
                GameSettings.DetectAutoOn = on;
                _toast?.Invoke(on ? "자동 탐지 ON (3초마다)" : "자동 탐지 OFF", new Color(0.6f, 0.9f, 1f));
            }
            RefreshButton();
        }

        private void ChooseMode(DetectMode mode)
        {
            _scanner.SetMode(mode);
            GameSettings.DetectMode = mode;
            if (mode == DetectMode.Auto) GameSettings.DetectAutoOn = true;
            SetModePopup(false);
            RefreshButton();
            _toast?.Invoke(mode == DetectMode.Auto ? "자동 탐지 (3초마다 재탐지)" : "수동 탐지 (탭하면 재탐지)", new Color(0.6f, 0.9f, 1f));
        }

        private void SetModePopup(bool open)
        {
            _modePopup.SetActive(open);
            if (!open) return;
            _modePopup.transform.SetAsLastSibling();
            var on = new Color(0.25f, 0.62f, 0.95f, 0.95f);
            var off = new Color(0.22f, 0.24f, 0.3f, 0.95f);
            _autoChoiceBg.color = _scanner.Mode == DetectMode.Auto ? on : off;
            _manualChoiceBg.color = _scanner.Mode == DetectMode.Manual ? on : off;
        }

        private void RefreshButton()
        {
            if (_scanner.Mode == DetectMode.Manual)
            {
                _buttonBg.color = new Color(0.85f, 0.6f, 0.2f, 0.95f);
                _buttonLabel.text = "탐지 · 수동\n<size=14>탭: 재탐지 · 꾹: 방식</size>";
            }
            else
            {
                _buttonBg.color = _scanner.AutoOn ? new Color(0.25f, 0.62f, 0.95f, 0.95f) : new Color(0.22f, 0.24f, 0.3f, 0.95f);
                _buttonLabel.text = (_scanner.AutoOn ? "탐지 · 자동 ON" : "탐지 · 자동 OFF") + "\n<size=14>탭: ON/OFF · 꾹: 방식</size>";
            }
        }

        /// <summary>Call every frame. Hidden when <paramref name="visible"/> is false (raids, no player).</summary>
        public void Tick(PlayerController player, bool visible)
        {
            visible &= player != null;
            _player = player;
            if (_root.activeSelf != visible) _root.SetActive(visible);
            if (!visible) return;

            if (_scanner.ShouldScan(Time.unscaledTime))
            {
                _entries = NearbyDetector.Scan(player.Self);
                Draw();
                return;
            }
            if (!_scanner.Active && _entries.Count > 0)
            {
                _entries.Clear();
                Draw();
                return;
            }
            // Distances follow the targets between scans (order stays until the next scan).
            if (Time.unscaledTime >= _nextLabelRefresh)
            {
                _nextLabelRefresh = Time.unscaledTime + 0.25f;
                UpdateDistances(player.transform.position);
                Highlight();
            }
        }

        /// <summary>
        /// 칸 탭: an enemy (몬스터 · 보스 · 적대 플레이어) becomes the 지정 대상 and is chased + attacked;
        /// anyone else (NPC · 동료 · 호의 플레이어) is walked to.
        /// </summary>
        private void OnCellTapped(int index)
        {
            if (_player == null || index >= _entries.Count) return;
            var e = _entries[index];
            var src = e.Source as Component;
            var c = src as Combatant;
            if (src == null || (c != null && c.IsDead))
            {
                _toast?.Invoke($"{e.Name}: 이미 사라졌습니다", new Color(1f, 0.6f, 0.5f));
                return;
            }
            bool enemy = e.Kind == DetectKind.Monster || e.Kind == DetectKind.Boss || e.Kind == DetectKind.HostilePlayer;
            if (enemy && c != null)
            {
                if (!_player.Engage(c))
                {
                    _toast?.Invoke($"{e.Name}: 지금은 공격할 수 없습니다", new Color(1f, 0.6f, 0.5f));
                    return;
                }
                _selected = c;
                _toast?.Invoke($"대상 지정: {e.Name}", new Color(1f, 0.8f, 0.5f));
            }
            else
            {
                Vector3 from = _player.transform.position, to = src.transform.position;
                Vector3 dir = to - from;
                dir.y = 0f;
                float d = dir.magnitude;
                if (d <= 2f)
                {
                    _toast?.Invoke($"{e.Name}: 바로 옆에 있습니다", new Color(0.6f, 0.9f, 1f));
                    return;
                }
                _player.ClearEngage();
                _player.BeginTravel(new[] { to - dir / d * 1.5f }, e.Name);
                _selected = src;
                _toast?.Invoke($"{e.Name}에게 이동", new Color(0.6f, 0.9f, 1f));
            }
            Highlight();
        }

        /// <summary>The 지정 대상 / 이동 대상 cell gets a brighter background.</summary>
        private void Highlight()
        {
            object current = _player != null && _player.EngageTarget != null ? _player.EngageTarget
                : _player != null && _player.IsTraveling ? _selected : null;
            if (current == null) _selected = null;
            for (int i = 0; i < DetectRules.MaxEntries; i++)
            {
                if (i >= _entries.Count) continue;
                bool sel = current != null && ReferenceEquals(_entries[i].Source, current);
                _cells[i].color = sel ? new Color(0.45f, 0.32f, 0.12f, 0.95f) : new Color(0.1f, 0.12f, 0.16f, 0.85f);
            }
        }

        private void Draw()
        {
            int count = _entries.Count;
            for (int i = 0; i < DetectRules.MaxEntries; i++)
            {
                bool has = i < count;
                _tags[i].enabled = has;
                if (!has)
                {
                    _names[i].text = "";
                    _dists[i].text = "";
                    _cells[i].color = new Color(0.1f, 0.12f, 0.16f, 0.5f);
                    continue;
                }
                var e = _entries[i];
                _tags[i].color = KindColor(e.Kind);
                _names[i].text = e.Name;
                _names[i].color = Color.Lerp(KindColor(e.Kind), Color.white, 0.55f);
                _dists[i].text = $"{e.Distance:0}m";
                _cells[i].color = new Color(0.1f, 0.12f, 0.16f, 0.85f);
            }
            Highlight();
            if (!_scanner.Active) _status.text = "자동 탐지 꺼짐";
            else _status.text = count == 0 ? $"반경 {DetectRules.Range:0}m · 없음" : $"반경 {DetectRules.Range:0}m · {count}개";
        }

        private void UpdateDistances(Vector3 origin)
        {
            for (int i = 0; i < _entries.Count && i < DetectRules.MaxEntries; i++)
            {
                var src = _entries[i].Source as Component;
                var c = src as Combatant;
                bool gone = src == null || (c != null && c.IsDead);
                if (gone)
                {
                    _dists[i].text = "-";
                    _names[i].color = new Color(0.6f, 0.6f, 0.6f, 0.7f);
                    continue;
                }
                Vector3 p = src.transform.position;
                float d = Mathf.Sqrt((p.x - origin.x) * (p.x - origin.x) + (p.z - origin.z) * (p.z - origin.z));
                _dists[i].text = $"{d:0}m";
            }
        }

        public static Color KindColor(DetectKind kind)
        {
            switch (kind)
            {
                case DetectKind.Monster: return new Color(1f, 0.35f, 0.3f);
                case DetectKind.Boss: return new Color(1f, 0.2f, 0.6f);
                case DetectKind.HostilePlayer: return new Color(1f, 0.55f, 0.1f);
                case DetectKind.FriendlyPlayer: return new Color(0.45f, 0.9f, 0.45f);
                case DetectKind.Companion: return new Color(0.4f, 0.75f, 1f);
                default: return new Color(1f, 0.85f, 0.4f);
            }
        }
    }
}
