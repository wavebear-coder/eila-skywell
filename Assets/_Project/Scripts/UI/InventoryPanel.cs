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
    /// Modal bag window: equipment slots (left), shared bag grid (middle) with ▲ on upgrades and 잠금 badges, selected item
    /// detail with equip/unequip, lock and dismantle (right), plus 정렬 · 일괄 분해. Selling only happens at the 잡화상
    /// (town NPC). Rebuilt from data on every change; placeholder visuals.
    /// </summary>
    internal sealed class InventoryPanel
    {
        private const int Columns = 8;
        private const float Cell = 100f, Gap = 8f, EquipCell = 120f;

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

        private readonly GameObject _root;
        private readonly RectTransform _bagRoot;
        private readonly Text _header, _detail;
        private readonly (Image bg, Text text)[] _equipCells = new (Image, Text)[EquipmentSet.SlotCount];
        private readonly Button _primary, _lock, _dismantle, _enhance;
        private readonly Text _primaryLabel, _lockLabel;
        private readonly BulkActionPopup _bulk;
        private (Image bg, Text text, Image frame, Text upgrade, GameObject locked)[] _bagCells =
            Array.Empty<(Image, Text, Image, Text, GameObject)>();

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
            var dim = NewImage("InventoryPanel", canvas, new Color(0f, 0f, 0f, 0.45f));
            Stretch(dim.rectTransform);
            _root = dim.gameObject;

            var frame = NewImage("Frame", dim.transform, new Color(0.08f, 0.09f, 0.12f, 0.96f)).rectTransform;
            Anchor(frame, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1760f, 860f));

            _header = NewText("Header", frame, 34, TextAnchor.MiddleLeft);
            Anchor(_header.rectTransform, new Vector2(0f, 1f), new Vector2(560f, -50f), new Vector2(1040f, 60f));
            _header.supportRichText = true;

            var close = NewButton(frame, "Close", "닫기", 30, new Color(0.5f, 0.3f, 0.3f), () => SetOpen(false));
            Anchor(close.background.rectTransform, new Vector2(1f, 1f), new Vector2(-100f, -50f), new Vector2(140f, 60f));
            var potions = NewButton(frame, "Potions", "물약", 30, new Color(0.3f, 0.5f, 0.4f), () => PotionsRequested?.Invoke());
            Anchor(potions.background.rectTransform, new Vector2(1f, 1f), new Vector2(-260f, -50f), new Vector2(140f, 60f));

            // Equipment: 3 × 4 grid on the left.
            for (int p = 0; p < GridOrder.Length; p++)
            {
                var slot = GridOrder[p];
                int i = (int)slot;
                int col = p % 3, row = p / 3;
                var b = NewButton(frame, $"Equip{i}", "", 24, Color.white, () => SelectEquipped(slot));
                Anchor(b.background.rectTransform, new Vector2(0f, 1f),
                    new Vector2(60f + EquipCell * 0.5f + col * (EquipCell + 14f), -165f - row * (EquipCell + 40f)),
                    new Vector2(EquipCell, EquipCell));
                b.label.supportRichText = true;
                var caption = NewText("Caption", b.background.transform, 20, TextAnchor.UpperCenter);
                Anchor(caption.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, -18f), new Vector2(EquipCell, 26f));
                caption.text = SlotNames[i];
                caption.color = new Color(1f, 1f, 1f, 0.55f);
                LongPressTooltip.Attach(b.background.gameObject,
                    () => _progression != null ? ItemTooltips.Equipment(_progression.Equipment[slot], _progression.Equipment) : null);
                _equipCells[i] = (b.background, b.label);
            }

            // Bag grid in the middle.
            _bagRoot = NewRect("Bag", frame);
            _bagRoot.anchorMin = _bagRoot.anchorMax = new Vector2(0f, 1f);
            _bagRoot.pivot = new Vector2(0f, 1f);
            _bagRoot.anchoredPosition = new Vector2(520f, -110f);
            _bagRoot.sizeDelta = new Vector2(Columns * (Cell + Gap), 5 * (Cell + Gap));

            // Detail column on the right.
            _detail = NewText("Detail", frame, 24, TextAnchor.UpperLeft);
            _detail.rectTransform.anchorMin = _detail.rectTransform.anchorMax = new Vector2(1f, 1f);
            _detail.rectTransform.pivot = new Vector2(0f, 1f);
            _detail.rectTransform.anchoredPosition = new Vector2(-370f, -120f);
            _detail.rectTransform.sizeDelta = new Vector2(340f, 440f);
            _detail.horizontalOverflow = HorizontalWrapMode.Wrap;
            _detail.supportRichText = true;

            var enhance = NewButton(frame, "Enhance", "강화", 30, new Color(0.85f, 0.55f, 0.2f), OnEnhance);
            Anchor(enhance.background.rectTransform, new Vector2(1f, 0f), new Vector2(-200f, 265f), new Vector2(320f, 64f));
            _enhance = enhance.button;

            var primary = NewButton(frame, "PrimaryAction", "장착", 30, new Color(0.25f, 0.55f, 0.95f), OnPrimary);
            Anchor(primary.background.rectTransform, new Vector2(1f, 0f), new Vector2(-200f, 190f), new Vector2(320f, 64f));
            _primary = primary.button;
            _primaryLabel = primary.label;
            var lockButton = NewButton(frame, "Lock", "잠금", 28, new Color(0.45f, 0.42f, 0.3f), OnLock);
            Anchor(lockButton.background.rectTransform, new Vector2(1f, 0f), new Vector2(-285f, 105f), new Vector2(150f, 60f));
            _lock = lockButton.button;
            _lockLabel = lockButton.label;
            var dismantle = NewButton(frame, "Dismantle", "분해", 28, new Color(0.3f, 0.45f, 0.6f), OnDismantle);
            Anchor(dismantle.background.rectTransform, new Vector2(1f, 0f), new Vector2(-115f, 105f), new Vector2(150f, 60f));
            _dismantle = dismantle.button;

            // Under the bag grid: 정렬 · 일괄 분해 (selling is at the 잡화상 only).
            var sort = NewButton(frame, "Sort", "정렬", 28, new Color(0.3f, 0.34f, 0.42f), OnSort);
            Anchor(sort.background.rectTransform, new Vector2(0f, 1f), new Vector2(600f, -710f), new Vector2(160f, 60f));
            var bulk = NewButton(frame, "BulkDismantle", "일괄 분해", 28, new Color(0.3f, 0.45f, 0.6f), OnBulkDismantle);
            Anchor(bulk.background.rectTransform, new Vector2(0f, 1f), new Vector2(790f, -710f), new Vector2(190f, 60f));
            var best = NewButton(frame, "EquipBest", "최적 장착", 28, new Color(0.25f, 0.55f, 0.95f), OnEquipBest);
            Anchor(best.background.rectTransform, new Vector2(0f, 1f), new Vector2(990f, -710f), new Vector2(190f, 60f));
            var hint = NewText("SellHint", frame, 20, TextAnchor.MiddleLeft);
            Anchor(hint.rectTransform, new Vector2(0f, 1f), new Vector2(1240f, -710f), new Vector2(280f, 60f));
            hint.text = "판매는 마을 잡화상 모라에게서";
            hint.color = new Color(1f, 1f, 1f, 0.5f);

            _bulk = new BulkActionPopup(frame);
            _bulk.Message += (m, c) => Message?.Invoke(m, c);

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
            if (open) Refresh();
            else _bulk.Close();
        }

        public void Refresh()
        {
            if (!IsOpen || _bag == null || _progression == null) return;
            var equipment = _progression.Equipment;

            _header.text = $"가방 {_bag.Items.Count}/{_bag.Capacity}    <color=#FFD25A>골드 {_bag.Gold:N0}</color>    " +
                           $"<color=#8CD8FF>파편 조각 {_bag.Shards:N0}</color>    <color=#E39CFF>균열 핵 {_bag.RiftCores:N0}</color>    " +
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
                ItemSlot.Decorate(bg, item != null ? ItemIcons.For(item) : ItemIcons.Equipment(type), EnhanceTag(item), LevelTag(item),
                    item != null ? Color.white : new Color(0.22f, 0.24f, 0.3f, 0.6f));
            }

            RebuildBagCells(_bag.Capacity);
            for (int i = 0; i < _bagCells.Length; i++)
            {
                var (bg, text, frame, upgrade, locked) = _bagCells[i];
                var item = i < _bag.Items.Count ? _bag.Items[i] : null;
                bool selected = item != null && item.Uid == _selectedUid;
                bg.color = item != null ? CellColor(item.Grade, selected) : new Color(0.15f, 0.16f, 0.2f, 0.8f);
                frame.enabled = selected;
                text.text = "";
                ItemSlot.Decorate(bg, item != null ? ItemIcons.For(item) : null, EnhanceTag(item), LevelTag(item));
                upgrade.enabled = item != null && IsUpgrade(item, _progression);
                upgrade.transform.SetAsLastSibling();
                locked.SetActive(item != null && item.Locked);
                locked.transform.SetAsLastSibling();
            }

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
            if (item == null)
            {
                ClearSelection();
                _detail.text = "<color=#999999>아이템을 선택하세요</color>";
                return;
            }

            _primaryLabel.text = equipped ? "해제" : "장착";
            _lockLabel.text = item.Locked ? "잠금 해제" : "잠금";
            _dismantle.interactable = !item.Locked;
            bool levelOk = _progression.Level >= item.RequiredLevel;
            int classId = _progression.Class != null ? (int)_progression.Class.Id : -1;
            bool classOk = item.CanBeWornBy(classId);
            _primary.interactable = equipped || (levelOk && classOk);

            var sb = new StringBuilder();
            sb.Append($"<size=32><color=#{ColorUtility.ToHtmlStringRGB(ItemCatalog.GradeColor(item.Grade))}>{item.DisplayName}</color></size>\n");
            sb.Append($"<color=#{ColorUtility.ToHtmlStringRGB(ItemCatalog.GradeColor(item.Grade))}>{ItemGrades.DisplayName(item.Grade)}</color> " +
                      $"{ItemTooltips.TypeName(item.SlotType)} · 아이템 Lv.{item.ItemLevel}\n");
            string cls = ItemTooltips.ClassLine(item);
            if (cls != null) sb.Append(classOk ? $"{cls}\n" : $"<color=#FF7766>{cls}</color>\n");
            sb.Append(levelOk ? $"착용 가능 Lv.{item.RequiredLevel}\n\n" : $"<color=#FF7766>착용 Lv.{item.RequiredLevel} 필요</color>\n\n");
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

        private void RebuildBagCells(int capacity)
        {
            if (_bagCells.Length == capacity) return;
            foreach (var c in _bagCells) UnityEngine.Object.Destroy(c.bg.gameObject);
            _bagCells = new (Image, Text, Image, Text, GameObject)[capacity];
            for (int i = 0; i < capacity; i++)
            {
                int index = i;
                var b = NewButton(_bagRoot, $"Cell{i}", "", 22, Color.white, () => SelectBag(index));
                var rt = b.background.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2((i % Columns) * (Cell + Gap), -(i / Columns) * (Cell + Gap));
                rt.sizeDelta = new Vector2(Cell, Cell);
                b.label.supportRichText = true;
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
                    _bag != null && index < _bag.Items.Count ? ItemTooltips.EquipmentWithComparison(_bag.Items[index], _progression) : null);
                _bagCells[i] = (b.background, b.label, frame, up, lockBadge.gameObject);
            }
        }

        private static Color CellColor(ItemGrade grade, bool selected) =>
            Color.Lerp(ItemCatalog.GradeColor(grade), Color.black, selected ? 0.15f : 0.45f);

        private static string EnhanceTag(ItemInstance item) =>
            item != null && item.Enhance > 0 ? $"<color=#FFD25A>+{item.Enhance}</color>" : null;

        private static string LevelTag(ItemInstance item) => item != null ? $"<size=17>Lv.{item.ItemLevel}</size>" : null;

        // ---------- selection & actions ----------

        private void SelectBag(int index)
        {
            if (_bag == null || index >= _bag.Items.Count) return;
            _selectedUid = _bag.Items[index].Uid;
            _selectedSlot = null;
            Refresh();
        }

        private void SelectEquipped(EquipSlot slot)
        {
            if (_progression == null || _progression.Equipment[slot] == null) return;
            _selectedSlot = slot;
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
