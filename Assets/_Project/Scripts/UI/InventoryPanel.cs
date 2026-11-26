using System;
using System.Collections.Generic;
using System.Text;
using ProjectJ.Core.Items;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.UI;
using static ProjectJ.UI.HudKit;

namespace ProjectJ.UI
{
    /// <summary>
    /// 가방 = right-side drawer (the game stays visible on the left). 4-column scrolling grid with vertical category tabs on
    /// its right (전체 · 무기 · 방어구 · 장신구 · 착용 · 물약), 칸 수 + 칸 확장 and 정렬 · 일괄 분해 · 최적 장착 at the bottom.
    /// Tapping an item opens its detail card left of the drawer (장착/해제 · 강화 · 잠금 · 분해); tap it again to close.
    /// Selling only happens at the 잡화상 (town NPC).
    /// </summary>
    internal sealed class InventoryPanel
    {
        private const int Columns = 4, VisibleRows = 6;
        private const float EquipCell = 110f, DrawerWidth = 620f, GridLeft = 28f, GridTop = -140f;
        private static readonly Color TabOn = new Color(0.25f, 0.45f, 0.75f, 0.95f), TabOff = new Color(0.12f, 0.14f, 0.19f, 0.9f);

        private enum Tab { All, Weapons, Armor, Accessories, Worn }

        private static readonly (Tab tab, string icon, string caption)[] Tabs =
        {
            (Tab.All, "all", "전체"), (Tab.Weapons, "weapon", "무기"), (Tab.Armor, "armor", "방어구"),
            (Tab.Accessories, "accessory", "장신구"), (Tab.Worn, "worn", "착용"),
        };

        /// <summary>Captions by EquipSlot value.</summary>
        private static readonly string[] SlotNames = { "무기", "보조", "투구", "갑옷", "장갑", "신발", "목걸이", "반지", "반지", "어깨", "팔찌", "바지" };

        /// <summary>Grid order (3 columns × 4 rows): weapons + head, body, legs/feet/hands, accessories.</summary>
        private static readonly EquipSlot[] GridOrder =
        {
            EquipSlot.Weapon, EquipSlot.Offhand, EquipSlot.Helmet,
            EquipSlot.Shoulder, EquipSlot.Armor, EquipSlot.Gloves,
            EquipSlot.Pants, EquipSlot.Boots, EquipSlot.Necklace,
            EquipSlot.Bracelet, EquipSlot.Ring1, EquipSlot.Ring2,
        };

        private readonly GameObject _root, _detailCard;
        private readonly RectTransform _equipTab, _bagTab;
        private readonly Image[] _tabBgs = new Image[5];
        private readonly ItemGrid _grid;
        private readonly GameObject _expandPopup;
        private readonly Text _expandText, _count;
        private readonly Button _expand1, _expand10;
        private readonly Text _header, _detail;
        private readonly (Image bg, Text text)[] _equipCells = new (Image, Text)[EquipmentSet.SlotCount];
        private readonly Button _primary, _lock, _dismantle, _enhance;
        private readonly Text _primaryLabel, _lockLabel;
        private readonly BulkActionPopup _bulk;
        private readonly List<ItemInstance> _view = new List<ItemInstance>();
        private Tab _tab = Tab.All;

        private Inventory _bag;
        private PlayerProgression _progression;
        private long _selectedUid = -1;
        private EquipSlot? _selectedSlot;

        /// <summary>Feedback for actions (shown as a HUD toast).</summary>
        public event Action<string, Color> Message;
        /// <summary>(item, equipment of the current character) — opens the enhancement window.</summary>
        public event Action<ItemInstance, EquipmentSet> EnhanceRequested;
        /// <summary>The 물약 button (consumables window).</summary>
        public event Action PotionsRequested;

        public bool IsOpen => _root.activeSelf;

