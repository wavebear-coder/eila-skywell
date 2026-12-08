using System.Collections.Generic;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.UI;
using static ProjectJ.UI.HudKit;

namespace ProjectJ.UI
{
    /// <summary>
    /// One clipped map drawing: ground, named areas (town / hunting grounds), unit dots and the player arrow.
    /// Rotated with the camera yaw so "up" on the map is "up" on screen (quarter view).
    /// </summary>
    internal sealed class MapView
    {
        private static readonly Color GroundColor = new Color(0.32f, 0.4f, 0.26f, 0.95f);
        private static readonly Color MonsterColor = new Color(1f, 0.35f, 0.3f);
        private static readonly Color BossColor = new Color(1f, 0.2f, 0.6f);
        private static readonly Color AllyColor = new Color(0.4f, 0.75f, 1f);
        private static readonly Color RivalColor = new Color(1f, 0.55f, 0.1f);

        private readonly RectTransform _rotor, _content, _static, _dots;
        private readonly Image _player;
        private readonly Text _north;
        private readonly float _dotSize;
        private readonly List<Image> _dotPool = new List<Image>();
        private readonly List<RectTransform> _labels = new List<RectTransform>();
        private float _scale;
        private bool _built;

        public RectTransform Root { get; }
        /// <summary>North stays up instead of turning with the camera (the world map: the whole continent fits better).</summary>
        public bool NorthUp;
        /// <summary>UI units per metre.</summary>
        public float Scale => _scale;

        public MapView(Transform parent, string name, Vector2 size, float scale, float dotSize)
        {
            _scale = scale;
            _dotSize = dotSize;
            var bg = NewImage(name, parent, new Color(0.05f, 0.07f, 0.09f, 0.75f));
            Root = bg.rectTransform;
            Root.sizeDelta = size;
            bg.gameObject.AddComponent<RectMask2D>();

            _rotor = NewRect("Rotor", Root);
            _rotor.anchorMin = _rotor.anchorMax = new Vector2(0.5f, 0.5f);
            _rotor.sizeDelta = Vector2.zero;
            _content = NewRect("Content", _rotor);
            _content.anchorMin = _content.anchorMax = new Vector2(0.5f, 0.5f);
            _content.sizeDelta = Vector2.zero;
            _static = NewRect("Areas", _content);
            _dots = NewRect("Dots", _content);

            _player = NewImage("Player", _content, Color.white, PlaceholderSprites.Arrow);
            _player.raycastTarget = false;
            _player.rectTransform.sizeDelta = Vector2.one * dotSize * 2.4f;

            _north = NewText("North", _rotor, Mathf.RoundToInt(dotSize * 2.2f), TextAnchor.MiddleCenter);
            _north.text = "N";
            _north.color = new Color(1f, 0.9f, 0.6f);
            AddOutline(_north);
            _north.rectTransform.sizeDelta = new Vector2(40f, 40f);
            _north.rectTransform.anchoredPosition = new Vector2(0f, Mathf.Min(size.x, size.y) * 0.5f - dotSize * 2f);
        }

        public bool IsBuilt => _built;

        /// <summary>The next <see cref="Build"/> call is wanted again (the scale is about to change).</summary>
        public void Invalidate() => _built = false;

        private Image _highlight;
        private RectTransform _popup;
        private Text _popupText, _instantLabel;
        private System.Action _popupAction, _instantAction;
        private GameObject _instantButton;
        private RectTransform _moveRect;
        private const float PopupWidth = 520f, PopupHeight = 160f;

