using System;
using ProjectJ.Core.Items;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.UI;
using static ProjectJ.UI.HudKit;

namespace ProjectJ.UI
{
    /// <summary>
    /// "새 장비 장착?" — next to the 자동 전투 switch for 5 seconds after picking up equipment that beats what the
    /// current class wears (<see cref="GearBalance.UpgradeGain"/>). 장착 wears it in the slot that gains the most.
    /// Hold the icon for the item description.
    /// </summary>
    internal sealed class UpgradePrompt
    {
        public const float Seconds = 5f;
        /// <summary>Upgrades smaller than this (+0.5% 전투력) aren't worth a popup.</summary>
        public const float MinGain = GearBalance.MinUpgradeGain;

        private readonly GameObject _root;
        private readonly Image _frame, _timer;
        private readonly Text _text;
        private ItemInstance _item;
        private EquipSlot _slot;
        private float _shownAt;

        public event Action<string, Color> Message;
        public bool IsShowing => _root.activeSelf;
        public ItemInstance Item => IsShowing ? _item : null;

        public UpgradePrompt(RectTransform canvas, Vector2 position)
        {
            var bg = NewImage("UpgradePrompt", canvas, new Color(0.07f, 0.08f, 0.11f, 0.92f));
            Anchor(bg.rectTransform, new Vector2(1f, 0f), position, new Vector2(430f, 120f));
            _root = bg.gameObject;
            var outline = bg.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(1f, 0.85f, 0.45f, 0.8f);
            outline.effectDistance = new Vector2(2f, -2f);

            _frame = ItemSlot.Create(bg.transform, "Icon", null, Color.white,
                () => _item != null ? ItemTooltips.Equipment(_item) : null);
            Anchor(_frame.rectTransform, new Vector2(0f, 0.5f), new Vector2(58f, 4f), new Vector2(92f, 92f));

            _text = NewText("Text", bg.transform, 24, TextAnchor.MiddleLeft);
            Anchor(_text.rectTransform, new Vector2(0f, 0.5f), new Vector2(214f, 4f), new Vector2(190f, 100f));
            _text.supportRichText = true;
            _text.horizontalOverflow = HorizontalWrapMode.Wrap;

            var equip = NewButton(bg.transform, "Equip", "장착", 28, new Color(0.25f, 0.55f, 0.95f), Equip);
            Anchor(equip.background.rectTransform, new Vector2(1f, 0.5f), new Vector2(-62f, 4f), new Vector2(104f, 76f));

            _timer = NewImage("Timer", bg.transform, new Color(1f, 0.82f, 0.4f, 0.9f));
            var trt = _timer.rectTransform;
            trt.anchorMin = new Vector2(0f, 0f);
            trt.anchorMax = new Vector2(1f, 0f);
            trt.pivot = new Vector2(0f, 0f);
            trt.sizeDelta = new Vector2(0f, 6f);
            trt.anchoredPosition = Vector2.zero;
            _timer.raycastTarget = false;
            _timer.type = Image.Type.Filled;
            _timer.fillMethod = Image.FillMethod.Horizontal;

            _root.SetActive(false);
        }

        /// <summary>Shows the prompt if <paramref name="item"/> is an upgrade for the current character. True if shown.</summary>
        public bool Offer(PlayerProgression progression, ItemInstance item)
        {
            if (progression == null || item == null) return false;
            float gain = GearBalance.Compare(progression, item, out var slot, out int before, out int after);
            if (gain < MinGain) return false;
            _item = item;
            _slot = slot;
            _shownAt = Time.unscaledTime;
            _frame.color = ItemCatalog.GradeColor(item.Grade);
            ItemSlot.Decorate(_frame, ItemIcons.For(item), item.Enhance > 0 ? $"+{item.Enhance}" : null, null);
            string color = ColorUtility.ToHtmlStringRGB(ItemCatalog.GradeColor(item.Grade));
            _text.text = $"<color=#{color}>{item.DisplayName}</color>\n<size=20>전투력 <color=#7CFF9A>+{after - before:N0}</color></size>";
            _timer.fillAmount = 1f;
            if (Debug.isDebugBuild) Debug.Log($"[Upgrade] {item.DisplayName} 전투력 {before} → {after} → {slot}");
            _root.SetActive(true);
            _root.transform.SetAsLastSibling();
            return true;
        }

        public void Hide()
        {
            _root.SetActive(false);
            _item = null;
        }

        /// <summary>Counts down the 5 seconds; closes early if the item left the bag (sold, worn, moved).</summary>
        public void Tick()
        {
            if (!IsShowing) return;
            float left = Seconds - (Time.unscaledTime - _shownAt);
            var boot = PrototypeBootstrap.Instance;
            if (left <= 0f || boot == null || _item == null || boot.Bag.Find(_item.Uid) == null)
            {
                Hide();
                return;
            }
            _timer.fillAmount = left / Seconds;
        }

        /// <summary>The 장착 button.</summary>
        public void Equip()
        {
            var boot = PrototypeBootstrap.Instance;
            var progression = PrototypeBootstrap.Player != null ? PrototypeBootstrap.Player.GetComponent<PlayerProgression>() : null;
            if (boot == null || progression == null || _item == null)
            {
                Hide();
                return;
            }
            var item = _item;
            var result = progression.Equipment.Equip(boot.Bag, item.Uid, progression.Level, _slot,
                progression.Class != null ? (int)progression.Class.Id : -1);
            var bad = new Color(1f, 0.5f, 0.4f);
            switch (result)
            {
                case EquipResult.Success: Message?.Invoke($"장착: {item.DisplayName}", ItemCatalog.GradeColor(item.Grade)); break;
                case EquipResult.InventoryFull: Message?.Invoke("가방이 가득 찼습니다", bad); break;
                case EquipResult.LevelTooLow: Message?.Invoke("레벨이 부족합니다", bad); break;
                case EquipResult.WrongClass: Message?.Invoke("다른 직업의 전용 장비입니다", bad); break;
                default: Message?.Invoke("장착할 수 없습니다", bad); break;
            }
            Hide();
        }
    }
}