        public InventoryPanel(RectTransform canvas)
        {
            // Root: full screen but transparent (no backdrop), so the field stays visible and only the drawer/card take taps.
            var root = NewRect("InventoryPanel", canvas);
            Stretch(root);
            _root = root.gameObject;

            var drawer = NewImage("Drawer", root, new Color(0.07f, 0.08f, 0.12f, 1f)).rectTransform;
            drawer.anchorMin = new Vector2(1f, 0f);
            drawer.anchorMax = new Vector2(1f, 1f);
            drawer.pivot = new Vector2(1f, 0.5f);
            drawer.anchoredPosition = Vector2.zero;
            drawer.sizeDelta = new Vector2(DrawerWidth, 0f);
            var edge = NewImage("Edge", drawer, new Color(1f, 0.82f, 0.45f, 0.25f));
            var ert = edge.rectTransform;
            ert.anchorMin = new Vector2(0f, 0f);
            ert.anchorMax = new Vector2(0f, 1f);
            ert.pivot = new Vector2(0f, 0.5f);
            ert.sizeDelta = new Vector2(3f, 0f);
            edge.raycastTarget = false;

            // Header: 가방 · 물약 · 닫기, currencies under it.
            var title = NewText("Title", drawer, 36, TextAnchor.MiddleLeft);
            Anchor(title.rectTransform, new Vector2(0f, 1f), new Vector2(GridLeft + 100f, -52f), new Vector2(200f, 60f));
            title.text = "가방";
            var close = IconButton(drawer, "Close", ItemIcons.Menu("close"), null, new Vector2(84f, 72f), () => SetOpen(false));
            Anchor(close.background.rectTransform, new Vector2(1f, 1f), new Vector2(-24f - 42f, -52f), new Vector2(84f, 72f));
            var potions = IconButton(drawer, "Potions", ItemIcons.Menu("potion"), null, new Vector2(84f, 72f), () => PotionsRequested?.Invoke(),
                new Color(0.2f, 0.36f, 0.3f, 0.9f));
            Anchor(potions.background.rectTransform, new Vector2(1f, 1f), new Vector2(-24f - 42f - 96f, -52f), new Vector2(84f, 72f));
            _header = NewText("Currencies", drawer, 22, TextAnchor.MiddleLeft);
            Anchor(_header.rectTransform, new Vector2(0f, 1f), new Vector2(GridLeft + 282f, -108f), new Vector2(564f, 40f));
            _header.supportRichText = true;
            _header.resizeTextForBestFit = true;
            _header.resizeTextMinSize = 14;
            _header.resizeTextMaxSize = 22;

            // Vertical category tabs on the drawer's right edge.
            float tabX = GridLeft + ItemGrid.WidthFor(Columns) + 18f + 55f;
            for (int i = 0; i < Tabs.Length; i++)
            {
                var tab = Tabs[i].tab;
                var t = IconButton(drawer, $"Tab{tab}", ItemIcons.Menu(Tabs[i].icon), Tabs[i].caption, new Vector2(110f, 96f), () => ShowTab(tab), TabOff, 20);
                Anchor(t.background.rectTransform, new Vector2(0f, 1f), new Vector2(tabX, GridTop - 48f - i * 104f), new Vector2(110f, 96f));
                _tabBgs[i] = t.background;
            }

            // 착용 tab: the 12 worn slots, 3 × 4.
            _equipTab = NewRect("EquipmentTab", drawer);
            Stretch(_equipTab);
            for (int p = 0; p < GridOrder.Length; p++)
            {
                var slot = GridOrder[p];
                int i = (int)slot;
                int col = p % 3, row = p / 3;
                var b = NewButton(_equipTab, $"Equip{i}", "", 24, Color.white, () => SelectEquipped(slot));
                Anchor(b.background.rectTransform, new Vector2(0f, 1f),
                    new Vector2(GridLeft + EquipCell * 0.5f + 10f + col * (EquipCell + 34f), GridTop - EquipCell * 0.5f - row * (EquipCell + 44f)),
                    new Vector2(EquipCell, EquipCell));
                b.label.supportRichText = true;
                var caption = NewText("Caption", b.background.transform, 20, TextAnchor.UpperCenter);
                Anchor(caption.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, -16f), new Vector2(EquipCell, 26f));
                caption.text = SlotNames[i];
                caption.color = new Color(1f, 1f, 1f, 0.55f);
                LongPressTooltip.Attach(b.background.gameObject,
                    () => _progression != null ? ItemTooltips.Equipment(_progression.Equipment[slot], _progression.Equipment) : null);
                _equipCells[i] = (b.background, b.label);
            }

