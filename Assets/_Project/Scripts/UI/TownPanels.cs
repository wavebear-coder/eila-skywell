using System;
using System.Collections.Generic;
using ProjectJ.Core.Items;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.UI;
using static ProjectJ.UI.HudKit;

namespace ProjectJ.UI
{
    /// <summary>Vertical scrolling list built from code (rows are plain RectTransforms of fixed height).</summary>
    internal sealed class ScrollList
    {
        private readonly RectTransform _content;
        private readonly float _width;
        private float _y;

        public RectTransform Root { get; }

        public ScrollList(Transform parent, Vector2 anchoredPosition, Vector2 size)
        {
            var bg = NewImage("List", parent, new Color(0f, 0f, 0f, 0.25f));
            Root = bg.rectTransform;
            Anchor(Root, new Vector2(0.5f, 0.5f), anchoredPosition, size);
            bg.gameObject.AddComponent<RectMask2D>();
            _width = size.x;

            _content = NewRect("Content", Root);
            _content.anchorMin = new Vector2(0f, 1f);
            _content.anchorMax = new Vector2(1f, 1f);
            _content.pivot = new Vector2(0.5f, 1f);
            _content.anchoredPosition = Vector2.zero;
            _content.sizeDelta = Vector2.zero;

            var scroll = bg.gameObject.AddComponent<ScrollRect>();
            scroll.content = _content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
            scroll.viewport = Root;
        }

        public void Clear()
        {
            for (int i = _content.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(_content.GetChild(i).gameObject);
            _y = 0f;
            _content.sizeDelta = Vector2.zero;
        }

        /// <summary>Adds a row; children use left-anchored x positions (0 = left edge of the list).</summary>
        public RectTransform AddRow(float height, Color? background = null)
        {
            var img = NewImage("Row", _content, background ?? new Color(1f, 1f, 1f, 0.05f));
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(8f, -_y - 6f);
            rt.sizeDelta = new Vector2(_width - 16f, height);
            _y += height + 8f;
            _content.sizeDelta = new Vector2(0f, _y + 6f);
            return rt;
        }

        public static Text Label(RectTransform row, string text, float x, float width, int size, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var t = NewText("Text", row, size, align);
            var rt = t.rectTransform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(x, 0f);
            rt.sizeDelta = new Vector2(width, 0f);
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.text = text;
            return t;
        }

        public static Button Button(RectTransform row, string text, float rightX, float width, Color color, Action onClick, bool interactable = true)
        {
            var b = NewButton(row, "Button", text, 26, interactable ? color : new Color(0.25f, 0.25f, 0.28f), onClick);
            var rt = b.background.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 0.5f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.anchoredPosition = new Vector2(-rightX, 0f);
            rt.sizeDelta = new Vector2(width, 56f);
            b.button.interactable = interactable;
            return b.button;
        }
    }

    /// <summary>Shared modal frame: dim background, title, gold readout, close button.</summary>
    internal abstract class TownWindow
    {
        protected static readonly Color BuyColor = new Color(0.25f, 0.55f, 0.95f);
        protected static readonly Color Good = new Color(0.55f, 1f, 0.65f);
        protected static readonly Color Bad = new Color(1f, 0.55f, 0.45f);

        private readonly GameObject _root;
        private readonly Text _gold;
        protected readonly RectTransform Frame;

        public event Action<string, Color> Message;
        public bool IsOpen => _root.activeSelf;

        protected TownWindow(RectTransform canvas, string name, string title, Vector2 size)
        {
            var dim = NewImage(name, canvas, new Color(0f, 0f, 0f, 0.45f));
            Stretch(dim.rectTransform);
            _root = dim.gameObject;
            Frame = NewImage("Frame", dim.transform, new Color(0.08f, 0.09f, 0.12f, 0.97f)).rectTransform;
            Anchor(Frame, new Vector2(0.5f, 0.5f), Vector2.zero, size);

            var t = NewText("Title", Frame, 38, TextAnchor.MiddleLeft);
            Anchor(t.rectTransform, new Vector2(0f, 1f), new Vector2(250f, -50f), new Vector2(440f, 60f));
            t.text = title;
            t.supportRichText = true;
            _gold = NewText("Gold", Frame, 28, TextAnchor.MiddleRight);
            Anchor(_gold.rectTransform, new Vector2(1f, 1f), new Vector2(-390f, -50f), new Vector2(360f, 60f));
            _gold.supportRichText = true;
            var close = NewButton(Frame, "Close", "닫기", 30, new Color(0.5f, 0.3f, 0.3f), () => SetOpen(false));
            Anchor(close.background.rectTransform, new Vector2(1f, 1f), new Vector2(-100f, -50f), new Vector2(140f, 60f));
            _root.SetActive(false);
        }