        /// <summary>
        /// Small panel standing just above <paramref name="area"/> on screen (kept upright like the labels) with
        /// <paramref name="text"/>, a "걸어서 이동" button (<paramref name="onMove"/>) and — when <paramref name="onInstant"/>
        /// is given — a "즉시 이동" button labelled <paramref name="instantLabel"/>.
        /// </summary>
        public void ShowPopup(MapArea area, string text, System.Action onMove, System.Action onInstant = null, string instantLabel = null)
        {
            if (_popup == null)
            {
                var bg = NewImage("Popup", _content, new Color(0.08f, 0.09f, 0.12f, 0.94f));
                _popup = bg.rectTransform;
                _popup.anchorMin = _popup.anchorMax = new Vector2(0.5f, 0.5f);
                _popup.sizeDelta = new Vector2(PopupWidth, PopupHeight);
                _popupText = NewText("Text", _popup, 26, TextAnchor.MiddleCenter);
                _popupText.rectTransform.anchorMin = new Vector2(0f, 0.5f);
                _popupText.rectTransform.anchorMax = new Vector2(1f, 1f);
                _popupText.rectTransform.offsetMin = new Vector2(12f, 0f);
                _popupText.rectTransform.offsetMax = new Vector2(-12f, -6f);
                AddOutline(_popupText);
                var move = NewButton(_popup, "Move", "걸어서 이동", 26, new Color(0.25f, 0.55f, 0.95f, 0.95f), () => _popupAction?.Invoke());
                _moveRect = move.background.rectTransform;
                _moveRect.anchorMin = _moveRect.anchorMax = new Vector2(0.5f, 0f);
                _moveRect.pivot = new Vector2(0.5f, 0f);
                _moveRect.sizeDelta = new Vector2(210f, 60f);
                var instant = NewButton(_popup, "Instant", "", 24, new Color(0.85f, 0.6f, 0.2f, 0.95f), () => _instantAction?.Invoke());
                var irt = instant.background.rectTransform;
                irt.anchorMin = irt.anchorMax = new Vector2(0.5f, 0f);
                irt.pivot = new Vector2(0.5f, 0f);
                irt.anchoredPosition = new Vector2(115f, 12f);
                irt.sizeDelta = new Vector2(230f, 60f);
                instant.label.supportRichText = true;
                _instantLabel = instant.label;
                _instantButton = instant.background.gameObject;
                _labels.Add(_popup);
            }
            _popupAction = onMove;
            _instantAction = onInstant;
            _popupText.text = text;
            bool instantOn = onInstant != null;
            _instantButton.SetActive(instantOn);
            if (instantOn) _instantLabel.text = instantLabel ?? "즉시 이동";
            _moveRect.anchoredPosition = new Vector2(instantOn ? -115f : 0f, 12f);
            // Pivot below the panel so it floats over the area's top edge whatever the map rotation.
            _popup.pivot = new Vector2(0.5f, -(area.Radius * _scale * 0.6f + 6f) / PopupHeight);
            _popup.anchoredPosition = new Vector2(area.Center.x, area.Center.z) * _scale;
            _popup.localRotation = Quaternion.Euler(0f, 0f, -_rotor.localEulerAngles.z);
            _popup.gameObject.SetActive(true);
            _popup.SetAsLastSibling();
        }

        public void HidePopup()
        {
            if (_popup != null) _popup.gameObject.SetActive(false);
            _popupAction = null;
            _instantAction = null;
        }