            // Item tabs: 4 columns, scrolls down (150 칸 at first, up to 550).
            _bagTab = NewRect("BagTab", drawer);
            Stretch(_bagTab);
            _grid = new ItemGrid(_bagTab, "Bag", new Vector2(GridLeft, GridTop), Columns, VisibleRows)
            {
                Capacity = () => _tab == Tab.All ? (_bag != null ? _bag.Capacity : 0) : Math.Max(Columns * VisibleRows, _view.Count),
                ItemAt = i => i < _view.Count ? _view[i] : null,
                IsSelected = item => item.Uid == _selectedUid,
                ShowUpgrade = item => _progression != null && IsUpgrade(item, _progression),
                Tooltip = item => ItemTooltips.EquipmentWithComparison(item, _progression),
            };
            _grid.Clicked += i =>
            {
                var item = i < _view.Count ? _view[i] : null;
                if (item == null) return;
                _selectedUid = item.Uid == _selectedUid ? -1 : item.Uid; // tap again = close the card
                _selectedSlot = null;
                Refresh();
            };

            // Bottom: 칸 수 + 칸 확장, then 정렬 · 일괄 분해 · 최적 장착.
            _count = NewText("Count", drawer, 28, TextAnchor.MiddleLeft);
            var crt = _count.rectTransform;
            crt.anchorMin = crt.anchorMax = new Vector2(0f, 0f);
            crt.pivot = new Vector2(0f, 0.5f);
            crt.anchoredPosition = new Vector2(GridLeft + 4f, 140f);
            crt.sizeDelta = new Vector2(260f, 50f);
            _count.supportRichText = true;
            var expand = NewButton(drawer, "ExpandBag", "칸 확장", 26, new Color(0.35f, 0.45f, 0.7f), () => SetExpandOpen(true));
            Anchor(expand.background.rectTransform, new Vector2(1f, 0f), new Vector2(-24f - 90f, 140f), new Vector2(180f, 56f));
            float bw = (DrawerWidth - GridLeft - 24f - 20f) / 3f;
            (string name, string text, Color color, Action act)[] buttons =
            {
                ("Sort", "정렬", new Color(0.3f, 0.34f, 0.42f), OnSort),
                ("BulkDismantle", "일괄 분해", new Color(0.3f, 0.45f, 0.6f), OnBulkDismantle),
                ("EquipBest", "최적 장착", new Color(0.25f, 0.55f, 0.95f), OnEquipBest),
            };
            for (int i = 0; i < buttons.Length; i++)
            {
                var b = NewButton(drawer, buttons[i].name, buttons[i].text, 26, buttons[i].color, buttons[i].act);
                Anchor(b.background.rectTransform, new Vector2(0f, 0f), new Vector2(GridLeft + bw * 0.5f + i * (bw + 10f), 64f), new Vector2(bw, 62f));
            }

            // Detail card (left of the drawer) — only while an item is selected.
            var card = NewImage("DetailCard", root, new Color(0.08f, 0.09f, 0.13f, 0.97f)).rectTransform;
            card.anchorMin = card.anchorMax = new Vector2(1f, 1f);
            card.pivot = new Vector2(1f, 1f);
            card.anchoredPosition = new Vector2(-DrawerWidth - 16f, GridTop + 10f);
            card.sizeDelta = new Vector2(440f, 700f);
            _detailCard = card.gameObject;
            var cardClose = IconButton(card, "DetailClose", ItemIcons.Menu("close"), null, new Vector2(60f, 56f), () =>
            {
                ClearSelection();
                Refresh();
            }, new Color(0f, 0f, 0f, 0f));
            Anchor(cardClose.background.rectTransform, new Vector2(1f, 1f), new Vector2(-36f, -34f), new Vector2(60f, 56f));
            _detail = NewText("Detail", card, 24, TextAnchor.UpperLeft);
            _detail.rectTransform.anchorMin = _detail.rectTransform.anchorMax = new Vector2(0f, 1f);
            _detail.rectTransform.pivot = new Vector2(0f, 1f);
            _detail.rectTransform.anchoredPosition = new Vector2(24f, -20f);
            _detail.rectTransform.sizeDelta = new Vector2(350f, 420f);
            _detail.horizontalOverflow = HorizontalWrapMode.Wrap;
            _detail.supportRichText = true;