        public void SetOpen(bool open)
        {
            _root.SetActive(open);
            if (open)
            {
                _root.transform.SetAsLastSibling();
                Refresh();
            }
        }

        protected static PrototypeBootstrap Boot => PrototypeBootstrap.Instance;

        public void Refresh()
        {
            if (!IsOpen || Boot == null) return;
            var bag = Boot.Bag;
            _gold.text = $"<color=#FFD25A>골드 {bag.Gold:N0}</color>";
            Rebuild();
        }

        protected abstract void Rebuild();

        protected void Say(bool ok, string message)
        {
            Message?.Invoke(message, ok ? Good : Bad);
            Refresh();
        }

        protected static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);
    }

    /// <summary>잡화상: HP/MP potions and the four buff families in grades 5 … 1.</summary>
    internal sealed class ShopPanel : TownWindow
    {
        private readonly ScrollList _list;

        public ShopPanel(RectTransform canvas) : base(canvas, "ShopPanel", "잡화상 모라 <size=26><color=#AAAAAA>소모품</color></size>",
            new Vector2(1200f, 820f))
        {
            _list = new ScrollList(Frame, new Vector2(0f, -40f), new Vector2(1140f, 680f));
        }

        protected override void Rebuild()
        {
            _list.Clear();
            var bag = Boot.Bag;
            foreach (var def in ConsumableCatalog.All)
            {
                var row = _list.AddRow(76f);
                var color = def.IsBuff ? GradeTint(def.Grade) : def.Kind == ConsumableKind.HealHp ? new Color(1f, 0.45f, 0.45f) : new Color(0.5f, 0.7f, 1f);
                ScrollList.Label(row, $"<color=#{Hex(color)}>{def.Name}</color>", 20f, 300f, 28);
                ScrollList.Label(row, $"<color=#CCCCCC>{def.Describe()}</color>", 320f, 300f, 22);
                ScrollList.Label(row, $"<color=#FFD25A>{def.Price:N0}</color> 골드", 620f, 170f, 24);
                ScrollList.Label(row, $"보유 {bag.CountOf(def.Id)}", 790f, 120f, 22);
                string id = def.Id;
                ScrollList.Button(row, "10개", 14f, 100f, BuyColor, () => Buy(id, 10), bag.Gold >= def.Price * 10);
                ScrollList.Button(row, "1개", 124f, 100f, BuyColor, () => Buy(id, 1), bag.Gold >= def.Price);
            }
        }

        private void Buy(string id, int count)
        {
            bool ok = TownServices.BuyConsumable(Boot, id, count, out var msg);
            Say(ok, msg);
        }

        /// <summary>5등급 grey … 1등급 orange (same feel as item grades, but independent).</summary>
        public static Color GradeTint(int grade)
        {
            switch (grade)
            {
                case 1: return new Color(1f, 0.6f, 0.25f);
                case 2: return new Color(0.8f, 0.5f, 1f);
                case 3: return new Color(0.4f, 0.7f, 1f);
                case 4: return new Color(0.5f, 0.95f, 0.5f);
                default: return new Color(0.85f, 0.85f, 0.85f);
            }
        }
    }

    /// <summary>스킬서 상인: per-class tabs; books for every skill above Lv.1, learned per class.</summary>
    internal sealed class SkillBookPanel : TownWindow
    {
        private readonly ScrollList _list;
        private readonly List<(Image bg, ClassId id)> _tabs = new List<(Image, ClassId)>();
        private ClassId _selected;
        private bool _selectedSet;

        public SkillBookPanel(RectTransform canvas) : base(canvas, "SkillBookPanel", "스킬서 상인 에델", new Vector2(1200f, 820f))
        {
            _list = new ScrollList(Frame, new Vector2(0f, -90f), new Vector2(1140f, 580f));
        }

        private void BuildTabs()
        {
            if (_tabs.Count > 0 || Boot == null || Boot.Classes == null) return;
            float x = -460f;
            foreach (var cls in Boot.Classes)
            {
                if (cls == null) continue;
                var id = cls.Id;
                var b = NewButton(Frame, $"Tab{id}", cls.DisplayName, 26, Color.white, () =>
                {
                    _selected = id;
                    Refresh();
                });
                Anchor(b.background.rectTransform, new Vector2(0.5f, 1f), new Vector2(x, -130f), new Vector2(210f, 56f));
                _tabs.Add((b.background, id));
                x += 230f;
            }
        }

