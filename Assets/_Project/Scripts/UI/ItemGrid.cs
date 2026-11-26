using System;
using ProjectJ.Core.Items;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.UI;
using static ProjectJ.UI.HudKit;

namespace ProjectJ.UI
{
    /// <summary>
    /// Scrolling item grid (가방 · 창고): <c>capacity</c> slots in <see cref="Columns"/> columns, scrolled vertically.
    /// Only <see cref="VisibleRows"/>+2 rows of cells exist; they are moved and redrawn as the list scrolls, so 550 칸 stay cheap.
    /// Tap = <see cref="Clicked"/> (slot index), long press = item tooltip.
    /// </summary>
    internal sealed class ItemGrid
    {
        public const float Cell = 100f, Gap = 8f, Step = Cell + Gap;

        public readonly int Columns, VisibleRows;
        public RectTransform Root { get; }

        private readonly RectTransform _content;
        private readonly (Image bg, Image frame, Text upgrade, GameObject locked)[] _cells;
        private readonly int[] _cellIndex;
        private int _firstRow = -1;

        /// <summary>Slot count (filled + empty).</summary>
        public Func<int> Capacity;
        /// <summary>Item in a slot, null when empty.</summary>
        public Func<int, ItemInstance> ItemAt;
        public Func<ItemInstance, bool> IsSelected;
        /// <summary>Green ▲ (better than what the character wears). Null = never.</summary>
        public Func<ItemInstance, bool> ShowUpgrade;
        public Func<ItemInstance, string> Tooltip;
        public event Action<int> Clicked;

        public static float WidthFor(int columns) => columns * Step - Gap;

        /// <param name="topLeft">Top-left corner inside <paramref name="parent"/> (anchored to its top-left).</param>
        public ItemGrid(Transform parent, string name, Vector2 topLeft, int columns, int visibleRows)
        {
            Columns = columns;
            VisibleRows = visibleRows;
            var viewport = NewImage(name, parent, new Color(0f, 0f, 0f, 0.001f));
            Root = viewport.rectTransform;
            Root.anchorMin = Root.anchorMax = new Vector2(0f, 1f);
            Root.pivot = new Vector2(0f, 1f);
            Root.anchoredPosition = topLeft;
            Root.sizeDelta = new Vector2(columns * Step, visibleRows * Step);
            viewport.gameObject.AddComponent<RectMask2D>();

            _content = NewRect("Content", Root);
            _content.anchorMin = _content.anchorMax = new Vector2(0f, 1f);
            _content.pivot = new Vector2(0f, 1f);
            _content.anchoredPosition = Vector2.zero;
            _content.sizeDelta = Root.sizeDelta;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = _content;
            scroll.viewport = Root;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
            scroll.onValueChanged.AddListener(_ => Layout(false));

            int count = (visibleRows + 2) * columns;
            _cells = new (Image, Image, Text, GameObject)[count];
            _cellIndex = new int[count];
            for (int i = 0; i < count; i++)
            {
                int cell = i;
                _cellIndex[i] = -1;
                var b = NewButton(_content, $"Cell{i}", "", 22, Color.white, () =>
                {
                    if (_cellIndex[cell] >= 0) Clicked?.Invoke(_cellIndex[cell]);
                });
                var rt = b.background.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.sizeDelta = new Vector2(Cell, Cell);
                var frame = NewImage("Selected", rt, new Color(1f, 1f, 1f, 0.9f), PlaceholderSprites.Ring);
                Stretch(frame.rectTransform, -6f);
                frame.raycastTarget = false;
                frame.enabled = false;
                // ▲ = stronger than what the current character wears (green, top-right).
                var up = NewText("Upgrade", rt, 30, TextAnchor.UpperRight);
                Stretch(up.rectTransform, 4f);
                up.text = "▲";
                up.color = new Color(0.45f, 1f, 0.55f);
                AddOutline(up);
                up.enabled = false;
                // 잠금 badge (bottom-left).
                var lockBadge = NewImage("Locked", rt, new Color(0.1f, 0.1f, 0.12f, 0.85f));
                var lrt = lockBadge.rectTransform;
                lrt.anchorMin = lrt.anchorMax = new Vector2(0f, 0f);
                lrt.pivot = new Vector2(0f, 0f);
                lrt.anchoredPosition = new Vector2(3f, 3f);
                lrt.sizeDelta = new Vector2(44f, 24f);
                lockBadge.raycastTarget = false;
                var lockText = NewText("Text", lrt, 16, TextAnchor.MiddleCenter);
                Stretch(lockText.rectTransform);
                lockText.text = "잠금";
                lockText.color = new Color(1f, 0.85f, 0.4f);
                lockBadge.gameObject.SetActive(false);
                LongPressTooltip.Attach(b.background.gameObject, () =>
                {
                    var item = _cellIndex[cell] >= 0 ? ItemAt?.Invoke(_cellIndex[cell]) : null;
                    return item != null ? Tooltip?.Invoke(item) : null;
                });
                _cells[i] = (b.background, frame, up, lockBadge.gameObject);
            }
        }

        /// <summary>Redraws every visible cell (call after the items or the selection changed).</summary>
        public void Refresh()
        {
            int capacity = Capacity?.Invoke() ?? 0;
            int rows = Mathf.Max(VisibleRows, (capacity + Columns - 1) / Columns);
            _content.sizeDelta = new Vector2(Columns * Step, rows * Step);
            Layout(true);
        }

        public void ScrollToTop() => _content.anchoredPosition = Vector2.zero;

        private void Layout(bool force)
        {
            int capacity = Capacity?.Invoke() ?? 0;
            int rows = (capacity + Columns - 1) / Columns;
            int first = Mathf.Clamp(Mathf.FloorToInt(_content.anchoredPosition.y / Step), 0, Mathf.Max(0, rows - VisibleRows));
            if (!force && first == _firstRow) return;
            _firstRow = first;
            for (int i = 0; i < _cells.Length; i++)
            {
                int row = first + i / Columns, col = i % Columns;
                int index = row * Columns + col;
                var (bg, frame, upgrade, locked) = _cells[i];
                bool inGrid = index < capacity;
                bg.gameObject.SetActive(inGrid);
                _cellIndex[i] = inGrid ? index : -1;
                if (!inGrid) continue;
                bg.rectTransform.anchoredPosition = new Vector2(col * Step, -row * Step);
                var item = ItemAt?.Invoke(index);
                bool selected = item != null && IsSelected != null && IsSelected(item);
                bg.color = item != null
                    ? Color.Lerp(ItemCatalog.GradeColor(item.Grade), Color.black, selected ? 0.15f : 0.45f)
                    : new Color(0.15f, 0.16f, 0.2f, 0.8f);
                frame.enabled = selected;
                ItemSlot.Decorate(bg, item != null ? ItemIcons.For(item) : null,
                    item != null && item.Enhance > 0 ? $"<color=#FFD25A>+{item.Enhance}</color>" : null, null);
                upgrade.enabled = item != null && ShowUpgrade != null && ShowUpgrade(item);
                upgrade.transform.SetAsLastSibling();
                locked.SetActive(item != null && item.Locked);
                locked.transform.SetAsLastSibling();
            }
        }
    }
}