            var enhance = NewButton(card, "Enhance", "강화", 30, new Color(0.85f, 0.55f, 0.2f), OnEnhance);
            Anchor(enhance.background.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 196f), new Vector2(392f, 62f));
            _enhance = enhance.button;
            var primary = NewButton(card, "PrimaryAction", "장착", 30, new Color(0.25f, 0.55f, 0.95f), OnPrimary);
            Anchor(primary.background.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 122f), new Vector2(392f, 62f));
            _primary = primary.button;
            _primaryLabel = primary.label;
            var lockButton = NewButton(card, "Lock", "잠금", 28, new Color(0.45f, 0.42f, 0.3f), OnLock);
            Anchor(lockButton.background.rectTransform, new Vector2(0.5f, 0f), new Vector2(-100f, 48f), new Vector2(192f, 60f));
            _lock = lockButton.button;
            _lockLabel = lockButton.label;
            var dismantle = NewButton(card, "Dismantle", "분해", 28, new Color(0.3f, 0.45f, 0.6f), OnDismantle);
            Anchor(dismantle.background.rectTransform, new Vector2(0.5f, 0f), new Vector2(100f, 48f), new Vector2(192f, 60f));
            _dismantle = dismantle.button;
            _detailCard.SetActive(false);

            // Popups cover the whole screen.
            _bulk = new BulkActionPopup(root);
            _bulk.Message += (m, c) => Message?.Invoke(m, c);

            // 칸 확장 popup: +1칸 / +10칸 for 샘결정.
            var popDim = NewImage("ExpandPopup", root, new Color(0f, 0f, 0f, 0.55f));
            Stretch(popDim.rectTransform);
            _expandPopup = popDim.gameObject;
            var pop = NewImage("Frame", popDim.transform, new Color(0.11f, 0.12f, 0.16f, 0.98f)).rectTransform;
            Anchor(pop, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760f, 400f));
            _expandText = NewText("Text", pop, 28, TextAnchor.UpperCenter);
            Anchor(_expandText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(700f, 170f));
            _expandText.supportRichText = true;
            _expandText.horizontalOverflow = HorizontalWrapMode.Wrap;
            var e1 = NewButton(pop, "Expand1", "", 26, new Color(0.25f, 0.55f, 0.95f), () => OnExpand(1));
            Anchor(e1.background.rectTransform, new Vector2(0.5f, 0f), new Vector2(-240f, 70f), new Vector2(220f, 70f));
            e1.label.supportRichText = true;
            _expand1 = e1.button;
            var e10 = NewButton(pop, "Expand10", "", 26, new Color(0.25f, 0.55f, 0.95f), () => OnExpand(10));
            Anchor(e10.background.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(220f, 70f));
            e10.label.supportRichText = true;
            _expand10 = e10.button;
            var popClose = NewButton(pop, "Close", "닫기", 26, new Color(0.5f, 0.3f, 0.3f), () => SetExpandOpen(false));
            Anchor(popClose.background.rectTransform, new Vector2(0.5f, 0f), new Vector2(240f, 70f), new Vector2(220f, 70f));
            _expandPopup.SetActive(false);

            ShowTab(Tab.All);
            _root.SetActive(false);
        }

        public void Bind(Inventory bag, PlayerProgression progression)
        {
            if (_bag != null) _bag.Changed -= Refresh;
            _bag = bag;
            _progression = progression;
            if (_bag != null) _bag.Changed += Refresh;
            ClearSelection();
            Refresh();
        }

        public void SetOpen(bool open)
        {
            _root.SetActive(open);
            if (open)
            {
                _root.transform.SetAsLastSibling();
                Refresh();
            }
            else
            {
                _bulk.Close();
                _expandPopup.SetActive(false);
            }
        }

        public void Refresh()
        {
            if (!IsOpen || _bag == null || _progression == null) return;
            var equipment = _progression.Equipment;

            _count.text = $"<color=#AAAAAA>칸</color> {_bag.Items.Count} / {_bag.Capacity}";
            _header.text = $"<color=#FFD25A>골드 {_bag.Gold:N0}</color>   " +
                           $"<color=#8CD8FF>파편 조각 {_bag.Shards:N0}</color>   <color=#E39CFF>균열 핵 {_bag.RiftCores:N0}</color>   " +
                           $"<color=#FFB066>주문서 {_bag.WeaponScrolls:N0}·{_bag.ArmorScrolls:N0}·{_bag.AccessoryScrolls:N0}</color>";

            for (int i = 0; i < EquipmentSet.SlotCount; i++)
            {
                var item = equipment.Slots[i];
                var (bg, text) = _equipCells[i];
                bool selected = _selectedSlot == (EquipSlot)i;
                bg.color = item != null ? CellColor(item.Grade, selected) : new Color(0.18f, 0.19f, 0.23f, selected ? 1f : 0.8f);
                text.text = "";
                // Empty slots show a faint silhouette of what goes there.
                var type = ItemStats.TypeOf((EquipSlot)i);
                ItemSlot.Decorate(bg, item != null ? ItemIcons.For(item) : ItemIcons.Equipment(type), EnhanceTag(item), null,
                    item != null ? Color.white : new Color(0.22f, 0.24f, 0.3f, 0.6f));
            }

            if (_tab != Tab.Worn)
            {
                _view.Clear();
                foreach (var item in _bag.Items)
                    if (InTab(item, _tab)) _view.Add(item);
                _grid.Refresh();
            }
            RefreshExpand();

            RefreshDetail(equipment);
        }

        private void RefreshDetail(EquipmentSet equipment)
        {
            ItemInstance item = _selectedSlot.HasValue ? equipment[_selectedSlot.Value] : _bag.Find(_selectedUid);
            bool equipped = _selectedSlot.HasValue;
            _primary.gameObject.SetActive(item != null);
            _enhance.gameObject.SetActive(item != null);
            _lock.gameObject.SetActive(item != null && !equipped);
            _dismantle.gameObject.SetActive(item != null && !equipped);
            if (_detailCard.activeSelf != (item != null)) _detailCard.SetActive(item != null);
            if (item == null)
            {
                ClearSelection();
                return;
            }

            _primaryLabel.text = equipped ? "해제" : "장착";
            _lockLabel.text = item.Locked ? "잠금 해제" : "잠금";
            _dismantle.interactable = !item.Locked;
            int classId = _progression.Class != null ? (int)_progression.Class.Id : -1;
            bool classOk = item.CanBeWornBy(classId);
            _primary.interactable = equipped || classOk;

            var sb = new StringBuilder();
            sb.Append($"<size=29><color=#{ColorUtility.ToHtmlStringRGB(ItemCatalog.GradeColor(item.Grade))}>{item.DisplayName}</color></size>\n");
            sb.Append($"<color=#{ColorUtility.ToHtmlStringRGB(ItemCatalog.GradeColor(item.Grade))}>{ItemGrades.DisplayName(item.Grade)}</color> " +
                      $"{ItemTooltips.TypeName(item.SlotType)}\n");
            string cls = ItemTooltips.ClassLine(item);
            if (cls != null) sb.Append(classOk ? $"{cls}\n" : $"<color=#FF7766>{cls}</color>\n");
            sb.Append("\n");
            sb.Append($"<b>{ItemStats.Format(item.MainStat, item.EffectiveMainValue)}</b>");
            if (item.HasSub) sb.Append($"\n<b>{ItemStats.Format(item.SubStat, item.EffectiveSubValue)}</b>");
            if (item.Enhance > 0) sb.Append($"\n<color=#AAAAAA>(강화 ×{Enhancement.MainMultiplier(item.Enhance):0.00} 적용)</color>");
            sb.Append("\n");
            if (item.Options.Count > 0)
            {
                sb.Append("<color=#AAAAAA>— 옵션 —</color>\n");
                ItemTooltips.AppendOptions(sb, item);
            }

            ItemTooltips.AppendSet(sb, item, equipment.Slots);

            if (!equipped)
            {
                sb.Append('\n');
                ItemTooltips.AppendComparison(sb, item, _progression, compact: true);
                sb.Append(item.Locked
                    ? "<color=#FFD25A>잠금 — 판매·분해 안 됨</color>"
                    : $"<color=#AAAAAA>분해 시 {ItemInstance.DismantleText}</color>");
            }
            _detail.text = sb.ToString();
        }

        // ---------- 칸 확장 ----------

        private static Core.Cosmetics.CosmeticCollection Wallet => PrototypeBootstrap.Instance != null ? PrototypeBootstrap.Instance.Cosmetics : null;

        private void SetExpandOpen(bool open)
        {
            _expandPopup.SetActive(open);
            if (open)
            {
                _expandPopup.transform.SetAsLastSibling();
                RefreshExpand();
            }
        }

        private void RefreshExpand()
        {
            if (!_expandPopup.activeSelf || _bag == null) return;
            int crystals = Wallet != null ? Wallet.Crystals : 0;
            int left = _bag.ExpandableSlots;
            _expandText.text = $"<size=34>가방 칸 확장</size>\n\n가방 {_bag.Capacity} / 최대 {Inventory.MaxCapacity}칸\n" +
                               $"1칸 <color=#8FD3FF>샘결정 {Inventory.ExpandCostPerSlot}</color>    보유 <color=#8FD3FF>샘결정 {crystals:N0}</color>" +
                               (left <= 0 ? "\n<color=#FFD25A>최대 칸 수입니다</color>" : "");
            SetExpandButton(_expand1, 1, left, crystals);
            SetExpandButton(_expand10, 10, left, crystals);
        }

        private static void SetExpandButton(Button button, int slots, int left, int crystals)
        {
            int n = Math.Min(slots, left);
            var label = button.GetComponentInChildren<Text>();
            label.text = n > 0 ? $"+{n}칸\n<size=20>샘결정 {n * Inventory.ExpandCostPerSlot}</size>" : $"+{slots}칸";
            button.interactable = n > 0 && crystals >= n * Inventory.ExpandCostPerSlot;
        }

        private void OnExpand(int slots)
        {
            if (_bag == null) return;
            int bought = _bag.Expand(Wallet, slots);
            if (bought > 0) Message?.Invoke($"가방 +{bought}칸 ({_bag.Capacity}/{Inventory.MaxCapacity})", new Color(0.55f, 0.85f, 1f));
            else if (_bag.ExpandableSlots <= 0) Message?.Invoke("가방이 최대 칸 수입니다", new Color(1f, 0.6f, 0.5f));
            else Message?.Invoke("샘결정이 부족합니다", new Color(1f, 0.55f, 0.45f));
            Refresh();
            RefreshExpand();
        }

        private static Color CellColor(ItemGrade grade, bool selected) =>
            Color.Lerp(ItemCatalog.GradeColor(grade), Color.black, selected ? 0.15f : 0.45f);

        private static string EnhanceTag(ItemInstance item) =>
            item != null && item.Enhance > 0 ? $"<color=#FFD25A>+{item.Enhance}</color>" : null;


        // ---------- selection & actions ----------

        private static bool InTab(ItemInstance item, Tab tab)
        {
            switch (tab)
            {
                case Tab.Weapons: return item.SlotType == ItemSlotType.Weapon || item.SlotType == ItemSlotType.Offhand;
                case Tab.Accessories:
                    return item.SlotType == ItemSlotType.Necklace || item.SlotType == ItemSlotType.Ring || item.SlotType == ItemSlotType.Bracelet;
                case Tab.Armor: return !InTab(item, Tab.Weapons) && !InTab(item, Tab.Accessories);
                default: return true;
            }
        }

        /// <summary>Category tab (or 착용 = worn slots). Switching closes the detail card and scrolls to the top.</summary>
        private void ShowTab(Tab tab)
        {
            _tab = tab;
            bool worn = tab == Tab.Worn;
            _equipTab.gameObject.SetActive(worn);
            _bagTab.gameObject.SetActive(!worn);
            for (int i = 0; i < Tabs.Length; i++) _tabBgs[i].color = Tabs[i].tab == tab ? TabOn : TabOff;
            _grid.ScrollToTop();
            ClearSelection();
            Refresh();
        }

        private void SelectEquipped(EquipSlot slot)
        {
            if (_progression == null || _progression.Equipment[slot] == null) return;
            _selectedSlot = _selectedSlot == slot ? (EquipSlot?)null : slot; // tap again = close the card
            _selectedUid = -1;
            Refresh();
        }

        private void ClearSelection()
        {
            _selectedUid = -1;
            _selectedSlot = null;
        }

        private void OnPrimary()
        {
            if (_bag == null || _progression == null) return;
            var equipment = _progression.Equipment;
            var result = _selectedSlot.HasValue
                ? equipment.Unequip(_bag, _selectedSlot.Value)
                : equipment.Equip(_bag, _selectedUid, _progression.Level, null,
                    _progression.Class != null ? (int)_progression.Class.Id : -1);

            switch (result)
            {
                case EquipResult.LevelTooLow: Message?.Invoke("레벨이 부족합니다", new Color(1f, 0.5f, 0.4f)); break;
                case EquipResult.WrongClass: Message?.Invoke("다른 직업의 전용 장비입니다", new Color(1f, 0.5f, 0.4f)); break;
                case EquipResult.InventoryFull: Message?.Invoke("가방이 가득 찼습니다", new Color(1f, 0.5f, 0.4f)); break;
                case EquipResult.Success: ClearSelection(); break;
            }
            Refresh();
        }

        private void OnEnhance()
        {
            if (_progression == null) return;
            var item = _selectedSlot.HasValue ? _progression.Equipment[_selectedSlot.Value] : _bag?.Find(_selectedUid);
            if (item != null) EnhanceRequested?.Invoke(item, _progression.Equipment);
        }

        /// <summary>True if wearing <paramref name="item"/> would raise the current character's 전투력.</summary>
        internal static bool IsUpgrade(ItemInstance item, PlayerProgression progression) =>
            GearBalance.UpgradeGain(progression, item, out _) >= GearBalance.MinUpgradeGain;

        /// <summary>일괄 판매/분해 never touch items better than what the current character wears (▲).</summary>
        internal static Predicate<ItemInstance> KeepUpgradesFor(PlayerProgression progression) => item => IsUpgrade(item, progression);

        private bool KeepUpgrade(ItemInstance item) => IsUpgrade(item, _progression);

        private void OnLock()
        {
            var item = _bag?.Find(_selectedUid);
            if (item == null) return;
            _bag.SetLocked(item.Uid, !item.Locked);
            Message?.Invoke(item.Locked ? $"잠금: {item.DisplayName}" : $"잠금 해제: {item.DisplayName}", new Color(1f, 0.85f, 0.45f));
            Refresh();
        }

        /// <summary>최적 장착: wears every ▲ item that raises 전투력, best first.</summary>
        private void OnEquipBest()
        {
            if (_bag == null || _progression == null) return;
            int n = GearBalance.EquipBest(_progression, _bag, out int before, out int after);
            Message?.Invoke(n > 0 ? $"최적 장착 {n}개 · 전투력 {before:N0} → {after:N0} (+{after - before:N0})" : "지금보다 좋은 장비가 없습니다",
                n > 0 ? new Color(0.55f, 1f, 0.65f) : new Color(0.8f, 0.85f, 0.9f));
            ClearSelection();
            Refresh();
        }

        private void OnSort()
        {
            if (_bag == null) return;
            _bag.SortItems();
            Refresh();
        }

        private void OnBulkDismantle()
        {
            if (_bag == null) return;
            _bulk.Open("일괄 분해", "분해", grades =>
            {
                var list = _bag.BulkCandidates(grades, KeepUpgrade);
                float expected = list.Count * ItemInstance.DismantleChance * ItemInstance.ShardsPerDismantle;
                return (list.Count, $"<color=#8CD8FF>파편 조각 약 +{expected:N0}</color> <color=#AAAAAA>(개당 {ItemInstance.DismantleChance * 100f:0}%)</color>");
            }, grades =>
            {
                var (count, shards) = _bag.DismantleAll(grades, KeepUpgrade);
                ClearSelection();
                Refresh();
                return count > 0 ? $"{count}개 분해: 파편 조각 +{shards:N0}" : null;
            });
        }

        private void OnDismantle()
        {
            var item = _bag?.Find(_selectedUid);
            if (item == null) return;
            if (item.Locked)
            {
                Message?.Invoke("잠긴 아이템은 분해할 수 없습니다", new Color(1f, 0.5f, 0.4f));
                return;
            }
            if (_bag.Dismantle(item.Uid, out int shards))
                Message?.Invoke(shards > 0 ? $"분해: 파편 조각 +{shards}" : "분해: 파편 조각 없음", new Color(0.55f, 0.85f, 1f));
            ClearSelection();
            Refresh();
        }
    }
}
