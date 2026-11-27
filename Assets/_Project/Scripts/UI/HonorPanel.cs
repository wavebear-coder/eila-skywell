using System;
using System.Text;
using ProjectJ.Core.Items;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.UI;
using static ProjectJ.UI.HudKit;

namespace ProjectJ.UI
{
    /// <summary>명예 창 (메뉴 ▸ 명예). Left: 명예 상점. Right: 복수 목록 (display only).</summary>
    internal sealed class HonorPanel
    {
        private const float RowStep = 78f;

        private readonly GameObject _root;
        private readonly Text _balance, _revenge;

        public event Action<string, Color> Message;
        public bool IsOpen => _root.activeSelf;

        private static PrototypeBootstrap Boot => PrototypeBootstrap.Instance;

        public HonorPanel(RectTransform canvas)
        {
            var dim = NewImage("HonorPanel", canvas, new Color(0f, 0f, 0f, 0.5f));
            Stretch(dim.rectTransform);
            _root = dim.gameObject;
            var frame = NewImage("Frame", dim.transform, new Color(0.08f, 0.09f, 0.12f, 0.97f)).rectTransform;
            Anchor(frame, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400f, 860f));
            var title = NewText("Title", frame, 40, TextAnchor.MiddleLeft);
            Anchor(title.rectTransform, new Vector2(0f, 1f), new Vector2(200f, -55f), new Vector2(300f, 60f));
            title.text = "명예";
            _balance = NewText("Balance", frame, 30, TextAnchor.MiddleLeft);
            Anchor(_balance.rectTransform, new Vector2(0f, 1f), new Vector2(560f, -55f), new Vector2(400f, 60f));
            // Hand-written to match HonorRules.Pays: change it together with that list when the content ships.
            var source = NewText("HonorSourceNotice", frame, 22, TextAnchor.MiddleLeft);
            Anchor(source.rectTransform, new Vector2(0f, 1f), new Vector2(610f, -98f), new Vector2(500f, 30f));
            source.color = new Color(0.67f, 0.67f, 0.67f);
            source.text = "PvP 경기장·길드전에서 획득 (준비 중)";
            var close = NewButton(frame, "Close", "닫기", 30, new Color(0.5f, 0.3f, 0.3f), () => SetOpen(false));
            Anchor(close.background.rectTransform, new Vector2(1f, 1f), new Vector2(-100f, -55f), new Vector2(140f, 60f));

            for (int i = 0; i < HonorShop.Offers.Count; i++)
            {
                var offer = HonorShop.Offers[i];
                var row = NewImage($"Offer{i}", frame, new Color(0.14f, 0.16f, 0.21f, 0.97f)).rectTransform;
                Anchor(row, new Vector2(0f, 1f), new Vector2(350f, -150f - i * RowStep), new Vector2(600f, 68f));
                var label = NewText("Label", row, 26, TextAnchor.MiddleLeft);
                Anchor(label.rectTransform, new Vector2(0f, 0.5f), new Vector2(220f, 0f), new Vector2(400f, 56f));
                var def = ConsumableCatalog.Find(offer.ConsumableId);
                label.text = $"{(def != null ? def.Name : offer.ConsumableId)} ×{offer.Count}";
                var buy = NewButton(row, $"HonorBuy{i}", $"명예 {offer.Price}", 24, new Color(0.25f, 0.55f, 0.95f), () => Buy(offer));
                Anchor(buy.background.rectTransform, new Vector2(1f, 0.5f), new Vector2(-90f, 0f), new Vector2(160f, 52f));
            }

            _revenge = NewText("RevengeText", frame, 24, TextAnchor.UpperLeft);
            Anchor(_revenge.rectTransform, new Vector2(0f, 1f), new Vector2(1030f, -460f), new Vector2(640f, 680f));
            _revenge.supportRichText = true;
            _root.SetActive(false);
        }

        public void SetOpen(bool open)
        {
            _root.SetActive(open);
            if (!open) return;
            _root.transform.SetAsLastSibling();
            Refresh();
        }

        private void Buy(HonorOffer offer)
        {
            if (Boot == null) return;
            if (HonorShop.TryBuy(Boot.Bag, offer)) Message?.Invoke("구매했습니다", new Color(0.6f, 1f, 0.65f));
            else Message?.Invoke(Boot.Bag.Honor < offer.Price ? "명예가 부족합니다" : "더 가질 수 없습니다", new Color(1f, 0.6f, 0.5f));
            Refresh();
        }

        private void Refresh()
        {
            if (Boot == null) return;
            _balance.text = $"보유 명예 {Boot.Bag.Honor:N0}";
            var text = new StringBuilder("<size=30>복수 목록</size>\n");
            var entries = Boot.Revenge.Entries;
            if (entries.Count == 0) text.Append("\n<color=#AAAAAA>아직 나를 처치한 상대가 없습니다</color>");
            foreach (var e in entries)
            {
                var when = DateTimeOffset.FromUnixTimeSeconds(e.KilledAt).ToLocalTime();
                text.Append($"\n{e.Nickname} (Lv.{e.Level} 사냥터) · {e.ClassName}  <color=#AAAAAA>{when:MM-dd HH:mm}</color>");
            }
            _revenge.text = text.ToString();
        }
    }
}
