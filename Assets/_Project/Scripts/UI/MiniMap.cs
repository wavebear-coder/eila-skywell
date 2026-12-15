using System.Collections.Generic;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;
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
        private static readonly Color WildColor = new Color(0.21f, 0.25f, 0.2f, 0.95f);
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
        private readonly List<Vector2> _labelPos = new List<Vector2>(), _labelBox = new List<Vector2>();
        /// <summary>Label indices, most important first (towns, then names, then spots): they win an overlap.</summary>
        private readonly List<int> _labelOrder = new List<int>();
        private readonly List<Rect> _placed = new List<Rect>();
        private float _scale;
        private bool _built;

        public RectTransform Root { get; }
        /// <summary>North stays up instead of turning with the camera (the world map: the whole continent fits better).</summary>
        public bool NorthUp;
        /// <summary>UI units per metre the layer was built at.</summary>
        public float Scale => _scale;
        /// <summary>Magnification of the built layer (1 = as built); dots, labels and the player arrow are counter-scaled.</summary>
        public float Zoom = 1f;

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

        /// <summary>The next <see cref="Build"/> call is wanted again (the areas may have changed).</summary>
        public void Invalidate() => _built = false;

        private Image _highlight;
        private RectTransform _popup;
        private Text _popupText, _instantLabel;
        private System.Action _popupAction, _instantAction;
        private GameObject _instantButton;
        private RectTransform _moveRect;
        private MapArea _popupArea;
        private IReadOnlyList<MapArea> _areas = new List<MapArea>();
        private const float PopupWidth = 520f, PopupHeight = 160f;

        /// <summary>Areas drawn by the last <see cref="Build"/> (the world map's tap targets).</summary>
        public IReadOnlyList<MapArea> Areas => _areas;

        /// <summary>
        /// Small panel beside <paramref name="area"/> (kept fully inside the viewport, under the area near the top edge)
        /// with <paramref name="text"/>, a "걸어서 이동" button (<paramref name="onMove"/>) and — when <paramref name="onInstant"/>
        /// is given — a "즉시 이동" button labelled <paramref name="instantLabel"/>.
        /// </summary>
        public void ShowPopup(MapArea area, string text, MapViewport view, System.Action onMove, System.Action onInstant = null, string instantLabel = null)
        {
            if (_popup == null)
            {
                var bg = NewImage("Popup", Root, new Color(0.08f, 0.09f, 0.12f, 0.94f));
                var block = bg.gameObject.AddComponent<Button>(); // swallows presses: the map underneath isn't tapped or dragged
                block.transition = Selectable.Transition.None;
                _popup = bg.rectTransform;
                _popup.anchorMin = _popup.anchorMax = new Vector2(0.5f, 0.5f);
                _popup.pivot = Vector2.zero;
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
            }
            _popupArea = area;
            _popupAction = onMove;
            _instantAction = onInstant;
            _popupText.text = text;
            bool instantOn = onInstant != null;
            _instantButton.SetActive(instantOn);
            if (instantOn) _instantLabel.text = instantLabel ?? "즉시 이동";
            _moveRect.anchoredPosition = new Vector2(instantOn ? -115f : 0f, 12f);
            _popup.gameObject.SetActive(true);
            _popup.SetAsLastSibling();
            RefreshPopup(view);
        }

        /// <summary>Re-places the popup after a pan / zoom so it follows its area and stays fully on screen.</summary>
        public void RefreshPopup(MapViewport view)
        {
            if (_popup == null || !_popup.gameObject.activeSelf) return;
            Vector2 centre = view.ToView(new Vector2(_popupArea.Center.x, _popupArea.Center.z));
            _popup.anchoredPosition = MapViewport.PlacePopup(centre, _popupArea.Radius * view.Scale,
                new Vector2(PopupWidth, PopupHeight), view.Size);
        }

        public void HidePopup()
        {
            if (_popup != null) _popup.gameObject.SetActive(false);
            _popupAction = null;
            _instantAction = null;
        }

        /// <summary>Draws the static layer once the bootstrap (and its areas) exist.</summary>
        public void Build(PrototypeBootstrap boot, float? fitScale = null)
        {
            if (fitScale.HasValue) _scale = fitScale.Value;
            foreach (Transform child in _static) Object.Destroy(child.gameObject);
            _labels.Clear();
            _labelPos.Clear();
            _labelBox.Clear();
            _labelOrder.Clear();
            var ranks = new List<int>();

            var w = boot.WorldRect;
            bool world = w == HuntingGrounds.WorldRect;
            // Wild ground under everything; in the world layout each zone is an irregular area on top of it.
            var wild = NewImage("Ground", _static, world ? WildColor : GroundColor);
            wild.raycastTarget = false;
            Place(wild.rectTransform, new Vector3(w.center.x, 0f, w.center.y), new Vector2(w.width, w.height));
            if (world)
                for (int z = 0; z < HuntingGrounds.Zones.Length; z++)
                {
                    var bounds = HuntingGrounds.ZoneBounds(z);
                    var polygon = NewRect("Zone", _static).gameObject.AddComponent<PolygonGraphic>();
                    polygon.raycastTarget = false;
                    polygon.color = GroundColor;
                    Place(polygon.rectTransform, new Vector3(bounds.center.x, 0f, bounds.center.y), bounds.size);
                    var outline = HuntingGrounds.ZoneOutline(z);
                    var points = new Vector2[outline.Length];
                    for (int i = 0; i < points.Length; i++) points[i] = (outline[i] - bounds.center) * _scale;
                    polygon.Set(points, (HuntingGrounds.Zones[z].Center - bounds.center) * _scale);
                }

            var areas = boot.MapAreas();
            _areas = areas;
            // Rings first, each "cut" with ground colour, so smaller areas drawn later stay visible on top.
            foreach (var a in areas)
            {
                if (a.InnerRadius <= 0f) continue;
                Circle(a.Center, a.Radius, Fade(a.Color, 0.28f), PlaceholderSprites.Disc);
                Circle(a.Center, a.InnerRadius, GroundColor, PlaceholderSprites.Disc);
            }
            PolygonSetGraphic spotLayer = null;
            foreach (var a in areas)
            {
                if (a.InnerRadius > 0f) continue;
                if (a.Outline != null)
                {
                    if (spotLayer == null)
                    {
                        spotLayer = NewRect("Spots", _static).gameObject.AddComponent<PolygonSetGraphic>();
                        spotLayer.raycastTarget = false;
                        spotLayer.rectTransform.anchorMin = spotLayer.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                        spotLayer.rectTransform.anchoredPosition = Vector2.zero; // local (0, 0) = world origin
                        spotLayer.rectTransform.sizeDelta = new Vector2(w.width, w.height) * _scale;
                    }
                    var spotPoints = new Vector2[a.Outline.Length];
                    for (int i = 0; i < spotPoints.Length; i++) spotPoints[i] = a.Outline[i] * _scale;
                    spotLayer.Add(spotPoints, new Vector2(a.Center.x, a.Center.z) * _scale, Fade(a.Color, 0.3f));
                    continue;
                }
                Circle(a.Center, a.Radius, Fade(a.Color, a.Safe ? 0.45f : 0.3f), PlaceholderSprites.Disc);
                if (a.Safe) Circle(a.Center, a.Radius, a.Color, PlaceholderSprites.Ring);
            }
            foreach (var a in areas)
            {
                // Ring labels sit on the band (east side); disc labels in the middle.
                Vector3 at = a.InnerRadius > 0f ? a.Center + new Vector3((a.Radius + a.InnerRadius) * 0.5f, 0f, 0f) : a.Center;
                // Labels are counter-scaled against the zoom, so they keep this one size at every zoom level.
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
                _labelPos.Add(label.rectTransform.anchoredPosition);
                _labelBox.Add(new Vector2(a.Name.Length * size * 0.75f + 10f, size * 1.3f)); // on-screen size (the label is counter-scaled)
                // 0 towns, 1 zone names, 2 region names, 3 hunting spots (explicit, independent of the order areas are added).
                ranks.Add(a.Safe ? 0 : a.IsZoneName ? 1 : a.Radius <= 0f ? 2 : 3);
            }
            for (int rank = 0; rank <= 3; rank++)
                for (int i = 0; i < ranks.Count; i++)
                    if (ranks[i] == rank) _labelOrder.Add(i);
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
            bool irregular = area.HasValue && area.Value.Outline != null;
            _highlight.enabled = area.HasValue && !irregular;
            if (_highlightPoly != null) _highlightPoly.enabled = irregular; // kept (never destroyed) so the clip registry stays valid
            if (!area.HasValue) return;
            if (irregular)
            {
                // The tapped spot's own outline, lit up (a circle would not match the lumpy ground).
                _highlightPoly = Polygon(area.Value, new Color(1f, 1f, 1f, 0.4f), 1.08f, _content, _highlightPoly);
                _highlightPoly.enabled = true;
                _highlightPoly.transform.SetSiblingIndex(_dots.GetSiblingIndex()); // above areas, below dots
                return;
            }
            Place(_highlight.rectTransform, area.Value.Center, Vector2.one * (area.Value.Radius * 2f + 3f));
            _highlight.transform.SetSiblingIndex(_dots.GetSiblingIndex()); // above areas, below dots
        }

        private PolygonGraphic _highlightPoly;

        /// <summary>An area's irregular outline as a filled polygon, grown about its centre by <paramref name="grow"/>.</summary>
        private PolygonGraphic Polygon(MapArea a, Color color, float grow, Transform parent = null, PolygonGraphic reuse = null)
        {
            var polygon = reuse != null ? reuse : NewRect("Area", parent != null ? parent : _static).gameObject.AddComponent<PolygonGraphic>();
            polygon.raycastTarget = false;
            polygon.color = color;
            Place(polygon.rectTransform, a.Center, Vector2.one * a.Radius * 2f * grow);
            var points = new Vector2[a.Outline.Length];
            var c = new Vector2(a.Center.x, a.Center.z);
            for (int i = 0; i < points.Length; i++) points[i] = (a.Outline[i] - c) * (_scale * grow);
            polygon.Set(points, Vector2.zero);
            return polygon;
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

        /// <summary>Centres the map on <paramref name="focus"/> at <see cref="Zoom"/>; labels keep their on-screen size.</summary>
        public void ApplyView(Vector3 focus)
        {
            var cam = CameraFacing.Main;
            float yaw = cam != null && !NorthUp ? cam.transform.eulerAngles.y : 0f;
            _rotor.localRotation = Quaternion.Euler(0f, 0f, yaw);
            float zoom = Mathf.Max(0.0001f, Zoom);
            _content.localScale = Vector3.one * zoom;
            _content.anchoredPosition = -new Vector2(focus.x, focus.z) * (_scale * zoom);
            var upright = Quaternion.Euler(0f, 0f, -yaw);
            var inverse = Vector3.one / zoom;
            Vector2 half = Root.rect.size * 0.5f, content = _content.anchoredPosition;
            _placed.Clear();
            for (int n = 0; n < _labels.Count; n++)
            {
                int i = _labelOrder.Count == _labels.Count ? _labelOrder[n] : n;
                var l = _labels[i];
                bool on = true;
                l.anchoredPosition = _labelPos[i];
                if (on && NorthUp)
                {
                    // Screen position of the label; one that is on the map but cut by its edge is nudged inside, and one that
                    // would sit on a more important label is hidden.
                    Vector2 box = _labelBox[i], s = content + _labelPos[i] * zoom;
                    if (Mathf.Abs(s.x) <= half.x && Mathf.Abs(s.y) <= half.y)
                    {
                        s.x = Mathf.Clamp(s.x, Mathf.Min(0f, -half.x + box.x * 0.5f), Mathf.Max(0f, half.x - box.x * 0.5f));
                        s.y = Mathf.Clamp(s.y, Mathf.Min(0f, -half.y + box.y * 0.5f), Mathf.Max(0f, half.y - box.y * 0.5f));
                        var r = new Rect(s - box * 0.5f, box);
                        for (int k = 0; k < _placed.Count && on; k++) on = !r.Overlaps(_placed[k]);
                        if (on) _placed.Add(r);
                    }
                    if (on) l.anchoredPosition = (s - content) / zoom;
                }
                if (l.gameObject.activeSelf != on) l.gameObject.SetActive(on);
                l.localRotation = upright;
                l.localScale = inverse;
            }
            _north.rectTransform.localRotation = upright;
            _north.rectTransform.anchoredPosition = new Vector2(0f, Mathf.Min(Root.rect.width, Root.rect.height) * 0.5f - _dotSize * 2f);
            _player.rectTransform.sizeDelta = Vector2.one * (_dotSize * 2.4f / zoom);
        }

        /// <summary>Centres the map on <paramref name="focus"/> and refreshes dots and the player arrow.</summary>
        public void Tick(Vector3 focus, PlayerController player, Combatant boss)
        {
            ApplyView(focus);
            float zoom = Mathf.Max(0.0001f, Zoom);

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
                rt.sizeDelta = Vector2.one * ((isBoss ? _dotSize * 2.2f : _dotSize) / zoom);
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

    /// <summary>Many filled star-shaped polygons (one triangle fan each, own colour) in one graphic: the hunting spots' outlines on the map.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class PolygonSetGraphic : MaskableGraphic
    {
        private readonly List<(Vector2[] points, Vector2 centre, Color color)> _shapes = new List<(Vector2[], Vector2, Color)>();

        public void Add(Vector2[] points, Vector2 centre, Color shapeColor)
        {
            _shapes.Add((points, centre, shapeColor));
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            int vertex = 0;
            foreach (var (points, centre, shapeColor) in _shapes)
            {
                if (points.Length < 3) continue;
                vh.AddVert(centre, shapeColor, Vector2.zero);
                for (int i = 0; i < points.Length; i++) vh.AddVert(points[i], shapeColor, Vector2.zero);
                for (int i = 0; i < points.Length; i++) vh.AddTriangle(vertex, vertex + (i + 1) % points.Length + 1, vertex + i + 1);
                vertex += points.Length + 1;
            }
        }
    }

    /// <summary>A filled star-shaped polygon (triangle fan from its centre): a zone's irregular ground on the map.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class PolygonGraphic : MaskableGraphic
    {
        private Vector2[] _points = new Vector2[0];
        private Vector2 _centre;

        public void Set(Vector2[] points, Vector2 centre)
        {
            _points = points;
            _centre = centre;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (_points.Length < 3) return;
            vh.AddVert(_centre, color, Vector2.zero);
            for (int i = 0; i < _points.Length; i++) vh.AddVert(_points[i], color, Vector2.zero);
            for (int i = 0; i < _points.Length; i++) vh.AddTriangle(0, (i + 1) % _points.Length + 1, i + 1);
        }
    }

    /// <summary>
    /// Touch / mouse gestures of the world map: one finger or the left button drags (pan), two fingers pinch (zoom), the mouse
    /// wheel zooms; a press that never moves past the slop is a tap. All points are reported relative to the viewport centre.
    /// </summary>
    internal sealed class MapGestures : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler, IDragHandler, IScrollHandler
    {
        /// <summary>Swallows the click: otherwise it bubbles to the dimmed backdrop's "close" button and a tap closes the map.</summary>
        public void OnPointerClick(PointerEventData e) { }

        private readonly Dictionary<int, Vector2> _pointers = new Dictionary<int, Vector2>();
        private RectTransform _area;
        private Vector2 _start, _last;
        private bool _moved, _pinched;
        private float _prevDistance;
        private Vector2 _prevMid;

        public System.Action<Vector2> Pan;           // viewport delta
        public System.Action<Vector2, float> Zoom;   // viewport point, scale factor
        public System.Action<Vector2> Tap;           // viewport point

        /// <summary>Screen pixels a press may wander and still be a tap (at least Unity's own drag threshold).</summary>
        public static float Slop => Mathf.Max(EventSystem.current != null ? EventSystem.current.pixelDragThreshold : 10f,
            Mathf.Min(Screen.width, Screen.height) * 0.015f);

        public void Init(RectTransform area) => _area = area;

        // The map closed mid-press: no pointer-up arrives, so drop the stale state.
        private void OnDisable()
        {
            _pointers.Clear();
            _moved = _pinched = false;
            _prevDistance = 0f;
        }

        private Vector2 Local(Vector2 screen, Camera cam)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_area, screen, cam, out var local);
            return local;
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (_pointers.Count == 0)
            {
                _start = _last = e.position;
                _moved = _pinched = false;
            }
            _pointers[e.pointerId] = e.position;
            if (_pointers.Count == 2)
            {
                _pinched = true;
                _prevDistance = 0f;
            }
        }

        public void OnDrag(PointerEventData e)
        {
            if (!_pointers.ContainsKey(e.pointerId)) return; // a drag that started on the popup etc.
            _pointers[e.pointerId] = e.position;
            var cam = e.pressEventCamera;
            if (_pointers.Count >= 2)
            {
                Pinch(cam);
                return;
            }
            if (!_moved)
            {
                if (MapViewport.IsTap(_start, e.position, Slop)) return;
                _moved = true; // from here it is a drag, never a tap
            }
            Pan?.Invoke(Local(e.position, cam) - Local(_last, cam));
            _last = e.position;
        }

        private void Pinch(Camera cam)
        {
            Vector2 a = default, b = default;
            int n = 0;
            foreach (var p in _pointers.Values)
            {
                if (n == 0) a = p; else if (n == 1) b = p;
                n++;
            }
            float distance = Vector2.Distance(a, b);
            Vector2 mid = (a + b) * 0.5f;
            if (_prevDistance > 1f && distance > 1f)
            {
                Vector2 midLocal = Local(mid, cam);
                Zoom?.Invoke(midLocal, distance / _prevDistance);
                Pan?.Invoke(midLocal - Local(_prevMid, cam));
            }
            _prevDistance = distance;
            _prevMid = mid;
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (!_pointers.Remove(e.pointerId)) return;
            if (_pointers.Count == 0)
            {
                if (!_pinched && !_moved && MapViewport.IsTap(_start, e.position, Slop)) Tap?.Invoke(Local(e.position, e.pressEventCamera));
                return;
            }
            // Pinch ended with one finger left: it keeps panning from where it is, and the gesture can no longer be a tap.
            _moved = true;
            _prevDistance = 0f;
            foreach (var p in _pointers.Values) _last = p;
        }

        public void OnScroll(PointerEventData e)
        {
            float y = e.scrollDelta.y;
            if (Mathf.Approximately(y, 0f)) return;
            float notches = Mathf.Abs(y) >= 10f ? y / 120f : y * 0.25f; // wheel notches (legacy ±1, new input system ±120) or a trackpad
            Zoom?.Invoke(Local(e.position, e.enterEventCamera), Mathf.Pow(1.25f, Mathf.Clamp(notches, -3f, 3f)));
        }
    }

    /// <summary>
    /// Top-right minimap (follows the player, ~35 m radius). Tap it for the world map: drag to pan, pinch / wheel to zoom,
    /// tap a spot for its info and the move buttons. Hidden during raids (the arena is a single room).
    /// </summary>
    internal sealed class MiniMap
    {
        private const float MiniSize = HudTop.MapFrame - 6f;
        private const float MiniScale = 4.2f; // UI units per metre → ±36 m visible
        /// <summary>Nominal map size before the first layout (the real size is the map rect: the whole screen minus the bars).</summary>
        private static readonly Vector2 WorldMapSize = new Vector2(2380f, 940f);
        private const float Margin = 8f, HeaderHeight = 72f, FooterHeight = 48f;
        /// <summary>The world map is drawn once at this UI-units-per-metre and then magnified (at most ~1.9x at the maximum zoom).</summary>
        private const float WorldBuildScale = 6f;
        /// <summary>Zoom when the map opens (UI units per metre): a few spots around the player.</summary>
        private const float OpenScale = 2.4f;
        private const string Hint = "끌어서 이동 · 두 손가락/휠로 확대 · 사냥터를 누르면 정보와 이동 버튼";

        private readonly MapView _mini, _world;
        private readonly GameObject _miniRoot, _worldRoot;
        private readonly Text _coords, _spotInfo;
        private MapViewport _view;
        private PlayerController _player;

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

            // World map overlay: header row above the map, the map itself, legend row below — nothing covers the map.
            var dim = NewImage("WorldMap", canvas, new Color(0f, 0f, 0f, 0.82f));
            Stretch(dim.rectTransform);
            _worldRoot = dim.gameObject;
            var closeAll = dim.gameObject.AddComponent<Button>();
            closeAll.targetGraphic = dim;
            closeAll.onClick.AddListener(() => SetWorldMapOpen(false));

            // Full-screen popup: a thin header (top) and legend row (bottom); the map takes everything else.
            _world = new MapView(dim.transform, "Map", WorldMapSize, WorldBuildScale, 14f) { NorthUp = true };
            _world.Root.anchorMin = Vector2.zero;
            _world.Root.anchorMax = Vector2.one;
            _world.Root.offsetMin = new Vector2(Margin, FooterHeight);
            _world.Root.offsetMax = new Vector2(-Margin, -HeaderHeight);
            var gestures = _world.Root.gameObject.AddComponent<MapGestures>();
            gestures.Init(_world.Root);
            gestures.Pan = OnPan;
            gestures.Zoom = OnZoom;
            gestures.Tap = OnTap;

            var topLeft = new Vector2(0f, 1f);
            var topRight = new Vector2(1f, 1f);
            var topMid = new Vector2(0.5f, 1f);
            var bottomLeft = new Vector2(0f, 0f);
            var bottomRight = new Vector2(1f, 0f);
            float headerY = -HeaderHeight * 0.5f, footerY = FooterHeight * 0.5f;
            var title = NewText("Title", dim.transform, 40, TextAnchor.MiddleLeft);
            Anchor(title.rectTransform, topLeft, new Vector2(Margin + 90f, headerY), new Vector2(180f, 60f));
            title.text = "지도";
            AddOutline(title);

            _spotInfo = NewText("SpotInfo", dim.transform, 28, TextAnchor.MiddleCenter);
            Anchor(_spotInfo.rectTransform, topMid, new Vector2(-170f, headerY), new Vector2(1000f, 64f));
            _spotInfo.horizontalOverflow = HorizontalWrapMode.Wrap;
            _spotInfo.verticalOverflow = VerticalWrapMode.Truncate;
            _spotInfo.resizeTextForBestFit = true;
            _spotInfo.resizeTextMinSize = 14;
            _spotInfo.resizeTextMaxSize = _spotInfo.fontSize;
            _spotInfo.color = new Color(1f, 0.92f, 0.65f);
            AddOutline(_spotInfo);

            var close = NewButton(dim.transform, "WorldMapClose", "닫기", 30, new Color(0.5f, 0.3f, 0.3f), () => SetWorldMapOpen(false));
            Anchor(close.background.rectTransform, topRight, new Vector2(-Margin - 70f, headerY), new Vector2(140f, 56f));
            var all = NewButton(dim.transform, "WorldMapAll", "전체", 28, new Color(0.25f, 0.4f, 0.6f), ShowAll);
            Anchor(all.background.rectTransform, topRight, new Vector2(-Margin - 230f, headerY), new Vector2(140f, 56f));
            var mine = NewButton(dim.transform, "WorldMapMine", "내 위치", 28, new Color(0.25f, 0.5f, 0.35f), RecenterOnPlayer);
            Anchor(mine.background.rectTransform, topRight, new Vector2(-Margin - 390f, headerY), new Vector2(150f, 56f));

            var legend = NewText("Legend", dim.transform, 24, TextAnchor.MiddleLeft);
            Anchor(legend.rectTransform, bottomLeft, new Vector2(Margin + 650f, footerY), new Vector2(1300f, 40f));
            legend.supportRichText = true;
            legend.text = "<color=#FFFFFF>▲ 나</color>    <color=#FF5A4D>● 몬스터</color>    <color=#66BFFF>● 동료</color>    " +
                          "<color=#FFD166>◎ 마을(안전 지대)</color>    색 영역 = 사냥터(위험 지대)";
            AddOutline(legend);
            _coords = NewText("Coords", dim.transform, 24, TextAnchor.MiddleRight);
            Anchor(_coords.rectTransform, bottomRight, new Vector2(-Margin - 320f, footerY), new Vector2(640f, 40f));
            AddOutline(_coords);

            _spotInfo.text = Hint;
            _worldRoot.SetActive(false);
        }

        /// <summary>Text currently shown for the tapped spot (empty when none).</summary>
        public string SpotInfo => _spotInfo.text;

        // ---- gestures --------------------------------------------------------------------------------------------

        private void ApplyView()
        {
            if (_view == null || !_world.IsBuilt) return;
            _world.Zoom = _view.Scale / WorldBuildScale;
            _world.ApplyView(new Vector3(_view.Focus.x, 0f, _view.Focus.y));
            _world.RefreshPopup(_view);
        }

        private void OnPan(Vector2 delta)
        {
            if (_view == null) return;
            _view.Pan(delta);
            ApplyView();
        }

        private void OnZoom(Vector2 at, float factor)
        {
            if (_view == null) return;
            _view.ZoomByAt(at, factor);
            ApplyView();
        }

        /// <summary>A real tap (not a drag): the spot under it gets its info + popup, empty ground clears them.</summary>
        private void OnTap(Vector2 at)
        {
            if (_view == null) return;
            int hit = _view.HitTest(_world.Areas, _view.ToWorld(at));
            if (hit >= 0) ShowSpot(_world.Areas[hit]);
            else ClearSpot();
        }

        private void ClearSpot()
        {
            _spotInfo.text = Hint;
            _world.Highlight(null);
            _world.HidePopup();
        }

        /// <summary>Back to the player, zoom kept.</summary>
        public void RecenterOnPlayer()
        {
            if (_view == null || _player == null) return;
            var p = _player.transform.position;
            _view.CenterOn(new Vector2(p.x, p.z));
            ApplyView();
        }

        /// <summary>Whole zone 1 on one screen.</summary>
        public void ShowAll()
        {
            if (_view == null) return;
            _view.ShowAll();
            ApplyView();
        }

        // ---- spots -----------------------------------------------------------------------------------------------

        private void ShowSpot(MapArea area)
        {
            _spotInfo.text = area.Detail;
            _world.Highlight(area);
            var boot = PrototypeBootstrap.Instance;
            Vector3 destination = boot != null ? Destination(boot, area) : area.Center;
            int cost = boot != null ? boot.InstantTravelCost(destination) : 0;
            _world.ShowPopup(area, area.Detail.Replace(" — ", "\n"), _view, () => TravelTo(area), () => InstantTo(area),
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

        // ---- open / tick -----------------------------------------------------------------------------------------

        public void SetWorldMapOpen(bool open)
        {
            _view = null; // next tick builds a viewport centred on the player
            _world.Invalidate();
            _nextTick = 0f; // draw immediately
            _worldRoot.SetActive(open);
            ClearSpot();
            if (open) _worldRoot.transform.SetAsLastSibling();
        }

        private MapViewport NewViewport(PrototypeBootstrap boot, Vector3 player)
        {
            var world = boot.WorldRect;
            var fit = world; // the minimum zoom shows the whole continent
            float radius = 0f;
            foreach (var a in boot.MapAreas()) if (!a.Safe && a.InnerRadius <= 0f) radius = Mathf.Max(radius, a.Radius);
            var size = _world.Root.rect.size;
            if (size.x < 100f || size.y < 100f) size = WorldMapSize; // same "real size" test as Tick
            var view = new MapViewport(world, fit, size, radius > 0f ? radius : HuntingGrounds.SpotRadius);
            view.CenterOn(new Vector2(player.x, player.z), OpenScale);
            return view;
        }

        private float _nextTick;

        /// <summary>Refreshes at 10 Hz (dots don't need 60 fps; this keeps canvas rebuilds cheap). Pan / zoom apply at once.</summary>
        public void Tick(PlayerController player)
        {
            if (Time.unscaledTime < _nextTick) return;
            _nextTick = Time.unscaledTime + 0.1f;
            _player = player;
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
            var p = player.transform.position;
            var mapSize = _world.Root.rect.size;
            if (_view == null || _view.World != boot.WorldRect || (mapSize.x >= 100f && mapSize.y >= 100f && (_view.Size - mapSize).sqrMagnitude > 1f))
                _view = NewViewport(boot, p); // also when the screen was resized / rotated
            if (!_world.IsBuilt) _world.Build(boot, WorldBuildScale);
            _world.Zoom = _view.Scale / WorldBuildScale;
            _world.Tick(new Vector3(_view.Focus.x, 0f, _view.Focus.y), player, null);
            _world.RefreshPopup(_view);
            _coords.text = $"현재 위치  {boot.DescribeLocation(p, out _)}";
        }
    }
}
