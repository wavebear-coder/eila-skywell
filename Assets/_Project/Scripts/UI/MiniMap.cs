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

        private readonly RectTransform _rotor, _content, _static, _dots;
        private readonly Image _player;
        private readonly Text _north;
        private readonly float _dotSize;
        private readonly List<Image> _dotPool = new List<Image>();
        private readonly List<RectTransform> _labels = new List<RectTransform>();
        private float _scale;
        private bool _built;

        public RectTransform Root { get; }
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

        /// <summary>Draws the static layer once the bootstrap (and its areas) exist.</summary>
        public void Build(PrototypeBootstrap boot, float? fitScale = null)
        {
            if (fitScale.HasValue) _scale = fitScale.Value;
            foreach (Transform child in _static) Object.Destroy(child.gameObject);
            _labels.Clear();

            var w = boot.WorldRect;
            var ground = NewImage("Ground", _static, GroundColor);
            ground.raycastTarget = false;
            Place(ground.rectTransform, new Vector3(w.center.x, 0f, w.center.y), new Vector2(w.width, w.height));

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
                Circle(a.Center, a.Radius, Fade(a.Color, a.Safe ? 0.45f : 0.3f), PlaceholderSprites.Disc);
                if (a.Safe) Circle(a.Center, a.Radius, a.Color, PlaceholderSprites.Ring);
            }
            foreach (var a in areas)
            {
                // Ring labels sit on the band (east side); disc labels in the middle.
                Vector3 at = a.InnerRadius > 0f ? a.Center + new Vector3((a.Radius + a.InnerRadius) * 0.5f, 0f, 0f) : a.Center;
                var label = NewText("Label", _static, Mathf.RoundToInt(_dotSize * (a.Safe ? 2.1f : 1.7f)), TextAnchor.MiddleCenter);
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

        private void Circle(Vector3 center, float radius, Color color, Sprite sprite)
        {
            var img = NewImage("Area", _static, color, sprite);
            img.raycastTarget = false;
            Place(img.rectTransform, center, Vector2.one * radius * 2f);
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
            float yaw = cam != null ? cam.transform.eulerAngles.y : 0f;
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
                dot.color = c.Team == Team.Player ? AllyColor : isBoss ? BossColor : MonsterColor;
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
        private const float MiniSize = 300f;
        private const float MiniScale = 4.2f; // UI units per metre → ±36 m visible
        private static readonly Vector2 WorldMapSize = new Vector2(1400f, 820f);

        private readonly MapView _mini, _world;
        private readonly GameObject _miniRoot, _worldRoot;
        private readonly Text _coords;

        public bool IsWorldMapOpen => _worldRoot.activeSelf;

        public MiniMap(RectTransform canvas)
        {
            // Minimap: thin frame + map + tap target.
            var frame = NewImage("MiniMapFrame", canvas, new Color(0.85f, 0.75f, 0.5f, 0.8f));
            Anchor(frame.rectTransform, new Vector2(1f, 1f), new Vector2(-30f - MiniSize * 0.5f, -30f - MiniSize * 0.5f),
                Vector2.one * (MiniSize + 6f));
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
            Anchor(hint.rectTransform, new Vector2(1f, 0f), new Vector2(-75f, -18f), new Vector2(150f, 30f)); // just below the frame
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

            _world = new MapView(dim.transform, "Map", WorldMapSize, 4f, 14f);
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

            _worldRoot.SetActive(false);
        }

        public void SetWorldMapOpen(bool open)
        {
            _nextTick = 0f; // draw immediately
            _worldRoot.SetActive(open);
            if (open) _worldRoot.transform.SetAsLastSibling();
        }

        private float _nextTick;

        /// <summary>Refreshes at 10 Hz (dots don't need 60 fps; this keeps canvas rebuilds cheap).</summary>
        public void Tick(PlayerController player)
        {
            if (Time.unscaledTime < _nextTick) return;
            _nextTick = Time.unscaledTime + 0.1f;
            var boot = PrototypeBootstrap.Instance;
            bool raid = boot != null && boot.Raid != null && boot.Raid.IsActive;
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
            if (!_world.IsBuilt) _world.Build(boot, FitScale(boot.WorldRect));
            var w = boot.WorldRect;
            _world.Tick(new Vector3(w.center.x, 0f, w.center.y), player, null);
            var p = player.transform.position;
            _coords.text = $"현재 위치  {boot.DescribeLocation(p, out _)}";
        }

        /// <summary>Scale at which the whole (camera-rotated) world rectangle fits the map panel.</summary>
        private static float FitScale(Rect world)
        {
            var cam = CameraFacing.Main;
            float yaw = (cam != null ? cam.transform.eulerAngles.y : 0f) * Mathf.Deg2Rad;
            float c = Mathf.Abs(Mathf.Cos(yaw)), s = Mathf.Abs(Mathf.Sin(yaw));
            float bw = world.width * c + world.height * s, bh = world.width * s + world.height * c;
            return Mathf.Min(WorldMapSize.x / bw, WorldMapSize.y / bh) * 0.95f;
        }
    }
}