        /// <summary>Draws the static layer once the bootstrap (and its areas) exist. With <paramref name="onAreaTap"/>, areas
        /// that have a <see cref="MapArea.Detail"/> become tappable.</summary>
        public void Build(PrototypeBootstrap boot, float? fitScale = null, System.Action<MapArea> onAreaTap = null)
        {
            if (fitScale.HasValue) _scale = fitScale.Value;
            foreach (Transform child in _static) Object.Destroy(child.gameObject);
            _labels.Clear();
            if (_popup != null) _labels.Add(_popup);

            var w = boot.WorldRect;
            // The world layout isn't a rectangle (zone 1's square + the strip of zones 2~4).
            var lands = w == HuntingGrounds.WorldRect ? new[] { HuntingGrounds.Zone1Rect, HuntingGrounds.EastLand } : new[] { w };
            foreach (var land in lands)
            {
                var ground = NewImage("Ground", _static, GroundColor);
                ground.raycastTarget = false;
                Place(ground.rectTransform, new Vector3(land.center.x, 0f, land.center.y), new Vector2(land.width, land.height));
            }

            var areas = boot.MapAreas();
            // Rings first, each "cut" with ground colour, so smaller areas drawn later stay visible on top.
            foreach (var a in areas)
            {
                if (a.InnerRadius <= 0f) continue;
                Circle(a.Center, a.Radius, Fade(a.Color, 0.28f), PlaceholderSprites.Disc);
                Circle(a.Center, a.InnerRadius, GroundColor, PlaceholderSprites.Disc);
            }
            foreach (var a in areas)
            {
                if (a.InnerRadius > 0f) continue;
                var disc = Circle(a.Center, a.Radius, Fade(a.Color, a.Safe ? 0.45f : 0.3f), PlaceholderSprites.Disc);
                if (a.Safe) Circle(a.Center, a.Radius, a.Color, PlaceholderSprites.Ring);
                if (onAreaTap == null || a.Detail == null) continue;
                disc.raycastTarget = true;
                var area = a;
                var button = disc.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.onClick.AddListener(() => onAreaTap(area));
            }
            foreach (var a in areas)
            {
                // Ring labels sit on the band (east side); disc labels in the middle.
                Vector3 at = a.InnerRadius > 0f ? a.Center + new Vector3((a.Radius + a.InnerRadius) * 0.5f, 0f, 0f) : a.Center;
                // Spot labels shrink with the map so 90 of them stay readable; towns and region names stay larger.
                int size = a.Safe ? Mathf.RoundToInt(_dotSize * 1.6f)
                    : a.Radius > 0f ? Mathf.Clamp(Mathf.RoundToInt(a.Radius * _scale * 0.95f), 12, Mathf.RoundToInt(_dotSize * 1.7f))
                    : Mathf.RoundToInt(_dotSize * 1.5f);
                var label = NewText("Label", _static, size, TextAnchor.MiddleCenter);
                label.text = a.Name;
                label.color = a.Safe ? new Color(1f, 0.92f, 0.65f) : Color.Lerp(a.Color, Color.white, 0.45f);
                AddOutline(label);
                label.rectTransform.sizeDelta = new Vector2(300f, 40f);
                label.rectTransform.anchoredPosition = new Vector2(at.x, at.z) * _scale;
                _labels.Add(label.rectTransform);
            }
            _built = true;
        }

        private static Color Fade(Color c, float a) => new Color(c.r, c.g, c.b, a);

        /// <summary>Outlines one area (the tapped spot); null hides it.</summary>
        public void Highlight(MapArea? area)
        {
            if (_highlight == null)
            {
                _highlight = NewImage("Highlight", _content, Color.white, PlaceholderSprites.Ring);
                _highlight.raycastTarget = false;
            }
            _highlight.enabled = area.HasValue;
            if (!area.HasValue) return;
            Place(_highlight.rectTransform, area.Value.Center, Vector2.one * (area.Value.Radius * 2f + 3f));
            _highlight.transform.SetSiblingIndex(_dots.GetSiblingIndex()); // above areas, below dots
        }

        private Image Circle(Vector3 center, float radius, Color color, Sprite sprite)
        {
            var img = NewImage("Area", _static, color, sprite);
            img.raycastTarget = false;
            Place(img.rectTransform, center, Vector2.one * radius * 2f);
            return img;
        }

        private void Place(RectTransform rt, Vector3 world, Vector2 sizeMetres)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(world.x, world.z) * _scale;
            rt.sizeDelta = sizeMetres * _scale;
        }