        protected override void Rebuild()
        {
            BuildTabs();
            if (!_selectedSet && Boot.CurrentClass != null)
            {
                _selected = Boot.CurrentClass.Id; // open on the class being played
                _selectedSet = true;
            }
            foreach (var (bg, id) in _tabs)
            {
                var cls = Boot.FindClass(id);
                var c = cls != null ? cls.Color : Color.gray;
                bg.color = id == _selected ? Color.Lerp(c, Color.white, 0.15f) : Color.Lerp(c, Color.black, 0.6f);
            }

            _list.Clear();
            var data = Boot.FindClass(_selected);
            if (data == null) return;
            var progress = Boot.ProgressOf(_selected);
            foreach (var skill in data.Skills)
            {
                if (skill == null) continue;
                var row = _list.AddRow(96f);
                bool innate = skill.UnlockLevel <= 1;
                bool known = innate || progress.Knows(skill.Id);
                bool levelOk = progress.Level >= skill.UnlockLevel;
                ScrollList.Label(row, $"<color=#{Hex(Color.Lerp(skill.EffectColor, Color.white, 0.4f))}>{skill.DisplayName}</color>", 20f, 300f, 30);
                ScrollList.Label(row, $"<color=#CCCCCC>Lv.{skill.UnlockLevel} · 쿨타임 {skill.Cooldown:0.#}초 · MP {skill.EffectiveManaCost}</color>",
                    320f, 420f, 22);
                if (innate)
                {
                    ScrollList.Label(row, "<color=#8CFFA0>기본 스킬</color>", 760f, 200f, 24);
                    continue;
                }
                int price = TownServices.SkillBookPrice(skill);
                ScrollList.Label(row, known
                    ? "<color=#8CFFA0>습득함</color>"
                    : $"<color=#FFD25A>{price:N0}</color> 골드{(levelOk ? "" : $"\n<size=20><color=#FF8C78>Lv.{skill.UnlockLevel}부터 사용</color></size>")}",
                    760f, 200f, 24);
                if (!known)
                {
                    var s = skill;
                    var cls = _selected;
                    ScrollList.Button(row, "구매", 14f, 140f, BuyColor, () =>
                    {
                        bool ok = TownServices.BuySkillBook(Boot, cls, s, out var msg);
                        Say(ok, msg);
                    }, Boot.Bag.Gold >= price);
                }
            }
            var note = _list.AddRow(60f, new Color(0f, 0f, 0f, 0f));
            ScrollList.Label(note, "<color=#AAAAAA>스킬서는 구매 즉시 해당 직업이 익힙니다. 레벨이 낮으면 해금 레벨부터 사용할 수 있습니다.</color>",
                20f, 1080f, 22);
        }
    }

    /// <summary>창고지기: bag on the left (맡기기), storage on the right (꺼내기). Equipped items stay worn.</summary>
    internal sealed class StoragePanel : TownWindow
    {
        private readonly ScrollList _bag, _storage;
        private readonly Text _bagTitle, _storageTitle;

        public StoragePanel(RectTransform canvas) : base(canvas, "StoragePanel", "창고지기 구스타", new Vector2(1400f, 820f))
        {
            _bagTitle = NewText("BagTitle", Frame, 28, TextAnchor.MiddleLeft);
            Anchor(_bagTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(-340f, -120f), new Vector2(640f, 40f));
            _storageTitle = NewText("StorageTitle", Frame, 28, TextAnchor.MiddleLeft);
            Anchor(_storageTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(340f, -120f), new Vector2(640f, 40f));
            _bag = new ScrollList(Frame, new Vector2(-340f, -70f), new Vector2(660f, 600f));
            _storage = new ScrollList(Frame, new Vector2(340f, -70f), new Vector2(660f, 600f));
        }

        protected override void Rebuild()
        {
            var bag = Boot.Bag;
            var storage = Boot.Storage;
            _bagTitle.text = $"가방 {bag.Items.Count}/{bag.Capacity}";
            _storageTitle.text = $"창고 {storage.Items.Count}/{storage.Capacity}";

            _bag.Clear();
            foreach (var item in bag.Items) Row(_bag, item, "맡기기", !storage.IsFull, uid =>
            {
                bool ok = TownServices.Deposit(Boot, uid, out var msg);
                Say(ok, msg);
            });
            _storage.Clear();
            foreach (var item in storage.Items) Row(_storage, item, "꺼내기", !bag.IsFull, uid =>
            {
                bool ok = TownServices.Withdraw(Boot, uid, out var msg);
                Say(ok, msg);
            });
            if (storage.Items.Count == 0)
            {
                var row = _storage.AddRow(60f, new Color(0f, 0f, 0f, 0f));
                ScrollList.Label(row, "<color=#AAAAAA>비어 있음 — 왼쪽에서 맡길 장비를 고르세요</color>", 20f, 600f, 22);
            }
        }

        private static void Row(ScrollList list, ItemInstance item, string action, bool can, Action<long> onClick)
        {
            var row = list.AddRow(70f);
            string enh = item.Enhance > 0 ? $"+{item.Enhance} " : "";
            ScrollList.Label(row, $"<color=#{Hex(ItemCatalog.GradeColor(item.Grade))}>{enh}{item.DisplayName}</color>", 16f, 380f, 24);
            ScrollList.Label(row, $"<color=#AAAAAA>Lv.{item.ItemLevel}</color>", 400f, 90f, 22);
            long uid = item.Uid;
            ScrollList.Button(row, action, 10f, 130f, new Color(0.3f, 0.5f, 0.4f), () => onClick(uid), can);
        }
    }

    /// <summary>텔레포터: paid jumps to each hunting ground's entrance.</summary>
    internal sealed class TeleportPanel : TownWindow
    {
        private readonly ScrollList _list;

        public TeleportPanel(RectTransform canvas) : base(canvas, "TeleportPanel", "텔레포터 세린", new Vector2(1000f, 640f))
        {
            _list = new ScrollList(Frame, new Vector2(0f, -40f), new Vector2(940f, 500f));
        }

        protected override void Rebuild()
        {
            _list.Clear();
            int level = PrototypeBootstrap.Player != null ? PrototypeBootstrap.Player.GetComponent<PlayerProgression>().Level : 1;
            foreach (var d in Boot.TeleportDestinations())
            {
                var row = _list.AddRow(90f);
                ScrollList.Label(row, d.Name, 20f, 380f, 30);
                string lv = level + 2 < d.RecommendedLevel ? $"<color=#FF8C78>권장 Lv.{d.RecommendedLevel}+</color>" : $"<color=#AAAAAA>권장 Lv.{d.RecommendedLevel}+</color>";
                ScrollList.Label(row, lv, 400f, 200f, 22);
                ScrollList.Label(row, $"<color=#FFD25A>{d.Price:N0}</color> 골드", 600f, 150f, 24);
                var dest = d;
                ScrollList.Button(row, "이동", 14f, 130f, BuyColor, () =>
                {
                    bool ok = TownServices.Teleport(Boot, dest, out var msg);
                    Say(ok, msg);
                    if (ok) SetOpen(false);
                }, Boot.Bag.Gold >= d.Price);
            }
            var note = _list.AddRow(50f, new Color(0f, 0f, 0f, 0f));
            ScrollList.Label(note, "<color=#AAAAAA>마을로 돌아올 때는 상단의 「귀환」을 사용하세요.</color>", 20f, 880f, 22);
        }
    }

    /// <summary>물약 가방: owned consumables with a use button (buffs show their remaining time on the HUD).</summary>
    internal sealed class PotionPanel : TownWindow
    {
        private readonly ScrollList _list;

        public PotionPanel(RectTransform canvas) : base(canvas, "PotionPanel", "물약", new Vector2(1000f, 700f))
        {
            _list = new ScrollList(Frame, new Vector2(0f, -40f), new Vector2(940f, 560f));
        }

        protected override void Rebuild()
        {
            _list.Clear();
            var bag = Boot.Bag;
            int shown = 0;
            foreach (var def in ConsumableCatalog.All)
            {
                int n = bag.CountOf(def.Id);
                if (n <= 0) continue;
                shown++;
                var row = _list.AddRow(76f);
                var color = def.IsBuff ? ShopPanel.GradeTint(def.Grade) : Color.white;
                ScrollList.Label(row, $"<color=#{Hex(color)}>{def.Name}</color>  ×{n}", 20f, 380f, 26);
                ScrollList.Label(row, $"<color=#CCCCCC>{def.Describe()}</color>", 400f, 330f, 22);
                string id = def.Id;
                ScrollList.Button(row, "사용", 14f, 130f, new Color(0.3f, 0.55f, 0.4f), () =>
                {
                    var r = ConsumableService.Use(id, PrototypeBootstrap.Player, Boot.Bag);
                    if (r == UseResult.Used) Refresh();
                    else Say(false, ConsumableService.Message(r));
                });
            }
            if (shown == 0)
            {
                var row = _list.AddRow(60f, new Color(0f, 0f, 0f, 0f));
                ScrollList.Label(row, "<color=#AAAAAA>물약이 없습니다 — 마을의 잡화상 모라에게서 구매하세요.</color>", 20f, 880f, 24);
            }
        }
    }
}