        /// <summary>Centres the map on <paramref name="focus"/> and refreshes dots and the player arrow.</summary>
        public void Tick(Vector3 focus, PlayerController player, Combatant boss)
        {
            var cam = CameraFacing.Main;
            float yaw = cam != null && !NorthUp ? cam.transform.eulerAngles.y : 0f;
            _rotor.localRotation = Quaternion.Euler(0f, 0f, yaw);
            _content.anchoredPosition = -new Vector2(focus.x, focus.z) * _scale;
            var upright = Quaternion.Euler(0f, 0f, -yaw);
            foreach (var l in _labels) l.localRotation = upright;
            _north.rectTransform.localRotation = upright;

            int used = 0;
            var all = CombatantRegistry.Combatants;
            for (int i = 0; i < all.Count; i++)
            {
                var c = all[i];
                if (c == null || c.IsDead || (player != null && c == player.Self)) continue;
                var dot = used < _dotPool.Count ? _dotPool[used] : NewDot();
                used++;
                bool isBoss = c == boss;
                dot.color = c.Team == Team.Player ? AllyColor : c.Team == Team.Rival ? RivalColor : isBoss ? BossColor : MonsterColor;
                var rt = dot.rectTransform;
                rt.sizeDelta = Vector2.one * (isBoss ? _dotSize * 2.2f : _dotSize);
                Vector3 p = c.transform.position;
                rt.anchoredPosition = new Vector2(p.x, p.z) * _scale;
                if (!dot.enabled) dot.enabled = true;
            }
            for (int i = used; i < _dotPool.Count; i++) if (_dotPool[i].enabled) _dotPool[i].enabled = false;

            if (player != null)
            {
                Vector3 p = player.transform.position;
                _player.rectTransform.anchoredPosition = new Vector2(p.x, p.z) * _scale;
                Vector3 f = player.Self.Facing;
                _player.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg);
                _player.color = player.Self.IsDead ? new Color(1f, 1f, 1f, 0.4f) : Color.white;
                _player.transform.SetAsLastSibling();
            }
        }

        private Image NewDot()
        {
            var img = NewImage("Dot", _dots, Color.white, PlaceholderSprites.Disc);
            img.raycastTarget = false;
            img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            _dotPool.Add(img);
            return img;
        }
    }

    /// <summary>
    /// Top-right minimap (follows the player, ~35 m radius). Tap it for the world map (whole field, legend).
    /// Hidden during raids (the arena is a single room and the abandon button lives there).
    /// </summary>
    internal sealed class MiniMap
    {
        private const float MiniSize = HudTop.MapFrame - 6f;
        private const float MiniScale = 4.2f; // UI units per metre → ±36 m visible
        private static readonly Vector2 WorldMapSize = new Vector2(1400f, 820f);

        private readonly MapView _mini, _world;
        private readonly GameObject _miniRoot, _worldRoot;
        private readonly Text _coords, _spotInfo;

        public bool IsWorldMapOpen => _worldRoot.activeSelf;

        private readonly System.Action<string, Color> _toast;

        public MiniMap(RectTransform canvas, System.Action<string, Color> toast = null)
        {
            _toast = toast;
            // Minimap: thin frame + map + tap target.
            var frame = NewImage("MiniMapFrame", canvas, new Color(0.85f, 0.75f, 0.5f, 0.8f));
            Anchor(frame.rectTransform, new Vector2(1f, 1f), new Vector2(HudTop.MapX, HudTop.MapY), // top-right, right of the 과제 · 탐지 tabs
                Vector2.one * HudTop.MapFrame);
            _miniRoot = frame.gameObject;
            frame.gameObject.AddComponent<Canvas>(); // dots move every tick: rebuild only the map
            frame.gameObject.AddComponent<GraphicRaycaster>();
            _mini = new MapView(frame.transform, "MiniMap", Vector2.one * MiniSize, MiniScale, 9f);
            _mini.Root.anchorMin = _mini.Root.anchorMax = new Vector2(0.5f, 0.5f);
            _mini.Root.anchoredPosition = Vector2.zero;
            var tap = frame.gameObject.AddComponent<Button>();
            tap.targetGraphic = frame;
            tap.onClick.AddListener(() => SetWorldMapOpen(true));
            var hint = NewText("Hint", frame.transform, 20, TextAnchor.UpperRight);
            Anchor(hint.rectTransform, new Vector2(1f, 0f), new Vector2(-80f, 20f), new Vector2(150f, 30f)); // inside, bottom-right
            hint.text = "탭: 전체 지도";
            hint.color = new Color(1f, 1f, 1f, 0.7f);
            AddOutline(hint);

            // World map overlay.
            var dim = NewImage("WorldMap", canvas, new Color(0f, 0f, 0f, 0.6f));
            Stretch(dim.rectTransform);
            _worldRoot = dim.gameObject;
            var closeAll = dim.gameObject.AddComponent<Button>();
            closeAll.targetGraphic = dim;
            closeAll.onClick.AddListener(() => SetWorldMapOpen(false));

            _world = new MapView(dim.transform, "Map", WorldMapSize, 4f, 14f) { NorthUp = true };
            _world.Root.anchorMin = _world.Root.anchorMax = new Vector2(0.5f, 0.5f);
            _world.Root.anchoredPosition = new Vector2(0f, -10f);

            var title = NewText("Title", dim.transform, 40, TextAnchor.MiddleLeft);
            Anchor(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-WorldMapSize.x * 0.5f + 180f, WorldMapSize.y * 0.5f - 45f),
                new Vector2(300f, 60f)); // inside the map's top-left corner
            title.text = "지도";
            AddOutline(title);
            var close = NewButton(dim.transform, "WorldMapClose", "닫기", 30, new Color(0.5f, 0.3f, 0.3f), () => SetWorldMapOpen(false));
            Anchor(close.background.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(WorldMapSize.x * 0.5f - 90f, WorldMapSize.y * 0.5f - 45f),
                new Vector2(140f, 56f));

            var zoom = NewButton(dim.transform, "WorldMapZoom", "전체", 28, new Color(0.25f, 0.4f, 0.6f), ToggleZoom);
            Anchor(zoom.background.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(WorldMapSize.x * 0.5f - 250f, WorldMapSize.y * 0.5f - 45f),
                new Vector2(140f, 56f));
            _zoomLabel = zoom.label;

            var legend = NewText("Legend", dim.transform, 24, TextAnchor.MiddleLeft);
            Anchor(legend.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -WorldMapSize.y * 0.5f - 30f), new Vector2(WorldMapSize.x, 40f));
            legend.supportRichText = true;
            legend.text = "<color=#FFFFFF>▲ 나</color>    <color=#FF5A4D>● 몬스터</color>    <color=#66BFFF>● 동료</color>    " +
                          "<color=#FFD166>◎ 마을(안전 지대)</color>    색 영역 = 사냥터(위험 지대)";
            AddOutline(legend);
            _coords = NewText("Coords", dim.transform, 24, TextAnchor.MiddleRight);
            Anchor(_coords.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(WorldMapSize.x * 0.5f - 160f, -WorldMapSize.y * 0.5f - 30f),
                new Vector2(320f, 40f));
            AddOutline(_coords);

            _spotInfo = NewText("SpotInfo", dim.transform, 30, TextAnchor.MiddleCenter);
            Anchor(_spotInfo.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, WorldMapSize.y * 0.5f - 45f), new Vector2(900f, 56f));
            _spotInfo.color = new Color(1f, 0.92f, 0.65f);
            AddOutline(_spotInfo);

            _worldRoot.SetActive(false);
        }

        /// <summary>Text currently shown for the tapped spot (empty when none).</summary>
        public string SpotInfo => _spotInfo.text;

        private void ShowSpot(MapArea area)
        {
            _spotInfo.text = area.Detail;
            _world.Highlight(area);
            var boot = PrototypeBootstrap.Instance;
            Vector3 destination = boot != null ? Destination(boot, area) : area.Center;
            int cost = boot != null ? boot.InstantTravelCost(destination) : 0;
            _world.ShowPopup(area, area.Detail.Replace(" — ", "\n"), () => TravelTo(area), () => InstantTo(area),
                $"즉시 이동\n<size=18><color=#FFE9A8>{cost:N0} 골드</color></size>");
        }

        /// <summary>Town → its arrival point (not the well); a hunting spot → half-way between its centre and north edge.</summary>
        private static Vector3 Destination(PrototypeBootstrap boot, MapArea area) =>
            area.Safe ? boot.TownArrivalPoint(boot.TownAt(area.Center) ?? boot.Town) : area.Center + new Vector3(0f, 0f, area.Radius * 0.5f);

        /// <summary>The popup's "즉시 이동": pay distance × gold and appear there now.</summary>
        private void InstantTo(MapArea area)
        {
            var boot = PrototypeBootstrap.Instance;
            if (boot == null) return;
            string label = area.Detail.Split('—')[0].Trim();
            bool ok = boot.InstantTravel(Destination(boot, area), label, out var message);
            if (ok) SetWorldMapOpen(false);
            _toast?.Invoke(message, ok ? new Color(0.6f, 0.9f, 1f) : new Color(1f, 0.5f, 0.4f));
        }

        /// <summary>
        /// The popup's "이동": close the map and walk there — town → its spawn point (not the well); a hunting spot → halfway
        /// between its north edge and centre: inside auto-combat range of the nearest monsters, not in the middle of the pack.
        /// </summary>
        private void TravelTo(MapArea area)
        {
            var boot = PrototypeBootstrap.Instance;
            if (boot == null) return;
            Vector3 destination = Destination(boot, area);
            string label = area.Detail.Split('—')[0].Trim();
            bool ok = boot.BeginTravel(destination, label, out var message);
            if (ok) SetWorldMapOpen(false);
            _toast?.Invoke(message, ok ? new Color(0.6f, 0.9f, 1f) : new Color(1f, 0.5f, 0.4f));
        }


        /// <summary>True = the map is enlarged around the player (zone 1 is 1500 m across); false = the whole continent.</summary>
        public bool IsWorldMapZoomed { get; private set; }

        private readonly Text _zoomLabel;

        public void ToggleZoom() => SetZoom(!IsWorldMapZoomed);

        private void SetZoom(bool zoomed)
        {
            IsWorldMapZoomed = zoomed;
            _zoomLabel.text = zoomed ? "전체" : "확대";
            _world.Invalidate();
            _world.Highlight(null);
            _world.HidePopup();
            _nextTick = 0f;
        }

        public void SetWorldMapOpen(bool open)
        {
            if (open) SetZoom(true);
            _nextTick = 0f; // draw immediately
            _worldRoot.SetActive(open);
            _spotInfo.text = "사냥터나 마을을 누르면 정보와 이동 · 즉시 이동 버튼이 나옵니다";
            _world.Highlight(null);
            _world.HidePopup();
            if (open) _worldRoot.transform.SetAsLastSibling();
        }

        private float _nextTick;

        /// <summary>Refreshes at 10 Hz (dots don't need 60 fps; this keeps canvas rebuilds cheap).</summary>
        public void Tick(PlayerController player)
        {
            if (Time.unscaledTime < _nextTick) return;
            _nextTick = Time.unscaledTime + 0.1f;
            var boot = PrototypeBootstrap.Instance;
            bool raid = boot != null && boot.InInstance;
            bool show = boot != null && player != null && !raid;
            if (_miniRoot.activeSelf != show) _miniRoot.SetActive(show);
            if (!show)
            {
                if (IsWorldMapOpen) SetWorldMapOpen(false);
                return;
            }

            if (!_mini.IsBuilt) _mini.Build(boot);
            _mini.Tick(player.transform.position, player, null);

            if (!IsWorldMapOpen) return;
            var w = boot.WorldRect;
            var p = player.transform.position;
            bool zoneOne = HuntingGrounds.ZoneAt(p) == 0;
            // 확대: zone 1 across the panel; the narrow zones 2~4 a bit closer still.
            float scale = !IsWorldMapZoomed ? FitScale(w)
                : Mathf.Max(FitScale(w), zoneOne ? WorldMapSize.x / HuntingGrounds.Zone1Size * 0.97f : 1.5f);
            if (!_world.IsBuilt || !Mathf.Approximately(_world.Scale, scale)) _world.Build(boot, scale, ShowSpot);
            _world.Tick(IsWorldMapZoomed ? Focus(w, p, scale) : new Vector3(w.center.x, 0f, w.center.y), player, null);
            _coords.text = $"현재 위치  {boot.DescribeLocation(p, out _)}";
        }

        /// <summary>The player, kept far enough inside the world that the panel isn't half empty.</summary>
        private static Vector3 Focus(Rect world, Vector3 p, float scale)
        {
            float hx = WorldMapSize.x * 0.5f / scale, hz = (WorldMapSize.y - 90f) * 0.5f / scale;
            float x = world.width <= hx * 2f ? world.center.x : Mathf.Clamp(p.x, world.xMin + hx, world.xMax - hx);
            float z = world.height <= hz * 2f ? world.center.y : Mathf.Clamp(p.z, world.yMin + hz, world.yMax - hz);
            return new Vector3(x, 0f, z);
        }

        /// <summary>Scale at which the whole (north-up) world rectangle fits the map panel.</summary>
        private static float FitScale(Rect world) => Mathf.Min(WorldMapSize.x / world.width, (WorldMapSize.y - 90f) / world.height) * 0.97f;
    }
}
